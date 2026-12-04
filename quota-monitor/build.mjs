import esbuild from "esbuild";
import fs from "node:fs";
import path from "node:path";

const root = process.cwd();
const distDir = path.join(root, "dist");
fs.mkdirSync(distDir, { recursive: true });

// 1. Собираем MCP-сервер в один самодостаточный CJS-файл.
await esbuild.build({
  entryPoints: [path.join(root, "src", "server.ts")],
  bundle: true,
  platform: "node",
  format: "cjs",
  target: "node20",
  outfile: path.join(distDir, "server.cjs"),
});

// 2. Собираем клиентский код UI-панели и встраиваем в один HTML-файл.
const uiBuild = await esbuild.build({
  entryPoints: [path.join(root, "src", "ui.ts")],
  bundle: true,
  platform: "browser",
  format: "iife",
  target: "es2022",
  minify: true,
  write: false,
});

const jsBundle = uiBuild.outputFiles[0].text;
const template = fs.readFileSync(path.join(root, "src", "ui.html"), "utf8");
const finalHtml = template.replace("/*__INLINE_JS__*/", () => jsBundle);

fs.writeFileSync(path.join(distDir, "app.html"), finalHtml, "utf8");
console.log("Сборка завершена: dist/server.cjs и dist/app.html");
