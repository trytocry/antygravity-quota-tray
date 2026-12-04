import { execFile } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { promisify } from "node:util";
import { Server } from "@modelcontextprotocol/sdk/server/index.js";
import { StdioServerTransport } from "@modelcontextprotocol/sdk/server/stdio.js";
import {
  CallToolRequestSchema,
  ListResourcesRequestSchema,
  ListToolsRequestSchema,
  ReadResourceRequestSchema,
} from "@modelcontextprotocol/sdk/types.js";

const execFileAsync = promisify(execFile);

const APP_URI = "ui://quota-monitor/app.html";

interface QuotaItem {
  kind: "five_hour" | "weekly" | "other";
  label: string;
  remaining: number;
  resetText: string;
  resetActive: boolean;
}

interface QuotaGroup {
  model: string;
  items: QuotaItem[];
}

interface QuotaPayload {
  updatedAt: string;
  groups: QuotaGroup[];
  raw: string;
  error?: string;
}

// Находит бинарник agy.exe в стандартной папке пользователя или в PATH.
function resolveAgyBinary(): string {
  if (process.env.AGY_BIN && fs.existsSync(process.env.AGY_BIN)) {
    return process.env.AGY_BIN;
  }
  const localAppData = process.env.LOCALAPPDATA;
  if (localAppData) {
    const candidate = path.join(localAppData, "agy", "bin", "agy.exe");
    if (fs.existsSync(candidate)) {
      return candidate;
    }
  }
  return "agy";
}

