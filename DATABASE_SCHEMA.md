# Tech Support Scheduler — Схема базы данных

## Общие соглашения

- **СУБД**: MySQL 8.x
- **Кодировка**: `utf8mb4`
- **Движок**: InnoDB (поддержка транзакций и FK)
- **Именование**: snake_case для таблиц и колонок
- **ID**: `BIGINT UNSIGNED AUTO_INCREMENT`
- **Timestamps**: `created_at`, `updated_at` — в каждой таблице
- **Soft delete**: `is_active` (BOOLEAN) где применимо

---

## ER-диаграмма (текстовая)

```
employees ─────────┐
                    │
stations ───────┐  │
                │  │
golden_templates│  │
    │           │  │
    ▼           │  │
template_slots ─┘  │
                   │
employee_constraints┘
                   │
schedules ─────────┤
    │              │
    ▼              │
schedule_entries ──┘
    │
solver_logs
```

---

## Таблицы

### 1. `employees` — Сотрудники

Хранит информацию о каждом сотруднике техподдержки.

| Колонка              | Тип                     | Null | Описание                                          |
|----------------------|-------------------------|------|---------------------------------------------------|
| `id`                 | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                          |
| `first_name`         | VARCHAR(100)            | NO   | Имя                                               |
| `last_name`          | VARCHAR(100)            | NO   | Фамилия                                           |
| `email`              | VARCHAR(255)            | YES  | Email (опционально)                               |
| `target_days_per_week` | TINYINT UNSIGNED      | NO   | Целевое кол-во рабочих дней в неделю (по умолч. 4)|
| `max_consecutive_days`| TINYINT UNSIGNED       | NO   | Макс. дней подряд (по умолч. 4)                   |
| `is_active`          | BOOLEAN                 | NO   | Активен ли сотрудник (soft delete)                |
| `created_at`         | DATETIME                | NO   | Дата создания записи                              |
| `updated_at`         | DATETIME                | NO   | Дата последнего обновления                        |

**Индексы:**
- `PRIMARY KEY (id)`
- `UNIQUE INDEX idx_employees_email (email)` — если email задан

---

### 2. `employee_skills` — Навыки сотрудников

Связка «сотрудник ↔ станция», определяющая, на каких станциях сотрудник может работать.

| Колонка      | Тип                     | Null | Описание                              |
|--------------|-------------------------|------|---------------------------------------|
| `id`         | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор              |
| `employee_id`| BIGINT UNSIGNED FK      | NO   | → employees.id                        |
| `station_id` | BIGINT UNSIGNED FK      | NO   | → stations.id                         |
| `proficiency`| ENUM('junior','mid','senior') | NO | Уровень квалификации на станции  |
| `created_at` | DATETIME                | NO   | Дата создания                         |

**Индексы:**
- `PRIMARY KEY (id)`
- `UNIQUE INDEX idx_emp_skill (employee_id, station_id)` — один навык на станцию
- `FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE`
- `FOREIGN KEY (station_id) REFERENCES stations(id) ON DELETE CASCADE`

---

### 3. `stations` — Станции

Определяет типы рабочих станций с правилами запуска смен.

| Колонка           | Тип                     | Null | Описание                                      |
|-------------------|-------------------------|------|-----------------------------------------------|
| `id`              | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                      |
| `name`            | VARCHAR(100)            | NO   | Название (Чаты, Звонки, Сервисная, Универс.)  |
| `station_type`    | ENUM('chat','calls','service','universal') | NO | Тип станции             |
| `start_type`      | ENUM('floating','fixed','auto') | NO | Тип старта смен                        |
| `allowed_start_hours` | JSON                | YES  | Массив допустимых часов старта, напр. [7,8,..,14] |
| `description`     | TEXT                    | YES  | Описание станции                              |
| `created_at`      | DATETIME                | NO   | Дата создания                                 |
| `updated_at`      | DATETIME                | NO   | Дата последнего обновления                    |

**Значения `allowed_start_hours` по типу станции:**
- **Чаты/Звонки** (floating): `[7, 8, 9, 10, 11, 12, 13, 14]`
- **Сервисная** (fixed): `[3, 7, 17]`
- **Универсальная** (auto): `[0, 1, 2, 3, 4, 5, 6]` — автометка для Сервисной линии 00:00–07:00

**Индексы:**
- `PRIMARY KEY (id)`
- `UNIQUE INDEX idx_station_name (name)`

---

### 4. `golden_templates` — Золотые шаблоны

Метаданные 6-недельного обезличенного шаблона.

| Колонка        | Тип                     | Null | Описание                                |
|----------------|-------------------------|------|-----------------------------------------|
| `id`           | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                |
| `name`         | VARCHAR(200)            | NO   | Название шаблона                        |
| `start_date`   | DATE                    | NO   | Дата начала периода (первый понедельник)|
| `end_date`     | DATE                    | NO   | Дата окончания периода                  |
| `weeks_count`  | TINYINT UNSIGNED        | NO   | Кол-во недель (по умолч. 6)             |
| `is_active`    | BOOLEAN                 | NO   | Активный шаблон                         |
| `google_sheet_id` | VARCHAR(255)         | YES  | ID Google Sheets для импорта/экспорта   |
| `created_at`   | DATETIME                | NO   | Дата создания                           |
| `updated_at`   | DATETIME                | NO   | Дата последнего обновления              |

