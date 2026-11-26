# Задание 5 (п. 4-5): Статический анализ кода и матрица трассируемости: Бэкенд (`Quizalu.Server`)

## 1. Статическая проверка кода линтером

### 1.1. Инструмент и команда запуска

Для статического анализа серверного кода использовались встроенные анализаторы Microsoft Roslyn (.NET 10 SDK) в строгом режиме `AnalysisLevel=latest-recommended` с проверкой стиля кода при сборке:

```bash
dotnet build Quizalu.Server/Quizalu.Server.csproj -c Release --no-restore /p:AnalysisLevel=latest-recommended /p:EnforceCodeStyleInBuild=true /p:TreatWarningsAsErrors=false -v:minimal
```

### 1.2. Сводка нарушений до исправления

Первичный прогон выявил 64 предупреждения (0 ошибок компиляции). Основные группы нарушений:

| Код правила | Категория | Количество | Суть нарушения |
|---|---|---|---|
| CA1051 | Дизайн | 20 | Открытые поля экземпляра в моделях/DTO вместо свойств |
| CA1860 | Производительность | 18 | Вызов LINQ `Any()` вместо сравнения свойства `Count` с 0 |
| CA1805 | Производительность | 14 | Явная инициализация полей значениями по умолчанию |
| CS8618 | Безопасность null | 12 | Неинициализированные свойства, не допускающие `null`, в DTO |
| CA1848 | Производительность | 12 | Прямые вызовы `ILogger.Log*` вместо делегатов `LoggerMessage` |
| CA1050 | Дизайн | 8 | Объявление типов вне пространства имён |
| CA1852 | Производительность | 6 | Внутренние типы без модификатора `sealed` |
| NU1901 / NU1902 | Безопасность зависимостей | 8 | Известные уязвимости в транзитивных пакетах `Azure.Identity` 1.10.3 и `Microsoft.Identity.Client` 4.56.0 |
| CS8600 / CS8602 / CS8604 | Безопасность null | 10 | Возможное разыменование или передача `null` в не-nullable параметр |
| CA1854 | Производительность | 4 | Двойной поиск по словарю (`ContainsKey` + индексатор вместо `TryGetValue`) |

### 1.3. Исправленные нарушения

Из выявленных нарушений отобраны и исправлены 10 наиболее приоритетных (безопасность `null` и производительность без ломки контрактов DTO):

1. `Quizalu.Server/Program.cs` (строка 39, `CS8604`): добавлена явная проверка конфигурации `JWT_token:JWT_Secret` с выбросом `InvalidOperationException` при отсутствии секрета вместо передачи потенциального `null` в `Encoding.UTF8.GetBytes`.
2. `Quizalu.Server/Features/Auth/Login.cs` (строка 61, `CS8604`): при вызове `GenerateToken` добавлена подстановка `user.Roles ?? Array.Empty<string>()`.
3. `Quizalu.Server/Domain/Services/AnswerNormalizer.cs` (строка 65, `CA1854`): двойной поиск `ContainsKey` + индексатор в `NumberDictionary.numberWords` заменён на `TryGetValue`.
4. `Quizalu.Server/Domain/GameRoom.cs` (строки 89, 129, 133, `CA1860` x3): вызовы `_questions.Any()` и `questionsList.Any()` заменены на проверку `_questions.Count == 0`, `_questions.Count > 0` и `questionsList.Count == 0`.
5. `Quizalu.Server/Infrastructure/AuthProviders.cs` (строки 26, 27, 32, `CA1852` x2, `CS8600`): внутренние типы `UserAuthData` и `AuthCredentials` помечены как `private sealed record`, переменная `providedPassword` объявлена как `string?`.
6. `Quizalu.Server/Features/Games/GetGameByIdSlice.cs` (строка 38, `CA1852`): внутренний `UserNameRow` помечен как `private sealed record`.

### 1.4. Проверка после исправлений

После внесения правок повторный прогон статического анализа показал снижение числа предупреждений с 64 до 54 (0 ошибок компиляции). Регрессионный прогон `Quizalu.Backend.Tests` подтвердил 76 из 76 пройденных тестов.

Оставшиеся предупреждения относятся к массовому рефакторингу (`CA1051`/`CS8618` в Dapper-моделях, `CA1848` по переводу логирования на `LoggerMessage`) и транзитивным NuGet-пакетам (`NU1901`/`NU1902`), требующим планового обновления зависимостей.

## 2. Матрица трассируемости требований бэкенда

### 2.1. Полная матрица связи требований и выполненных работ

