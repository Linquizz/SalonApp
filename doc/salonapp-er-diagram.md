# SalonApp: предметная область, ER-диаграмма и описание сущностей

Документ описывает структуру данных приложения SalonApp: какие сущности есть в системе, какие атрибуты они содержат и как связаны между собой.

---

## 1. ER-диаграмма

```mermaid
erDiagram
    SPECIALTY ||--o{ WORK_TYPE : "нужна для выполнения"
    SPECIALTY }o--o{ MASTER : "владеет мастер"
    CLIENT ||--o{ APPOINTMENT : "записан"
    MASTER ||--o{ APPOINTMENT : "принимает"
    WORK_TYPE ||--o{ APPOINTMENT : "выполняется"
    STATUS ||--o{ APPOINTMENT : "состояние записи"
    APPOINTMENT ||--o| REMINDER_NOTIFICATION : "журнал уведомлений"
    CLIENT ||--o{ REMINDER_NOTIFICATION : "получатель"

    CLIENT {
        ObjectId _id PK
        string LastName "фамилия"
        string FirstName "имя"
        string MiddleName "отчество, необязательно"
        date BirthDate "необязательно"
        string Phone
        string Email "необязательно"
        string Comment "до 150 символов"
        long TelegramChatId "после подключения бота"
        string LinkToken UK "секрет для ссылки и QR"
    }

    SPECIALTY {
        ObjectId _id PK
        string Name
    }

    MASTER {
        ObjectId _id PK
        string LastName
        string FirstName
        string MiddleName "необязательно"
        ObjectId[] SpecialtyIds FK "массив ссылок на SPECIALTY"
    }

    WORK_TYPE {
        ObjectId _id PK
        string Name
        int DurationMinutes "5-600"
        ObjectId SpecialtyId FK
    }

    STATUS {
        ObjectId _id PK
        string Name
        bool IsDefault "один на всю таблицу"
        bool IsCancelled "системный признак для Отказ"
    }

    APPOINTMENT {
        ObjectId _id PK
        ObjectId ClientId FK
        ObjectId MasterId FK
        ObjectId WorkTypeId FK
        ObjectId StatusId FK
        datetime Start
        datetime End "Start + длительность работы"
        datetime CreatedAt
    }

    REMINDER_NOTIFICATION {
        ObjectId _id PK
        ObjectId AppointmentId FK, UK
        ObjectId ClientId FK
        string Channel
        bool IsSent
        datetime SentAt
        datetime LastAttemptAt
        int Attempts
        string LastError
        string Text
        datetime ManualSentAt
        int ManualSentCount
    }

    APP_USER {
        ObjectId _id PK
        string Email UK "логин"
        string PasswordHash "PBKDF2, не пароль"
        string FullName
        bool IsActive
        datetime CreatedAt
    }

    APP_SETTINGS {
        string _id PK "всегда main"
        int RemindBeforeMinutes
        string Channel
        string BotUsername "username бота"
        string BotToken "токен бота"
    }
```

> Диаграмма отображается в GitHub, GitLab, VS Code (расширение Markdown Preview Mermaid Support) и на сайте https://mermaid.live — вставьте туда код из блока выше.

Сущности `APP_USER` и `APP_SETTINGS` с остальными не связаны.

---

## 2. Описание сущностей и атрибутов

Обозначения: **PK** — первичный ключ, **FK** — ссылка на другую сущность, **UK** — уникальное значение.

### CLIENT — клиент

| Атрибут | Тип | Обязательно | Описание |
|---|---|---|---|
| `_id` | ObjectId | да, PK | Идентификатор, создаётся автоматически |
| `LastName` | string | да | Фамилия, до 50 символов, только буквы, пробел, дефис |
| `FirstName` | string | да | Имя, до 50 символов |
| `MiddleName` | string | нет | Отчество, до 50 символов |
| `BirthDate` | date | нет | Дата рождения (не в будущем) |
| `Phone` | string | да | Телефон, 10–20 символов (цифры, `+`, пробелы, скобки, дефисы) |
| `Email` | string | нет | Адрес электронной почты |
| `Comment` | string | нет | Комментарий, до 150 символов |
| `TelegramChatId` | long | нет | Адрес чата в Telegram; заполняется, когда клиент нажал «Старт» в боте |
| `LinkToken` | string | да, UK | Случайный секрет, из которого строится персональная ссылка и QR-код |

Полное имя (`FullName`) и краткое (`ShortName`, «Иванов И.») в базе **не хранятся** — они вычисляются из трёх полей ФИО.

### SPECIALTY — специальность

| Атрибут | Тип | Обязательно | Описание |
|---|---|---|---|
| `_id` | ObjectId | да, PK | Идентификатор |
| `Name` | string | да | Название («Парикмахер», «Массажист») |

### MASTER — мастер

| Атрибут | Тип | Обязательно | Описание |
|---|---|---|---|
| `_id` | ObjectId | да, PK | Идентификатор |
| `LastName` | string | да | Фамилия |
| `FirstName` | string | да | Имя |
| `MiddleName` | string | нет | Отчество |
| `SpecialtyIds` | ObjectId[] | да, минимум 1 | Список идентификаторов специальностей мастера (FK → `SPECIALTY`) |

