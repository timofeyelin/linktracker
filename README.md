# LinkTracker


Проект сделан в рамках курса Академия Бэкенда.
Приложение для отслеживания обновлений контента по ссылкам.
При появлении новых событий отправляется уведомление в Telegram.
Проект состоит из 3-х приложений:

Bot
Scrapper
AI-Agent (исходно отсутствует в шаблоне)


Описание сервисов

Bot Service
Отвечает за взаимодействие с пользователями через Telegram Bot API:

Регистрация и авторизация пользователей
Обработка команд (/track, /untrack, /list и др.)
Управление подписками через взаимодействие со Scrapper Service
Отправка уведомлений пользователям
Хранение данных о пользователях и их настройках


Scrapper Service
Осуществляет мониторинг контента:

Периодическая проверка отслеживаемых URL на наличие изменений
Парсинг контента с различных источников (GitHub, Stack Overflow, Reddit и др.)
Определение изменений (diff detection)
Отправка уведомлений в Bot Service при обнаружении обновлений
Хранение информации о подписках и состоянии контента


Методы коммуникации:

REST API для синхронной коммуникации
Apache Kafka для асинхронной обработки


AI Agent Service
Обрабатывает контент перед отправкой уведомлений:

Суммаризация длинных обновлений
Фильтрация по стоп-словам и авторам
Приоритизация обновлений
Группировка связанных обновлений
Работает как промежуточное звено между Scrapper и Bot

## Домашнее задание №1: Telegram API

В рамках первого задания реализован базовый каркас Bot Service. Настроена маршрутизация команд, Dependency Injection и структурное логирование.

Инструкция по запуску для проверки

1. Подготовка токена
Получите токен для бота у @BotFather в Telegram.

2. Настройка User Secrets
В соответствии с требованиями безопасности, токен не хранится в коде или appsettings.json. Для локального запуска используются User Secrets.

Откройте терминал в папке проекта LinkTracker.Bot и выполните команды:

dotnet user-secrets init
dotnet user-secrets set "BotOptions:BotToken" "ВАШ_ТОКЕН_СЮДА"

3. Запуск бота
Запустите проект из вашей IDE (Rider / Visual Studio) или выполните команду в корне решения:
dotnet run --project src/LinkTracker.Bot/LinkTracker.Bot.csproj
Для запуска тестов используйте Test Runner вашей IDE или команду:
dotnet test

## Домашнее задание №2:HTTP и планировщик задач

Реализован микросервис Scrapper для фонового отслеживания обновлений (через Quartz) и настроено синхронное HTTP-взаимодействие между ним и Telegram-ботом.
Параметры планировщика задаются в `src/LinkTracker.Scrapper/appsettings.json` в секции `Scheduler`:
`Interval` (интервал запуска) и `BatchSize` (размер пачки ссылок, допустимый диапазон `50..500`).

1. Настройка токена GitHub
Откройте терминал в папке проекта LinkTracker.Scrapper и выполните:
dotnet user-secrets init
dotnet user-secrets set "GithubOptions:Token" "ВАШ_GITHUB_ТОКЕН"

2. Запуск приложения
Поскольку теперь проект состоит из двух микросервисов, их нужно запускать параллельно. В вашей IDE запустите оба проекта параллельно, либо запустите в двух разных терминалах:

Терминал 1:
dotnet run --project src/LinkTracker.Bot/LinkTracker.Bot.csproj

Терминал 2:
dotnet run --project src/LinkTracker.Scrapper/LinkTracker.Scrapper.csproj

## Домашнее задание №3: База данных

Реализовано хранение данных в PostgreSQL с двумя провайдерами: raw SQL (Dapper) и ORM (Entity Framework Core).

### Структура базы данных

- tg_chats — пользователи (chat_id)
- links — отслеживаемые ссылки
- subscriptions — связь пользователей с ссылками
- tag — теги пользователей
- subscription_tags — связь подписок с тегами

### Запуск с базой данных

1. Создайте файл `.env` в корне проекта:

DB_USER=postgres
DB_PASSWORD=your_password


2. Запустите PostgreSQL и миграции:

docker compose up -d


3. Настройте connection string через User Secrets:

cd src/LinkTracker.Scrapper
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=scrapper;Username=postgres;Password=your_password"

4. Выберите способ работы с БД:

dotnet user-secrets set "access-type" "ORM" или "SQL"


5. Запустите приложение:

dotnet run --project src/LinkTracker.Scrapper/LinkTracker.Scrapper.csproj


Запуск тестов

Тесты используют Testcontainers и автоматически поднимают PostgreSQL в Docker:
dotnet test

### Kafka

По умолчанию Scrapper отправляет уведомления через Kafka ('NotificationType=Kafka').
Для локального запуска инфраструктуры:
docker compose up -d

Compose поднимает PostgreSQL, Liquibase migrations, Kafka cluster из 3 брокеров, Kafka UI, Schema Registry и создаёт топики:
link.raw-updates (Scrapper -> AI Agent)
link.raw-updates-dlq (AI Agent Dead Letter Queue)
link.processed-updates (AI Agent -> Bot)
link.processed-updates-dlq (Bot Dead Letter Queue)
Топики созданы с partitions=3 и replication-factor=3, чтобы распределять нагрузку между брокерами и сохранять доступность сообщений при падении одного брокера.

### Нагрузочное тестирование

Smoke run:
.\scripts\run-load-tests.ps1 -Seed -K6Runner docker -RampUp 5s -StageDuration 30s -WarmupDuration 5s -Vus 2

Full run:
.\scripts\run-load-tests.ps1 -Seed -K6Runner docker

Отчет о результатах: docs/load-testing-report.md.

## Домашнее задание №8: AI Agent Service

Для ДЗ 8 используется следующая архитектура:

```text
Scrapper -> link.raw-updates -> AI Agent -> link.processed-updates -> Bot -> Telegram
```

Топики:

- `link.raw-updates` - сырые обновления от Scrapper в AI Agent;
- `link.raw-updates-dlq` - DLQ для ошибок чтения/валидации raw-сообщений;
- `link.processed-updates` - обработанные обновления от AI Agent в Bot;
- `link.processed-updates-dlq` - DLQ для ошибок обработки processed-сообщений в Bot.

Ключ Gemini соответствует полю `SummarizationOptions.ApiKey`. Не храните реальный ключ в `appsettings.json`; для локального запуска используйте user-secrets или переменную окружения. В `src/LinkTracker.AiAgent/appsettings.json` оставлен только пустой плейсхолдер:

```json
"ApiKey": ""
```

Для добавления ключа в user-secrets:

```powershell
cd src/LinkTracker.AiAgent
dotnet user-secrets init
dotnet user-secrets set "AiAgent:Summarization:ApiKey" "ВАШ_GEMINI_API_KEY"
```
Либо можно использовать переменную окружения:

```powershell
$env:GEMINI_API_KEY="ВАШ_GEMINI_API_KEY"
```

Для ДЗ-8 в Scrapper должен быть включен режим:

```json
"NotificationType": "Kafka"
```

### Домашнее задание №9: AI Agent Service. Приоритизация, группировка и публикация

Правила приоритета:

- если описание содержит любое слово из `HighKeywords`, событие получает `HIGH`;
- если high-слов нет, но есть слово из `LowKeywords`, событие получает `LOW`;
- если совпадений нет, событие получает `MEDIUM`.

Группировка выполняется по одному `tgChatId` внутри окна `WindowMs`. Если для чата за окно пришло несколько обновлений, AI Agent публикует одно сообщение с нумерованным списком и максимальным приоритетом среди входящих обновлений. Если обновление одиночное, оно отправляется без группировки и сохраняет исходный список `tgChatIds`.

В режиме `Kafka` Scrapper сразу отправляет обновления в `link.raw-updates`, поэтому AI Agent всегда выполняет фильтрацию и суммаризацию перед отправкой в Bot.

Режим `Fallback` оставлен для совместимости с 7 ДЗ: Scrapper сначала пробует отправить уведомление напрямую в Bot по HTTP, а Kafka используется только если HTTP-транспорт недоступен. Для ДЗ-8 такой режим нежелателен, потому что успешная HTTP-отправка обходит AI Agent.