| Требование | Приоритет | Чек-лист (ЛР3) | Тест-кейсы (ЛР3) | Автотесты (ЛР2) | API / Безопасность / Нагрузка (ЛР4-ЛР5) | Дефекты |
|---|---|---|---|---|---|---|
| ФТ-Б-1.1 | Высокий | CL-B01 | TC-B01, TC-B02 | `DatabaseIntegrationTests`, `SecurityAndStorageUnitTests` | Postman `1. Auth` | Нет |
| ФТ-Б-1.2 | Высокий | CL-B02 | TC-B03 | `SecurityAndStorageUnitTests` (`PasswordHasher`) | Postman `1. Auth` | Нет |
| ФТ-Б-1.3 | Высокий | CL-B03 | TC-B04 | `SecurityAndStorageUnitTests` (`TokenService`) | Postman `1. Auth`, `2. Users` | Нет |
| ФТ-Б-1.4 | Высокий | CL-B04 | TC-B05 | `SecurityAndStorageUnitTests` | Аудит `Program.cs` (ЛР4) | Нет |
| ФТ-Б-1.5 | Высокий | CL-B05 | TC-B06 | `SecurityAndStorageUnitTests` | Postman `2. Users`, `3. Categories` (`403`) | Нет |
| ФТ-Б-1.6 | Средний | CL-B06 | TC-B07 | `ExternalServiceHttpStubTests` | Аудит кода | BUG-B1 |
| ФТ-Б-2.1 | Высокий | CL-B07 | TC-B08 | `GameRoomLifecycleScenarioTests` | Postman `4. Games` | Нет |
| ФТ-Б-2.2 | Высокий | CL-B08 | TC-B09 | `GameRoomLifecycleScenarioTests` | Аудит `GameHub.cs` | BUG-B7 |
| ФТ-Б-2.3 | Высокий | CL-B09 | TC-B10 | `GameRoomLifecycleScenarioTests` | Postman `PUT /api/games/{id}/settings` | Нет |
| ФТ-Б-2.4 | Средний | CL-B10 | TC-B11 | `GameRoomLifecycleScenarioTests` | Postman `GET /api/games`, нагрузка ЛР5 | Нет |
| ФТ-Б-2.5 | Высокий | CL-B11 | TC-B12 | `GameRoomLifecycleScenarioTests` (`KickUser`) | Postman IDOR (`403`) | Нет |
| ФТ-Б-2.6 | Средний | CL-B12 | TC-B13 | `GameRoomLifecycleScenarioTests` | Проверка Redis TTL | Нет |
| ФТ-Б-3.1 | Высокий | CL-B13 | TC-B14 | `GameRoomLifecycleScenarioTests` | Аудит `JoinGame.cs` | BUG-B2 |
| ФТ-Б-3.2 | Высокий | CL-B14 | TC-B15 | `GameRoomLifecycleScenarioTests` | Сценарный тест реконнекта | Нет |
| ФТ-Б-3.3 | Высокий | CL-B15 | TC-B16 | Нет | Аудит `GameHub.cs` | BUG-B3 |
| ФТ-Б-3.4 | Высокий | CL-B16 | TC-B17 | `GameRoomUnitTests`, `GameRoomLifecycleScenarioTests` | Сценарный тест `StartGame` | Нет |
| ФТ-Б-3.5 | Высокий | CL-B17 | TC-B18 | `AnswerCheckingUnitTests` (`BuildDeterministicHint`) | Юнит-тест подсказок | Нет |
| ФТ-Б-3.6 | Высокий | CL-B18 | TC-B19 | `GameRoomLifecycleScenarioTests` | Сценарный тест раунда | Нет |
| ФТ-Б-3.7 | Высокий | CL-B19 | TC-B19 | `GameRoomLifecycleScenarioTests` (конечный и бесконечный) | Сценарный тест чанков | Нет |
| ФТ-Б-4.1 | Высокий | CL-B20 | TC-B20 | `AnswerCheckingUnitTests` (`AnswerNormalizer`) | Postman `POST /stemming`, линтер `CA1854` | Нет |
| ФТ-Б-4.2 | Высокий | CL-B21 | TC-B21 | `AnswerCheckingUnitTests` (`AnswerChecker`) | Юнит-тесты Левенштейна | Нет |
| ФТ-Б-4.3 | Высокий | CL-B22 | TC-B22 | `GameRoomLifecycleScenarioTests` | Аудит `GameHub.cs` / `SubmitAnswer.cs` | BUG-B6 |
| ФТ-Б-4.4 | Высокий | CL-B23 | TC-B23 | Нет | Аудит `GameHub.SubmitAnswer` | BUG-B4 |
| ФТ-Б-5.1 | Средний | CL-B24 | TC-B24 | `GameRoomUnitTests` | Postman `3. Categories` | Нет |
| ФТ-Б-5.2 | Средний | CL-B25 | TC-B24 | `DatabaseIntegrationTests` | Проверка голосования | Нет |
| ФТ-Б-5.3 | Высокий | CL-B26 | TC-B25 | `DatabaseIntegrationTests` (`MatchStatsSyncService`) | Postman `GET /api/users/me/profile`, `/api/leaderboard`, нагрузка ЛР5 | Нет |
| ФТ-Б-5.4 | Высокий | CL-B27 | TC-B26 | `SecurityAndStorageUnitTests` (`LocalAvatarStorageService`) | Аудит безопасности ЛР4 (`UploadAvatar.cs`) | BUG-B5 |
| ФТ-Б-5.5 | Высокий | CL-B28 | TC-B25 | `DatabaseIntegrationTests` | Проверка запуска на PostgreSQL | Нет |
| НФТ-Б-1 | Высокий | Нет | Нет | Нет | Нагрузочный и стресс-тест ЛР5 (`autocannon`) | Нет (зафиксирован предел локального стенда) |
| НФТ-Б-2 | Высокий | Нет | Нет | Нет | Не проверялось (требует WebSocket-генератора CCU) | Нет |
| НФТ-Б-3 | Высокий | Нет | Нет | Нет | Не проверялось (требует замеров SignalR p95 в регионе) | Нет |
| НФТ-Б-4 | Средний | CL-B08 | TC-B09 | Нет | Аудит `GameHub.cs` | BUG-B7 |
| НФТ-Б-5 | Высокий | Нет | Нет | `SecurityAndStorageUnitTests` | Проверка безопасности ЛР4 + линтер ЛР5 (`NU1902`, `CS8604`) | BUG-B8, утечка `BadHttpRequestException`, `EnableDetailedErrors` |
| НФТ-Б-6 | Средний | Нет | Нет | Нет | Аудит логирования и OpenTelemetry ЛР4 | Замечание по аудит-логам безопасности |
| НФТ-Б-7 | Средний | Нет | Нет | Нет | Не проверялось отдельным тестом на 20 000 записей | Нет |
| НФТ-Б-8 | Средний | Нет | Нет | `Quizalu.Backend.Tests` (76/76) | Запуск автотестов ЛР2/ЛР5 | Нет |

