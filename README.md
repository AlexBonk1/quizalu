# QUIZALU

Многопользовательская браузерная игра-викторина в реальном времени.

## 1. Название, назначение и целевые пользователи

QUIZALU это веб-платформа для проведения интеллектуальных викторин в реальном времени. В игре есть комнаты с настраиваемыми параметрами, категории и уровни сложности, таймеры раундов, поэтапные подсказки, нечёткая проверка ответов и общая таблица лидеров.

Целевые пользователи делятся на три группы:
- Игроки участвуют в викторинах, набирают очки, следят за рейтингом и просматривают историю матчей.
- Создатели комнат (хосты) открывают и настраивают лобби (категория, сложность, число вопросов или бесконечный режим, лимит времени), запускают игру и управляют составом участников.
- Администраторы редактируют базу вопросов и категорий, модерируют контент, назначают роли и блокируют нарушителей.

> Исходный набор вопросов собран из открытых источников, включая базу "Что? Где? Когда?".

## 2. Стек технологий

Проект написан на C# (.NET 10).

Бэкенд:
- ASP.NET Core (Minimal APIs, SignalR)
- Доступ к БД и миграции: Dapper, Npgsql, DbUp (`dbup-postgresql`)
- Кеширование и состояние: `StackExchange.Redis`, `Microsoft.Extensions.Caching.Hybrid` (`HybridCache`)
- Обработка текста: `Lucene.Net.Analysis.Common` (`RussianStemmer`) и алгоритм расстояния Левенштейна
- Валидация и обработка ошибок: `FluentValidation`, `ErrorOr`
- Аутентификация и безопасность: JWT Bearer, Argon2 (`Konscious.Security.Cryptography.Argon2`)
- Документация API: OpenAPI / Swagger (`Swashbuckle.AspNetCore`)

Фронтенд: Blazor WebAssembly, `Microsoft.AspNetCore.SignalR.Client`, `Microsoft.AspNetCore.Components.Authorization`.

СУБД и хранилища:
- PostgreSQL 18 хранит постоянные данные: пользователей, вопросы, категории, историю матчей и рейтинг.
- Redis 7/8 хранит состояние активных игр, очереди вопросов, таймеры, текущий счёт и распределённый кеш.

Наблюдаемость и инфраструктура: OpenTelemetry (OTLP), Jaeger, Docker / Docker Compose.

Тестирование: xUnit, Coverlet, Testcontainers (PostgreSQL, Redis).

## 3. Архитектура системы

Бэкенд организован по принципу Vertical Slice Architecture: каждый функциональный срез лежит в каталоге `Features/`. Состояние активных игр хранится в Redis, чтобы не нагружать PostgreSQL во время раунда. Итоговые результаты матчей синхронизируются в PostgreSQL после завершения игры или при обновлении лидерборда.

```mermaid
flowchart LR
    subgraph Browser["Браузер пользователя"]
        Client["Quizalu.Frontend<br/>(Blazor WebAssembly + SignalR Client)"]
        LocalStorage["Browser LocalStorage<br/>(JWT-токен)"]
        Client <--> LocalStorage
    end

    subgraph Server["Quizalu.Server (ASP.NET Core .NET 10)"]
        API["REST Minimal APIs<br/>(/api/*, Swagger)"]
        Hub["SignalR Hub<br/>(/hubs/game)"]
        Domain["Domain Services<br/>(AnswerNormalizer + AnswerChecker)"]
        BgService["GameHintBackgroundService<br/>(таймеры и подсказки)"]
        Sync["MatchStatsSyncService<br/>(синхронизация итогов)"]
        Storage["LocalAvatarStorageService"]

        API --> Domain
        Hub --> Domain
        Hub --> Sync
        BgService --> Hub
        BgService --> Sync
        API --> Storage
    end

    subgraph Data["Хранилища и инфраструктура"]
        PG[("PostgreSQL<br/>(Dapper / Npgsql / DbUp)")]
        Redis[("Redis + HybridCache<br/>(StackExchange.Redis)")]
        FS[("Файловая система<br/>(wwwroot/avatars)")]
    end

    Client <-->|"HTTP / JSON (JWT)"| API
    Client <-->|"WebSockets / SignalR (JWT)"| Hub

    API <--> PG
    Hub <--> PG
    BgService <--> PG
    Sync --> PG

    API <--> Redis
    Hub <--> Redis
    BgService <--> Redis
    Sync <--> Redis

    Storage <--> FS
```

### Механика проверки ответов

