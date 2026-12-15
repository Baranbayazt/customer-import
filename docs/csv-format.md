# Sözleşme — CSV Biçimleri ve Doğrulama Kuralları

İki dosya biçimi var: (A) sisteme **giren** müşteri dosyası, (B) sistemden **çıkan** hata raporu.
Kaynak tanımın açık bıraktığı ayrıntılar varsayımla dolduruldu; varsayımların özeti README'dedir.

---

## A. Girdi: müşteri dosyası

### Dosya düzeyi

| Özellik | Kural | Uymazsa |
|---|---|---|
| Uzantı | `.csv` | Yükleme reddi `FILE_NOT_CSV` |
| Kodlama | UTF-8; baştaki BOM kabul edilir | Yükleme reddi `FILE_NOT_CSV` |
| Boyut | ≤ 300 MB (yapılandırılabilir) | `FILE_TOO_LARGE` |
| İlk satır | Başlık satırı | `HEADER_INVALID` |
| Ayraç | `,` `;` ya da sekme; başlık satırından algılanır | — |
| Satır sonu | `\n` ya da `\r\n` | — |
| Tırnaklama | RFC 4180: alan `"…"` içinde olabilir; iç tırnak `""` | Satır hatası `MALFORMED_ROW` |
| Tırnak içinde satır sonu | Desteklenmez: kapanmayan ya da başka satırda "kapanan" tırnaktan ayırt edilemez ve müşteri alanlarının hiçbiri satır sonu içermez | İşlem o satırda durur; önceki satırlar aktarılmış kalır, neden işin ayrıntısında yazar |
| Başlıkta açık kalan tırnak | — | Yükleme reddi `HEADER_INVALID` |
| Veri satırı | 1 – 1.000.000 | `FILE_EMPTY` / `TOO_MANY_ROWS` |

### Başlık satırı

Sekiz sütun zorunludur. Eşleme **ada göre** yapılır: sıra önemsiz; büyük/küçük harf, boşluk, alt
çizgi ve tire duyarsız (`Customer ID` = `CustomerId` = `customer_id`). Fazladan sütunlar yok sayılır.: başlık adlarının ödev tablosundaki İngilizce
adlar olduğu varsayıldı.

```text
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
```

### Satır düzeyi kurallar

Değerler önce baş-son boşluktan arındırılır. Bir satırdaki **tüm** ihlaller toplanır.

| Alan | Kural | Normalizasyon | Hata kodu |
|---|---|---|---|
| **Customer ID** | Zorunlu; 1–50 karakter | Kırpma | `REQUIRED_CUSTOMER_ID`, `CUSTOMER_ID_TOO_LONG` |
| **First Name** | Zorunlu; 1–100 karakter | Kırpma | `REQUIRED_FIRST_NAME`, `FIRST_NAME_TOO_LONG` |
| **Last Name** | Zorunlu; 1–100 karakter | Kırpma | `REQUIRED_LAST_NAME`, `LAST_NAME_TOO_LONG` |
| **National ID** | Zorunlu; tam 11 rakam; ilk hane ≠ 0 | — | `REQUIRED_NATIONAL_ID`, `INVALID_NATIONAL_ID_FORMAT` |
| | 10. ve 11. kontrol haneleri doğru | — | `INVALID_NATIONAL_ID_CHECKSUM` |
| **Email** | Zorunlu; ≤ 254 karakter; tek `@`; iki yanı dolu; alan adında nokta; boşluk yok | Küçük harf | `REQUIRED_EMAIL`, `INVALID_EMAIL` |
| **Phone** | Zorunlu; ayıklandıktan sonra 10 haneli TR numarası | `+90XXXXXXXXXX` | `REQUIRED_PHONE`, `INVALID_PHONE` |
| **Birth Date** | Zorunlu; geçerli tarih; bugünden sonra değil; 1900-01-01'den önce değil | `date` | `REQUIRED_BIRTH_DATE`, `INVALID_BIRTH_DATE`, `BIRTH_DATE_OUT_OF_RANGE` |
| **Created Date** | Zorunlu; geçerli tarih ya da tarih-saat; şimdiden sonra değil | UTC `timestamptz` | `REQUIRED_CREATED_DATE`, `INVALID_CREATED_DATE`, `CREATED_DATE_IN_FUTURE` |
| *(alanlar arası)* | Created Date ≥ Birth Date | — | `CREATED_DATE_BEFORE_BIRTH_DATE` |
| *(satır yapısı)* | Sütun sayısı başlıkla aynı; tırnaklar dengeli | — | `MALFORMED_ROW` |

