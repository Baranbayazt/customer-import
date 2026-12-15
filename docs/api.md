# Sözleşme — REST API

Taban yol: `/api/v1` (sağlık uçları hariç: `/health/live`, `/health/ready` kök yoldadır). Tüm gövdeler
JSON (`camelCase`), zamanlar ISO 8601 UTC. `auth/login` ve `/health/*` dışındaki her uç
`Authorization: Bearer <jwt>` ister. `createdAt` alanı veritabanındaki `created_date` sütunudur.

Uygulamada bu sözleşme OpenAPI belgesi olarak üretilir (`/openapi/v1.json`, arayüz `/swagger`);
bu dosya tasarım anındaki hedeftir ve sözleşme testlerinin kaynağıdır.

## Uçlar

| # | Yöntem ve yol | Amaç | FR |
|---|---|---|---|
| 1 | `POST /auth/login` | Oturum aç, JWT al | FR-030 |
| 2 | `POST /imports` | CSV yükle | FR-001–005, 024 |
| 3 | `GET /imports` | Yüklenen dosyaların geçmişi | FR-006, 017 |
| 4 | `GET /imports/{id}` | Tek işlemin durumu ve ilerlemesi | FR-017–020 |
| 5 | `GET /imports/{id}/summary` | Sonuç özeti, hata dağılımı | FR-023 |
| 6 | `GET /imports/{id}/errors` | Hatalı kayıtlar (sayfalı) | FR-021 |
| 7 | `GET /imports/{id}/errors/export` | Hata raporu CSV | FR-022, 033 |
| 8 | `GET /health/live` | Süreç ayakta mı | — |
| 9 | `GET /health/ready` | Veritabanına erişiyor mu | — |

---

## 1. `POST /auth/login`

```jsonc
// istek
{ "username": "user1", "password": "…" }

// 200
{ "accessToken": "eyJ…", "tokenType": "Bearer", "expiresIn": 3600 }
```

| Kod | Durum |
|---|---|
| 200 | Başarılı |
| 400 | Eksik alan (`INVALID_REQUEST`) |
| 401 | `INVALID_CREDENTIALS` — kullanıcı yok ya da parola hatalı; hangisi olduğu söylenmez |
| 401 | `ACCOUNT_DISABLED` — hesap pasif (bilinçli tercih) |
| 413 | `REQUEST_TOO_LARGE` — gövde 16 KB'tan büyük |

---

## 2. `POST /imports`

`Content-Type: multipart/form-data`, tek parça: `file`.

```jsonc
// 202 Accepted
// Location: /api/v1/imports/0193a1b2-…
{
  "id": "0193a1b2-7c3d-7e4f-8a5b-6c7d8e9f0a1b",
  "referenceNo": "IMP-20261128-000042",
  "fileName": "musteriler-kasim.csv",
  "fileSizeBytes": 148233110,
  "totalRows": 1000000,
  "status": "Pending",
  "createdAt": "2026-11-28T20:15:03Z"
}
```

| Kod | `code` | Durum |
|---|---|---|
| 202 | — | Kabul edildi; işlem arka planda |
| 400 | `FILE_MISSING` | `file` parçası yok |
| 400 | `FILE_EMPTY` | Dosya boş ya da yalnız başlık satırı var |
| 400 | `FILE_NOT_CSV` | Uzantı `.csv` değil ya da içerik metin değil (NUL baytı, geçersiz UTF-8) |
| 400 | `HEADER_INVALID` | Zorunlu sütun eksik; `missingColumns` alanında liste |
| 400 | `TOO_MANY_ROWS` | Veri satırı 1.000.000'u aşıyor |
| 401 | — | Jeton yok/geçersiz |
| 413 | `FILE_TOO_LARGE` | Boyut sınırı aşıldı (varsayılan 300 MB) |
| 415 | — | Gövde `multipart/form-data` değil |

Aynı içeriğin yeniden yüklenmesi engellenmez (2026-11-29); satırları mükerrer sayılır.

---

## 3. `GET /imports`

Sorgu: `page` (≥1, varsayılan 1), `pageSize` (1–100, varsayılan 20), `status` (isteğe bağlı),
`from`, `to` (yüklenme tarihi aralığı, isteğe bağlı), `sort` (`createdAt` | `-createdAt`, varsayılan
`-createdAt`).

`Operator` yalnız kendi işlemlerini, `Admin` tümünü görür. `uploadedBy` (yükleyenin kullanıcı adı)
yalnız `Admin`'e dolu döner; `Operator`'a her zaman `null`'dır (zaten yalnız kendi işlemlerini görür).

```jsonc
// 200
{
  "items": [
    {
      "id": "0193a1b2-…",
      "referenceNo": "IMP-20261128-000042",
      "fileName": "musteriler-kasim.csv",
      "status": "PartiallyCompleted",
      "totalRows": 1000000,
      "processedRows": 1000000,
      "successRows": 968412,
      "invalidRows": 11588,
      "duplicateRows": 20000,
      "createdAt": "2026-11-28T20:15:03Z",
      "startedAt": "2026-11-28T20:15:04Z",
      "completedAt": "2026-11-28T20:17:21Z",
      "uploadedBy": "user1"
    }
  ],
  "page": 1, "pageSize": 20, "totalItems": 7, "totalPages": 1
}
```

| Kod | Durum |
|---|---|
| 200 | Başarılı (boş liste dahil) |
| 400 | Geçersiz sayfalama/süzme parametresi |
| 401 | Jeton yok/geçersiz |

---

## 4. `GET /imports/{id}`

