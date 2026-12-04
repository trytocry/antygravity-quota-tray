import {
  App,
  applyDocumentTheme,
  applyHostStyleVariables,
} from "@modelcontextprotocol/ext-apps";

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
  updatedAt?: string;
  groups?: QuotaGroup[];
  raw?: string;
  error?: string;
}

const app = new App({ name: "Лимиты Antigravity", version: "1.0.0" }, {});

const statusEl = document.getElementById("status") as HTMLElement;
const contentEl = document.getElementById("content") as HTMLElement;
const refreshBtn = document.getElementById("refresh-btn") as HTMLButtonElement;
const intervalSelect = document.getElementById("interval-select") as HTMLSelectElement;

let autoRefreshTimer: number | null = null;
let isLoading = false;

// Форматирует время в 24-часовом формате (ЧЧ:ММ:СС).
function formatTime(iso?: string): string {
  const date = iso ? new Date(iso) : new Date();
  if (Number.isNaN(date.getTime())) return "";
  return date.toLocaleTimeString("ru-RU", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false,
  });
}

// Разбирает дату сброса из ISO-8601 (UTC) или формата "YYYY-MM-DD HH:MM MSK".
function parseResetDate(resetText: string): Date | null {
  const isoDate = new Date(resetText);
  if (!Number.isNaN(isoDate.getTime())) {
    return isoDate;
  }
  const m = resetText.match(/^(\d{4})-(\d{2})-(\d{2})\s+(\d{2}):(\d{2})/);
  if (!m) return null;
  const [, y, mo, d, h, mi] = m;
  const parsed = new Date(
    Number(y),
    Number(mo) - 1,
    Number(d),
    Number(h),
    Number(mi),
    0
  );
  return Number.isNaN(parsed.getTime()) ? null : parsed;
}

// Форматирует дату сброса в локальном 24-часовом формате и считает остаток времени.
function formatResetInfo(resetText: string): string {
  const target = parseResetDate(resetText);
  if (!target) return `Сброс: ${resetText}`;

  const datePart = target.toLocaleDateString("ru-RU", {
    day: "2-digit",
    month: "2-digit",
  });
  const timePart = target.toLocaleTimeString("ru-RU", {
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  });

  const diffMs = target.getTime() - Date.now();
  let countdown = "";
  if (diffMs > 0) {
    const totalMin = Math.floor(diffMs / 60000);
    const days = Math.floor(totalMin / (60 * 24));
    const hours = Math.floor((totalMin % (60 * 24)) / 60);
    const mins = totalMin % 60;
    if (days > 0) countdown = ` (через ${days} д ${hours} ч)`;
    else if (hours > 0) countdown = ` (через ${hours} ч ${mins} мин)`;
    else countdown = ` (через ${mins} мин)`;
  }

  return `Сброс: ${datePart} в ${timePart}${countdown}`;
}

// Определяет цветовой класс прогресс-бара по проценту остатка.
function toneClass(remaining: number): string {
  if (remaining >= 50) return "tone-ok";
  if (remaining >= 20) return "tone-warn";
  return "tone-danger";
}

