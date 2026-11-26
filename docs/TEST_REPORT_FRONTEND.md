# Отчёт по тестированию фронтенда (`Quizalu.Frontend.Tests`)

## 1. Состав тест-пака

Тесты фронтенда вынесены в проект `tests/Quizalu.Frontend.Tests` и разделены на три группы:

- Юнит-тесты (`Unit/AuthAndStorageUnitTests.cs`): проверка `CustomAuthStateProvider` (валидный JWT с ролями, истёкший токен, повреждённый payload), `JwtAuthorizationMessageHandler` (подстановка заголовка `Bearer` и поведение без токена), `SoundService` (инициализация, переключение Mute, воспроизведение и устойчивость к ошибкам JS), `LocalStorageService` и клиентских DTO (`UserSession`, `AdminUserItem`, `QuestionDto`). Для замены `IBrowserLocalStorage` и `IJSRuntime` используются моки `NSubstitute`.
- Интеграционные тесты (`Integration/FrontendApiIntegrationTests.cs`): проверка всех методов `AuthService` и `QuizApiService` через HTTP-заглушку `StubHttpMessageHandler : HttpMessageHandler` (логин, регистрация, гостевой вход, выход, CRUD категорий и вопросов, пагинация, импорт, голосование, лидерборд, профиль, бан и роли, а также обработка кодов 401/404 и сетевых сбоев).
- Тесты сценариев (`Scenarios/FrontendLifecycleScenarioTests.cs`): проверка переходов состояний клиентской сессии и взаимодействия сервисов в связке (`JwtAuthorizationMessageHandler` + `CustomAuthStateProvider` + `AuthService` + `QuizApiService`):
  - сценарий игрока: неавторизованное состояние -> вход -> сохранение JWT в `LocalStorage` -> создание приватной комнаты и поиск по 4-символьному коду -> обновление настроек -> оценка вопроса -> загрузка профиля -> выход и очистка сессии;
  - сценарий администратора: вход с ролью `admin` -> проверка `IsAdmin` -> создание категории -> смена статуса модерации вопроса.

Все тесты следуют структуре Arrange-Act-Assert, включают параметризованные наборы (`[Theory]` + `[InlineData]`), негативные и граничные проверки и не зависят от порядка запуска.

## 2. Результаты прогона и покрытие кода

Инструмент оценки покрытия: `coverlet.collector` (`XPlat Code Coverage`, формат Cobertura) с настройками в `tests/Quizalu.Frontend.Tests/coverlet.runsettings`. Из подсчёта исключены сгенерированный код Razor (`*.razor`, `obj/`) и конфигурация запуска (`Program.cs`).

Команда запуска:

```bash
dotnet test tests/Quizalu.Frontend.Tests/Quizalu.Frontend.Tests.csproj -c Release --collect:"XPlat Code Coverage" --settings tests/Quizalu.Frontend.Tests/coverlet.runsettings
```

Итоги:
- Всего тестов: 20
- Пройдено: 20
- Не пройдено: 0
- Пропущено: 0
- Покрытие по строкам (line-rate): 88.18% (433 / 491)
- Покрытие по веткам (branch-rate): 64.73%
