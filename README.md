# Оценка залогов — ЧСП «Актив Бонк»

Бэкенд системы автоматизации оценки залогов (автомобилей) по документам
«Схема проекта», «Схема проекта по оценкам» и «Схема проекта, часть 2».

**Стек:** .NET 10, ASP.NET Core Web API, EF Core 10 + PostgreSQL, Clean Architecture.

---

## Структура (Clean Architecture)

```
src/
├── CollateralValuation.Domain           ← ядро, без зависимостей
│   ├── Entities/        CollateralCase (осмотр), VehicleValuation (оценка), ValuationAnalog,
│   │                    Branch, User, справочники, Reminder, AuditEntry
│   ├── Enums/           роли, категории ТС I–VI, страны, статусы, виды файлов, документы …
│   └── Services/        ValuationCalculator   — формулы Excel-образца (строки 15–33)
│                        CoefficientResolver   — таблица Замимаи №5 + правила ручного коэффициента
│                        AdjustmentSuggester   — типовые корректировки по методике
│                        NumberToWords         — суммы прописью (рус. / тоҷ.)
├── CollateralValuation.Application      ← сценарии (use cases), зависит только от Domain
│   ├── Abstractions/    интерфейсы репозиториев, файлов, НБТ, Colvir, генератора документов
│   ├── Dtos/            запросы/ответы API
│   └── Services/        CollateralCaseService, ValuationService, DocumentService,
│                        ReferenceService, MonitoringService, Auth/User/Branch, Audit
├── CollateralValuation.Infrastructure   ← реализация интерфейсов
│   ├── Persistence/     AppDbContext, конфигурации EF, репозитории
│   ├── Services/        файловое хранилище, курс nbt.tj, клиент Colvir (Mock / Http), хеширование паролей
│   ├── Documents/       генерация .docx и .xlsx без сторонних библиотек
│   └── Seed/            справочники (коэффициенты, марки, корректировки) + демо-пользователи
└── CollateralValuation.Web              ← ASP.NET Core API: контроллеры, авторизация, Swagger, ошибки
```

Зависимости идут только внутрь: `Web → Infrastructure → Application → Domain`.

---

## Запуск

### Вариант 1 — Docker (проще всего)

```bash
docker compose up --build
```

API: http://localhost:5080/swagger

### Вариант 2 — локально

1. PostgreSQL (локально или `docker compose up db`).
2. Строка подключения — `src/CollateralValuation.Web/appsettings.json` → `ConnectionStrings:Default`.
3. Запуск:

```bash
dotnet restore
dotnet run --project src/CollateralValuation.Web
```

Swagger: http://localhost:5080/swagger

При первом старте схема БД создаётся автоматически (`EnsureCreated`), справочники заполняются.
Для продакшена лучше перейти на миграции:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add Initial -p src/CollateralValuation.Infrastructure -s src/CollateralValuation.Web -o Persistence/Migrations
```

Если миграции есть — при старте выполняется `Migrate()` вместо `EnsureCreated()`.

### Демо-пользователи (только Development, `Seed:DemoData = true`)

| Логин | Пароль | Роль |
|---|---|---|
| admin | Admin123! | Администратор |
| expert | Expert123! | Кредитный эксперт |
| appraiser | Appraiser123! | МБГ (оценщик) |
| head | Head123! | Руководитель кредитного подразделения |
| risk | Risk1234! | Риск-менеджер |

В продакшене создаётся только `admin / Admin123!` — **смените пароль сразу**.

---

## Авторизация

`POST /api/auth/login` `{ "login": "expert", "password": "Expert123!" }` →
`{ tokenType, accessToken, expiresIn, refreshToken }`.

Дальше заголовок `Authorization: Bearer <accessToken>`.
Обновление: `POST /api/auth/refresh` `{ "refreshToken": "..." }`. Текущий пользователь: `GET /api/auth/me`.

Используются встроенные bearer-токены ASP.NET Core (без внешних пакетов). Если запускаете
несколько экземпляров API — настройте общее хранилище ключей Data Protection.

Перечисления в JSON передаются строками (`"PassengerCar"`, `"Appraiser"` …).
Русские названия для выпадающих списков: `GET /api/references/enums`.

---

## Процесс (кто что делает)

```
Кредитный эксперт                МБГ (оценщик)                         Руководитель
─────────────────                ─────────────                         ────────────
POST /api/cases                  POST /api/valuations
PUT  /cases/{id}/vehicle         PUT  /valuations/{id}/usd-rate  (или POST …/usd-rate/fetch — nbt.tj)
POST /cases/{id}/files ×13       PUT  /valuations/{id}/analogs
POST /cases/{id}/complete-       GET  /valuations/{id}/adjustments/suggestions
     inspection                  PUT  /valuations/{id}/analogs/{aid}/adjustments
                                 POST /valuations/{id}/files  (фото аналогов, скриншоты, курс НБТ)
                                 PUT  /valuations/{id}/stop-factors
                                 GET/PUT /valuations/{id}/coefficient
                                 POST /valuations/{id}/calculate
                                 POST /valuations/{id}/submit  ───────►  POST /valuations/{id}/approve
                                                                          (или /return с комментарием)
