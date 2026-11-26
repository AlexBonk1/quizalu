# Задание 5 (п. 4-5): Статический анализ кода и матрица трассируемости: Фронтенд (`Quizalu.Frontend`)

## 1. Статическая проверка кода линтером

### 1.1. Инструмент и команда запуска

Для статического анализа клиентского приложения Blazor WebAssembly использовались встроенные анализаторы Microsoft Roslyn (.NET 10 SDK) с включённым уровнем `AnalysisLevel=latest-recommended` и проверкой стиля кода при сборке:

```bash
dotnet build Quizalu.Frontend/Quizalu.Frontend.csproj -c Release --no-restore /p:AnalysisLevel=latest-recommended /p:EnforceCodeStyleInBuild=true /p:TreatWarningsAsErrors=false -v:minimal
```

### 1.2. Нарушения до исправления и их разбор

Первичный прогон выявил 3 предупреждения (0 ошибок компиляции):

| Файл и строка | Код правила | Категория | Суть нарушения |
|---|---|---|---|
| `Quizalu.Frontend/Models/Dtos.cs` (строка 54) | CA1805 | Производительность | Свойство `RoomOptionsDto.Difficulty` явно инициализировано значением по умолчанию `= 0` |
| `Quizalu.Frontend/Services/AuthService.cs` (строка 162) | CA1806 | Надёжность | Вызов `Guid.TryParse(idStr, out var userId)` игнорирует возвращаемое булево значение |
| `Quizalu.Frontend/Services/QuizApiService.cs` (строка 258) | CA1852 | Производительность | Внутренний вспомогательный класс `ImportResult` не помечен модификатором `sealed` |

### 1.3. Исправленные нарушения и проверка результата

Все 3 нарушения исправлены:
1. В `Quizalu.Frontend/Models/Dtos.cs` убрана избыточная инициализация `= 0` у `Difficulty`.
2. В `Quizalu.Frontend/Services/AuthService.cs` возвращаемое значение `Guid.TryParse` проверяется явно: `var userId = Guid.TryParse(idStr, out var parsedId) ? parsedId : Guid.Empty;`.
3. В `Quizalu.Frontend/Services/QuizApiService.cs` класс `ImportResult` объявлен как `private sealed class ImportResult`.

Повторный запуск анализатора подтвердил результат: 0 предупреждений, 0 ошибок сборки. Регрессионный прогон `Quizalu.Frontend.Tests` прошёл полностью (20 из 20 тестов пройдены).

## 2. Матрица трассируемости требований фронтенда

### 2.1. Полная матрица связи требований и выполненных работ