### WORK_TYPE — вид работ

| Атрибут | Тип | Обязательно | Описание |
|---|---|---|---|
| `_id` | ObjectId | да, PK | Идентификатор |
| `Name` | string | да | Название («Стрижка мужская») |
| `DurationMinutes` | int | да | Продолжительность в минутах, 5–600 |
| `SpecialtyId` | ObjectId | да, FK | Специальность, нужная мастеру для этой работы (FK → `SPECIALTY`) |

### STATUS — статус записи

| Атрибут | Тип | Обязательно | Описание |
|---|---|---|---|
| `_id` | ObjectId | да, PK | Идентификатор |
| `Name` | string | да | Название («В очереди», «В работе», «Завершена», «Отказ») |
| `IsDefault` | bool | да | Статус для новых записей; `true` ровно у одного статуса |
| `IsCancelled` | bool | да | Системный признак. `true` только у стандартного статуса «Отказ»: такая запись не занимает время мастера и не получает автоматических напоминаний |

### APPOINTMENT — запись

| Атрибут | Тип | Обязательно | Описание |
|---|---|---|---|
| `_id` | ObjectId | да, PK | Идентификатор |
| `ClientId` | ObjectId | да, FK | Клиент (→ `CLIENT`) |
| `MasterId` | ObjectId | да, FK | Мастер (→ `MASTER`) |
| `WorkTypeId` | ObjectId | да, FK | Вид работы (→ `WORK_TYPE`) |
| `StatusId` | ObjectId | да, FK | Статус (→ `STATUS`) |
| `Start` | datetime | да | Дата и время начала |
| `End` | datetime | да | Дата и время окончания (`Start` + `DurationMinutes` вида работы) |
| `CreatedAt` | datetime | да | Дата и время создания записи |

### REMINDER_NOTIFICATION — журнал напоминаний

Не больше одного документа на запись.

| Атрибут | Тип | Описание |
|---|---|---|
| `_id` | ObjectId | Первичный ключ |
| `AppointmentId` | ObjectId | FK → `APPOINTMENT`, уникальное значение |
| `ClientId` | ObjectId | FK → `CLIENT` |
| `Channel` | string | Канал уведомлений («Telegram») |
| `IsSent` | bool | Флаг успешной автоматической отправки напоминания |
| `SentAt` | datetime | Время отправки автоматического напоминания |
| `LastAttemptAt` | datetime | Время последней попытки автоматической отправки |
| `Attempts` | int | Число реальных попыток отправки (не считая «нет контакта»); после 10 попыток отправка прекращается |
| `LastError` | string | Причина последней неудачи |
| `Text` | string | Текст сообщения |
| `ManualSentAt` | datetime | Время последней ручной отправки |
| `ManualSentCount` | int | Количество ручных отправок |

### APP_USER — пользователь системы

| Атрибут | Тип | Описание |
|---|---|---|
| `_id` | ObjectId | Первичный ключ |
| `Email` | string | Логин, уникальный, хранится в нижнем регистре |
| `PasswordHash` | string | Хеш пароля (сам пароль не хранится) |
| `FullName` | string | Отображаемое имя пользователя |
| `IsActive` | bool | Признак активности (`false` — вход заблокирован) |
| `CreatedAt` | datetime | Дата создания учётной записи |

### APP_SETTINGS — настройки

Единственный экземпляр настроек с `_id = "main"`.

| Атрибут | Тип | Описание |
|---|---|---|
| `_id` | string | Всегда `"main"` |
| `RemindBeforeMinutes` | int | За сколько минут до записи напоминать, 1–10080 (по умолчанию 60) |
| `Channel` | string | Канал уведомлений (сейчас только «Telegram») |
| `BotUsername` | string | Username Telegram-бота без `@` |
| `BotToken` | string | Токен Telegram-бота |

---

## 3. Связи и правила предметной области

| Связь | Тип | Поведение при удалении |
|---|---|---|
| `SPECIALTY` — `WORK_TYPE` | один ко многим | Специальность с привязанными видами работ удалить нельзя |
| `SPECIALTY` — `MASTER` | многие ко многим | При удалении специальность убирается из списка специальностей мастеров |
| `CLIENT` — `APPOINTMENT` | один ко многим | Записи клиента удаляются вместе с ним |
| `MASTER` — `APPOINTMENT` | один ко многим | Записи мастера удаляются вместе с ним |
| `WORK_TYPE` — `APPOINTMENT` | один ко многим | Записи с этим видом работ удаляются вместе с ним |
| `STATUS` — `APPOINTMENT` | один ко многим | Статус, используемый в записях, удалить нельзя |
| `APPOINTMENT` — `REMINDER_NOTIFICATION` | один к одному (необязательно) | Журнал удаляется вместе с записью |
| `CLIENT` — `REMINDER_NOTIFICATION` | один ко многим | Журнал удаляется вместе с записями клиента |

**Ключевые бизнес-правила:**

* Мастера можно выбрать для записи только в том случае, если он владеет специальностью выбранного вида работ.
* Две записи одного мастера не могут пересекаться по времени (записи со статусом «Отказ» не учитываются).
* Статус по умолчанию (`IsDefault = true`) должен быть ровно один на всю систему.