```jsonc
// 200
{
  "id": "0193a1b2-…",
  "referenceNo": "IMP-20261128-000042",
  "fileName": "musteriler-kasim.csv",
  "fileSizeBytes": 148233110,
  "status": "Processing",
  "totalRows": 1000000,
  "processedRows": 415000,
  "successRows": 402110,
  "invalidRows": 4590,
  "duplicateRows": 8300,
  "progressPercent": 41.5,
  "createdAt": "2026-11-28T20:15:03Z",
  "startedAt": "2026-11-28T20:15:04Z",
  "completedAt": null,
  "failureReason": null,
  "uploadedBy": "user1"
}
```

`progressPercent = processedRows / totalRows × 100`; dosya sonuna kadar işlenmiş son durumlarda 100,
`failureReason` dolu (yarıda kalmış) işlerde işlenen/toplam oranı. `uploadedBy` listedeki
kuralla aynı: yalnız `Admin`'e dolu.

| Kod | Durum |
|---|---|
| 200 | Başarılı |
| 401 | Jeton yok/geçersiz |
| 404 | İşlem yok **ya da başkasına ait** (varlık bilgisi sızdırılmaz) |

---

## 5. `GET /imports/{id}/summary`

```jsonc
// 200
{
  "referenceNo": "IMP-20261128-000042",
  "status": "PartiallyCompleted",
  "totalRows": 1000000,
  "successRows": 968412,
  "invalidRows": 11588,
  "duplicateRows": 20000,
  "durationSeconds": 137.4,
  "rowsPerSecond": 7278,
  "errorBreakdown": [
    { "code": "DUPLICATE_NATIONAL_ID_IN_FILE", "count": 14200 },
    { "code": "INVALID_NATIONAL_ID_CHECKSUM", "count": 6120 },
    { "code": "DUPLICATE_NATIONAL_ID_EXISTING", "count": 5800 },
    { "code": "INVALID_EMAIL", "count": 3904 }
  ]
}
```

Bir satırda birden çok kod olabildiği için `errorBreakdown` toplamı `invalidRows + duplicateRows`
değerinden büyük olabilir.

| Kod | Durum |
|---|---|
| 200 | Başarılı |
| 404 | Yok ya da başkasına ait |
| 409 | `IMPORT_NOT_FINISHED` — işlem henüz son durumda değil |

---

## 6. `GET /imports/{id}/errors`

Anahtar tabanlı sayfalama. Sorgu: `afterRow` (varsayılan 0), `limit` (1–500,
varsayılan 100), `errorType` (`Validation` | `Duplicate`, isteğe bağlı).

```jsonc
// 200
{
  "items": [
    {
      "rowNumber": 1287,
      "errorType": "Validation",
      "errorCodes": ["INVALID_NATIONAL_ID_CHECKSUM", "INVALID_EMAIL"],
      "errorMessage": "T.C. kimlik numarasının kontrol haneleri hatalı. E-posta adresi geçersiz.",
      "rawLine": "C-001286,Ayşe,Yılmaz,12345678951,ayse@@ornek,05321234567,1990-04-12,2024-01-15"
    }
  ],
  "nextAfterRow": 1287,
  "hasMore": true
}
```

İstemci sonraki sayfa için `afterRow=<nextAfterRow>` gönderir. `rawLine` maskelenmez
(2026-11-29): uç yetkilidir ve yalnız dosyanın sahibine açıktır; operatör satırı düzeltebilmelidir.

| Kod | Durum |
|---|---|
| 200 | Başarılı (boş liste dahil) |
| 400 | Geçersiz `limit` / `afterRow` / `errorType` |
| 404 | Yok ya da başkasına ait |

---

## 7. `GET /imports/{id}/errors/export`

Yanıt: `200`, `Content-Type: text/csv; charset=utf-8`,
`Content-Disposition: attachment; filename="IMP-20261128-000042-hatalar.csv"`.
Gövde akış halinde yazılır; biçimi [csv-format.md](./csv-format.md) § Hata raporu.

| Kod | Durum |
|---|---|
| 200 | Başarılı (hata yoksa yalnız başlık satırı) |
| 404 | Yok ya da başkasına ait |
| 409 | `IMPORT_NOT_FINISHED` — işlem bitmeden indirilen dosya eksik olurdu |

---

## 8–9. Sağlık

`GET /health/live` → `200` (süreç yanıt veriyor).
`GET /health/ready` → `200` veritabanına erişiliyorsa, aksi hâlde `503`.

---

## Hata yanıtı biçimi (RFC 9457)

Tüm 4xx/5xx yanıtları `application/problem+json`:

```jsonc
{
  "type": "/errors/header-invalid",
  "title": "Başlık satırı geçersiz",
  "status": 400,
  "detail": "Zorunlu sütunlar eksik: National ID, Birth Date",
  "code": "HEADER_INVALID",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "missingColumns": ["National ID", "Birth Date"]
}
```

- `code` makine-okurdur ve sürümler arasında değişmez; `title`/`detail` insan içindir.
- 500 yanıtlarında `detail` genel bir cümledir; istisna mesajı, yığın izi ve SQL **dönmez**.
- `traceId` aynı isteğin log satırlarında bulunur.
- Hata gövdesi, istemcinin `Accept` başlığı ne olursa olsun problem+json'dır.
- `/api` altındaki her yanıt `Cache-Control: no-store` taşır.

## Yetki matrisi

| Uç | Anonim | Operator | Admin |
|---|---|---|---|
| `POST /auth/login`, `/health/*` | ✅ | ✅ | ✅ |
| `POST /imports` | ❌ 401 | ✅ | ✅ |
| `GET /imports` | ❌ 401 | yalnız kendi | tümü |
| `GET /imports/{id}` ve alt uçlar | ❌ 401 | kendi ✅ / başkası **404** | ✅ |