function escapeHtml(text: string): string {
  return text
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function setLoading(loading: boolean): void {
  isLoading = loading;
  refreshBtn.disabled = loading;
  refreshBtn.textContent = loading ? "Обновляю…" : "Обновить";
}

function renderLoading(): void {
  setLoading(true);
  statusEl.textContent = "Запрашиваю лимиты через agy…";
  if (!contentEl.innerHTML.trim()) {
    contentEl.innerHTML = `<div class="empty">Загрузка данных…</div>`;
  }
}

function renderPayload(payload: QuotaPayload | undefined): void {
  setLoading(false);

  if (!payload) {
    statusEl.textContent = "Нет данных";
    contentEl.innerHTML = `<div class="empty">Нажмите «Обновить», чтобы загрузить лимиты.</div>`;
    return;
  }

  const timeStr = formatTime(payload.updatedAt);
  statusEl.textContent = timeStr ? `Обновлено в ${timeStr}` : "Обновлено";

  if (payload.error) {
    contentEl.innerHTML = `
      <div class="error-box">
        <div class="error-title">Не удалось получить лимиты</div>
        <div class="error-msg">${escapeHtml(payload.error)}</div>
      </div>
    `;
    return;
  }

  const groups = payload.groups || [];
  if (groups.length === 0) {
    contentEl.innerHTML = `
      <div class="error-box">
        <div class="error-title">Неожиданный формат вывода</div>
        <pre class="raw-pre">${escapeHtml(payload.raw || "(пусто)")}</pre>
      </div>
    `;
    return;
  }

  const cardsHtml = groups
    .map((group) => {
      const rowsHtml = group.items
        .map((item) => {
          const tone = toneClass(item.remaining);
          const resetLabel = item.resetActive
            ? escapeHtml(formatResetInfo(item.resetText))
            : "Окно ещё не начато";

          return `
            <div class="quota-row">
              <div class="quota-row-head">
                <span class="quota-label">${escapeHtml(item.label)}</span>
                <span class="quota-pct ${tone}">${item.remaining}%</span>
              </div>
              <div class="bar-track" role="progressbar" aria-valuenow="${item.remaining}" aria-valuemin="0" aria-valuemax="100">
                <div class="bar-fill ${tone}" style="width: ${item.remaining}%"></div>
              </div>
              <div class="quota-reset">${resetLabel}</div>
            </div>
          `;
        })
        .join("");

      return `
        <section class="card">
          <h2 class="card-title">${escapeHtml(group.model)}</h2>
          <div class="card-body">${rowsHtml}</div>
        </section>
      `;
    })
    .join("");

  const rawBlock = payload.raw
    ? `<details class="raw-details">
         <summary>Исходный вывод agy</summary>
         <pre class="raw-pre">${escapeHtml(payload.raw)}</pre>
       </details>`
    : "";

  contentEl.innerHTML = `<div class="cards">${cardsHtml}</div>${rawBlock}`;
}

async function triggerRefresh(): Promise<void> {
  if (isLoading) return;
  renderLoading();
  try {
    const result = await app.callServerTool({
      name: "refresh_quota",
      arguments: {},
    });
    renderPayload(result.structuredContent as QuotaPayload | undefined);
  } catch (err: unknown) {
    const message = err instanceof Error ? err.message : String(err);
    renderPayload({
      updatedAt: new Date().toISOString(),
      error: message,
    });
  }
}

function updateAutoRefresh(): void {
  if (autoRefreshTimer !== null) {
    window.clearInterval(autoRefreshTimer);
    autoRefreshTimer = null;
  }
  const minutes = Number.parseInt(intervalSelect.value, 10);
  if (minutes > 0) {
    autoRefreshTimer = window.setInterval(() => {
      void triggerRefresh();
    }, minutes * 60 * 1000);
  }
}

refreshBtn.addEventListener("click", () => {
  void triggerRefresh();
});

intervalSelect.addEventListener("change", () => {
  updateAutoRefresh();
});

// Регистрируем обработчики до connect(), чтобы не пропустить начальный результат.
app.ontoolinput = () => {
  renderLoading();
};

app.ontoolresult = (result) => {
  renderPayload(result.structuredContent as QuotaPayload | undefined);
};

app.onhostcontextchanged = (ctx) => {
  if (ctx.theme) applyDocumentTheme(ctx.theme);
  if (ctx.styles?.variables) applyHostStyleVariables(ctx.styles.variables);
};

async function init(): Promise<void> {
  await app.connect();
  const ctx = app.getHostContext();
  if (ctx?.theme) applyDocumentTheme(ctx.theme);
  if (ctx?.styles?.variables) applyHostStyleVariables(ctx.styles.variables);
}

void init();