Залогодатель подписывает акт → POST /valuations/{id}/pledgor-consent
POST /valuations/{id}/send-to-colvir   → залоговая стоимость уходит в Colvir, ставится срок переоценки
```

Документы (после расчёта):

* `GET /api/valuations/{id}/documents/act` — «Санади муайянкунии арзиши гарав» (Замимаи №1), .docx
* `GET /api/valuations/{id}/documents/calculation-sheet` — расчётный лист .xlsx: та же раскладка и **живые формулы**, что в образце
  (`=C14/$B$1`, `=C14*(1+C16)`, `=ROUND(AVERAGE(C29:E29),-2)` …), фото в строке 7, лист 2 — скриншоты аналогов и курса НБТ
* `GET /api/valuations/{id}/documents/committee-report` — отчёт для кредитного комитета, .docx

Все суммы продублированы прописью (п. 23): в акте и расчётном листе — на таджикском, в отчёте — на русском.

---

## 🆕 Автоматическое распознавание техпаспорта

Кнопка «Автоматическое распознавание» в форме авто (фронт) вызывает
`POST /api/cases/{id}/tech-passport/recognize` (multipart: `front`, `back`) — OCR (по умолчанию локальный Tesseract,
либо Google Cloud Vision — `Ocr:Provider`) читает
техпаспорт, бэкенд возвращает готовые значения для формы (`vehicle.*` — те же имена, что в `PUT /vehicle`),
предупреждения (несовпадение VIN, владелец ≠ залогодатель…) и список нераспознанных полей.
Данные авто сохраняет сам эксперт обычным `PUT /api/cases/{id}/vehicle` — распознавание ничего не пишет без него.

Настройка: по умолчанию ничего не нужно — модели Tesseract (rus, tgk, eng) лежат в `src/CollateralValuation.Web/tessdata`
(на Windows нужен Visual C++ Redistributable x64). Для Google: `"Ocr": { "Provider": "Google" }` + `GoogleVision:CredentialsPath`.

| Слой | Файл |
|---|---|
| Контракт OCR | `Application/Abstractions/TechPassportOcr.cs` |
| DTO | `Application/Dtos/TechPassportDtos.cs` |
| Разбор полей (без зависимостей) | `Application/Services/TechPassport/TechPassportParser.cs` |
| Сценарии | `Application/Services/TechPassport/TechPassportService.cs` |
| Tesseract (локально) | `Infrastructure/Ocr/TesseractTechPassportOcr.cs` |
| Google Vision | `Infrastructure/Ocr/GoogleVisionTechPassportOcr.cs` |
| Подготовка фото / PDF, сборка строк | `Infrastructure/Ocr/OcrImageTools.cs`, `OcrRowBuilder.cs` |
| API | `Web/Controllers/TechPassportController.cs` |

**Полный справочник всех эндпоинтов — [`docs/API.md`](docs/API.md).**

---

## Как реализованы требования

| Требование | Где |
|---|---|
| Подразделение, директор, кред. эксперт, залогодатель, фото паспорта / селфи | `CollateralCase`, `Branch`, `User`, `AttachmentKind` |
| Движимые залоги: все поля авто, фото (7 ракурсов + техпаспорт), видео | `VehicleInfo`, `CollateralCase.RequiredVehicleFiles` |
| Недвижимые: квартира / хавли / объект, тех. состояние, правоустанавливающие документы (12 видов) | `RealEstateInfo`, `TitleDocumentType` |
| Осмотр нельзя завершить без всех данных и файлов | `CollateralCase.CompleteInspection()` |
| Курс НБТ вручную или с nbt.tj, USD-эквивалент | `NbtExchangeRateProvider`, `ValuationCalculator` |
| Аналоги с somon.tj (2–6, рекомендуется 3) + фото и скриншоты | `ValuationAnalog`, `ValuationService.SetAnalogsAsync` |
| 7 корректировок, мультипликативно, в порядке строк 16–28 | `Adjustments.InOrder()`, `ValuationCalculator` |
| Типовые значения корректировок (−5% торг, год −5/−10, повреждения −3/−5/−7, пробег ±3) | `AdjustmentSuggester`, `ValuationSettings` |
| Справедливая = ОКРУГЛ(среднее; −2), округление настраивается | `ValuationCalculator.RoundToStep` |
| Коэффициент по таблице Замимаи №5; X / старше таблицы → ≤ 0,3; ручной 0,6–0,8 для легковых с обоснованием и факторами Замимаи №4 | `CoefficientResolver`, `DataSeeder.CoefficientTable` |
| Залоговая = справедливая × коэффициент; пересчёт в USD | `ValuationCalculator` |
| Стоп-факторы блокируют оценку (VIN ≠ техпаспорт и отсутствие VIN/номера — автоматически) | `StopFactors.Evaluate` |
| Согласование не менее чем 2 сотрудниками | `VehicleValuation.Approve` (согласующий ≠ оценщик) |
| Подпись залогодателя перед передачей | `ConfirmPledgorConsent` |
| Мониторинг: 12 мес. / 3 мес. для проблемных, напоминания | `CollateralCase.RegisterPledgedValue`, `MonitoringBackgroundService` |
| Роли и права | атрибуты `[Authorize(Roles=…)]` + проверки в сервисах |
| Справочники (коэффициенты, марки → страна, корректировки, настройки) | `/api/references/*`, правит администратор |
| Аудит всех действий | `AuditEntry`, `GET /api/audit` |

---

## Что нужно уточнить у бизнеса

1. **Корректировка на условия продажи.** В «Схеме проекта» диапазон −1…−3%, в «Части 2» — всегда −5%, в образце Excel — −10%.
   Сейчас: по умолчанию −5%, допустимо от −10% до 0%. Меняется в `PUT /api/references/adjustment-rules/SaleConditions`.
2. **Залоговый коэффициент.** В «Части 2» формула `=B30*0,8`, в «Схеме проекта» — таблица Замимаи №5 (макс. 0,7) и ручной 0,6–0,8.
   Реализовано по таблице + ручная корректировка с обоснованием.
3. **Знак корректировок на год и пробег** взят буквально из «Части 2»: год — всегда минус («не важно больше или меньше»),
   пробег залога меньше → аналогу −3%. Порог «большой разницы» в пробеге — 20 000 км (настройка `MileageThreshold`).
4. **Шаблон «санад.docx»** не был приложен — акт формируется по структуре, описанной в требованиях.
   Пришлите шаблон, подгоню вёрстку и формулировки на таджикском.
6. Модуль оценивает только автомобили (как в границах проекта). Недвижимость регистрируется в осмотре, но её оценка — отдельный модуль.

---

## Настройки (`appsettings.json`)

| Ключ | Назначение |
|---|---|
| `ConnectionStrings:Default` | PostgreSQL |
| `FileStorage:RootPath` | папка для фото/видео/сканов |
| `Nbt:UrlTemplate` | адрес XML-курсов НБТ (`{0}` — дата yyyy-MM-dd) |
| `Auth:AccessTokenMinutes`, `Auth:RefreshTokenDays` | время жизни токенов |
| `Seed:DemoData` | создавать демо-пользователей и филиалы |
| `Cors:Origins` | адреса фронтенда (по умолчанию Vite :5173) |
