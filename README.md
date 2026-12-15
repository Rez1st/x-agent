# X-Agent

Набор агентов, которые готовят остроумные посты для X (Twitter) и иногда мягко продвигают сайт переводов.
Агенты **никогда не публикуют сами**: черновик одобряет и публикует маркетолог, а система следит за статистикой поста и учится на результатах.

Статус: готовы хранилище, оркестратор и «офис агентов» (E0–E3.4); реальных агентов с Claude пока нет, они появятся с E4/E5. Где мы сейчас, смотри в [docs/epics.md](docs/epics.md).

## С чего начать

| Файл | Зачем |
|---|---|
| [CLAUDE.md](CLAUDE.md) | Правила работы для Claude Code и для любого, кто продолжает проект |
| [decisions.md](decisions.md) | Все принятые решения, критические правила, риски, открытые вопросы |
| [docs/epics.md](docs/epics.md) | Карта эпиков и мини-шагов: что сделано, что дальше |
| [docs/architecture.md](docs/architecture.md) | Как устроена система: агенты, жизненный цикл поста, интерфейсы |

## Требования

- .NET SDK 10.0.405 или новее feature-band 10.0.4xx (закреплено в `global.json`)
- Git
- Node.js 26 LTS (26.15.0) через nvm-windows: нужен с эпика E3 (фронт). Включить: `nvm use 26.15.0` (просит права администратора); переключает Node для всей машины

## Быстрый старт

```powershell
dotnet build XAgent.slnx
dotnet test XAgent.slnx
```

Запуск оркестратора. Раз в минуту он смотрит незавершённые посты и запускает агентов, которым пора работать (реальных агентов пока нет, в логе будет `NotImplemented` или `NoEnabledAgent`). Уведомления людям пока тоже пишутся в этот лог строками `Notify Marketer: …` и `Notify Developer: …`. В Development он сам создаёт и обновляет базу, см. «База данных»:

```powershell
dotnet run --project src/XAgent.Worker
```

Запуск API (`GET /health` и `GET /api/agents`, см. «Фронт»):

```powershell
dotnet run --project src/XAgent.Api
```

## Открыть в Visual Studio

Нужна **Visual Studio 2026** (MSBuild 18+). Visual Studio 2022 не загрузит проекты: SDK .NET 10 из `global.json` требует MSBuild 18, и все проекты будут «unloaded».

1. Открыть `XAgent.slnx` в Visual Studio 2026.
2. Запуск оркестратора: `XAgent.Worker` → Set as Startup Project → F5 (профиль уже задаёт `DOTNET_ENVIRONMENT=Development`, миграции применятся сами).
3. Тесты: Test → Test Explorer.

## Фронт

Фронт «офис агентов» лежит в `web/`: Vite + React + TypeScript, нужен Node 26 (см. «Требования»).

Первый раз и после изменения `package-lock.json` поставить пакеты ровно по lock-файлу:

```powershell
cd web
npm ci
```

Запуск в режиме разработки: в одном терминале Api, в другом фронт.

```powershell
dotnet run --project src/XAgent.Api --launch-profile http
```

```powershell
cd web
npm run dev
```

Открыть http://localhost:5173. Vite проксирует `/health` и `/api` на Api (`http://localhost:5192`), поэтому CORS не нужен.

На странице «офис»: комната, у каждого агента свой стол. Работающий сидит перед зелёным экраном, на котором видно, что он делает («пишу», «проверяю»…); спящий лежит головой на столе; при ошибке экран красный, мигает лампа, агент стоит рядом с «?»; у выключенного пустой стул и чёрный монитор. Под столом то же словами и последнее действие агента. На стене доска (идеи, черновики, ждут тебя, опубликовано) и табличка связи с Api: «На связи · обновлено в …» или «Нет связи с Api», последние данные при этом остаются на экране. Страница перезапрашивает Api каждые 5 секунд. Пока агентов в базе нет, в комнате пустые столы и надпись «Агентов пока нет»: агенты появятся с E4/E5.

Чтобы видеть и работу агентов, в третьем терминале запустить Worker: `dotnet run --project src/XAgent.Worker`.

Проверки: `npm test` (Vitest + Testing Library на jsdom), `npm run lint` (oxlint) и `npm run build` (TypeScript + сборка в `web/dist`).

Что отдаёт Api фронту:

| Запрос | Что возвращает |
|---|---|
| `GET /health` | `{"status":"ok"}` |
| `GET /api/agents` | карточки агентов: `name`, `kind`, `enabled`, `state` (`Idle`, `Working`, `Error`, `Disabled`), `workingSince`, `workingOnPostId`, `lastRun` (последний запуск из журнала) |
| `GET /api/posts/counts` | число постов в каждом статусе, все статусы по порядку жизненного цикла, нули тоже: `[{"status":"Idea","count":7}, …]` |

В Development Api сам применяет миграции, как и Worker. Авторизации пока нет: Api рассчитан только на localhost.

Пакеты ставятся без установочных скриптов (`web/.npmrc`: `ignore-scripts=true`), новые зависимости записываются точной версией (`save-exact=true`).

