# ExpenseTracker API

Навчальний REST API для спільного обліку витрат у групах. Проєкт створений за мотивами предметної області Splitwise, але має власні назви сутностей, DTO та сервісів.

## Можливості

- Реєстрація користувачів і вхід за допомогою JWT.
- Створення груп та додавання учасників за email.
- Додавання спільних витрат із рівним розподілом або індивідуальними частками.
- Перегляд витрат і поточних боргів між учасниками.
- Фіксація платежів для погашення боргів.
- Перевірка доступу до групи, валідація сум і обмежень.
- NUnit-тести алгоритму розрахунку балансів.

## Архітектура

- `ExpenseTracker.Domain` — доменні сутності.
- `ExpenseTracker.Application` — контракти, DTO, сервіси та розрахунок балансів.
- `ExpenseTracker.Infrastructure` — Entity Framework Core, SQLite та ASP.NET Core Identity.
- `ExpenseTracker.Api` — HTTP-контролери, JWT-автентифікація та конфігурація застосунку.
- `ExpenseTracker.Tests` — модульні тести.

## Вимоги

- .NET SDK 9.0
- Visual Studio 2026 / Rider або CLI

## Запуск

З кореневої папки рішення:

```bash
dotnet restore
dotnet build
dotnet test
dotnet run --project src/ExpenseTracker.Api
```

У середовищі Development доступний Swagger. API за замовчуванням створює SQLite-файл `expense-tracker.db`.

## Основні маршрути

| Метод | Маршрут | Призначення |
|---|---|---|
| POST | `/api/auth/register` | Створення облікового запису |
| POST | `/api/auth/login` | Вхід і отримання JWT |
| POST | `/api/groups` | Створення групи |
| GET | `/api/groups` | Перелік груп користувача |
| GET | `/api/groups/{id}` | Перегляд групи |
| POST | `/api/groups/{id}/members` | Додавання учасника за email |
| POST | `/api/groups/{id}/expenses` | Додавання витрати |
| GET | `/api/groups/{id}/expenses` | Перегляд витрат |
| GET | `/api/groups/{id}/balances` | Розрахунок боргів |
| POST | `/api/groups/{id}/payments` | Реєстрація погашення боргу |

Для захищених маршрутів передавайте заголовок `Authorization: Bearer <token>`.

## Приклади JSON

Реєстрація:

```json
{ "email": "alex@example.com", "password": "Password123", "displayName": "Alex" }
```

Створення групи:

```json
{ "name": "Подорож до Львова", "memberEmails": ["sam@example.com"] }
```

Витрата з рівним розподілом (якщо `exactShares` не передано):

```json
{ "description": "Вечеря", "amount": 1200.00, "paidByUserId": "USER_ID", "exactShares": null }
```

Витрата з точними частками:

```json
{ "description": "Проживання", "amount": 1500.00, "paidByUserId": "USER_ID", "exactShares": { "USER_ID_1": 900.00, "USER_ID_2": 600.00 } }
```

Погашення:

```json
{ "fromUserId": "DEBTOR_ID", "toUserId": "CREDITOR_ID", "amount": 300.00, "note": "Переказ" }
```

## Налаштування безпеки

Ключ JWT у `appsettings.json` є демонстраційним. Перед реальним використанням замініть його секретом із User Secrets або змінних середовища. Не публікуйте секрети в репозиторії.

> Примітка: це навчальна реалізація. Перед використанням у production слід додати міграції EF Core, rate limiting, журналювання аудиту, перевірки ролей/прав на операції та інтеграційні тести API.


## Сумісність із Visual Studio 2022 17.14
Ця копія архіву налаштована на .NET 9 (net9.0) та пакети EF Core / Identity 9.0.11,
щоб її можна було відкривати у Visual Studio 2022 17.14. Потрібно встановити .NET 9 SDK.
