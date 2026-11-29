# Örnek dosyalar

`customers-10k.csv` — ödevin istediği en az 10.000 kayıtlık örnek. Bilerek kirli: geçersiz T.C.
kimlik numarası, bozuk e-posta/telefon, boş zorunlu alan, gelecekteki doğum tarihi, okunamayan tarih,
eksik sütunlu satır ve dosya içinde tekrar eden T.C. kimlik numaraları içerir.

Üretim (sabit tohum, her seferinde birebir aynı dosya):

```bash
dotnet run --project tools/CustomerImport.CsvGenerator -- \
  --rows 10000 --invalid-rate 0.05 --duplicate-rate 0.03 --seed 2026 -o samples/customers-10k.csv
```

Boş bir veritabanına yüklendiğinde beklenen sonuç (`SampleFileTests` bunu sabitler):

| Alan | Değer |
|---|---|
| `status` | `PartiallyCompleted` |
| `totalRows` | 10.000 |
| `successRows` | 9.208 |
| `invalidRows` | 469 |
| `duplicateRows` | 323 (`DUPLICATE_NATIONAL_ID_IN_FILE`) |

Aynı dosya ikinci kez yüklenirse geçerli 9.531 satırın tamamı (9.208 + dosya içi 323 tekrar)
`DUPLICATE_NATIONAL_ID_EXISTING` ile mükerrer sayılır, 469 satır yine hatalıdır ve durum `Failed`
olur (hiçbir satır aktarılmadı).