### T.C. kimlik numarası algoritması

`d1…d11` haneler olmak üzere:

```text
d1 ≠ 0
d10 = ((d1 + d3 + d5 + d7 + d9) × 7 − (d2 + d4 + d6 + d8)) mod 10
d11 = (d1 + d2 + … + d10) mod 10
```

**Uygulama tuzağı:** Ara değer negatif olabilir; C#'ta `%` negatif sayıda negatif döner. Sonuç
`((x % 10) + 10) % 10` ile 0–9 aralığına çekilmelidir.

Test vektörleri:

| Değer | Beklenen | Neden |
|---|---|---|
| `10000000146` | geçerli | Yaygın test numarası |
| `12345678950` | geçerli | |
| `19090909018` | geçerli | Ara değer negatif (−29) — mod tuzağını yakalar |
| `99999999990` | geçerli | Yabancı kimlik aralığı (99 ile başlar), aynı algoritma |
| `10000000147` | `INVALID_NATIONAL_ID_CHECKSUM` | 11. hane yanlış |
| `10000000156` | `INVALID_NATIONAL_ID_CHECKSUM` | 10. hane yanlış |
| `01234567890` | `INVALID_NATIONAL_ID_FORMAT` | 0 ile başlıyor |
| `1234567890` | `INVALID_NATIONAL_ID_FORMAT` | 10 hane |
| `1234567890A` | `INVALID_NATIONAL_ID_FORMAT` | Rakam değil |

### Kabul edilen tarih biçimleri

Kültürden bağımsız, tam eşleşmeyle ayrıştırılır.

| Alan | Biçimler |
|---|---|
| Birth Date | `yyyy-MM-dd`, `dd.MM.yyyy`, `dd/MM/yyyy` |
| Created Date | Yukarıdakiler + `yyyy-MM-dd HH:mm:ss`, `yyyy-MM-ddTHH:mm:ss`, `yyyy-MM-ddTHH:mm:ssZ`, `yyyy-MM-ddTHH:mm:sszzz`, `dd.MM.yyyy HH:mm:ss` |

Saat dilimi belirtilmemiş değerler `Europe/Istanbul` kabul edilir ve UTC'ye çevrilir.
`MM/dd/yyyy` (ABD yazımı) **bilerek kabul edilmez**: `03/04/2024` gibi değerlerde `dd/MM` ile
ayırt edilemez.

### Kabul edilen telefon yazımları

Rakam dışındaki her karakter atılır; sonra önek soyulur.

| Girdi | Sonuç |
|---|---|
| `05321234567` | `+905321234567` |
| `5321234567` | `+905321234567` |
| `+90 532 123 45 67` | `+905321234567` |
| `90 (532) 123-45-67` | `+905321234567` |
| `0212 555 12 34` | `+902125551234` (sabit hat da kabul) |
| `532123456` | `INVALID_PHONE` (9 hane) |
| `+44 20 7946 0958` | `INVALID_PHONE` (TR değil) |

### Mükerrerlik

Sekiz alanın **sekizi de zorunludur** (2026-11-29). Mükerrerliğin tek anahtarı T.C. kimlik
numarasıdır; müşteri numarası benzersiz değildir.

| Kod | Koşul |
|---|---|
| `DUPLICATE_NATIONAL_ID_IN_FILE` | Aynı T.C. kimlik no bu dosyada daha önceki bir satırda aktarıldı |
| `DUPLICATE_NATIONAL_ID_EXISTING` | Aynı T.C. kimlik no sistemde başka bir dosyadan kayıtlı |

