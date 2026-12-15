# Phase 1 — Veri Modeli: Yüksek Hacimli CSV Müşteri Aktarımı

Dört tablo, bir sequence, bir oturuma özel geçici tablo. 2026-11-29 kararlarıyla güncellendi (BaseEntity sütunları ve S2 sıralaması bu tarihten sonra değişti; S2'nin sıralaması 29 Kasım'da ayrıca denendi). Aşağıdaki DDL ve sorgular 2026-11-28'de
PostgreSQL 16.15 üzerinde çalıştırılarak denendi. Uygulamada şema
EF Core migration'larıyla üretilir; buradaki DDL **hedef şemadır** ve migration çıktısı bununla
karşılaştırılır (görev T012).

## İlişkiler

```text
users 1 ──── * import_jobs 1 ──── * import_row_errors
                    │
                    └──── * customers        (source_import_job_id: izlenebilirlik)
```

---

## Ortak sütunlar (BaseEntity)

Her tabloda bulunur; üçü de `NOT NULL`. İlk kayıtta `modified_date = created_date`
(tüm tablolarda ortak taban alanlar).

**Veritabanında `DEFAULT` yok:** uygulama ve toplu yazma SQL'i her sütunu açıkça yazar. EF Core,
varsayılanı olan bir `bool` sütunda açıkça verilen `false`'u sessizce atlayabildiği için bu bilinçli bir
seçim; `SchemaTests` hiçbir sütunda varsayılan olmadığını doğrular.

| Sütun | Tip | Kısıt |
|---|---|---|
| `created_date` | `timestamptz` | NOT NULL |
| `modified_date` | `timestamptz` | NOT NULL |
| `is_active` | `boolean` | NOT NULL |

Aşağıdaki tablolarda bu üç sütun yinelenmez.

---

## users

| Sütun | Tip | Kısıt | Not |
|---|---|---|---|
| `id` | `uuid` | PK | UUID v7 |
| `username` | `text` | NOT NULL, UNIQUE | |
| `password_hash` | `text` | NOT NULL | PBKDF2 (`PasswordHasher<T>`) |
| `role` | `text` | NOT NULL, CHECK IN (`Admin`,`Operator`) | |

İki kullanıcı açılışta tohumlanır; parolaları ortam değişkeninden okunur (depoda parola yok).

---

## import_jobs

Hem iş kaydı hem kuyruk. Null olabilen yalnız `started_at`, `completed_at`,
`failure_reason` (2026-11-29 kararı).

| Sütun | Tip | Kısıt | Not |
|---|---|---|---|
| `id` | `uuid` | PK | UUID v7; URL'de görünür |
| `reference_no` | `text` | NOT NULL, UNIQUE | `IMP-yyyyMMdd-NNNNNN`; FR-005 |
| `original_file_name` | `text` | NOT NULL | Kullanıcının verdiği ad; yalnız gösterim için |
| `stored_file_name` | `text` | NOT NULL | Sunucunun ürettiği ad; kullanıcı girdisi yola karışmaz |
| `file_size_bytes` | `bigint` | NOT NULL, CHECK > 0 | |
| `delimiter` | `char(1)` | NOT NULL | Yüklemede algılanan ayraç |
| `status` | `text` | NOT NULL, CHECK IN (5 değer) | Aşağıdaki durum makinesi |
| `total_rows` | `integer` | NOT NULL, CHECK ≥ 0 | Yüklemede sayılır, bitişte gerçek değerle düzeltilir |
| `processed_rows` | `integer` | NOT NULL | |
| `success_rows` | `integer` | NOT NULL | |
| `invalid_rows` | `integer` | NOT NULL | Doğrulama hatası |
| `duplicate_rows` | `integer` | NOT NULL | Mükerrer |
| `last_committed_row` | `integer` | NOT NULL | İlerleme işareti (dosya satır no); K-11 |
| `failure_reason` | `text` | NULL | İnsan-okur neden |
| `uploaded_by` | `uuid` | NOT NULL, FK → users | Sahiplik; FR-030 |
| `started_at` | `timestamptz` | NULL | İlk `Processing` anı |
| `completed_at` | `timestamptz` | NULL | Son duruma geçiş anı |

