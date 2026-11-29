# Mimari ve Teknik Tercihler

Bu belge ödevin 8. teslim kalemidir: sistemin nasıl kurulduğunu, hangi kararların neden verildiğini
ve hangi ödünlerin bilerek kabul edildiğini anlatır. Kararların tam gerekçesi, elenen alternatifler
ve beklenen sorular [`specs/001-csv-musteri-aktarimi/research.md`](../specs/001-csv-musteri-aktarimi/research.md)
içindedir; burada özetlenir.

## 1. Bileşenler

```text
            ┌──────────────┐        ┌──────────────────────────────────────────────┐
 tarayıcı ─▶│ web (nginx)  │─/api─▶ │ api (ASP.NET Core, tek süreç)                 │
            │ React + Vite │        │                                              │
            └──────────────┘        │  Controllers ─▶ Application services         │
                                    │                    │                          │
                                    │  ImportWorker × N ─┤  (BackgroundService)      │
                                    │                    ▼                          │
                                    │  Infrastructure: EF Core, Npgsql COPY,        │
                                    │  CsvHelper, yerel disk                        │
                                    └───────────────┬──────────────────────────────┘
                                                    │
                                     ┌──────────────▼───────────┐   ┌──────────────┐
                                     │ PostgreSQL               │   │ uploads/     │
                                     │ users, import_jobs (iş + │   │ (Docker      │
                                     │ kuyruk), customers,      │   │  volume)     │
                                     │ import_row_errors        │   └──────────────┘
                                     └──────────────────────────┘
```

- **Tek süreç:** API ve arka plan işleyicileri aynı süreçtedir. Kuyruk veritabanında olduğu için
  ek altyapı (RabbitMQ, Redis) yoktur; `docker compose up` üç kapsayıcı başlatır.
- **Kuyruk = iş tablosu:** `import_jobs` satırı hem kullanıcıya gösterilen iş kaydı hem kuyruk
  girdisidir. "Kayıt yazıldı ama mesaj gitmedi" (dual-write) sorunu tanım gereği oluşmaz.

## 2. Katmanlar

| Proje | İçerik | Bağımlılık |
|---|---|---|
| `CustomerImport.Domain` | Entity'ler, durum kuralı (`ImportOutcome`), satır doğrulama (saf kod), repository port'ları | hiçbiri |
| `CustomerImport.Application` | Cohesive servisler (`ImportUploadService`, `ImportProcessingService`, `ImportQueryService`, `ImportErrorReportService`, `AuthService`), DTO'lar, port'lar | Domain |
| `CustomerImport.Infrastructure` | EF Core + migration, Npgsql toplu yazıcı ve kuyruk, CsvHelper okuyucu/yazıcı, yerel disk, JWT, worker | Application, Domain |
| `CustomerImport.Api` | Controller'lar, Problem Details, kimlik doğrulama, multipart akışı, kompozisyon kökü | Application (+ Infrastructure yalnız DI) |

Bağımlılık yönünü derleyici zorlar: Domain projesinin hiçbir referansı yoktur. CQRS, MediatR ve
AutoMapper bilerek kullanılmadı (research K-21): yedi iş ucu için işlem başına handler dosya sayısını
üçe katlar. Entity → DTO eşlemesi elle yazılır ve her eşleme testle kaplıdır.

## 3. İşleme hattı

```text
POST /api/v1/imports (multipart)
  ├─ gövde MultipartReader ile akış hâlinde diske yazılır (IFormFile yok, belleğe alınmaz)
  │    aynı geçişte: boyut sınırı · boş olmayan satır sayımı · UTF-8 / NUL / satır sonu denetimi
  ├─ başlık satırı: ayraç algılama (, ; sekme) + zorunlu sütunlar        → 400 HEADER_INVALID
  ├─ dosya kalıcı adına taşınır, SONRA iş satırı Pending yazılır       (dosyasız iş oluşamaz)
  └─ 202 Accepted + Location + işlem numarası (IMP-yyyyMMdd-NNNNNN)

Açılışta (bir kez):  Processing kalmış işler → Pending                 (sahibi önceki süreçti)

ImportWorker × WorkerCount (varsayılan 3)
  ├─ iş al:  UPDATE … WHERE id = (SELECT … FOR UPDATE SKIP LOCKED LIMIT 1)
  ├─ dosyayı CsvHelper ile satır satır oku; row_number ≤ last_committed_row olanları geç
  ├─ her satırı doğrula (tüm hatalar toplanır) → geçerli | hatalı
  ├─ 5.000 satırda bir TEK TRANSACTION:
  │     COPY geçerliler → stg (oturuma özel geçici tablo)
  │     COPY hatalılar  → import_row_errors
  │     INSERT customers SELECT DISTINCT ON (national_id) … ORDER BY national_id, row_number
  │            ON CONFLICT (national_id) DO NOTHING RETURNING …
  │     eklenmeyenler   → import_row_errors (dosya içi / sistemde kayıtlı)
  │     UPDATE import_jobs SET sayaçlar, last_committed_row
  └─ dosya bitti → total_rows gerçek kayıt sayısıyla düzeltilir, durum ImportOutcome ile belirlenir
```

