# MermaidMcpServer

Сервер рендеринга Mermaid-диаграмм с двухпанельным веб-UI (слева код, справа диаграмма)
и встроенным MCP-сервером (Streamable HTTP). Meziantou.Framework обрабатывает Mermaid,
генерирует код диаграмм и строит SVG и PNG из одной схемы размещения.

## Возможности
- Двухпанельный редактор с предпросмотром, светлой и тёмной темой и скачиванием SVG и PNG.
- В XY-диаграммах столбцы в общей позиции выводятся рядом. Подписи значений отображаются там, где им хватает места.
- Биржевой график со свечами OHLC и объёмом на отдельных панелях с общей осью дат.
- MCP-сервер (Streamable HTTP, `/mcp`) с [типами диаграмм Meziantou.Framework.Mermaid](https://framework.meziantou.net/api/Meziantou.Framework.Mermaid.MermaidDocument.html#Meziantou_Framework_Mermaid_MermaidDocument_SupportedDiagramTypes).

## Запуск
```bash
dotnet run --project src/MermaidMcpServer
```
Веб-UI: http://localhost:5000

## MCP-сервер (Streamable HTTP)
Эндпоинт MCP: `http://localhost:5000/mcp`. Транспорт — Streamable HTTP без сессий
(ревизия протокола `2026-07-28`, SDK `ModelContextProtocol.AspNetCore` 2.x); клиенты
старых ревизий подключаются через `initialize` к тому же адресу. Legacy-SSE (`/sse`,
`/message`) отключён. `GET /` отдаёт веб-UI.

### Подключение клиентов

**Claude Code (CLI):**
```bash
claude mcp add --transport http mermaid http://localhost:5000/mcp
```
Эквивалент в JSON-конфиге Claude Code: `{ "type": "http", "url": "http://localhost:5000/mcp" }`.

**Claude Desktop** — `claude_desktop_config.json` поддерживает только stdio-серверы, поэтому
подключение через мост `mcp-remote` (нужен Node.js / `npx`):
```json
{
  "mcpServers": {
    "mermaid": {
      "command": "npx",
      "args": ["-y", "mcp-remote", "http://localhost:5000/mcp", "--transport", "http-only"]
    }
  }
}
```
После правки конфига полностью перезапустите Claude Desktop (выход из трея, не просто
закрытие окна). Сервер (`dotnet run`) должен быть запущен до старта клиента.

### Инструменты
- `render_mermaid(code, format=code|svg|png)` возвращает ссылку на предпросмотр, SVG или PNG в Base64.
- `generate_mermaid_file(code, format=png|svg)` — рендерит файл на сервере и возвращает
  постоянную ссылку `{PublicBaseUrl}/files/{GUID}.png|svg` для вставки в документы.
- `validate_mermaid(code)` проверяет исходник Mermaid или `stockchart`.
- `create_flowchart(...)` строит исходник Mermaid по списку узлов и связей.

### Файлы генерации (`GET /files/{name}`)
`generate_mermaid_file` пишет файл в `Rendering:OutputDirectory` (по умолчанию `.`) и кладёт его
в память на 1 час; после часа (или перезапуска) endpoint читает файл с диска. Файлы не
удаляются. Ответ кэшируется браузером (`Cache-Control: immutable`); SVG отдаётся с CSP,
запрещающим скрипты. Автодеплой хранит файлы в `/var/lib/mermaid-mcp` — вне каталога
приложения, который подменяется при каждом обновлении. Реверс-прокси должен пропускать
`/mcp` и `/files/`.

## Серверный рендер (SVG/PNG)
Сервер строит сцену Meziantou.Framework и сохраняет её как SVG или PNG через
`Meziantou.Framework.Imaging.VectorGraphics`. Встроенные шрифты Liberation Sans поддерживают
кириллицу и латиницу. Рендеринг работает на .NET без Chromium, SkiaSharp и установки системных шрифтов.

В `appsettings.json` параметр `Rendering:EnableServerRender` включён. Он управляет экспортом
и валидацией через MCP. Веб-редактор отправляет форму с полем `code` и необязательным полем
`theme=dark` на `POST /render` для предпросмотра. `POST /render/svg` и `POST /render/png` отдают
готовые файлы с теми же параметрами. Максимальный размер исходника составляет 50 000 символов,
а размер изображения ограничен 8192 пикселями по стороне и 16 мегапикселями суммарно.

### Биржевой график

Выберите **Stock price and volume** в списке примеров или передайте тот же исходник в MCP.
`stockchart` — расширение этого сервера с одной строкой на торговую сессию. Даты указываются
в формате `yyyy-MM-dd`, числа используют точку как десятичный разделитель. Сервер сортирует
сессии по дате и отклоняет дубликаты, неверный диапазон OHLC и отрицательный объём.

```text
stockchart
date,open,high,low,close,volume
2026-07-06,100,108,97,105,1200000
2026-07-07,105,109,99,101,1600000
2026-07-08,101,110,100,108,1450000
```

Исходники компонентов и примеры доступны в документации [Mermaid](https://framework.meziantou.net/mermaid/introduction.html),
[Charts](https://framework.meziantou.net/charts/introduction.html) и [XY charts](https://framework.meziantou.net/mermaid/charts/xy-charts.html).
Шрифты поставляются по [SIL Open Font License](src/MermaidMcpServer/Rendering/Fonts/LICENSE).

## Автодеплой на Linux-сервер
Один запуск от root ставит сервис и автообновление (таймер раз в 5 минут подтягивает
`main`, пересобирает и перезапускает сервис; при неудаче откатывается на прежнюю версию).
Нужны `git`, `curl`, systemd и .NET SDK 10.
```bash
curl -fsSL https://raw.githubusercontent.com/tdav/Mermaid-Mcp-Server/main/deploy/deploy.sh \
  | sudo PUBLIC_BASE_URL=https://mermaid.example.com bash
```
Сервис слушает `127.0.0.1:40100` — наружу его отдаёт реверс-прокси. Окружение — в
`/etc/mermaid-mcp/mermaid.env`. Ручные команды: `deploy.sh --force | --status | --no-timer`
(см. шапку `deploy/deploy.sh`).

Реверс-прокси — готовый конфиг nginx в `deploy/nginx.conf` (открывает `/mcp`, `/files/` и
веб-UI; инструкция по установке — в шапке файла).

### Переход с SSE на `/mcp`
Legacy-эндпоинт `/sse` удалён. После обновления сервера:
1. Поставить/обновить `deploy/nginx.conf`: пути `/mcp` и `/files/` должны проходить через прокси.
2. Переподключить MCP-клиентов на новый адрес:
   ```bash
   claude mcp remove mermaid
   claude mcp add --transport http mermaid https://mermaid.example.com/mcp
   ```
   В Claude Desktop — заменить в `mcp-remote` адрес на `.../mcp` и флаг на `--transport http-only`
   (см. «Подключение клиентов»), затем полностью перезапустить приложение.

## Deploy SystemD (вручную)
```bash
[Unit]
Description=Mermaid Server

[Service]
WorkingDirectory=/var/www/{folder}
ExecStart=/var/www/{folder}/MermaidMcpServer --urls=http://localhost:40100/
Restart=always

RestartSec=10
KillSignal=SIGINT
SyslogIdentifier=MermaidMcpServer

User=root
Environment=ASPNETCORE_ENVIRONMENT=Development
Environment=DOTNET_PRINT_TELEMETRY_MESSAGE=false

[Install]
WantedBy=multi-user.target
```

