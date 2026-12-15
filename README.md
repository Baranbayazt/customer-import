# Customer Import — Yüksek Hacimli CSV Müşteri Aktarımı

[![ci](https://github.com/Baranbayazt/customer-import/actions/workflows/ci.yml/badge.svg)](https://github.com/Baranbayazt/customer-import/actions/workflows/ci.yml)

> **In English:** a .NET 10 service that validates customer records from CSV uploads and loads them
> into PostgreSQL in the background. A 1M-row file takes about 27 s with peak memory around 225 MB,
> because the file is streamed and never held in memory. Duplicates are rejected by a UNIQUE
> constraint, each chunk is one transaction, and concurrent imports stay consistent. Built test-first:
> 483 backend tests, 96% line coverage enforced in CI. Includes a React UI and a Docker Compose setup.
> The documentation below is in Turkish.

CSV dosyalarıyla gelen müşteri kayıtlarını iş kurallarına göre
doğrulayıp PostgreSQL'e aktaran, tek dosyada 1 milyon satıra kadar ölçeklenen arka plan işleme sistemi.

- **Backend:** .NET 10, ASP.NET Core Web API, EF Core 10 + Npgsql (binary `COPY`), CsvHelper, Serilog
- **Veritabanı:** PostgreSQL 17 (testler 16 ve 17'de koşar; sürüme özgü özellik yok)
- **Arayüz:** React 19 + TypeScript + Vite, TanStack Query — [`web/`](web/README.md)
- **Belgeler:** [mimari ve tercihler](docs/ARCHITECTURE.md) · [API sözleşmesi](docs/api.md) ·
  [CSV kuralları](docs/csv-format.md) · [veri modeli](docs/data-model.md)

## Hızlı başlangıç (Docker)

Gereken: Docker ve Docker Compose v2.

```bash
cp .env.example .env          # parolaları ve JWT anahtarını değiştirin
docker compose up --build -d
```

| Adres | Ne |
|---|---|
| http://localhost:3000 | Arayüz (deneme hesapları aşağıda; giriş ekranında da yazar) |
| http://localhost:8080/swagger | API dokümantasyonu (OpenAPI: `/openapi/v1.json`) |
| http://localhost:8080/health/ready | Veritabanına erişiliyor mu |

Açılışta migration'lar uygulanır ve üç deneme hesabı oluşturulur:

| Kullanıcı | Varsayılan parola | `.env` değişkeni | Rol | Ne görür |
|---|---|---|---|---|
| `admin` | `admin` | `SEED_ADMIN_PASSWORD` | Admin | Herkesin yüklemelerini |
| `user1` | `user1` | `SEED_USER1_PASSWORD` | Operator | Yalnız kendi yüklemelerini |
| `user2` | `user2` | `SEED_USER2_PASSWORD` | Operator | Yalnız kendi yüklemelerini; `user1`'in işi ona `404` döner |

Varsayılan parolalar `.env.example`'dakilerdir ve giriş ekranında da yazar; bir hesaba tıklamak formu
doldurur.

Parolalar `.env`'den gelir ve hash'lenerek saklanır. Hesap zaten varsa
dokunulmaz, yani `.env`'deki parolayı sonradan değiştirmek mevcut hesabı değiştirmez. Kayıt olma ve
parola sıfırlama yoktur (kapsam dışı); yeni kullanıcıyı gerçek bir sistemde admin açardı.

Uçtan uca hızlı kontrol (örnek dosyayı yükler ve sonucu bekler):

```bash
set -a && . ./.env && set +a
scripts/smoke.sh                       # doğrudan API
scripts/smoke.sh http://localhost:3000 # nginx üzerinden
```

## Arayüz

Giriş, yükleme ve geçmiş, canlı ilerleme, hata dağılımı ve hatalı kayıt tablosu, CSV indirme.
Görüntüler gerçek API'ye karşı alındı; telefon genişliğinde (360 px) de çalışır.

| Aktarımlar | Ayrıntı ve hatalar |
|---|---|
| ![Aktarımlar](web/docs/screenshots/imports-1280.png) | ![Ayrıntı](web/docs/screenshots/detail-errors-1280.png) |

İşlem sürerken: [masaüstü](web/docs/screenshots/detail-processing-1280.png) ·
[telefon](web/docs/screenshots/detail-processing-360.png) · [koyu tema](web/docs/screenshots/detail-errors-dark-1280.png)

## API

Taban yol `/api/v1`. `auth/login` ve `/health/*` dışındaki her uç `Authorization: Bearer <jwt>` ister.
Hatalar RFC 9457 Problem Details (`application/problem+json`) ve sabit bir `code` alanı taşır.

| Uç | Ne yapar |
|---|---|
| `POST /auth/login` | Kullanıcı adı + parola → JWT |
| `POST /imports` | CSV yükler (`multipart/form-data`, alan adı `file`) → `202 Accepted` + işlem numarası |
| `GET /imports` | Yüklenen dosyaların geçmişi (`page`, `pageSize`, `status`, `from`, `to`, `sort`) |
| `GET /imports/{id}` | Durum, sayaçlar, ilerleme yüzdesi |
| `GET /imports/{id}/summary` | Bitmiş işin özeti: süre, satır/sn, hata kodlarının dağılımı |
| `GET /imports/{id}/errors` | Hatalı kayıtlar, satır numarası ve tüm nedenleriyle (`afterRow`, `limit`, `errorType`) |
| `GET /imports/{id}/errors/export` | Hata raporu CSV (UTF-8 BOM, Excel'de güvenle açılır) |
| `GET /health/live`, `GET /health/ready` | Sağlık |

```bash
TOKEN=$(curl -s localhost:8080/api/v1/auth/login -H 'Content-Type: application/json' \
  -d "{\"username\":\"user1\",\"password\":\"$SEED_USER1_PASSWORD\"}" | jq -r .accessToken)

ID=$(curl -s localhost:8080/api/v1/imports -H "Authorization: Bearer $TOKEN" \
  -F file=@samples/customers-10k.csv | jq -r .id)

curl -s localhost:8080/api/v1/imports/$ID -H "Authorization: Bearer $TOKEN" | jq
curl -s "localhost:8080/api/v1/imports/$ID/errors?limit=5" -H "Authorization: Bearer $TOKEN" | jq
curl -s localhost:8080/api/v1/imports/$ID/errors/export -H "Authorization: Bearer $TOKEN" -o hatalar.csv
```

İşlem durumları: `Pending` → `Processing` → `Completed` (tüm satırlar aktarıldı) /
`PartiallyCompleted` (bir kısmı) / `Failed` (hiçbiri).

## Örnek dosya

[`samples/customers-10k.csv`](samples/README.md): 10.000 satır, bilerek kirli. Boş bir veritabanına
yüklendiğinde `PartiallyCompleted`: **9.208** aktarılır, **469** hatalı (geçersiz TCKN, e-posta,
telefon, tarih, eksik alan, bozuk satır), **323** dosya içi mükerrer. Bu sayılar bir testle sabitlenmiştir.
Elle denemek için her senaryonun temiz ve hatalı hâli [`test-data/`](test-data/README.md) altında;
yükleme sırası ve beklenen sonuçlar oradaki tabloda. Başka boyutta dosya üretmek için:

```bash
dotnet run --project tools/CustomerImport.CsvGenerator -- --rows 1000000 --invalid-rate 0.05 --duplicate-rate 0.03 --seed 7 -o 1m.csv
```

## Performans (ölçüm)

`scripts/benchmark.sh` ile; Release derlemesi, 4 vCPU / 16 GB RAM Linux, yerel PostgreSQL 16.15.
Ayrıntı ve sorgu planları: [ARCHITECTURE.md § 5–6](docs/ARCHITECTURE.md).

| Satır | Dosya | Yükleme yanıtı | İşleme | Satır/sn | API tepe belleği |
|---|---|---|---|---|---|
| 10.000 | 1,1 MB | 0,27 sn | 0,4 sn | 24.368 | 181 MB |
| 1.000.000 | 105 MB | 1,13 sn | 26,5 sn | 37.753 | 225 MB |

Dosya 100 kat büyürken bellek 181 → 225 MB: dosya hiçbir aşamada bütünüyle belleğe alınmıyor.
Ölçüm Docker dışında yapıldı; compose'daki `mem_limit: 512m` altında 1M satır ayrıca denenmedi.

## Geliştirme

Gereken: .NET SDK 10, PostgreSQL 16+ (ya da `docker compose up -d db`), Node 22 (arayüz için).

```bash
dotnet build
dotnet test tests/CustomerImport.UnitTests
TEST_DATABASE_URL="Host=localhost;Username=postgres;Password=postgres" dotnet test   # unit + entegrasyon

# API'yi yerelde çalıştırmak
export ConnectionStrings__Default="Host=localhost;Database=customer_import;Username=postgres;Password=postgres"
export Jwt__SigningKey="en-az-32-karakterlik-bir-anahtar-0123456789" \
  Seed__AdminPassword=admin Seed__User1Password=user1 Seed__User2Password=user2
dotnet run --project src/CustomerImport.Api
```

Entegrasyon testleri gerçek PostgreSQL kullanır (`COPY`, `ON CONFLICT`, `SKIP LOCKED` in-memory
sağlayıcılarda yok); her test sınıfı kendi veritabanını oluşturup siler. CI (GitHub Actions) her
push'ta biçim denetimi, derleme, tüm testler ve **satır ≥ %80, dal ≥ %80** coverage eşiğini çalıştırır;
ayrıca Docker imajlarını derleyip sistemi ayağa kaldırır ve örnek dosyayı API ile nginx üzerinden işletir.

Son ölçüm (`src/**`, migration'lar hariç): satır **%96,3**, dal **%91,6**; 345 unit + 138 entegrasyon
testi (arayüzde ayrıca 102 Vitest testi). Birim testleri CI'da bir kez de `Europe/Istanbul` saat
diliminde koşar. Paket art arda defalarca çalıştırıldı, kararsız test görülmedi.

## Varsayımlar

Kaynak tanımın açık bıraktığı noktalarda verilen kararlar; alan bazında ayrıntı [CSV kuralları](docs/csv-format.md)nda.

- **Mükerrer müşteri yalnız T.C. kimlik numarasıyla** belirlenir; müşteri numarası benzersiz değildir.
  Mükerrer satır atlanır ve sayılır, mevcut kayıt güncellenmez. Dosya içi tekrarda ilk satır kazanır.
- **Sekiz alanın sekizi de zorunludur.**
- **Satır numarası** dosyadaki fiziksel satırdır (başlık 1, ilk veri satırı 2).
- **Dosya:** UTF-8 (BOM olabilir), ilk satır başlık; ayraç `,` `;` ya da sekme (başlıktan algılanır);
  sütunlar ada göre eşlenir (büyük/küçük harf, boşluk, `_`, `-` duyarsız); satır sonu `\n` ya da `\r\n`.
- **Tarihler:** `yyyy-MM-dd`, `dd.MM.yyyy`, `dd/MM/yyyy`; kayıt tarihi saat içerebilir. Saat dilimi
  yoksa Türkiye saati. `MM/dd/yyyy` belirsiz olduğu için kabul edilmez.
- **Telefon:** Türkiye numarası; `0`, `90`, `+90` önekli yazımlar kabul edilir, `+90XXXXXXXXXX` saklanır.
- **Doğum tarihi** 1900'den önce ve bugünden sonra olamaz; kayıt tarihi gelecekte ve doğum tarihinden
  önce olamaz. Yaş sınırı yok.
- **Sınırlar:** 300 MB ve 1.000.000 veri satırı (yapılandırılabilir). CSV'deki "Created Date"
  müşterinin kayıt tarihi (`created_date`) olarak saklanır.
- **Aynı dosyanın yeniden yüklenmesi engellenmez;** satırları mükerrer sayılır.
- **Kullanıcı yönetimi kapsam dışı:** kayıt olma, parola sıfırlama yok; üç hazır deneme hesabı var (`admin`, `user1`, `user2`).

## Bilinen sınırlar

- Sistem tek süreçtir (API + işleyiciler). Birden çok kopya için gereken kalp atışı/toplayıcı kodlanmadı
  (ARCHITECTURE.md § 10).
- Tırnak içinde satır sonu desteklenmez. Kapanmayan bir tırnak, başka satırda "kapanan" bir tırnak ya
  da gerçekten çok satırlı bir alan işi o satırda durdurur; önceki satırlar aktarılmış kalır ve neden
  işin ayrıntısında gösterilir. Üçü birbirinden ayırt edilemez; sessizce satır kaybetmek yerine durmak
  seçildi.
- Veritabanı kesintisinde iş, kesinti ne kadar sürerse sürsün veritabanı dönünce kuyruğa geri verilir ve
  son kaydedilen satırdan devam eder. Açılışta veritabanı yoksa API yaklaşık bir dakika bekler. Aynı iş
  art arda 10 kez geçici hatayla düşerse (hiç geçmeyen bir kilit gibi) kaydedilen satırlarıyla nedeni
  yazılarak kapatılır.
- Saklanan dosyanın boyutu yüklemedekinden farklıysa (dosya kesilmiş ya da değiştirilmiş) iş işlenmez.
- Pasif bir hesabın varlığı `ACCOUNT_DISABLED` yanıtından anlaşılabilir (bilinçli tercih).
- Mükerrer kontrolü tüm sistem için tektir: bir operatör, yüklediği satırın `DUPLICATE_NATIONAL_ID_EXISTING`
  almasından o T.C. kimlik numarasının başka bir dosyada kayıtlı olduğunu öğrenebilir. Kural gereği
  (müşteri tektir); kayıtların kendisi ve sahibi gösterilmez.
- Yüklenen dosyalar ve hatalı satırların ham içeriği kişisel veri içerir ve süresiz saklanır; saklama
  politikası üretim notu olarak yazıldı.

## Depo düzeni

```text
src/CustomerImport.{Domain,Application,Infrastructure,Api}   katmanlar (bağımlılık içe doğru)
tests/CustomerImport.{UnitTests,IntegrationTests}           src ağacını aynalar
tools/CustomerImport.CsvGenerator                           örnek/kıyaslama dosyası üretici
web/                                                        arayüz
samples/                                                    örnek dosya ve beklenen sonuç
test-data/                                                  elle deneme dosyaları (temiz/hatalı) ve beklenen sonuçları
docs/ARCHITECTURE.md                                        mimari ve teknik tercihler
docs/{api,csv-format,data-model}.md                         API sözleşmesi, CSV kuralları, veri modeli
```

Geliştirme test-first ilerledi: her davranış önce kırmızı bir testle, sonra onu yeşile çeviren kodla
ayrı commit'lerde eklendi. Geliştirmede yapay zekâ destekli araçlar kullanıldı; tasarım kararları ve
kodun tamamı depo sahibinin sorumluluğundadır.