Bellekte aynı anda en fazla bir parça (5.000 satır) bulunur. Aktarılan satırlar ile ilerleme işareti
aynı transaction'da olduğu için ikisi asla ayrışmaz; süreç ne zaman ölürse ölsün iş tam olarak son
commit'ten devam eder.

## 4. Veri bütünlüğü ve eşzamanlılık

| Sorun | Önlem | Kanıt (test) |
|---|---|---|
| İki worker aynı işi alır | `FOR UPDATE SKIP LOCKED` | `PostgresImportJobQueueTests.Concurrent_claims_never_return_the_same_job` |
| Aynı müşteri iki kez yazılır | `customers.national_id` üzerinde tek `UNIQUE` kısıt + `ON CONFLICT DO NOTHING` | `DuplicateTests`, `NpgsqlCustomerBulkWriterTests` |
| Çakışan iki dosya birbirini kilitler (deadlock) | Ekleme `national_id` sırasıyla: herkes kilitleri aynı sırayla alır | `ConcurrentFilesTests` — dosya sırasıyla `40P01` üretildi (commit geçmişinde kırmızı test), sıralı eklemeyle 20 × 2.000 satırda 0 |
| Süreç parça ortasında ölür | Parça = transaction; açılışta `Processing → Pending`; `last_committed_row`'dan devam | `CrashResumeTests`, `StartupResumeTests` |
| Sayaçlar tutarsızlaşır | `CHECK (processed_rows = success_rows + invalid_rows + duplicate_rows)` + yazıcıda `inserted + duplicate = geçerli` kontrolü | `SchemaTests`, yazıcı testleri |
| Sonuç kaydedilemez (DB anlık koptu) | Worker işi `failure_reason` ile kapatır; `Processing`'te kalmaz | `WorkerRecoveryTests` |

**Neden advisory lock yok:** Tek benzersiz anahtar (TCKN) olduğu için tutarlı kilit sırası yeterli.
İki anahtar (TCKN + müşteri no) olsaydı tek sıralama ikisini birden sıralayamazdı ve birleştirmeyi
`pg_advisory_xact_lock` ile sıraya sokmak gerekirdi (research K-10). Uygulama içi kilit (`lock`,
`SemaphoreSlim`) yoktur; birden çok kopyada işe yaramazdı.

**Transaction yalıtımı:** `READ COMMITTED` yeterli. Mükerrer sınıflandırması birleştirmeden sonra
ayrı bir ifade olarak çalışır; bu sayede başka işlerin o arada commit ettiği satırları da görür.

## 5. Veritabanı

Şema EF Core migration'ı ile kurulur (`InitialSchema`); hedef DDL ve kritik SQL
[`data-model.md`](../specs/001-csv-musteri-aktarimi/data-model.md) içindedir.

