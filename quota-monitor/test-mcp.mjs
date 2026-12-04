import { spawn } from "node:child_process";
import path from "node:path";

const serverPath = path.join(
  process.env.USERPROFILE || "",
  ".gemini",
  "config",
  "plugins",
  "quota-monitor",
  "bin",
  "server.cjs"
);

const child = spawn("node", [serverPath], {
  stdio: ["pipe", "pipe", "pipe"],
});

child.stderr.on("data", (chunk) => {
  process.stderr.write("[stderr] " + chunk.toString());
});

let buffer = "";
const pending = new Map();

child.stdout.on("data", (chunk) => {
  buffer += chunk.toString();
  let idx;
  while ((idx = buffer.indexOf("\n")) !== -1) {
    const line = buffer.slice(0, idx).trim();
    buffer = buffer.slice(idx + 1);
    if (!line) continue;
    const msg = JSON.parse(line);
    if (msg.id && pending.has(msg.id)) {
      pending.get(msg.id)(msg);
      pending.delete(msg.id);
    }
  }
});

let nextId = 1;
function rpc(method, params = {}) {
  const id = nextId++;
  return new Promise((resolve) => {
    pending.set(id, resolve);
    child.stdin.write(
      JSON.stringify({ jsonrpc: "2.0", id, method, params }) + "\n"
    );
  });
}

const init = await rpc("initialize", {
  protocolVersion: "2024-11-05",
  capabilities: {},
  clientInfo: { name: "test", version: "1.0.0" },
});
console.log("initialize:", init.result?.serverInfo);

child.stdin.write(
  JSON.stringify({ jsonrpc: "2.0", method: "notifications/initialized" }) + "\n"
);

const tools = await rpc("tools/list");
console.log("tools/list:", JSON.stringify(tools.result?.tools, null, 2));

const resources = await rpc("resources/list");
console.log("resources/list:", JSON.stringify(resources.result?.resources, null, 2));

const readRes = await rpc("resources/read", {
  uri: "ui://quota-monitor/app.html",
});
const html = readRes.result?.contents?.[0]?.text || "";
console.log("app.html length:", html.length, "mime:", readRes.result?.contents?.[0]?.mimeType);

const callRes = await rpc("tools/call", {
  name: "open_quota_monitor",
  arguments: {},
});
console.log("tools/call content:", callRes.result?.content);
console.log("tools/call structuredContent:", JSON.stringify(callRes.result?.structuredContent, null, 2));

child.kill();