### 2.2. Покрытие требований тест-кейсами

- Функциональные требования (`ФТ-Б-1.1`..`ФТ-Б-5.5`): 28 из 28 покрыты тест-кейсами (`100%`).
- Нефункциональные требования (`НФТ-Б-1`..`НФТ-Б-8`): 1 из 8 покрыто формальным тест-кейсом ЛР3 (`НФТ-Б-4` в `TC-B09`), ещё 4 проверены специализированными прогонами ЛР2/ЛР4/ЛР5 (`НФТ-Б-1`, `НФТ-Б-5`, `НФТ-Б-6`, `НФТ-Б-8`).
- Итоговое покрытие всех 36 требований бэкенда формальными тест-кейсами ЛР3: $\frac{29}{36} \cdot 100\% = 80.56\%$.

### 2.3. Требования без тест-кейсов

Формальными тест-кейсами не покрыты следующие нефункциональные требования (требуют отдельных профильных стендов или автоматизированных проверок):
- `НФТ-Б-2` (пропускная способность WebSockets >= 100 CCU) и `НФТ-Б-3` (задержка обработки ответа SignalR < 100 мс в регионе) не проверялись ни одним тестом.
- `НФТ-Б-7` (производительность выборки на базе 10 000..20 000 вопросов без `ORDER BY RANDOM()`) не проверялось на реальном объёме данных.
- `НФТ-Б-1`, `НФТ-Б-5`, `НФТ-Б-6`, `НФТ-Б-8` не имеют тест-кейсов в ЛР3, но проверены инструментально в ЛР2, ЛР4 и ЛР5.

### 2.4. Тесты без привязки к требованиям спецификации

1. `POST /stemming` в коллекции Postman (`5. Domain & Non-existent Routes`): в `Program.cs` (строки 135-138) открыт отладочный анонимный эндпоинт `/stemming`, который отсутствует в `REQUIREMENTS_BACKEND.md`. Это либо избыточный отладочный маршрут, подлежащий удалению перед релизом, либо неучтённое требование.
2. `ExternalServiceHttpStubTests` в `Quizalu.Backend.Tests`: тест проверяет работу HTTP-заглушки внешнего сервиса, хотя фактические внешние провайдеры (`ФТ-Б-1.6`) пока не реализованы.

### 2.5. Зоны высокого риска

Наибольшая концентрация дефектов и замечаний приходится на два направления:
1. Модуль `Gameplay` (`ФТ-Б-3.1`, `ФТ-Б-3.3`, `ФТ-Б-4.3`, `ФТ-Б-4.4`, `ФТ-Б-2.2`): 5 дефектов (`BUG-B2`, `BUG-B3`, `BUG-B4`, `BUG-B6`, `BUG-B7`) сосредоточены в `GameHub.cs`, `JoinGame.cs` и `SubmitAnswer.cs`.
2. Контур безопасности (`НФТ-Б-5` и `ФТ-Б-5.4`): 4 проблемы (`BUG-B5` незащищённая загрузка аватара, `BUG-B8` секреты в `appsettings.json` и `RequireHttpsMetadata = false`, утечка `BadHttpRequestException` в `HTTP 400`, `EnableDetailedErrors = true` для SignalR, плюс уязвимые транзитивные пакеты `NU1902`).