**Индексы:**
- `PRIMARY KEY (id)`

---

### 5. `template_slots` — Ячейки шаблона

Каждая строка — одна анонимная смена в шаблоне: «в этот день, на этой станции, с этого часа нужен 1 человек».

| Колонка        | Тип                     | Null | Описание                                          |
|----------------|-------------------------|------|---------------------------------------------------|
| `id`           | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                          |
| `template_id`  | BIGINT UNSIGNED FK      | NO   | → golden_templates.id                             |
| `day_offset`   | SMALLINT UNSIGNED       | NO   | День от начала шаблона (0 = первый день, 41 = последний) |
| `station_id`   | BIGINT UNSIGNED FK      | NO   | → stations.id                                     |
| `start_hour`   | TINYINT UNSIGNED        | NO   | Час начала смены (0–23)                           |
| `shift_duration_hours` | TINYINT UNSIGNED | NO   | Длительность смены в часах (по умолч. 10)         |
| `lunch_at_hour`| TINYINT UNSIGNED        | NO   | На каком часу смены обед (5 или 6)                |
| `headcount`    | TINYINT UNSIGNED        | NO   | Сколько людей нужно на эту смену (обычно 1)       |
| `created_at`   | DATETIME                | NO   | Дата создания                                     |

**Индексы:**
- `PRIMARY KEY (id)`
- `INDEX idx_tslot_template (template_id)`
- `INDEX idx_tslot_day_station (template_id, day_offset, station_id)`
- `FOREIGN KEY (template_id) REFERENCES golden_templates(id) ON DELETE CASCADE`
- `FOREIGN KEY (station_id) REFERENCES stations(id) ON DELETE RESTRICT`

**Пример записи:**
> День 0 (понедельник W1), Станция «Чаты», старт 09:00, 10ч, обед на 5-м часу, нужен 1 человек.

---

### 6. `employee_constraints` — Ограничения сотрудников

Зелёные (обязательные) и красные (запрет) ячейки в матрице ограничений.

| Колонка         | Тип                     | Null | Описание                                          |
|-----------------|-------------------------|------|---------------------------------------------------|
| `id`            | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                          |
| `template_id`   | BIGINT UNSIGNED FK      | NO   | → golden_templates.id                             |
| `employee_id`   | BIGINT UNSIGNED FK      | NO   | → employees.id                                    |
| `day_offset`    | SMALLINT UNSIGNED       | NO   | День от начала шаблона (0–41)                     |
| `constraint_type` | ENUM('required','blocked') | NO | Тип: обязательная смена / запрет                |
| `reason`        | VARCHAR(255)            | YES  | Причина (отпуск, пожелание и т.д.)               |
| `created_at`    | DATETIME                | NO   | Дата создания                                     |
| `updated_at`    | DATETIME                | NO   | Дата последнего обновления                        |

**Индексы:**
- `PRIMARY KEY (id)`
- `UNIQUE INDEX idx_ec_unique (template_id, employee_id, day_offset)` — один constraint на ячейку
- `INDEX idx_ec_employee (employee_id)`
- `FOREIGN KEY (template_id) REFERENCES golden_templates(id) ON DELETE CASCADE`
- `FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE CASCADE`

---

### 7. `schedules` — Расписания (результаты солвера)

Каждый запуск солвера создаёт одну запись — метаданные готового графика.

| Колонка          | Тип                     | Null | Описание                                       |
|------------------|-------------------------|------|-------------------------------------------------|
| `id`             | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                        |
| `template_id`    | BIGINT UNSIGNED FK      | NO   | → golden_templates.id (на основе какого шаблона)|
| `status`         | ENUM('pending','running','completed','failed') | NO | Статус генерации       |
| `solver_duration_ms` | INT UNSIGNED        | YES  | Время работы солвера в миллисекундах            |
| `total_violations`| INT UNSIGNED           | YES  | Количество нарушений soft constraints           |
| `coverage_score` | DECIMAL(5,2)            | YES  | Общий балл покрытия (0–100%)                    |
| `google_sheet_id`| VARCHAR(255)            | YES  | ID Google Sheets для экспорта результата        |
| `created_at`     | DATETIME                | NO   | Дата создания (= время запуска)                 |
| `completed_at`   | DATETIME                | YES  | Дата завершения генерации                       |

**Индексы:**
- `PRIMARY KEY (id)`
- `INDEX idx_schedule_template (template_id)`
- `FOREIGN KEY (template_id) REFERENCES golden_templates(id) ON DELETE CASCADE`

---

### 8. `schedule_entries` — Назначения в расписании

Конкретное назначение: «сотрудник X работает в день Y на станции Z с часа H».