1. Ответ игрока приходит на сервер по SignalR (`GameHub` вызывает `SubmitAnswer`).
2. Сначала строки сравниваются напрямую после базовой очистки: нижний регистр, замена `ё` на `е`, удаление пунктуации и лишних пробелов.
3. Затем работает нормализация (`AnswerNormalizerService`): стемминг русских слов через `Lucene.Net` (`RussianStemmer`) и перевод числительных прописью в цифры (`NumberDictionary`).
4. Если точного совпадения нет, `AnswerCheckerService` проверяет ответы длиной от 5 символов по расстоянию Левенштейна с допуском в 1 или 2 символа, чтобы засчитывать опечатки.

<<<<<<< HEAD
## 4. Перечень модулей и их ответственность

### `Quizalu.Server` (бэкенд)

- `Features/Auth`: регистрация, вход и выход пользователей, выдача JWT-токенов, заготовка под внешнюю аутентификацию (`ExternalAuth`).
- `Features/Games`: создание, просмотр, изменение настроек и удаление игровых комнат (режим игры, категория, сложность, лимит времени).
- `Features/Gameplay`: SignalR-хаб `GameHub` (`/hubs/game`) и обработчики игрового цикла: подключение и реконнект (`JoinGame`), старт матча (`StartGame`), приём и проверка ответов (`SubmitAnswer`), завершение игры (`EndGame`), исключение игрока (`KickUser`).
- `Features/Questions`: CRUD-операции над базой вопросов и управление их статусами.
- `Features/Categories`: создание, получение и удаление категорий вопросов.
- `Features/Users`: данные текущего пользователя (`/me`), список пользователей, назначение ролей, блокировка (бан), загрузка аватаров.
- `Features/Stats`: статистика игр и пользователей, профиль игрока и общий лидерборд.
- `Features/Webhooks`: эндпоинт для вебхуков Telegram (`/api/webhooks/telegram`, заготовка).
- `Domain` и `Domain/Services`: доменные модели (`GameRoom`, `Player`, `Question`, `Category`, `User`, `ActiveQuestionState`), нормализация ответов (`AnswerNormalizerService`, `NumberDictionary`) и нечёткая проверка (`AnswerCheckerService`).
- `Services`: фоновый сервис `GameHintBackgroundService` (таймеры раундов, переход к следующему вопросу и рассылка детерминированных подсказок на отметках 30%, 55% и 80% времени) и `MatchStatsSyncService` (перенос результатов матчей из Redis в PostgreSQL).
- `Infrastructure` и `Migrations`: подключение к PostgreSQL (`NpSqlService`), автоматическое применение встроенных SQL-миграций через `DbUp` (`Migrations/*.sql`), хеширование паролей (`PasswordHasher` на Argon2), генерация JWT (`TokenService`), провайдеры аутентификации (`AuthProviders`), файловое хранилище аватаров (`LocalAvatarStorageService`).
- `Abstractions` и `Filters`: общие интерфейсы (`IEndpoint`, `IDbConnectionService`, `ITokenService`, `IAuthProvider`, `IAvatarStorageService`) и фильтр валидации входных моделей (`ValidationFilter` + `FluentValidation`).
=======
### Quizalu.Frontend
>>>>>>> 3d339375137ea93415c6a88bba44a5f4510a2c9a

### `Quizalu.Frontend` (клиентское SPA-приложение)

- `Pages`: экраны приложения: главная (`Home`), авторизация (`Auth`), список и создание комнат (`Rooms`), игровая комната (`GameRoom`), профиль и рейтинг (`Profile`), панель администратора (`Admin`).
- `Services`: работа с REST API (`QuizApiService`), авторизация и подстановка JWT (`AuthService`, `CustomAuthStateProvider`, `JwtAuthorizationMessageHandler`, `BlazorLocalStorage`), звуковые эффекты (`SoundService`).
- `Models` и `Layout`: клиентские DTO-модели и общий макет интерфейса (`MainLayout`).

### `tests` (автоматические тесты)

- `tests/Quizalu.Unit`: модульные тесты доменной логики (`AnswerNormalizer`, `AnswerChecker`), включая параметризованные кейсы из `TestData/normalize_cases.csv`.
- `tests/Quizalu.IntegrationTests`: интеграционные тесты на `xUnit` с изолированными контейнерами PostgreSQL и Redis через `Testcontainers`.

### `infrastructure`

- `infrastructure/configs` и `infrastructure/sql-scripts`: конфигурационные файлы сервисов (`postgresql.conf`, `redis.conf`) и SQL-скрипты начального заполнения БД.

## 5. Точки интеграции