| Требование | Приоритет | Чек-лист (ЛР3) | Тест-кейсы (ЛР3) | Автотесты (ЛР2) | UI / Совместимость / Безопасность / Нагрузка (ЛР4-ЛР5) | Дефекты |
|---|---|---|---|---|---|---|
| ФТ-Ф-1.1 | Высокий | CL-F01 | TC-F01, TC-F02 | `FrontendApiIntegrationTests` (`AuthService`) | Playwright `Auth: invalid credentials`, `Full lifecycle` (4 браузера) | Нет |
| ФТ-Ф-1.2 | Высокий | CL-F02 | TC-F03 | `AuthAndStorageUnitTests`, `FrontendLifecycleScenarioTests` | Playwright `Profile & Logout` | Нет |
| ФТ-Ф-1.3 | Высокий | CL-F03 | TC-F04 | `AuthAndStorageUnitTests` (`JwtAuthorizationMessageHandler`) | Проверка Network в браузере | Нет |
| ФТ-Ф-1.4 | Высокий | CL-F04 | TC-F05 | Нет | Живой прогон `/room/{id}` | Нет |
| ФТ-Ф-1.5 | Высокий | CL-F05 | TC-F06 | `AuthAndStorageUnitTests`, `FrontendLifecycleScenarioTests` | Живой прогон `/rooms` | Нет |
| ФТ-Ф-1.6 | Высокий | CL-F06 | TC-F07 | Нет | Playwright `Security: unauthenticated direct URLs` (4 браузера) | BUG-F3 |
| ФТ-Ф-1.7 | Высокий | CL-F07 | TC-F08 | `FrontendLifecycleScenarioTests` (`Logout`) | Playwright `Profile & Logout` (проверка очистки `LocalStorage`) | Нет |
| ФТ-Ф-2.1 | Высокий | CL-F08 | TC-F09 | `FrontendApiIntegrationTests` | Playwright `Full lifecycle`, живой скриншот `/rooms` | Нет |
| ФТ-Ф-2.2 | Средний | CL-F09 | TC-F09 | `FrontendApiIntegrationTests` | Живой прогон `/rooms` (пустое состояние) | Нет |
| ФТ-Ф-2.3 | Высокий | CL-F10 | TC-F10 | `FrontendLifecycleScenarioTests` | Аудит `QuizApiService.cs` (`LocalStorage`) | BUG-F2 |
| ФТ-Ф-2.4 | Высокий | CL-F11 | TC-F11 | `FrontendApiIntegrationTests` | Playwright `Full lifecycle` (создание комнаты), линтер `CA1805` | Нет |
| ФТ-Ф-2.5 | Средний | CL-F12 | TC-F12 | Нет | Playwright `Full lifecycle` (удаление своей комнаты `✕`) | Нет |
| ФТ-Ф-3.1 | Высокий | CL-F13 | TC-F13 | Нет | Playwright `Full lifecycle` (заголовок, `★`, статус лобби) | Нет |
| ФТ-Ф-3.2 | Высокий | CL-F14 | TC-F14 | `FrontendLifecycleScenarioTests` | Playwright `Full lifecycle` (кнопка "Готов" и активация "Начать") | Нет |
| ФТ-Ф-3.3 | Высокий | CL-F15 | TC-F15 | Нет | Проверка `GameRoom.razor` | Нет |
| ФТ-Ф-3.4 | Средний | CL-F16 | TC-F16 | Нет | Проверка `GameRoom.razor` | Нет |
| ФТ-Ф-3.5 | Высокий | CL-F17 | TC-F17 | Нет | Аудит `_hub.Reconnected` в `GameRoom.razor` | BUG-F4 |
| ФТ-Ф-3.6 | Средний | CL-F18 | TC-F18 | `FrontendLifecycleScenarioTests` (`VoteQuestion`) | Проверка `GameRoom.razor` | Нет |
| ФТ-Ф-3.7 | Средний | CL-F19 | TC-F19 | Нет | Playwright `Full lifecycle` (модалка выхода и возврат на `/rooms`) | Нет |
| ФТ-Ф-3.8 | Низкий | CL-F20 | TC-F20 | `AuthAndStorageUnitTests` (`SoundService`) | Юнит-тест Mute и ошибок JS | Нет |
| ФТ-Ф-4.1 | Высокий | CL-F21 | TC-F21 | `FrontendApiIntegrationTests`, `FrontendLifecycleScenarioTests` | Playwright `Profile & Logout` (4 браузера) | Нет |
| ФТ-Ф-4.2 | Высокий | CL-F22 | TC-F22 | `FrontendApiIntegrationTests` | Интеграционный тест категорий/поиска/пагинации | Нет |
| ФТ-Ф-4.3 | Высокий | CL-F23 | TC-F23 | `FrontendApiIntegrationTests`, `FrontendLifecycleScenarioTests` | Линтер `CA1852` (`ImportResult`) | Нет |
| ФТ-Ф-4.4 | Высокий | CL-F24 | TC-F24 | `FrontendApiIntegrationTests` | Интеграционный тест ролей и бана | Нет |
| ФТ-Ф-4.5 | Средний | CL-F25 | TC-F25 | Нет | Playwright `Profile & Logout` (переключение темы) | Нет |
| НФТ-Ф-1 | Средний | Нет | Нет | Нет | Нагрузочная раздача SPA ЛР5 (`http://localhost:5010/`) | BUG-F5 (нет контроля размера `.br`/`.gz`) |
| НФТ-Ф-2 | Высокий | Нет | Нет | Нет | Playwright адаптивность `375px..1920px` (4 браузера) | Переполнение `+5px`/`+15px` на `375px` при длинном названии |
| НФТ-Ф-3 | Средний | Нет | Нет | Нет | Кроссбраузерность Edge, Firefox, WebKit, Mobile Edge (ЛР4) | BUG-F5 (нет Telegram Mini Apps SDK) |
| НФТ-Ф-4 | Высокий | Нет | Нет | Нет | Аудит `GameRoom.razor` (`WithAutomaticReconnect`, `DisposeAsync`) | Нет |
| НФТ-Ф-5 | Средний | Нет | Нет | Нет | Не проверялось (нет замера INP < 50 мс) | Нет |
| НФТ-Ф-6 | Высокий | Нет | Нет | `AuthAndStorageUnitTests` | Playwright проверка очистки `LocalStorage` (XSS отдельно не тестировался) | Нет |
| НФТ-Ф-7 | Средний | CL-F25 | TC-F25 | Нет | Аудит `quizalu.js` (`prefers-color-scheme`) | BUG-F5 |
| НФТ-Ф-8 | Высокий | Нет | TC-F26 | Нет | Аудит `GameRoom.razor` (строки 699-700) | BUG-F1 |