`created_date` yüklenme tarihidir.

**Kısıtlar**

```sql
CONSTRAINT ck_import_jobs_counters
  CHECK (processed_rows = success_rows + invalid_rows + duplicate_rows)
```

Sayaç değişmezi veritabanında tutulur. Yanlış bir güncelleme sessizce tutarsız veri
bırakamaz; transaction hata verir.

**İndeksler**

| İndeks | Tanım | Hangi sorgu için |
|---|---|---|
| `ix_import_jobs_pending` | `(created_date) WHERE status = 'Pending'` | Worker'ın iş alması. Kısmi indeks: yalnız bekleyen işleri içerir, tablo büyüse de küçük kalır |
| `ix_import_jobs_uploader` | `(uploaded_by, created_date DESC)` | Kullanıcının geçmiş listesi; sıralama indeksten gelir |

**Durum makinesi**

```text
              yükleme
                 │
                 ▼
            ┌─────────┐   iş alındı    ┌────────────┐
            │ Pending │ ─────────────▶ │ Processing │
            └─────────┘                └────────────┘
                 ▲                        │   │   │
                 │  süreç yeniden başladı │   │   │  dosya bitti / dosya okunamadı
                 └────────────────────────┘   │   │
                                              ▼   ▼
              success = total ──────────▶ Completed
              0 < success < total ──────▶ PartiallyCompleted
              success = 0 ──────────────▶ Failed
```

Son durumlar (`Completed`, `PartiallyCompleted`, `Failed`) değişmez. Kural saf bir fonksiyondur:
`ImportOutcome.Decide(totalRows, successRows)`.

---

## customers

Merkezi müşteri tablosu. Hiçbir sütun null olamaz (2026-11-29 kararı).

| Sütun | Tip | Kısıt | Not |
|---|---|---|---|
| `id` | `bigint` | PK, IDENTITY | Dışarı açılmaz; toplu eklemede en ucuz anahtar |
| `external_customer_id` | `text` | NOT NULL | CSV "Customer ID"; **benzersiz değil** |
| `first_name` | `text` | NOT NULL | |
| `last_name` | `text` | NOT NULL | |
| `national_id` | `char(11)` | NOT NULL, **UNIQUE** | T.C. kimlik no; mükerrerliğin tek anahtarı |
| `email` | `text` | NOT NULL | Küçük harfe çevrilmiş; tekil **değil** |
| `phone` | `text` | NOT NULL | `+90XXXXXXXXXX` |
| `birth_date` | `date` | NOT NULL | |
| `source_import_job_id` | `uuid` | NOT NULL, FK → import_jobs | Hangi dosyadan geldi |
| `source_row_number` | `integer` | NOT NULL | Dosyadaki satır |

`created_date` = CSV "Created Date" (ayrı sütun yok; A-15). `modified_date` ilk kayıtta aynı değer.

**İndeksler:** Yalnızca birincil anahtar ve `national_id` benzersiz kısıtının indeksi. **Bilerek başka
indeks yok**: her ek indeks 1M satırlık eklemeyi yavaşlatır ve müşteri arama ucu yok.
`email`, `last_name` ya da `source_import_job_id` üzerinde indeks, onları kullanan bir sorgu
eklendiğinde eklenir — mülakatta "neden indeks yok?" sorusunun cevabı budur.

`source_import_job_id` + `source_row_number` üç işe yarar: (1) birleştirmede hangi satırların
eklendiğini `RETURNING` ile öğrenmek, (2) mükerrerin "dosya içi mi, mevcut mu" ayrımı, (3) denetim.

---

## import_row_errors

Aktarılmayan her satır için bir kayıt.

