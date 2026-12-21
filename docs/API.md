# API «Оценка залогов» — справочник эндпоинтов

Базовый адрес (локально): `http://localhost:5080`  ·  Swagger: `http://localhost:5080/swagger`

## Содержание

1. [Общие правила](#1-общие-правила)
2. [Авторизация — `/api/auth`](#2-авторизация--apiauth)
3. [Сотрудники и подразделения — `/api/users`, `/api/branches`](#3-сотрудники-и-подразделения)
4. [Справочники — `/api/references`](#4-справочники--apireferences)
5. [Залоговые дела (осмотр) — `/api/cases`](#5-залоговые-дела-осмотр--apicases)
6. [🆕 Распознавание техпаспорта — `/api/.../tech-passport`](#6--распознавание-техпаспорта)
7. [Оценки — `/api/valuations`](#7-оценки--apivaluations)
8. [Файлы, мониторинг, аудит](#8-файлы-мониторинг-аудит)
9. [Сквозной сценарий от начала до конца](#9-сквозной-сценарий)

---

## 1. Общие правила

**Заголовок авторизации** — во всех запросах, кроме входа и `/api/references/enums`:

```
Authorization: Bearer <accessToken>
```

**Роли** (`role` в токене):

| Роль | Кто это | Что делает |
|---|---|---|
| `CreditExpert` | Кредитный эксперт | Создаёт дело, вносит данные залога, загружает фото, **распознаёт техпаспорт** |
| `Appraiser` | МБГ (оценщик) | Аналоги, корректировки, коэффициент, расчёт |
| `Head` | Руководитель кред. подразделения | Согласует / возвращает оценку |
| `RiskManager` | Риск-менеджер | Просмотр, аудит, проблемные кредиты |
| `Admin` | Администратор | Справочники, пользователи |

**Перечисления** передаются строками: `"PassengerCar"`, `"Petrol"`. Русские названия для выпадающих списков — `GET /api/references/enums`.

**Ошибки** — в формате ProblemDetails:

```json
{ "status": 400, "title": "Ошибка валидации", "detail": "Ошибка валидации входных данных.",
  "errors": { "front": ["Файл больше 15 МБ."] } }
```

| Код | Когда |
|---|---|
| 400 | Ошибка валидации (`errors` — по полям) |
| 401 | Нет / просрочен токен |
| 403 | Не хватает роли или чужое дело |
| 404 | Не найдено |
| 422 | Нарушено бизнес-правило (например, дело уже не в черновике) |
| 502 | 🆕 Ошибка движка распознавания |
| 503 | 🆕 Распознавание не настроено (нет моделей Tesseract / ключа Google) |

---

## 2. Авторизация — `/api/auth`

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| POST | `/api/auth/login` | все | Вход |
| POST | `/api/auth/refresh` | все | Обновить токен |
| GET | `/api/auth/me` | любой вошедший | Текущий пользователь |

```http
POST /api/auth/login
{ "login": "expert", "password": "Expert123!" }
```
Ответ: `{ "tokenType": "Bearer", "accessToken": "...", "expiresIn": 3600, "refreshToken": "..." }`

```http
POST /api/auth/refresh
{ "refreshToken": "..." }
```

---

## 3. Сотрудники и подразделения

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/api/users?role=CreditExpert` | Admin, Head, Appraiser, RiskManager | Список сотрудников (фильтр по роли — необязательно) |
| POST | `/api/users` | Admin | Создать: `login, password, fullName, position?, phone?, email?, role, branchId?` |
| PUT | `/api/users/{id}` | Admin | Изменить: `fullName, position?, phone?, email?, role, branchId?, isActive` |
| PUT | `/api/users/{id}/password` | Admin | `{ "newPassword": "..." }` → 204 |
| GET | `/api/branches` | любой вошедший | Подразделения |
| POST | `/api/branches` | Admin | Создать: `code, name, city, district?, street?, directorFullName, directorPhone?, directorEmail?, isActive` |
| PUT | `/api/branches/{id}` | Admin | Изменить (те же поля) |

---

## 4. Справочники — `/api/references`

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/enums` | **без токена** | Все перечисления с русскими названиями |
| GET | `/coefficients` | все | Таблица коэффициентов (Замимаи №5); `coefficient: null` = «X» |
| PUT | `/coefficients/{id}` | Admin | `{ "coefficient": 0.6 }` |
| GET | `/brands` | все | Марки → страна производителя (используется и распознаванием техпаспорта) |
| POST | `/brands` | Admin | `{ "name": "Toyota", "countryGroup": "Japan", "country": "Япония" }` |
| PUT | `/brands/{id}` | Admin | То же тело |
| DELETE | `/brands/{id}` | Admin | 204 |
| GET | `/adjustment-rules` | все | Типовые корректировки (диапазоны, значения по умолчанию) |
| PUT | `/adjustment-rules/{type}` | Admin | `{ minPercent, maxPercent, defaultPercent?, hint? }` |
| GET | `/settings` | все | Параметры методики |
| PUT | `/settings` | Admin | Изменить параметры методики |

> Совет: чем полнее справочник марок, тем лучше распознавание — марка вернётся ровно в том написании, что в справочнике, и сразу подставится `countryGroup`.

---

## 5. Залоговые дела (осмотр) — `/api/cases`

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/api/cases` | все (эксперт видит только свои) | Поиск: `search, status, kind, branchId, creditExpertId, isProblemLoan, page, pageSize` |
| GET | `/api/cases/{id}` | все (эксперт — только свои) | Карточка дела |
| POST | `/api/cases` | CreditExpert, Admin | Создать дело |
| PUT | `/api/cases/{id}` | CreditExpert, Admin | Изменить подразделение / залогодателя |
| PUT | `/api/cases/{id}/vehicle` | CreditExpert, Admin | **Сохранить данные авто** |
| PUT | `/api/cases/{id}/real-estate` | CreditExpert, Admin | Данные недвижимости |
| POST | `/api/cases/{id}/files` | CreditExpert, Admin | Загрузить файл (multipart: `file, kind, titleDocumentType?`) |
| DELETE | `/api/cases/{id}/files/{fileId}` | CreditExpert, Admin | Удалить файл |
| POST | `/api/cases/{id}/complete-inspection` | CreditExpert, Admin | Завершить осмотр (проверяет, что всё заполнено) |
| POST | `/api/cases/{id}/reopen` | Appraiser, Head, Admin | Вернуть осмотр эксперту |
| POST | `/api/cases/{id}/reject` | Appraiser, Head | `{ "reason": "..." }` |
| PUT | `/api/cases/{id}/problem-loan` | Appraiser, Head, RiskManager | `{ "isProblemLoan": true }` (переоценка раз в 3 мес.) |

**Создать дело**
```http
POST /api/cases
{ "branchId": "…", "kind": "Movable", "pledgor": { "fullName": "Рахимов Алишер", "phone": "+992900000000" }, "creditExpertId": null }
```
`kind`: `Movable` (авто) / `Immovable` (недвижимость). `creditExpertId` нужен, только если дело создаёт не эксперт.

**Сохранить данные авто** — тело `VehicleDto`:
```json
{
  "category": "PassengerCar", "brand": "Toyota", "model": "CAMRY", "year": 2015,
  "fuelType": "Petrol", "mileage": 120000, "mileageUnit": "Kilometers", "engineVolumeCc": 2494,
  "vin": "JTDBE32K020123456", "plateNumber": "1234AB01", "color": "Белый",
  "techPassportNumber": "AB 1234567", "techPassportVin": "JTDBE32K020123456", "bodyType": "Седан",
  "countryGroup": null, "condition": "Average", "damageLevel": "None", "latitude": null, "longitude": null
}
```
`countryGroup: null` — берётся из справочника марок. `techPassportVin` ≠ `vin` → стоп-фактор при расчёте.

**Виды файлов (`kind`)** для авто, обязательные для завершения осмотра: `PassportFront`, `PassportBack`, `SelfieWithPassport`, `TechPassportFront`, `TechPassportBack`, `VehicleFront`, `VehicleBack`, `VehicleLeft`, `VehicleRight`, `VehicleVin`, `VehicleOdometer`, `VehicleInterior`, `VehicleVideo`.

---

## 6. 🆕 Распознавание техпаспорта

### Как это работает

```
 Эксперт в форме «Данные авто»
        │  нажимает «Автоматическое распознавание», выбирает фото техпаспорта
        ▼
 POST /api/cases/{id}/tech-passport/recognize   (multipart: front, back)
        │  1) OCR распознаёт текст (Tesseract локально или Google Vision; фото или PDF)
        │  2) парсер находит поля: госномер, VIN, марка, модель, год, цвет, объём, топливо…
        │  3) сверка с делом: VIN, госномер, владелец ↔ залогодатель
        │  4) файлы сохраняются в дело как TechPassportFront / TechPassportBack
        ▼
 Ответ: vehicle (готовые значения для формы) + warnings + notRecognized
        │
        ▼
 Фронт подставляет непустые значения в форму → эксперт проверяет, дописывает пробег, состояние…
        │
        ▼
 PUT /api/cases/{id}/vehicle   ← сохраняет как обычно
```

**Важно:** распознавание **ничего не записывает в данные авто** — оно только возвращает подсказку. Сохраняет эксперт своей кнопкой «Сохранить» через обычный `PUT /vehicle`. Если эксперт не хочет пользоваться кнопкой — всё работает по-старому, вручную.

### Эндпоинты

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/api/tech-passport/status` | любой вошедший | Включено ли распознавание (показывать ли кнопку) |
| POST | `/api/cases/{id}/tech-passport/recognize` | CreditExpert, Admin | **Основной.** Загрузить фото в дело и распознать |
| POST | `/api/cases/{id}/tech-passport/recognize-uploaded` | CreditExpert, Appraiser, Head, Admin | Распознать фото, которые уже лежат в деле |
| POST | `/api/tech-passport/recognize` | CreditExpert, Appraiser, Admin | Распознать без дела (ничего не сохраняется) |

#### `GET /api/tech-passport/status`
```json
{
  "enabled": true,
  "provider": "Tesseract OCR (локально)",
  "supportedContentTypes": ["image/jpeg","image/png","image/webp","image/bmp","image/tiff","image/gif","application/pdf"],
  "maxFileSizeBytes": 15728640
}
```
`enabled: false` → движок не настроен (нет папки tessdata или ключа Google), кнопку на фронте лучше скрыть.

#### `POST /api/cases/{id}/tech-passport/recognize` — основной

`multipart/form-data`:

| Поле | Тип | Обязательно | Описание |
|---|---|---|---|
| `front` | файл | да | Лицевая сторона (JPEG/PNG/WEBP/BMP/TIFF или PDF, до 15 МБ) |
| `back` | файл | нет | Оборотная сторона — повышает полноту |
| `saveFiles` | bool | нет, по умолчанию `true` | Сохранить файлы в дело как `TechPassportFront`/`TechPassportBack` (заменяют прежние). Тогда второй раз загружать техпаспорт через `/files` не нужно |

Условия: дело — движимый залог (`Movable`); при `saveFiles=true` дело в статусе «Черновик»; эксперт — только своё дело.
Если Google недоступен — файлы в деле **не меняются** (сначала OCR, потом сохранение).

Пример (curl):
```bash
curl -X POST "http://localhost:5080/api/cases/$CASE_ID/tech-passport/recognize" \
  -H "Authorization: Bearer $TOKEN" \
  -F "front=@techpassport_front.jpg" \
  -F "back=@techpassport_back.jpg" \
  -F "saveFiles=true"
```

Пример (фронт, fetch):
```js
const fd = new FormData();
fd.append('front', frontFile);
if (backFile) fd.append('back', backFile);
fd.append('saveFiles', 'true');

const res = await fetch(`/api/cases/${caseId}/tech-passport/recognize`, {
  method: 'POST', headers: { Authorization: `Bearer ${token}` }, body: fd
});
const data = await res.json();

// Подставляем только распознанные значения, остальное в форме не трогаем
for (const [key, value] of Object.entries(data.vehicle)) {
  if (value !== null) form[key] = value;
}
showWarnings(data.warnings);          // показать эксперту
highlight(data.notRecognized);        // подсветить поля, которые надо заполнить руками
```

**Ответ `200 OK`** — `TechPassportRecognitionDto`:
```json
{
  "success": true,
  "vehicle": {
    "category": "PassengerCar",
    "brand": "Toyota",
    "model": "CAMRY",
    "year": 2015,
    "fuelType": "Petrol",
    "engineVolumeCc": 2494,
    "vin": "JTDBE32K020123456",
    "plateNumber": "1234AB01",
    "color": "Белый",
    "techPassportNumber": "AB 1234567",
    "techPassportVin": "JTDBE32K020123456",
    "bodyType": "Седан",
    "countryGroup": "Japan"
  },
  "fields": [
    { "field": "PlateNumber", "value": "1234AB01", "confidence": "High", "source": "Рақами қайд / Рег. знак 1234 АВ 01" },
    { "field": "Vin", "value": "JTDBE32K020123456", "confidence": "High", "source": "VIN JTDBE32K020123456" },
    { "field": "Brand", "value": "Toyota", "confidence": "High", "source": "Тамға, модел / Марка, модель TOYOTA CAMRY" },
    { "field": "Model", "value": "CAMRY", "confidence": "Medium", "source": "Тамға, модел / Марка, модель TOYOTA CAMRY" },
    { "field": "Year", "value": "2015", "confidence": "High", "source": "Соли истеҳсол / Год выпуска 2015 …" }
  ],
  "ownerFullName": "Раҳимов Алишер Каримович",
  "engineNumber": "2AR1234567",
  "chassisNumber": null,
  "bodyNumber": null,
  "notRecognized": [],
  "warnings": [
    "Поле VIN заполнено из техпаспорта — обязательно сверьте его с табличкой VIN на автомобиле."
  ],
  "savedFiles": [
    { "id": "…", "kind": "TechPassportFront", "fileName": "techpassport_front.jpg", "contentType": "image/jpeg", "size": 812345, "uploadedAt": "…" },
    { "id": "…", "kind": "TechPassportBack", "fileName": "techpassport_back.jpg", "contentType": "image/jpeg", "size": 790012, "uploadedAt": "…" }
  ],
  "rawText": "ҶУМҲУРИИ ТОҶИКИСТОН\nШАҲОДАТНОМА …"
}
```

Поля ответа:

| Поле | Что это | Как использовать на фронте |
|---|---|---|
| `success` | Найдено хотя бы одно поле формы | `false` → показать «Не удалось распознать, заполните вручную» |
| `vehicle` | Значения с теми же именами, что в `PUT /vehicle` | Подставить **непустые** в форму |
| `vehicle.vin` | VIN из осмотра, если он уже был; иначе — из техпаспорта | — |
| `vehicle.techPassportVin` | VIN строго из техпаспорта | Сравнивается с `vin` для стоп-фактора |
| `vehicle.countryGroup` | Из справочника марок | `null` → эксперт выбирает страну вручную |
| `fields[]` | Каждое найденное поле: значение, `confidence`, исходная строка | Подсветка: `High` — зелёным, `Medium` — жёлтым, `Low` — красным |
| `notRecognized[]` | Имена полей формы, которые не нашлись (`"model"`, `"color"`…) | Подсветить «заполните вручную» |
| `warnings[]` | Человекочитаемые предупреждения | Показать списком |
| `ownerFullName` | Владелец по техпаспорту | Для сверки с залогодателем (в форму авто не идёт) |
| `engineNumber`, `chassisNumber`, `bodyNumber` | Номера агрегатов | Справочно (в форме их нет) |
| `savedFiles[]` | Файлы, сохранённые в дело | Обновить список фото |
| `rawText` | Весь распознанный текст | Для отладки / «показать исходный текст» |

**Уверенность (`confidence`)**:
* `High` — найдено рядом с подписью поля («Год выпуска 2015») и прошло проверку формата;
* `Medium` — найдено по шаблону без подписи (VIN из 17 символов, номер вида `1234AB01`) или из общего текста;
* `Low` — догадка (марки нет в списке, ключевое слово без подписи) — обязательно проверить.

**Какие предупреждения бывают**:
* VIN в техпаспорте не совпадает с VIN в осмотре — это **стоп-фактор**;
* поле VIN заполнено из техпаспорта — сверьте с табличкой на кузове;
* вместо VIN найден номер рамы (японские авто, `GSU35-0123456`);
* госномер отличается от указанного в осмотре;
* владелец по техпаспорту может не совпадать с залогодателем;
* марки нет в справочнике — выберите `countryGroup` вручную;
* текст не распознан / основные поля не найдены — переснимите фото;
* поле распознано с низкой уверенностью.

**Ошибки**:

| Код | Пример `detail` |
|---|---|
| 400 | `front`: «Прикрепите файл.», «Файл больше 15 МБ.», «Формат HEIC не поддерживается…», «Не удалось открыть PDF…» |
| 403 | Не та роль / дело другого эксперта |
| 404 | Дело не найдено |
| 422 | «Распознавание техпаспорта доступно только для движимого залога», «Данные осмотра можно менять только в статусе «Черновик»» |
| 502 | «Google Vision: нет доступа — проверьте ключ…», «превышена квота», «не ответил вовремя» |
| 503 | «Автоматическое распознавание не настроено…», «Не найдены библиотеки Tesseract…» |

#### `POST /api/cases/{id}/tech-passport/recognize-uploaded`
Без тела. Берёт последние загруженные в дело `TechPassportFront` (обязательно) и `TechPassportBack` (если есть). Ответ — тот же `TechPassportRecognitionDto` (`savedFiles` пустой). Удобно, если фото уже загружены через `POST /api/cases/{id}/files`, или оценщику — перепроверить.

#### `POST /api/tech-passport/recognize`
`multipart/form-data`: `front` (обязательно), `back`. Ничего не сохраняет и не сверяет с делом. Ответ — тот же DTO.

### Что распознаётся

| Поле формы | Подписи в документе (тадж. / рус.) | Нормализация |
|---|---|---|
| `plateNumber` | Рақами қайд, Рақами давлатӣ / Рег. знак, Госномер | Кириллица → латиница, без пробелов: `1234 АВ 01` → `1234AB01` |
| `vin`, `techPassportVin` | VIN, Рақами мушаххас / Идентификационный номер | 17 символов, `O→0`, `I→1`, `Q→0`; японский номер рамы тоже |
| `brand`, `model` | Тамға, Модел / Марка, Модель (вместе или отдельно) | Марка — по справочнику `/brands` + встроенный список (TOYOTA, ТОЙОТА, ВАЗ→Lada …) |
| `year` | Соли истеҳсол / Год выпуска | 1950…текущий+1 |
| `color` | Ранг / Цвет | Приводится к русскому: «Сафед» → «Белый» |
| `engineVolumeCc` | Ҳаҷми муҳаррик / Объём двигателя | `1 796`, `1796 см3`, `1.8 л` → 1800 |
| `fuelType` | Навъи сӯзишворӣ / Вид топлива | бензин, дизель, газ, бензин/газ, гибрид, электро |
| `category` | Навъи ВН, Тоифа / Тип ТС, Категория | легковой/сабукрав, грузовой/боркаш, автобус… или B/C/D |
| `bodyType` | Навъи бадан / Тип кузова | седан, хэтчбек, универсал, внедорожник… |
| `techPassportNumber` | Силсила / Серия | `AB 1234567` |

Не распознаются (их нет в техпаспорте) — эксперт заполняет сам: `mileage`, `mileageUnit`, `condition`, `damageLevel`, `latitude`, `longitude`.

### Настройка — движок распознавания

Движок выбирается в `appsettings.json`. Остальной код (разбор полей, эндпоинты, ответы фронту) от выбора не зависит.

```json
"Ocr": { "Provider": "Tesseract" }      // "Tesseract" — локально, бесплатно (по умолчанию) | "Google" — Google Cloud Vision
```

#### Tesseract (по умолчанию): локально и бесплатно
* Данные клиента **не покидают сервер**, интернет и оплата не нужны.
* Языковые модели `rus`, `tgk`, `eng`, `osd` (`*.traineddata`, ~21 МБ) уже лежат в `src/CollateralValuation.Web/tessdata` и при сборке копируются рядом с приложением.
* **Windows:** нужен **Microsoft Visual C++ Redistributable 2015–2022 (x64)**. На большинстве компьютеров он уже стоит; если при распознавании ошибка «Не найдены библиотеки Tesseract», установите его с сайта Microsoft.
* Первый запрос после запуска медленнее (≈ 1–3 с — загрузка моделей), дальше ≈ 2–6 с на сторону. Если фото повернуто на 90°/180°, движок сам пробует повороты (до ×4 времени).

```json
"Tesseract": {
  "TessDataPath": "tessdata",        // папка с моделями (относительно папки приложения или абсолютный путь)
  "Languages": "rus+tgk+eng",
  "MaxParallel": 2,                  // одновременных распознаваний (каждое ≈ 100–200 МБ памяти)
  "AutoRotate": true,                // пробовать повороты 90/180/270°, если полей почти не нашлось
  "TargetLongSide": 3000,            // размер изображения перед OCR, px
  "MinWordConfidence": 20            // отбрасывать слова с уверенностью ниже порога (0–100)
}
```

Что делается с фото перед распознаванием: поворот по EXIF → оттенки серого → приведение размера → контраст и резкость. Наклон фото учитывается при сборке строк (по базовой линии текста), поэтому подпись поля и значение попадают в одну строку.

**Linux / Docker.** NuGet-пакет `Tesseract` содержит библиотеки только для Windows. В Linux-образ нужно поставить системные (`apt-get install libtesseract5 liblept5`) и сделать ссылки в папку `x64` рядом с приложением: `libtesseract.so.5 → x64/libtesseract50.so`, `liblept.so.5 → x64/libleptonica-1.82.0.so`. Имена пакетов зависят от версии Debian/Ubuntu в образе.

#### Google Cloud Vision (точнее на плохих фото, платно сверх 1000 единиц в месяц)
`"Ocr": { "Provider": "Google" }` и путь к JSON-ключу сервисного аккаунта; в проекте Google Cloud должны быть включены Cloud Vision API и оплата (Billing).

```json
"GoogleVision": {
  "CredentialsPath": "C:/secrets/google-vision.json",
  "LanguageHints": [ "tg", "ru", "en" ],
  "CorrectClockSkew": true,          // подписывать токен по времени Google (если часы сервера сбиты)
  "PdfMaxPages": 2,
  "MaxImageSide": 3500,
  "TimeoutSeconds": 30
}
```
⚠️ При Google персональные данные из техпаспорта уходят на серверы Google — согласуйте с ИБ / комплаенсом.

### Советы по съёмке (передайте экспертам)
* техпаспорт целиком в кадре, без пальцев на тексте;
* без бликов от ламинации — снимать под небольшим углом к свету;
* лучше две стороны: на обороте часто объём, топливо, номера агрегатов.

---

## 7. Оценки — `/api/valuations`

Порядок работы оценщика: создать → курс НБТ → аналоги → корректировки → стоп-факторы → коэффициент → расчёт → на согласование.

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/api/valuations` | Appraiser, Head, RiskManager, Admin | Поиск: `status, appraiserId, branchId, from, to, page, pageSize` |
| GET | `/api/valuations/{id}` | все | Оценка целиком |
| POST | `/api/valuations` | Appraiser | `{ "caseId": "…", "valuationDate": "2026-12-21", "city": "Душанбе" }` |
| PUT | `/{id}/header` | Appraiser | `{ valuationDate, city, roundingStep? }` (1/10/100/1000) |
| PUT | `/{id}/usd-rate` | Appraiser | Курс вручную `{ "rate": 10.95 }` |
| POST | `/{id}/usd-rate/fetch` | Appraiser | Курс с nbt.tj на дату оценки |
| PUT | `/{id}/analogs` | Appraiser | Аналоги целиком (2–6): `{ "analogs": [ { id?, url, brand, model, year, engineVolumeCc, fuelType, mileage, condition, priceTjs, adjustments? } ] }` |
| GET | `/{id}/adjustments/suggestions` | все | Типовые корректировки (подсказка, без сохранения) |
| POST | `/{id}/adjustments/apply-suggestions` | Appraiser | Применить типовые ко всем аналогам |
| PUT | `/{id}/analogs/{analogId}/adjustments` | Appraiser | `{ saleConditions, year, condition, engine, technical, body, mileage }` в %, −5 = −5% |
| PUT | `/{id}/stop-factors` | Appraiser | `{ vinMismatch, elementDamageOver40Percent, throughDamageOrTears, corrosion, engineDoesNotStart, plateOrVinMissing, numbersUnidentifiable, highWearOrNotWorking }` |
| GET | `/{id}/coefficient/suggestion` | все | Коэффициент по таблице и диапазон ручного |
| PUT | `/{id}/coefficient` | Appraiser | `{ coefficient: null }` — по таблице; иначе ручной + `justification` + `factors` |
| POST | `/{id}/calculate` | Appraiser | Расчёт (или блокировка стоп-фактором) |
| POST | `/{id}/submit` | Appraiser | На согласование |
| POST | `/{id}/approve` | Head | Согласовать (согласующий ≠ оценщик) |
| POST | `/{id}/return` | Head | Вернуть: `{ "comment": "…" }` |
| POST | `/{id}/pledgor-consent` | Appraiser, CreditExpert | Подпись залогодателя в акте |
| POST | `/{id}/register-pledge` | Appraiser, Head | Зафиксировать залоговую стоимость (согласовано + подпись) |
| POST | `/{id}/files` | Appraiser | multipart: `file, kind` (`AnalogPhoto` / `AnalogScreenshot` + `analogId`, или `NbtRateScreenshot`) |
| DELETE | `/{id}/files/{fileId}` | Appraiser | Удалить файл |
| GET | `/{id}/documents/act` | все | Акт (Замимаи №1), .docx |
| GET | `/{id}/documents/calculation-sheet` | все | Расчётный лист с формулами, .xlsx |
| GET | `/{id}/documents/committee-report` | все | Отчёт для кредитного комитета, .docx |

Статусы оценки: `Draft → Calculated → PendingApproval → Approved → PledgeRegistered`; `Blocked` — стоп-фактор; `Returned` — возвращена руководителем.

---

## 8. Файлы, мониторинг, аудит

| Метод | Путь | Доступ | Описание |
|---|---|---|---|
| GET | `/api/files/{id}` | все (эксперт — только своих дел) | Скачать / показать вложение |
| GET | `/api/monitoring/reminders?onlyOpen=true` | Appraiser, Head, RiskManager, Admin | Напоминания о переоценке |
| POST | `/api/monitoring/run` | Head, Admin | Запустить проверку сроков вручную |
| GET | `/api/audit` | RiskManager, Admin | Журнал: `entityType, entityId, userId, from, to, page, pageSize` |
| GET | `/health` | все | Проверка, что API живо |

В журнале аудита распознавание пишется как `TechPassportRecognized` / `TechPassportRecognizedFromCase` (какие поля найдены, сколько предупреждений).

---

## 9. Сквозной сценарий

```
1. POST /api/auth/login                                  (expert)
2. POST /api/cases                                       → id дела
3. POST /api/cases/{id}/tech-passport/recognize          ← кнопка «Автоматическое распознавание»
       front + back → в ответе vehicle.*
4. PUT  /api/cases/{id}/vehicle                          ← форма с подставленными значениями
       + пробег, состояние, повреждения, координаты (вручную)
5. POST /api/cases/{id}/files  ×N                        паспорт, селфи, 7 ракурсов авто, видео
       (техпаспорт уже сохранён на шаге 3)
6. POST /api/cases/{id}/complete-inspection
──────────── оценщик ────────────
7. POST /api/valuations → usd-rate/fetch → analogs → adjustments → stop-factors → coefficient → calculate → submit
──────────── руководитель ───────
8. POST /api/valuations/{id}/approve
9. POST /api/valuations/{id}/pledgor-consent → register-pledge
10. GET  /api/valuations/{id}/documents/act | calculation-sheet | committee-report
```