- Her tabloda `created_date`, `modified_date`, `is_active` (NOT NULL; ilk kayıtta iki tarih eşit).
  Veritabanında `DEFAULT` yoktur: uygulama her sütunu açıkça yazar (EF, varsayılanı olan bir `bool`
  sütunda açıkça verilen `false`'u atlayabilir).
- `import_jobs`'ta null olabilen yalnız `started_at`, `completed_at`, `failure_reason`.
- CSV'deki "Created Date" müşterinin `created_date` sütunudur.

### İndeksler ve planlar

Ölçümler yerel PostgreSQL 16.15'te, 1M satırlık işten sonra alındı (`EXPLAIN (ANALYZE, BUFFERS)`).

| İndeks | Sorgu | Plan |
|---|---|---|
| `pk_import_row_errors (import_job_id, row_number)` | Hata listesi, 900.000. satırdan sonra 100 kayıt | `Index Scan using pk_import_row_errors`, 52 buffer, **0,12 ms**. OFFSET olsaydı 900.000 satır okunup atılırdı. |
| `ix_import_jobs_uploader (uploaded_by, created_date DESC)` | Operatörün geçmişi, 50.000 iş varken | `Index Scan using ix_import_jobs_uploader`, 5 buffer |
| `ix_import_jobs_pending (created_date) WHERE status = 'Pending'` | Worker'ın iş alması | `Index Scan using ix_import_jobs_pending` — kısmi indeks yalnız bekleyen işleri içerir |
| `ux_customers_national_id` | Mükerrer kontrolü (`ON CONFLICT`, sınıflandırma) | `Index Only Scan using ux_customers_national_id` |

**Bilerek eklenmeyen indeksler:** `customers.email`, `last_name`, `source_import_job_id`. Her ek
indeks 1M satırlık eklemeyi yavaşlatır ve bunları kullanan bir sorgu yok (müşteri arama ucu ödevde
yok). Bedeli: bir işi silmek istenseydi yabancı anahtar kontrolü `customers`'ı taramak zorunda
kalırdı — ölçümde 50.000 iş silme denemesi dakikalarca sürdü. Sistemde silme işlemi olmadığı için
kabul edildi; silme eklenirse önce bu indeks eklenir.

## 6. Performans ve bellek (ölçüm)

`scripts/benchmark.sh` ile, Release derlemesi, 4 vCPU / 16 GB RAM'li Linux konteyner, yerel
PostgreSQL 16.15 (varsayılan ayarlar), API ile veritabanı aynı makinede. Dosyalar %5 hatalı,
%3 dosya içi mükerrer.

| Satır | Dosya | Yükleme yanıtı | İşleme | Uçtan uca | Satır/sn | API tepe belleği (VmHWM) |
|---|---|---|---|---|---|---|
| 10.000 | 1,1 MB | 0,27 sn | 0,4 sn | 1,35 sn | 24.368 | 181 MB |
| 1.000.000 | 105 MB | 1,13 sn | 26,5 sn | 27,6 sn | 37.753 | 225 MB |

- Dosya 100 kat büyürken tepe bellek 181 → 225 MB: bellek dosya boyutuyla büyümüyor.
- 1M işin 79.721 satırlık hata raporu dışa aktarılırken tepe bellek değişmedi (231 MB → 231 MB);
  rapor 0,37 sn'de akarak indi.
- Ölçüm Docker dışında yapıldı (bu ortamda Docker yok). `docker-compose.yml`'daki `mem_limit: 512m`
  ile kapsayıcı içinde 1M satır ayrıca denenmedi; CI'daki Docker işi 10.000 satırlık örnekle çalışır.

**Ölçeklenme:** Dikeyde `Import:WorkerCount` ve `Import:BatchSize`. Yatayda birden çok API kopyası
iş almayı güvenle paylaşır (SKIP LOCKED), ama açılıştaki "Processing → Pending" adımı tek süreç
varsayar — çoklu kopya için kalp atışı + toplayıcı gerekir (aşağıda).

## 7. Hata yönetimi ve güvenlik

- Tüm hata yanıtları RFC 9457 Problem Details: sabit `code`, Türkçe `detail`, `traceId` (logdaki
  korelasyon kimliğiyle aynı). 500'lerde istisna mesajı, yığın izi ya da SQL dönmez.
- Satır hataları istisna değildir, veridir: 50.000 hatalı satır için 50.000 istisna fırlatılmaz.
- **Kimlik doğrulama:** JWT, üç hazır deneme hesabı: `admin` ve iki operatör (`user1`, `user2`)
  (parolalar ortam değişkeninden). Davranış eczanem'den
  uyarlandı: olmayan ve pasif hesapta da sahte özetle parola karşılaştırması (zamanlama ile hesap
  sayımına karşı), olmayan hesap ile yanlış parola aynı yanıt, pasifleştirilen hesabın jetonu bir
  sonraki istekte reddedilir. Varsayılan politika her ucu korur; açık uçlar `[AllowAnonymous]`.
  Bilinçli sızıntı: pasif hesap `ACCOUNT_DISABLED` döner (eczanem ile aynı; kullanıcının "parolam mı
  yanlış, hesabım mı kapalı" ayrımını görmesi için).
- **Yetki:** Operatör yalnız kendi işlerini görür; başkasının işi **404** (403 değil, varlık sızmaz).
  Kişisel veri taşıyan hata uçları `Cache-Control: no-store` döner.
- **Girdi:** dosya adı sunucu üretir (yol geçişi yok), boyut akış sırasında sınırlanır, 64 KB'tan uzun
  satır ve tek başına `\r` reddedilir, kapanmayan tırnak dosyanın geri kalanını tek alana çekemez
  (alan 64 KB ile sınırlı; o satıra kadarki satırlar yazılır, iş o satırda nedeniyle durur).
- **Dışa aktarım:** hücre başındaki `= + - @`, sekme, `\r`, `\n` ve tam genişlikli `＝ ＋ － ＠`
  karakterlerine `'` eklenir (OWASP CSV Injection listesi); hatalı satırın ham içeriğinde bu, her alan
  için yapılır — Türkçe Excel CSV'yi `;` ile böldüğü için tek hücre yetmez. Bedeli: indirilen raporda
  `+90…` gibi değerler `'+90…` görünür. API ve arayüzdeki hata tablosu ham satırı değiştirmeden verir,
  operatör aslını her zaman görür.
- **KVKK:** TCKN, e-posta ve telefon loglara yazılmaz; `LogPrivacyTests` örnek dosyanın tamamını
  işleyip yakalanan her log olayında bu değerleri arar.

## 8. Testler

| Tür | Ne | Nasıl |
|---|---|---|
| Unit | Doğrulama kuralları (tablo güdümlü; TCKN'de negatif ara değerli vektör), durum kuralı, eşlemeler, servisler (port'lar sahte), CSV okuma/yazma, akış denetimi | xUnit, Shouldly, NSubstitute, `FakeTimeProvider` |
| Entegrasyon | Uçtan uca yükle → işle → sorgula; toplu yazıcı (geri alma dahil); kuyruk; yetki; şema | Gerçek PostgreSQL (`TEST_DATABASE_URL`), her test sınıfı kendi veritabanını açıp siler; `WebApplicationFactory` |
| Eşzamanlılık | Çakışan iki dosya (20 tekrar), eşzamanlı iş alma, üç işin aynı anda işlenmesi, çökme sonrası devam, açılışta devam | Uyuyarak bekleme yok: kapılar (`TaskCompletionSource`) ve iş bitişini bildiren kuyruk sarmalayıcısı |

In-memory veritabanı ve SQLite kullanılmadı: `COPY`, `ON CONFLICT`, `SKIP LOCKED` orada yok.
CI satır ve dal coverage'ı %80'in altına düşerse kırmızıya döner.

## 9. Genişletme: nereye dokunulur

| İstek | Değişen yer |
|---|---|
| Yeni bir alan kuralı | `CustomerRowValidator` + `ImportErrorCodes` (kod ve mesaj tek katalogda) |
| Dosyaları S3/MinIO'da tutmak | Yeni bir `IFileStorage` uygulaması |
| İşleyicileri ayrı süreçte çalıştırmak | `ImportWorker` kaydını API'den alıp ayrı bir host'a taşımak (kuyruk zaten veritabanında) |
| Mesaj kuyruğu (RabbitMQ) | `IImportJobSignal` uygulamasını değiştirmek; iş kaydı yine tabloda kalır |
| Excel dosyası | Yeni bir `ICsvRowReader` benzeri okuyucu; hat aynı kalır |

## 10. Üretimde ne değişirdi

Bilerek kodlanmadı; ödev kapsamında gereksiz karmaşıklık olurdu.

- **Birden çok API kopyası:** iş satırına `locked_by` + `heartbeat_at`; süresi dolan işleri `Pending`'e
  döndüren toplayıcı; her yazmada sahiplik koşulu (fencing); deneme sayacı.
- **Dosya deposu:** ön imzalı URL ile doğrudan nesne deposuna yükleme; API dosyayı hiç taşımaz.
- **KVKK:** TCKN için HMAC özet sütunu üzerinde benzersiz indeks + şifreli değer; yüklenen dosyalar
  ve `import_row_errors.raw_line` için saklama süresi ve silme işi; `import_row_errors`'ı işe göre
  bölümleme (partitioning).
- **Kimlik:** kurumsal SSO/OIDC; refresh token; giriş ucunda hız sınırı (eczanem'de Cloudflare
  arkasındaki paylaşımlı IP sorunu nedeniyle ertelendiği gibi burada da kapsam dışı).
- **Canlı ilerleme:** yoklama yerine SSE.
- **Migration:** açılışta değil, dağıtım hattında ayrı adım.