## Секреты

Секреты **никогда** не лежат в репозитории, в `appsettings*.json`, в логах и в чатах.
Локально они хранятся в user-secrets (вне репозитория, в профиле Windows), в Azure будут в Key Vault.
Код читает их через `IConfiguration`, так что при переезде в Azure он не меняется.

Ключ Claude API нужен только Worker: агенты работают там, Api Claude не вызывает. Выполни команду сам в своём терминале:

```powershell
dotnet user-secrets set "Claude:ApiKey" "<твой ключ>" --project src/XAgent.Worker
```

Проверить, что ключ задан (значение выведется в твой терминал, не копируй его никуда):

```powershell
dotnet user-secrets list --project src/XAgent.Worker
```

При передаче компьютера удали локальные секреты:

```powershell
dotnet user-secrets clear --project src/XAgent.Worker
```

```powershell
dotnet user-secrets clear --project src/XAgent.Api
```

И удали сохранённый на компьютере вход в GitHub:

```powershell
cmdkey /delete:git:https://github.com
```

## База данных

Локально посты и агенты хранятся в SQLite, в файле `data/local/xagent.db` в корне репозитория. Папка в `.gitignore`, в git база не попадает.
Относительный путь из `Storage:ConnectionString` считается от корня репозитория (папки с `XAgent.slnx`), поэтому Worker, Api и `dotnet ef` работают с одним файлом, откуда бы их ни запустили.

Создать или обновить базу: просто запусти Worker в Development (так по умолчанию при `dotnet run`), он применит миграции сам.
Вручную то же самое делает локальный `dotnet-ef` из `dotnet-tools.json`:

```powershell
dotnet tool restore
```

```powershell
dotnet ef database update --project src/XAgent.Infrastructure
```

Новая миграция после изменения модели:

```powershell
dotnet ef migrations add <ИмяМиграции> --project src/XAgent.Infrastructure --output-dir Persistence/Migrations
```

Начать с чистой базы: останови Worker и Api и удали папку `data/local` целиком (вместе с файлами `xagent.db-wal` и `xagent.db-shm`). При следующем запуске Worker создаст базу заново.

В Azure (E10) миграции будут отдельным шагом деплоя, а не автоматическими при старте.

## Настройки

| Ключ | По умолчанию | Где |
|---|---|---|
| `Claude:Model` | `claude-opus-5-5` | appsettings.json |
| `Claude:MaxTokens` | `16000` | appsettings.json |
| `Claude:ApiKey` | нет | только user-secrets / Key Vault |
| `XMetrics:Source` | `Csv` | appsettings.json (`Csv` или `Api`) |
| `XMetrics:CsvFolder` | `data/local/x-metrics` | appsettings.json (папка в `.gitignore`) |
| `Storage:ConnectionString` | `Data Source=data/local/xagent.db` | appsettings.json (SQLite, путь от корня репозитория) |
| `Orchestrator:TickInterval` | `00:01:00` | appsettings.json Worker (от 5 секунд до 1 часа) |
| `Orchestrator:MaxStepsPerTick` | `5` | appsettings.json Worker (от 1 до 100; предохранитель расходов) |
| `Orchestrator:RetryBaseDelay` | `00:05:00` | appsettings.json Worker (от 1 минуты до 1 часа; пауза после первой неудачи шага) |
| `Orchestrator:RetryMaxDelay` | `06:00:00` | appsettings.json Worker (до 24 часов и не меньше `RetryBaseDelay`; потолок паузы) |

Настройки валидируются при старте приложения (`ValidateOnStart`): с неверным значением приложение не запустится и скажет, что не так.

## Структура

```
x-agent/
  XAgent.slnx                   solution
  global.json                   версия SDK
  dotnet-tools.json             локальные инструменты (dotnet-ef 10)
  Directory.Build.props         общие настройки сборки (net10.0, Nullable, ImplicitUsings)
  src/XAgent.Core               домен: посты, статусы, определения агентов, интерфейсы
  src/XAgent.Agents             реализации агентов                     → Core
  src/XAgent.Infrastructure     настройки, хранилище, Claude, метрики X → Core
  src/XAgent.Worker             оркестратор (фоновый сервис)           → Agents, Infrastructure
  src/XAgent.Api                API для фронта                          → Core, Infrastructure
  tests/XAgent.Core.Tests       тесты домена (xUnit)                    → Core
  tests/XAgent.Infrastructure.Tests  тесты хранилища (SQLite в памяти) → Infrastructure
  tests/XAgent.Api.Tests        тесты Api (WebApplicationFactory)       → Api
  web/                          фронт «офис агентов»: Vite + React + TypeScript
```

## Git

Ветка `main`, удалённый репозиторий: личный приватный GitHub разработчика, push делает он сам. Подпись коммитов задана только для этого репозитория (`git config --local`), глобальную настройку машины не трогаем. Коммиты мелкие, одно логическое изменение на коммит, сообщения в стиле conventional commits (`feat:`, `fix:`, `docs:`, `build:`, `chore:`, `test:`).
