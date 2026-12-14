# X-Agent

Набор агентов, которые готовят остроумные посты для X (Twitter) и иногда мягко продвигают сайт переводов.
Агенты **никогда не публикуют сами**: черновик одобряет и публикует маркетолог, а система следит за статистикой поста и учится на результатах.

Статус: эпик **E0 «Фундамент»**. Пока есть каркас решения без бизнес-логики. Где мы сейчас, смотри в [docs/epics.md](docs/epics.md).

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
- Node.js 22 LTS: понадобится с эпика E3 (фронт), сейчас не нужен

## Быстрый старт

```powershell
dotnet build XAgent.slnx
dotnet test XAgent.slnx
```

Запуск оркестратора (пока пустой фоновый цикл):

```powershell
dotnet run --project src/XAgent.Worker
```

Запуск API (пока только `GET /health`):

```powershell
dotnet run --project src/XAgent.Api
```

## Секреты

Секреты **никогда** не лежат в репозитории, в `appsettings*.json`, в логах и в чатах.
Локально они хранятся в user-secrets (вне репозитория, в профиле Windows), в Azure будут в Key Vault.
Код читает их через `IConfiguration`, так что при переезде в Azure он не меняется.

Ключ Claude API задаётся каждому запускаемому проекту отдельно. Выполни команды сам в своём терминале:

```powershell
dotnet user-secrets set "Claude:ApiKey" "<твой ключ>" --project src/XAgent.Worker
```

```powershell
dotnet user-secrets set "Claude:ApiKey" "<твой ключ>" --project src/XAgent.Api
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

## Настройки

| Ключ | По умолчанию | Где |
|---|---|---|
| `Claude:Model` | `claude-opus-5-5` | appsettings.json |
| `Claude:MaxTokens` | `16000` | appsettings.json |
| `Claude:ApiKey` | нет | только user-secrets / Key Vault |
| `XMetrics:Source` | `Csv` | appsettings.json (`Csv` или `Api`) |
| `XMetrics:CsvFolder` | `data/local/x-metrics` | appsettings.json (папка в `.gitignore`) |

Настройки валидируются при старте приложения (`ValidateOnStart`): с неверным значением приложение не запустится и скажет, что не так.

## Структура

```
x-agent/
  XAgent.slnx                   solution
  global.json                   версия SDK
  Directory.Build.props         общие настройки сборки (net10.0, Nullable, ImplicitUsings)
  src/XAgent.Core               домен: посты, статусы, определения агентов, интерфейсы
  src/XAgent.Agents             реализации агентов                     → Core
  src/XAgent.Infrastructure     настройки, хранилище, Claude, метрики X → Core
  src/XAgent.Worker             оркестратор (фоновый сервис)           → Agents, Infrastructure
  src/XAgent.Api                API для фронта                          → Core, Infrastructure
  tests/XAgent.Core.Tests       тесты (xUnit)                           → Core
```

## Git

Ветка `main`, удалённый репозиторий: личный приватный GitHub разработчика, push делает он сам. Подпись коммитов задана только для этого репозитория (`git config --local`), глобальную настройку машины не трогаем. Коммиты мелкие, одно логическое изменение на коммит, сообщения в стиле conventional commits (`feat:`, `fix:`, `docs:`, `build:`, `chore:`, `test:`).