| Колонка          | Тип                     | Null | Описание                                        |
|------------------|-------------------------|------|-------------------------------------------------|
| `id`             | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                        |
| `schedule_id`    | BIGINT UNSIGNED FK      | NO   | → schedules.id                                  |
| `employee_id`    | BIGINT UNSIGNED FK      | NO   | → employees.id                                  |
| `template_slot_id`| BIGINT UNSIGNED FK     | NO   | → template_slots.id (какой слот шаблона закрыт) |
| `day_offset`     | SMALLINT UNSIGNED       | NO   | День (денормализация для быстрых запросов)       |
| `start_hour`     | TINYINT UNSIGNED        | NO   | Час начала (денормализация)                      |
| `station_id`     | BIGINT UNSIGNED FK      | NO   | → stations.id (денормализация)                   |
| `shift_duration_hours` | TINYINT UNSIGNED  | NO   | Длительность смены                               |
| `lunch_at_hour`  | TINYINT UNSIGNED        | NO   | Час обеда внутри смены (5 или 6)                 |
| `created_at`     | DATETIME                | NO   | Дата создания                                    |

**Индексы:**
- `PRIMARY KEY (id)`
- `INDEX idx_se_schedule (schedule_id)`
- `INDEX idx_se_employee (employee_id)`
- `INDEX idx_se_day (schedule_id, day_offset)`
- `UNIQUE INDEX idx_se_slot (schedule_id, template_slot_id)` — один сотрудник на слот
- `FOREIGN KEY (schedule_id) REFERENCES schedules(id) ON DELETE CASCADE`
- `FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE RESTRICT`
- `FOREIGN KEY (template_slot_id) REFERENCES template_slots(id) ON DELETE RESTRICT`
- `FOREIGN KEY (station_id) REFERENCES stations(id) ON DELETE RESTRICT`

---

### 9. `solver_logs` — Логи солвера

Детальный лог решений солвера для дебаггинга.

| Колонка       | Тип                     | Null | Описание                                          |
|---------------|-------------------------|------|---------------------------------------------------|
| `id`          | BIGINT UNSIGNED AI PK   | NO   | Уникальный идентификатор                          |
| `schedule_id` | BIGINT UNSIGNED FK      | NO   | → schedules.id                                    |
| `log_level`   | ENUM('info','warning','error') | NO | Уровень сообщения                           |
| `category`    | VARCHAR(100)            | NO   | Категория (assignment, coverage, constraint, etc.)|
| `message`     | TEXT                    | NO   | Текст сообщения                                   |
| `employee_id` | BIGINT UNSIGNED FK      | YES  | → employees.id (если лог привязан к сотруднику)   |
| `day_offset`  | SMALLINT UNSIGNED       | YES  | День (если лог привязан к конкретному дню)         |
| `details_json`| JSON                    | YES  | Дополнительные данные в формате JSON               |
| `created_at`  | DATETIME                | NO   | Дата создания                                      |

**Индексы:**
- `PRIMARY KEY (id)`
- `INDEX idx_sl_schedule (schedule_id)`
- `INDEX idx_sl_level (schedule_id, log_level)`
- `FOREIGN KEY (schedule_id) REFERENCES schedules(id) ON DELETE CASCADE`
- `FOREIGN KEY (employee_id) REFERENCES employees(id) ON DELETE SET NULL`

---

## Связи между таблицами (сводка)

```
employees          1 ──── * employee_skills
stations           1 ──── * employee_skills

golden_templates   1 ──── * template_slots
stations           1 ──── * template_slots

golden_templates   1 ──── * employee_constraints
employees          1 ──── * employee_constraints

golden_templates   1 ──── * schedules
schedules          1 ──── * schedule_entries
employees          1 ──── * schedule_entries
template_slots     1 ──── * schedule_entries
stations           1 ──── * schedule_entries

schedules          1 ──── * solver_logs
employees          1 ──── * solver_logs (optional)
```

---

## Ключевые запросы (для справки)

### Покрытие за день (Coverage Monitor)
```sql
SELECT 
    se.day_offset,
    se.start_hour,
    s.name AS station_name,
    COUNT(*) AS headcount,
    -- Вычитаем людей на обеде для каждого часа
    COUNT(*) - SUM(
        CASE WHEN h.hour_of_day = (se.start_hour + se.lunch_at_hour) 
        THEN 1 ELSE 0 END
    ) AS effective_headcount
FROM schedule_entries se
JOIN stations s ON s.id = se.station_id
CROSS JOIN hours h  -- виртуальная таблица часов 0-23
WHERE se.schedule_id = ?
  AND h.hour_of_day >= se.start_hour 
  AND h.hour_of_day < se.start_hour + se.shift_duration_hours
GROUP BY se.day_offset, h.hour_of_day, s.name;
```

### Нагрузка сотрудника за неделю
```sql
SELECT 
    e.id,
    CONCAT(e.first_name, ' ', e.last_name) AS name,
    FLOOR(se.day_offset / 7) AS week_number,
    COUNT(*) AS days_worked
FROM schedule_entries se
JOIN employees e ON e.id = se.employee_id
WHERE se.schedule_id = ?
GROUP BY e.id, week_number;
```

---

## Журнал изменений

| Дата       | Изменение                                             |
|------------|-------------------------------------------------------|
| 2026-02-13 | Создана детальная схема БД: 9 таблиц, индексы, связи  |