| Sütun | Tip | Kısıt | Not |
|---|---|---|---|
| `import_job_id` | `uuid` | PK (1/2), FK → import_jobs | |
| `row_number` | `integer` | PK (2/2) | Dosyadaki fiziksel satır (başlık = 1) |
| `error_type` | `text` | NOT NULL, CHECK IN (`Validation`,`Duplicate`) | Sayaçlarla birebir |
| `error_codes` | `text[]` | NOT NULL | Bir satırda birden çok hata; FR-015 |
| `error_message` | `text` | NOT NULL | İnsan-okur, Türkçe |
| `raw_line` | `text` | NOT NULL | Özgün satır; kişisel veri içerir |

**Birincil anahtar `(import_job_id, row_number)`** hem tekilliği sağlar hem de hata listesinin
anahtar tabanlı sayfalamasını ek indeks olmadan karşılar:

```sql
SELECT row_number, error_type, error_codes, error_message, raw_line
FROM import_row_errors
WHERE import_job_id = @id AND row_number > @after_row
ORDER BY row_number
LIMIT @limit;
```

**Değişmez:** Bir iş için bu tablodaki satır sayısı = `invalid_rows + duplicate_rows`.

Hata türüne göre süzme (`AND error_type = @type`) aynı indeksi kullanır ve eşleşmeyenleri atlar;
ayrı indeks ancak ölçümde gerek görülürse eklenir.

---

## import_reference_seq

```sql
CREATE SEQUENCE import_reference_seq;
-- reference_no = 'IMP-' + <Türkiye saatine göre yyyyMMdd> + '-' + lpad(nextval(...), 6, '0')
-- Tarih uygulamada TimeProvider + Europe/Istanbul ile üretilir; sequence yalnız sıra numarasını verir.
```

---

## Geçici tablo: stg

Worker bağlantısı başına bir kez oluşturulur; her transaction sonunda kendiliğinden boşalır.

```sql
CREATE TEMP TABLE IF NOT EXISTS stg (
  row_number           integer PRIMARY KEY,
  external_customer_id text,
  first_name           text,
  last_name            text,
  national_id          char(11),
  email                text,
  phone                text,
  birth_date           date,
  created_date         timestamptz,
  raw_line             text,
  inserted             boolean NOT NULL DEFAULT false
) ON COMMIT DELETE ROWS;
```

Oturuma özel olduğu için worker'lar birbirinin verisini görmez; WAL'a yazılmaz; temizlik gerekmez.

---

## Kritik sorgular

### S1 — İş alma

```sql
UPDATE import_jobs
SET status = 'Processing',
    started_at = COALESCE(started_at, now()),
    modified_date = now()
WHERE id = (
  SELECT id FROM import_jobs
  WHERE status = 'Pending'
  ORDER BY created_date, id
  FOR UPDATE SKIP LOCKED
  LIMIT 1)
RETURNING *;
```

`SKIP LOCKED`: başka worker'ın kilitlediği satır beklenmez, atlanır → iki worker aynı işi alamaz,
biri diğerini bekletmez.

### S2 — Birleştirme (sıralı ekleme; kilit yok)

```sql
WITH ins AS (
  INSERT INTO customers (external_customer_id, first_name, last_name, national_id, email, phone,
                         birth_date, created_date, modified_date, is_active,
                         source_import_job_id, source_row_number)
  SELECT DISTINCT ON (national_id)
         external_customer_id, first_name, last_name, national_id, email, phone,
         birth_date, created_date, created_date, true, @job_id, row_number
  FROM stg
  ORDER BY national_id, row_number
  ON CONFLICT (national_id) DO NOTHING
  RETURNING source_row_number)
UPDATE stg SET inserted = true
FROM ins WHERE stg.row_number = ins.source_row_number;
```

- `DISTINCT ON (national_id) … ORDER BY national_id, row_number` → parça içindeki tekrarlardan
  dosyada **önce geçen** seçilir; aynı ifadede aynı anahtar iki kez denenmez.
- Ekleme `national_id` sırasıyla yapılır → eşzamanlı iki worker benzersiz indeks kilitlerini **aynı
  sırayla** alır; döngüsel bekleme (deadlock) oluşamaz. 🧪 15 tekrarda `ORDER BY row_number` ile 12
  deadlock, `ORDER BY national_id` ile 0. Dayanak: PostgreSQL belgeleri, Explicit
  Locking § Deadlocks — kilitleri tutarlı sırayla almak.
