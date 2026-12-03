# Test dosyaları

Arayüzden ya da API'den elle denemek için hazır CSV'ler. Her senaryonun bir **temiz** (hepsi aktarılır)
ve bir **hatalı** hâli var. Beklenen sonuçları `TestDataTests` sabitler.

## Yükleme sırası

Dosyaları **boş bir veritabanına, aşağıdaki sırayla** yükleyin. Sıra yalnız bir yerde önemli:
`test3_hatali.csv`'deki üç satır, `test1_temiz.csv`'nin aktardığı T.C. kimlik numaralarını kullanır ve
"sistemde zaten kayıtlı" senaryosunu bu sayede gösterir. Diğer dosyaların numaraları birbiriyle ve
`samples/` altındaki dosyalarla çakışmaz.

Veritabanını sıfırlamak için: `docker compose down -v && docker compose up -d`.

| # | Dosya | Ne dener | Durum | Toplam | Aktarılan | Hatalı | Mükerrer |
|---|---|---|---|---:|---:|---:|---:|
| 1 | `test1_temiz.csv` | Düz, geçerli kayıtlar | `Completed` | 15 | 15 | 0 | 0 |
| 2 | `test1_hatali.csv` | Her alan kuralı tek tek: boş müşteri no/ad/soyad, TCKN kontrol hanesi, 0 ile başlayan TCKN, e-posta, 9 haneli telefon, 1900 öncesi doğum, gelecekteki kayıt tarihi, doğumdan önce kayıt; bir satırda üç hata birden | `PartiallyCompleted` | 16 | 5 | 11 | 0 |
| 3 | `test2_temiz.csv` | Biçimler: `;` ayraç, UTF-8 BOM, CRLF satır sonu, karışık sütun sırası ve yazımı (`customer_id`, `FirstName`, `EMAIL`), fazladan sütun, araya boş satır, kabul edilen bütün tarih ve telefon yazımları, tırnak içinde `;` ve `"`, büyük harfli e-posta, baş/son boşluk, tekrar eden müşteri no | `Completed` | 12 | 12 | 0 | 0 |
| 4 | `test2_hatali.csv` | Biçim hataları: ABD tarihi (`04/13/1990`), 31 Şubat, okunamayan kayıt tarihi, yabancı telefon, boşluklu ve çift `@`'lı e-posta, 10 haneli ve harfli TCKN, 51 karakterlik müşteri no, eksik ve fazla sütunlu satır. Hiçbiri geçmez. | `Failed` | 12 | 0 | 12 | 0 |
| 5 | `test3_temiz.csv` | Benzersiz kayıtlar | `Completed` | 10 | 10 | 0 | 0 |
| 6 | `test3_hatali.csv` | Mükerrerlik: dosya içinde tekrar eden 3 TCKN, `test1_temiz`'den zaten kayıtlı 3 TCKN, hem hatalı hem mükerrer bir satır (hatalı sayılır), aynı müşteri no ile farklı TCKN (aktarılır) | `PartiallyCompleted` | 12 | 5 | 1 | 6 |
| 7 | `test4_temiz.csv` | 1.000 geçerli satır | `Completed` | 1.000 | 1.000 | 0 | 0 |
| 8 | `test4_hatali.csv` | 1.000 satır, %10 hatalı, %5 tekrar | `PartiallyCompleted` | 1.000 | 849 | 95 | 56 |
| 9 | `10bin_1_hatali.csv` | 10.000 satır, %5 hatalı, %3 tekrar | `PartiallyCompleted` | 10.000 | 9.169 | 544 | 287 |
| 10 | `10bin_2_hatali.csv` | 10.000 satır, %15 hatalı, %8 tekrar | `PartiallyCompleted` | 10.000 | 7.650 | 1.565 | 785 |

Her dosyada `Toplam = Aktarılan + Hatalı + Mükerrer`. Satır satır hata kodları arayüzde işin ayrıntısında
ya da `GET /api/v1/imports/{id}/errors` ile görülür.

## Nasıl üretildi

- `test1`–`test3`: elle tasarlandı; her satırın beklenen hata kodu bellidir. Kayıt tarihleri 2020
  sonrasındandır (İstanbul'da yaz saati uygulamasının olmadığı yıllar).
- `test4` ve `10bin`: projenin kendi üreteciyle, sabit tohumla:

```bash
dotnet run --project tools/CustomerImport.CsvGenerator -- --rows 1000  --invalid-rate 0    --duplicate-rate 0    --seed 41  -o test-data/test4_temiz.csv
dotnet run --project tools/CustomerImport.CsvGenerator -- --rows 1000  --invalid-rate 0.10 --duplicate-rate 0.05 --seed 42  -o test-data/test4_hatali.csv
dotnet run --project tools/CustomerImport.CsvGenerator -- --rows 10000 --invalid-rate 0.05 --duplicate-rate 0.03 --seed 101 -o test-data/10bin_1_hatali.csv
dotnet run --project tools/CustomerImport.CsvGenerator -- --rows 10000 --invalid-rate 0.15 --duplicate-rate 0.08 --seed 202 -o test-data/10bin_2_hatali.csv
```

Dosyalar git'te bayt bayt saklanır (`.gitattributes`): `test2_temiz.csv`'nin BOM'u ve CRLF satır sonları
denediği şeyin parçasıdır.
