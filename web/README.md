# Customer Import — Web arayüzü

Operatörün CSV müşteri dosyası yükleyip aktarımı izlediği küçük panel: giriş, aktarımlar
(yükleme + geçmiş) ve aktarım ayrıntısı. Arka uca yeni uç eklemez; yalnız `/api/v1` uçlarını kullanır.
Ekranlar ve durumlar: [`specs/001-csv-musteri-aktarimi/contracts/ui.md`](../specs/001-csv-musteri-aktarimi/contracts/ui.md).

## Çalıştırma

```bash
npm install
npm run dev        # http://localhost:5173 — /api istekleri http://localhost:8080'e iletilir
npm test -- --run  # Vitest + Testing Library
npm run lint       # ESLint (typescript-eslint + react-hooks)
npm run build      # tsc --noEmit + vite build → dist/
```

Docker: `docker build -t customer-import-web .` — nginx statik dosyaları sunar, `/api/` ve
`/health/` isteklerini `http://api:8080`'e iletir (tek köken, CORS gerekmez).

## Tasarım kararları

- **Az ekran, eksiksiz durum.** Her veri isteğinin iskelet, boş, hata (yeniden dene) ve dolu hâli var;
  her API hata kodu Türkçe, eyleme dönük bir cümleye çevrilir, ham kod gösterilmez.
- **Tek vurgu rengi, belirteçlerle stil.** Renk, boşluk, yazı ölçüsü `styles/tokens.css`'te;
  koyu tema yalnız belirteçlerin `prefers-color-scheme: dark` karşılığı. UI kütüphanesi yok;
  `components/ui/` altında sekiz küçük bileşen.
- **Veri için tipografi.** IBM Plex Sans + Plex Mono (işlem no, ham satır); sayılarda
  `tabular-nums` ve `tr-TR` biçimi — canlı sayaçlar zıplamaz, sütunlar hizalı kalır.
- **Durum yalnız renkle anlatılmaz.** Rozetlerde ikon + metin, ilerleme çubuğunda `role="progressbar"`.
- **Yoklama ölçülü.** Bekleyen/işlenen iş varken 2 sn'de bir; iş bitince ve sekme arka plandayken durur.
- **Büyük hata listeleri.** `afterRow` ile anahtar tabanlı "Daha fazla yükle"; DOM'da yalnız yüklenen sayfalar.
- **Gerçek yükleme yüzdesi** `XMLHttpRequest` ile (fetch'te yükleme ilerlemesi yok); CSV indirme
  `Authorization` başlığı gerektiği için `fetch` + blob ile.
- **Oturum** bellekte ve `sessionStorage`'da; 401 gelince oturum düşer, giriş ekranı nedenini söyler.
- **Dar ekran.** 360 px'te tablolar yatay kayar, sayaç kartları 2×2 olur.

## Ekran görüntüleri

Gerçek API'ye karşı (`samples/customers-10k.csv` ve üretilmiş 300.000 satırlık dosyalar) Playwright ile
alındı; `docs/screenshots/`.

| Aktarımlar | İşlenirken | Hatalı kayıtlar |
|---|---|---|
| ![](docs/screenshots/imports-1280.png) | ![](docs/screenshots/detail-processing-1280.png) | ![](docs/screenshots/detail-errors-1280.png) |