Mükerrerlik kontrolü yalnızca **doğrulamadan geçen** satırlara
uygulanır: geçersiz bir satır mükerrer sayılmaz, hatalı sayılır.

### Sayım kuralları

- **Satır numarası** = dosyadaki fiziksel satır; başlık 1, ilk veri satırı 2. Boş satırlar
  da sayılır.
- Tamamen boş satırlar atlanır; hiçbir sayaca girmez.
- `total = success + invalid + duplicate` (işlem bittiğinde).

### Örnek

```csv
Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
C-000001,Ayşe,Yılmaz,10000000146,ayse.yilmaz@ornek.com,05321234567,1990-04-12,2024-01-15
C-000002,Mehmet,"Öztürk, Jr.",12345678950,mehmet@ornek.com,+90 533 765 43 21,12.08.1985,2024-01-15 09:30:00
C-000003,Zeynep,Kaya,10000000147,zeynep@@ornek,5551234,2030-01-01,2024-01-16
C-000001,Ali,Demir,19090909018,ali@ornek.com,05441112233,1978-11-03,2024-01-16
C-000005,Ayşe,Yılmaz,10000000146,ayse2@ornek.com,05321234568,1990-04-12,2024-01-17
```

| Satır | Sonuç |
|---|---|
| 2 | Aktarılır |
| 3 | Aktarılır (tırnaklı alan, noktalı tarih, saatli kayıt tarihi) |
| 4 | `Validation`: `INVALID_NATIONAL_ID_CHECKSUM`, `INVALID_EMAIL`, `INVALID_PHONE`, `BIRTH_DATE_OUT_OF_RANGE`, `CREATED_DATE_BEFORE_BIRTH_DATE` |
| 5 | Aktarılır — müşteri numarası 2. satırla aynı ama TCKN farklı; ayrı müşteri |
| 6 | `Duplicate`: `DUPLICATE_NATIONAL_ID_IN_FILE` (TCKN 2. satırla aynı) |

---

## B. Çıktı: hata raporu

`GET /imports/{id}/errors/export` yanıtı.

| Özellik | Değer |
|---|---|
| Kodlama | UTF-8, **BOM ile** (Excel'de Türkçe karakterler bozulmasın) |
| Ayraç | `,` |
| Satır sonu | `\r\n` |
| Sıra | `row_number` artan |

```csv
Row Number,Error Type,Error Codes,Error Message,Raw Line
4,Validation,INVALID_NATIONAL_ID_CHECKSUM|INVALID_EMAIL|INVALID_PHONE|BIRTH_DATE_OUT_OF_RANGE|CREATED_DATE_BEFORE_BIRTH_DATE,"T.C. kimlik numarasının kontrol haneleri hatalı. E-posta adresi geçersiz. Telefon numarası geçersiz. Doğum tarihi geçerli aralıkta değil. Kayıt tarihi doğum tarihinden önce olamaz.","C-000003,Zeynep,Kaya,10000000147,zeynep@@ornek,5551234,2030-01-01,2024-01-16"
6,Duplicate,DUPLICATE_NATIONAL_ID_IN_FILE,"T.C. kimlik numarası bu dosyada daha önce geçti.","C-000005,Ayşe,Yılmaz,10000000146,ayse2@ornek.com,05321234568,1990-04-12,2024-01-17"
```

- Birden çok hata kodu `|` ile ayrılır.
- **Formül enjeksiyonu koruması:** Bir alan `=`, `+`, `-`, `@`, sekme ya da satır başı
  karakteriyle başlıyorsa başına tek tırnak (`'`) eklenir.
- Dışa aktarımda `Raw Line` **maskelenmez** — operatörün satırı düzeltebilmesi için tam içerik
  gerekir; uç yetkilidir ve yalnız dosyanın sahibine açıktır. Liste ucunda da maskeleme yoktur (2026-11-29).
