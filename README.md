# Antigravity Quota Monitor

Набор инструментов для отображения 5-часового и недельного лимитов моделей **Google Antigravity** (через `agy usage`):

1. **[`quota-tray/`](quota-tray/)** — нативный виджет для панели задач Windows 11 рядом со стрелкой трея (`^`).
2. **[`quota-monitor/`](quota-monitor/)** — локальный плагин (MCP App) для самого приложения Antigravity (боковая панель + карточка в ленте чата).

## Требования

- Установленный и авторизованный **Antigravity CLI (`agy`)**:
  ```powershell
  irm https://antigravity.google/cli/install.ps1 | iex
  agy
  ```
- Windows 10 / 11 (для `quota-tray` используется встроенный компилятор `.NET Framework 4.x`, сторонних зависимостей не требуется).
- Node.js 20+ (для сборки `quota-monitor`).

---

## 1. Виджет панели задач Windows 11 (`quota-tray`)

- Прозрачный виджет `UpdateLayeredWindow` слева от стрелки `^` в системном трее.
- Шрифт `Segoe UI Variable Text` и выравнивание по высоте системного индикатора языка (`РУС`/`ENG`) и часов.
- Монохромный (по умолчанию) или цветной значок Antigravity (переключается по правому клику).
- Левый клик — всплывающая карточка Windows 11 Fluent с 5-часовым и недельным лимитами и обратным отсчётом до сброса.
- Правый клик — обновление, интервал (5 / 10 / 15 мин), стиль значка, автозапуск с Windows.

### Сборка и установка

Собрать только виджет (с иконкой `app.ico`, генерируется через `make-icon.ps1`):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\quota-tray\build-tray.ps1
```

Собрать самодостаточный установщик `QuotaTray-Setup.exe` (устанавливает в `%LOCALAPPDATA%\Programs\AntigravityQuotaTray`, создаёт ярлыки на Рабочем столе и в меню «Пуск», включает автозапуск и регистрирует удаление в «Приложения и возможности» Windows):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\quota-tray\build-installer.ps1
```

Поддерживаются флаги `/silent` (тихая установка) и `/uninstall` (удаление).

---

## 2. Плагин для Antigravity (`quota-monitor`)

MCP App с двумя режимами:
- `open_quota_monitor` — правая боковая панель (`+` → «Лимиты») и пункт в левом меню.
- `show_quota_inline` — компактная карточка прямо в ленте чата.

### Сборка

```powershell
cd quota-monitor
npm install
npm run build
```

Скопируйте собранные `dist/server.cjs` → `bin/server.cjs`, `dist/app.html` → `ui/app.html`, `assets/logo.svg` и манифесты (`plugin.json`, `mcp_config.json`) в `%USERPROFILE%\.gemini\config\plugins\quota-monitor\`.