// Убирает ANSI-последовательности из вывода CLI.
function stripAnsi(input: string): string {
  return input.replace(/\x1B\[[0-9;]*[A-Za-z]/g, "");
}

// Разбирает текстовый вывод команды `agy -p "/usage"` в структуру по группам моделей.
function parseUsageOutput(rawOutput: string): QuotaGroup[] {
  const clean = stripAnsi(rawOutput).replace(/\r\n/g, "\n");
  const lines = clean.split("\n").map((l) => l.trim()).filter(Boolean);

  const groupsMap = new Map<string, QuotaItem[]>();
  const lineRegex =
    /^(.*?)\s+(Weekly Limit Remaining|Five Hour Limit Remaining)\s+(\d+)%\s+(.+)$/i;

  for (const line of lines) {
    const match = line.match(lineRegex);
    if (!match) continue;

    const model = match[1].trim();
    const limitType = match[2].toLowerCase();
    const remaining = Math.max(0, Math.min(100, Number.parseInt(match[3], 10)));
    const resetText = match[4].trim();
    const isFiveHour = limitType.includes("five hour");
    const kind: QuotaItem["kind"] = isFiveHour ? "five_hour" : "weekly";
    const label = isFiveHour ? "5-часовой лимит" : "Недельный лимит";
    const resetActive = !resetText.startsWith("1970-01-01");

    if (!groupsMap.has(model)) {
      groupsMap.set(model, []);
    }
    groupsMap.get(model)!.push({
      kind,
      label,
      remaining,
      resetText,
      resetActive,
    });
  }

  // Сортируем внутри каждой группы: сначала 5-часовой лимит, затем недельный.
  const order: Record<QuotaItem["kind"], number> = {
    five_hour: 0,
    weekly: 1,
    other: 2,
  };

  return Array.from(groupsMap.entries()).map(([model, items]) => ({
    model,
    items: items.sort((a, b) => order[a.kind] - order[b.kind]),
  }));
}

// Формирует краткий текстовый отчёт для модели.
function formatTextSummary(payload: QuotaPayload): string {
  if (payload.error) {
    return `Ошибка получения лимитов: ${payload.error}`;
  }
  if (payload.groups.length === 0) {
    return payload.raw || "Не удалось разобрать вывод agy -p \"/usage\".";
  }
  const lines: string[] = [];
  for (const group of payload.groups) {
    const parts = group.items.map((item) => {
      const reset = item.resetActive ? `сброс ${item.resetText}` : "окно не начато";
      return `${item.label}: ${item.remaining}% (${reset})`;
    });
    lines.push(`${group.model} — ${parts.join("; ")}`);
  }
  return lines.join("\n");
}

// Запускает `agy -p "/usage"` и возвращает разобранные данные.
async function fetchQuota(): Promise<QuotaPayload> {
  const updatedAt = new Date().toISOString();
  const agyBin = resolveAgyBinary();

  try {
    const { stdout, stderr } = await execFileAsync(agyBin, ["-p", "/usage"], {
      timeout: 25000,
      windowsHide: true,
      encoding: "utf8",
    });

    const combined = (stdout || "").trim() || (stderr || "").trim();
    const groups = parseUsageOutput(combined);

    if (groups.length === 0 && !combined) {
      return {
        updatedAt,
        groups: [],
        raw: "",
        error: "Команда agy не вернула данных. Проверьте авторизацию через agy в терминале.",
      };
    }

    return {
      updatedAt,
      groups,
      raw: stripAnsi(combined),
    };
  } catch (err: unknown) {
    const message =
      err instanceof Error ? err.message : String(err);
    return {
      updatedAt,
      groups: [],
      raw: "",
      error: `Не удалось выполнить ${agyBin} -p "/usage": ${message}`,
    };
  }
}

// Загружает собранный HTML UI-панели.
function loadAppHtml(): string {
  const htmlPath =
    process.env.QUOTA_MONITOR_HTML ||
    path.join(__dirname, "..", "ui", "app.html");
  return fs.readFileSync(htmlPath, "utf8");
}

const server = new Server(
  {
    name: "quota-monitor",
    version: "1.0.0",
  },
  {
    capabilities: {
      tools: {},
      resources: {},
    },
  }
);

server.setRequestHandler(ListResourcesRequestSchema, async () => ({
  resources: [
    {
      uri: APP_URI,
      name: "Лимиты Antigravity",
      description: "Интерактивная панель 5-часового и недельного лимитов Antigravity",
      mimeType: "text/html;profile=mcp-app",
      _meta: {
        ui: {
          prefersBorder: false,
        },
      },
    },
  ],
}));

server.setRequestHandler(ReadResourceRequestSchema, async (request) => {
  if (request.params.uri !== APP_URI) {
    throw new Error(`Неизвестный ресурс: ${request.params.uri}`);
  }
  return {
    contents: [
      {
        uri: APP_URI,
        mimeType: "text/html;profile=mcp-app",
        text: loadAppHtml(),
        _meta: {
          ui: {
            prefersBorder: false,
          },
        },
      },
    ],
  };
});

server.setRequestHandler(ListToolsRequestSchema, async () => ({
  tools: [
    {
      name: "open_quota_monitor",
      title: "Лимиты Antigravity",
      description:
        "Открывает панель с текущими 5-часовым и недельным лимитами моделей Antigravity.",
      inputSchema: {
        type: "object",
        properties: {},
        additionalProperties: false,
      },
      _meta: {
        ui: {
          resourceUri: APP_URI,
        },
        "com.google.antigravity/ui": {
          entrypoints: [
            { type: "aux_pane", title: "Лимиты" },
            { type: "global", title: "Лимиты" },
          ],
        },
      },
    },
    {
      name: "show_quota_inline",
      title: "Показать лимиты в чате",
      description:
        "Отображает компактную карточку 5-часового и недельного лимитов прямо внутри ленты чата.",
      inputSchema: {
        type: "object",
        properties: {},
        additionalProperties: false,
      },
      _meta: {
        ui: {
          resourceUri: APP_URI,
        },
      },
    },
    {
      name: "refresh_quota",
      title: "Обновить лимиты",
      description: "Внутренний инструмент панели для повторного чтения квот через agy.",
      inputSchema: {
        type: "object",
        properties: {},
        additionalProperties: false,
      },
      _meta: {
        ui: {
          visibility: ["app"],
        },
      },
    },
  ],
}));

server.setRequestHandler(CallToolRequestSchema, async (request) => {
  const { name } = request.params;
  if (
    name !== "open_quota_monitor" &&
    name !== "show_quota_inline" &&
    name !== "refresh_quota"
  ) {
    throw new Error(`Неизвестный инструмент: ${name}`);
  }

  const payload = await fetchQuota();
  return {
    content: [
      {
        type: "text",
        text: formatTextSummary(payload),
      },
    ],
    structuredContent: payload as unknown as Record<string, unknown>,
  };
});

async function main(): Promise<void> {
  const transport = new StdioServerTransport();
  await server.connect(transport);
}

main().catch((err) => {
  console.error("Ошибка запуска MCP-сервера quota-monitor:", err);
  process.exit(1);
});
