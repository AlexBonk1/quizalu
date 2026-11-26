# Отчёт по тестированию бэкенда (`Quizalu.Backend.Tests`)

## 1. Состав тест-пака

Тесты бэкенда вынесены в проект `tests/Quizalu.Backend.Tests` и разделены на три группы:

- Юнит-тесты (`Unit/GameRoomUnitTests.cs`, `Unit/AnswerCheckingUnitTests.cs`, `Unit/SecurityAndStorageUnitTests.cs`): проверка доменной логики `GameRoom` и `ActiveQuestionState`, нормализации и нечёткого сравнения ответов (`AnswerNormalizerService`, `AnswerCheckerService`), детерминированных подсказок (`GameHintBackgroundService.BuildDeterministicHint`), хеширования Argon2 (`PasswordHasher`), выпуска JWT (`TokenService`), локального хранилища аватаров (`LocalAvatarStorageService`), валидаторов `FluentValidation` и расширений `ErrorOr` / SignalR. Для изоляции зависимостей используются моки `NSubstitute` (`IAnswerCheckerService`, `IAnswerNormalizerService`, `ILogger`, `IHubContext`).
- Интеграционные тесты (`Integration/DatabaseIntegrationTests.cs`, `Integration/ExternalServiceHttpStubTests.cs`): работа `Register`, `Login`, `PasswordAuthProvider` и `MatchStatsSyncService` с реальной реляционной БД SQLite in-memory через `Dapper` и `IDbConnectionService`, а также проверка взаимодействия с внешними HTTP-сервисами через заглушку `StubHttpMessageHandler : HttpMessageHandler` (коды 200, 401, 500, 503 и сетевые исключения).
- Тесты сценариев (`Scenarios/GameRoomLifecycleScenarioTests.cs`): проверка переходов состояний `GameRoom` из спецификации:
  - конечный матч: `CreateGame` (`Lobby`) -> `UpdateRoomSettings` -> `JoinGame` -> `StartGame` (`InProgress`) -> `SubmitAnswer` -> `Finished` и синхронизация результатов в БД;
  - бесконечный матч: `Lobby` -> `InProgress` -> подгрузка следующего чанка вопросов -> `EndGame` (`Finished`);
  - управление участниками: `CreateGame` -> `JoinGame` -> `KickUser` (включая негативные кейсы прав доступа и самоудаления).

Все тесты написаны по структуре Arrange-Act-Assert, используют параметризацию (`[Theory]` + `[InlineData]`), покрывают негативные и граничные кейсы и работают независимо друг от друга (каждый тест создаёт изолированную БД in-memory, временный каталог и экземпляр `InMemoryRedisFake`).

## 2. Результаты прогона и покрытие кода

Инструмент оценки покрытия: `coverlet.collector` (`XPlat Code Coverage`, формат Cobertura) с настройками в `tests/Quizalu.Backend.Tests/coverlet.runsettings`. Из подсчёта исключены миграции (`Migrations/`), конфигурация и точка входа (`Program.cs`, `DIextensions`, `SwaggerExtensions`), сгенерированный код (`obj/`) и обёртки маршрутизации без доменной логики.

Команда запуска:

```bash
dotnet test tests/Quizalu.Backend.Tests/Quizalu.Backend.Tests.csproj -c Release --collect:"XPlat Code Coverage" --settings tests/Quizalu.Backend.Tests/coverlet.runsettings
```

Итоги:
- Всего тестов: 76
- Пройдено: 76
- Не пройдено: 0
- Пропущено: 0
- Покрытие по строкам (line-rate): 70.04% (865 / 1235)
- Покрытие по веткам (branch-rate): 60.37%