| Точка интеграции | Протокол / драйвер | Назначение | Конфигурация |
|---|---|---|---|
| PostgreSQL | TCP (`Npgsql`, `Dapper`, `DbUp`) | Хранение пользователей, ролей, вопросов, категорий, истории матчей и лидерборда. Встроенные миграции из `Quizalu.Server/Migrations` применяются автоматически при старте сервера. | `ConnectionStrings:DefaultConnection` в `Quizalu.Server/appsettings.json` |
| Redis | TCP (`StackExchange.Redis`, `HybridCache`) | Хранение активных лобби, очередей вопросов, таймеров, текущих очков (`SortedSet`) и распределённого кеша (`quizalu_cache:`). | `ConnectionStrings:Redis` в `Quizalu.Server/appsettings.json` |
| Файловая система | Локальная ФС (`LocalAvatarStorageService`) | Сохранение и чтение загружаемых аватаров пользователей. | `FileStorage:UploadsFolder` (по умолчанию `wwwroot/avatars`) |
| REST API и SignalR | HTTP/JSON + WebSockets (JWT Bearer) | Взаимодействие `Quizalu.Frontend` с `Quizalu.Server`: REST-эндпоинты (`/api/*`) и реал-тайм хаб `/hubs/game` (передача JWT через query-параметр `access_token`). | `ApiUrl`, `HubUrl` в `Quizalu.Frontend/wwwroot/appsettings.json`; `FrontendUrl` (CORS) на сервере |
| OpenTelemetry / Jaeger | OTLP / gRPC (`:4317`) | Экспорт трейсов (ASP.NET Core, Npgsql, Redis) и метрик производительности; просмотр трассировок в Jaeger UI (`http://localhost:16686`). | `AddOpenTelemetry()` в `Program.cs`, сервис `jaeger` в `docker-compose.dev.yml` |
| Prometheus Exporter | HTTP (`:9187`) | Сбор метрик PostgreSQL (описан в `docker-compose.yml` как опциональный сервис `postgres_exporter`). | `docker-compose.yml` |
| Внешние сервисы (точки расширения) | HTTP / OAuth / Webhook | Заложены эндпоинт Telegram Webhook (`/api/webhooks/telegram`) и заготовки провайдеров `GoogleAuthProvider` / `TelegramAuthProvider`. | `Features/Webhooks`, `Infrastructure/AuthProviders.cs` |
| Browser LocalStorage | JS Interop (`BlazorLocalStorage`) | Хранение JWT-токена и состояния авторизации в браузере. | `Quizalu.Frontend/Services/BlazorLocalStorage.cs` |

## 6. Инструкция по сборке и запуску

### Предварительные требования

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Docker

### Шаг 1. Запуск инфраструктуры (PostgreSQL, Redis, Jaeger)

Для локальной разработки используется `docker-compose.dev.yml`. Сначала создайте файл `.env` в корне репозитория или задайте переменные окружения:

```env
POSTGRES_USER=postgres
POSTGRES_PASSWORD=12345687
POSTGRES_DB=quizalu_db
PG_SCRIPTS_DIR=./infrastructure/sql-scripts
```

Запустите контейнеры:

```bash
<<<<<<< HEAD
docker compose -f docker-compose.dev.yml up -d
=======
docker compose up -d --build
>>>>>>> 3d339375137ea93415c6a88bba44a5f4510a2c9a
```

После запуска сервисы доступны по адресам:
- PostgreSQL: `localhost:5432`
- Redis: `localhost:6379`
- Jaeger UI: `http://localhost:16686`

### Шаг 2. Сборка и запуск бэкенда (`Quizalu.Server`)

При старте сервер сам создаст БД (если её нет) и применит SQL-миграции через `DbUp`.

```bash
dotnet run --project Quizalu.Server
```

- API: `http://localhost:5000`
- Swagger UI (в режиме `Development`): `http://localhost:5000/swagger`
- SignalR Hub: `http://localhost:5000/hubs/game`

### Шаг 3. Сборка и запуск фронтенда (`Quizalu.Frontend`)

В отдельном терминале выполните:

```bash
dotnet run --project Quizalu.Frontend
```

Веб-приложение откроется на `http://localhost:5010`.

### Шаг 4. Сборка решения и запуск тестов

```bash
# Запуск модульных тестов
dotnet test tests/Quizalu.Unit/Quizalu.Unit.csproj

# Запуск интеграционных тестов (требуется запущенный Docker для Testcontainers)
dotnet test tests/Quizalu.IntegrationTests/Quizalu.IntegrationTests.csproj
```
