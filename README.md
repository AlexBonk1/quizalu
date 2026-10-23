# Архитектура многопользовательского реал-тайм квиза

В данном документе описана архитектура высоконагруженной браузерной игры-викторины (в стиле «Квизариум»), поддерживающей UGC-контент, реал-тайм взаимодействие и защиту от перегрузок базы данных.

## 🛠 Технологический стек

* **Фронтенд:** Blazor WebAssembly

* **Бэкенд:** ASP.NET Core (C#).


* **Основная БД:** PostgreSQL (провайдер Npgsql для EF Core). Нативная поддержка массивов для хранения вариантов ответов.
* **Кеш и состояние:** Redis.

---

## Архитектура системы

Распределение ответственности между узлами системы спроектировано с учетом высоких нагрузок (сотни одновременных игровых сессий).

### 1. Redis (Горячее состояние)

Обслуживает текущий игровой процесс. PostgreSQL не опрашивается во время активного раунда.

* Хранение состояния активных комнат (текущий вопрос, оставшееся время таймера).
* Хранение промежуточных очков игроков в рамках одной игры.
* Rate Limiting (ограничение частоты запросов), например, для лимита на предложение новых вопросов пользователями.
* SignalR Backplane (при масштабировании на несколько серверов бэкенда).

### 2. PostgreSQL (Персистентность)

Хранит надежные данные и статистику.

* Профили пользователей, глобальный рейтинг и история игр.
* Полная база вопросов с категориями, сложностью и массивами валидных ответов (`accepted_answers` в формате `text[]`).
* Сложные аналитические выборки (например, оконные функции `RANK()` для лидербордов).

### 3. Фронтенд

### 4. Бекенд
- OpenId Auth(telegram)
- HybridCache
- SignalR (WebSockets).
- Dapper

### 5. Данные

Берем с ЧГК, и тд и тп
---

## Механика проверки ответов

Проверка осуществляется **в оперативной памяти сервера** без обращения к БД, чтобы избежать задержек.

1. Бэкенд получает ответ от клиента по WebSocket (SignalR).
2. **Нормализация:** Текст переводится в нижний регистр, удаляется пунктуация и лишние пробелы. Буква «ё» заменяется на «е».
3. **Конвертация чисел:** Числа, написанные прописью (например, «три»), программно переводятся в цифры («3») с помощью библиотек Text-to-Number.
4. **Сравнение:** Нормализованный ответ сравнивается с массивом правильных ответов для текущего вопроса (`accepted_answers`).
5. **Нечеткий поиск:** Для защиты от опечаток применяется алгоритм расстояния Левенштейна. Ответ засчитывается, если отклонение составляет 1-2 символа (в зависимости от длины слова).

Пример:

елочак Третья  -> елочак третья -> елочка 3 -> fuzzy search через pgtrgrm или C# логику -> сопвпадение(третья елочка)

---

## Оптимизация и работа с данными

### Формирование раунда (Проблема `ORDER BY RANDOM()`)

Для генерации пакета из 10 случайных вопросов **не используется** ресурсоемкая сортировка всей таблицы.
Вместо этого применяется нативная функция PostgreSQL **`TABLESAMPLE`**, которая мгновенно читает случайные физические страницы с диска:

```sql
SELECT * FROM questions 
TABLESAMPLE SYSTEM (1) 
WHERE status = 'active' AND category = 'history' 
LIMIT 10;

```

Это гарантирует ответ базы за миллисекунды даже при объеме в миллионы записей. Окончательное перемешивание (`Shuffle`) пакета производится в коде C#.

---

## UGC и Модерация контента (Жизненный цикл вопроса)

Игроки могут предлагать свои вопросы, формируя самообновляемую базу.

1. **Создание:** Пользователь отправляет вопрос через UI. Применяется Rate Limit (1 вопрос в день на юзера) через Redis TTL или уникальный индекс по дате в PostgreSQL `(author_id, created_at::date)`.
2. **Статус:** Вопрос попадает в базу со статусом `review`.
3. **Модерация (Админка):** Администратор видит дашборд с вопросами `review`. Может отредактировать синонимы и перевести в статус `active` (вопрос попадает в игру) или `rejected`.
4. **Саморегуляция (Рейтинг):** В игре присутствует система оценки (палец вверх/вниз). Оценки сохраняются в связующую таблицу `question_votes`. Если `SUM(vote)` вопроса падает ниже установленного порога (например, -15), триггер БД или фоновый воркер автоматически меняет его статус обратно на `review`, убирая из игры.

---

## Диаграмма компонентов (C4 Model / PlantUML)

```plantuml
@startuml
skinparam componentStyle rectangle

node "Браузер Игрока" {
  [Blazor WebAssembly] as Client
}

node "Бэкенд (ASP.NET Core)" {
  [SignalR Hub (Real-time)] as Hub
  [Game & Validation Logic] as Logic
}

database "PostgreSQL" as Db {
  [Questions, Users, Stats]
}

database "Redis" as Cache {
  [Active Games, Timers, Rate Limits]
}

Client <--> Hub : WebSockets / SignalR
Hub --> Logic
Logic --> Db : EF Core (Npgsql) / Сброс итогов
Logic <--> Cache : StackExchange.Redis
@enduml

```

```plantuml
 @startuml
' Настройки стиля для ER-диаграммы
hide circle

skinparam linetype ortho

skinparam EntityBackgroundColor #F9F9F9

skinparam EntityBorderColor #333333


' Таблица пользователей

entity "Users" as users {

  * id : uuid(uuid) PK DEFAULT uuid7()

  --

  * username : varchar(80)

  * password_hash : varchar(255)

  * avatar : text(fileref)

 * total_score : int = 0

 

}


' Таблица вопросов

entity "Questions" as questions {

  * id : uuid PK DEFAULT uuid7()

  --

  * category_id : FK uuid

  * difficulty : smallint CHECK(1-10)

  * tags TEXT[], 

  * body : text

  * main_answer : varchar(100)

  * status : ENUM(review_status) = 'review' 

  * created_at : timestamp

  * author_id : uuid <<FK>>

}

entity "Category" as categories{

 * id : uuid PK

 * name : varchar(80)

 * icon_name VARCHAR(50), -- название иконки на фронтенде

 * is_active BOOLEAN DEFAULT TRUE

}



' Таблица голосов за вопросы (рейтинг)

entity "Question_Votes" as votes {

  * user_id : uuid <<FK>>

  * question_id : uuid <<FK>>

  --

  * vote_value : int ' +1 или -1

  * created_at : timestamp

}


' Таблица истории игр (опционально, для статистики)

entity "Matches" as matches {

  * id : uuid <<PK>>

  --

  * played_at : timestamp

  * players_count : int

  * winner_id : uuid 

}


' Таблица результатов конкретной игры

entity "Match_Results" as match_results {

  * match_id : uuid <<FK>>

  * user_id : uuid <<FK>>

  --

  * score : int

  * rank : int

}


' Связи (Relationships)

users ||--o{ questions : "Предлагает (UGC)"

users ||--o{ votes : "Голосует"

questions ||--o{ votes : "Получает оценки"

matches ||--o{users

users ||--o{ match_results : "Получает очки"

matches ||--|{ match_results : "Фиксирует результаты"

questions ||--|{ categories : "Фиксирует результаты"

@enduml 
```