### 2.2. Покрытие требований тест-кейсами

- Функциональные требования (`ФТ-Ф-1.1`..`ФТ-Ф-4.5`): 25 из 25 покрыты тест-кейсами (`100%`).
- Нефункциональные требования (`НФТ-Ф-1`..`НФТ-Ф-8`): 2 из 8 покрыты формальными тест-кейсами ЛР3 (`НФТ-Ф-7` в `TC-F25` и `НФТ-Ф-8` в `TC-F26`), ещё 4 проверены в ЛР4-ЛР5 (`НФТ-Ф-1`, `НФТ-Ф-2`, `НФТ-Ф-3`, `НФТ-Ф-6`).
- Итоговое покрытие всех 33 требований фронтенда формальными тест-кейсами ЛР3: $\frac{27}{33} \cdot 100\% = 81.82\%$.

### 2.3. Требования без тест-кейсов

Формальными тест-кейсами не покрыты 6 нефункциональных требований:
- `НФТ-Ф-5` (локальный отклик интерфейса < 50 мс / INP) не проверялось ни одним тестом.
- `НФТ-Ф-4` (экспоненциальный реконнект SignalR 0/2/5/10/20 с) проверялось только аудитом кода, без автоматического теста.
- `НФТ-Ф-1`, `НФТ-Ф-2`, `НФТ-Ф-3`, `НФТ-Ф-6` не оформлены отдельными тест-кейсами в ЛР3, но частично проверены в ЛР2, ЛР4 и ЛР5 (при этом проверка защиты от XSS для `НФТ-Ф-6` и размера бандла для `НФТ-Ф-1` требуют отдельных тестов).

### 2.4. Тесты без привязки к требованиям спецификации

1. Проверка перехода на главную страницу по клику на логотип `quizalu` (ЛР4): стандартное UX-требование, которое не было отражено в `REQUIREMENTS_FRONTEND.md` (упущенное требование в SRS; фактически логотип свёрстан как некликабельный `<span>`).
2. Проверка доступности `favicon.png` (`HTTP 200`) в Playwright-тесте `Layout, favicon...`: проверка базового веб-стандарта, отсутствовавшего в `REQUIREMENTS_FRONTEND.md` (упущенное требование в SRS).

### 2.5. Зоны высокого риска

Наибольший риск для стабильности и UX фронтенда сосредоточен в трёх зонах:
1. Интеграция с бэкендом и конфигурация (`НФТ-Ф-8`, `ФТ-Ф-2.3`): два дефекта высокой важности (`BUG-F1` захардкоженный порт `:5000` в `GameRoom.razor`, `BUG-F2` хранение кодов приватных комнат только в локальном `LocalStorage` создателя).
2. Надёжность сессии и реконнекта (`ФТ-Ф-1.6`, `ФТ-Ф-3.5`): `BUG-F3` (отсутствие `AuthorizeRouteView`) и `BUG-F4` (поглощение ошибок `JoinGame` и отсутствие обновления списка игроков после реконнекта).
3. Мобильная адаптивность и окружение (`НФТ-Ф-1`, `НФТ-Ф-2`, `НФТ-Ф-3`, `НФТ-Ф-7`): `BUG-F5` (нет Telegram SDK, `prefers-color-scheme` и контроля размера сборки) и подтверждённое в 4 браузерах переполнение `overflow-x` на `375px` при длинном названии комнаты.