- `ON CONFLICT (national_id)` hedefli: tek benzersiz kısıt; başka bir kısıt ihlali yutulmaz.
- `UPDATE … FROM ins` etkilenen satır sayısı = bu parçanın `success_rows` artışı.

### S3 — Mükerrerlerin sınıflandırılması

```sql
INSERT INTO import_row_errors (import_job_id, row_number, error_type, error_codes, error_message,
                               raw_line, created_date, modified_date, is_active)
SELECT @job_id, s.row_number, 'Duplicate',
       ARRAY[CASE WHEN c.source_import_job_id = @job_id
                  THEN 'DUPLICATE_NATIONAL_ID_IN_FILE'
                  ELSE 'DUPLICATE_NATIONAL_ID_EXISTING' END],
       CASE WHEN c.source_import_job_id = @job_id THEN @msg_in_file ELSE @msg_existing END,
       s.raw_line, now(), now(), true
FROM stg s
JOIN customers c ON c.national_id = s.national_id
WHERE NOT s.inserted;
```

`JOIN` benzersiz indeks üzerinden tek satır döner; ifade S2'den sonra çalıştığı için bu parçada az
önce eklenen satırları da görür. Eklenmeyen her satırın TCKN'si artık `customers`'tadır (ya bu
transaction ekledi ya başkası commit etti), bu yüzden iç birleştirme kayıp satır üretmez. Etkilenen
satır sayısı = `duplicate_rows` artışı. Mesajlar uygulamadaki kod → mesaj kataloğundan parametre
olarak gelir (tek yer).

### S4 — Parça sonu: sayaçlar ve ilerleme

```sql
UPDATE import_jobs
SET processed_rows     = processed_rows + @ok + @invalid + @dup,
    success_rows       = success_rows + @ok,
    invalid_rows       = invalid_rows + @invalid,
    duplicate_rows     = duplicate_rows + @dup,
    last_committed_row = @last_row,
    modified_date      = now()
WHERE id = @job_id AND status = 'Processing';
```

Veri, hata kayıtları ve bu güncelleme **aynı transaction**'dadır: ilerleme işareti ile aktarılan
satırlar asla ayrışmaz.

### S5 — Açılışta devam (sade yeniden başlatma)

```sql
UPDATE import_jobs
SET status = 'Pending', modified_date = now()
WHERE status = 'Processing';
```

Worker'lar başlamadan önce bir kez çalışır. Worker API süreciyle birlikte öldüğü için `Processing`
kalmış her iş sahipsizdir; `Pending`'e alınır ve yeniden alındığında `row_number <= last_committed_row`
satırlar işlenmeden geçilir. Böylece dosya sonsuza dek `Processing` kalmaz ve iş kendi satırlarını
mükerrer saymaz. (Birden çok kopya kapsam dışı; orada kalp atışı + toplayıcı gerekirdi — ARCHITECTURE.md.)

### S6 — Özet: hata nedenlerinin dağılımı

```sql
SELECT code, count(*) AS adet
FROM import_row_errors, unnest(error_codes) AS code
WHERE import_job_id = @id
GROUP BY code
ORDER BY adet DESC;
```

En kötü durumda (1M hatalı satır) tek işin tüm hata kayıtlarını tarar. Yalnızca bitmiş işlerde ve
istek üzerine çalışır. Yavaş kalırsa dağılım parça yazılırken biriktirilip iş kaydına yazılabilir —
ölçülmeden yapılmayacak (T093).

---

## Doğrulama kuralları ve hata kodları

Alan bazlı kuralların tam listesi [csv-format.md](./csv-format.md) içindedir;
burada yinelenmez.

## Silme politikası

Bu özellikte hiçbir tablodan satır silinmez. İş kayıtları, hata kayıtları ve müşteriler kalıcıdır.
Saklama süresi ve temizlik `docs/ARCHITECTURE.md` içinde üretim notu olarak ele alınır.
