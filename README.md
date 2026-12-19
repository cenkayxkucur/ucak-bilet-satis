# SkyBilet — Uçak Bileti Satış Sistemi

SBR 114 Web Programlama Altyapıları II dönem projesi. ASP.NET Core MVC (.NET 10) · PostgreSQL 17 · EF Core (**DB-First**) · Bootstrap 5 · jQuery/AJAX.

## Klasörler
- `db/`: Önce yazılan veritabanı scriptleri: `01_schema.sql` (şema), `02_seed.sql` (demo verisi), `03_kisit_testleri.sql` (kısıt testleri).
- `UcakBiletSatisi/`: MVC web uygulaması. `Models/Entities` scaffold ile üretildi; elle değiştirilmez.
- `YarisTesti/`: Eş zamanlılık testi. N görev aynı koltuğa aynı anda saldırır; sadece 1'i kazanır.

## Kurulum
1. PostgreSQL'de veritabanını oluştur:
   ```sql
   CREATE DATABASE ucakbilet LOCALE_PROVIDER icu ICU_LOCALE 'tr-TR' LOCALE 'tr-TR' TEMPLATE template0;
   ```
2. Uygulama kullanıcısını oluştur:
   ```sql
   CREATE ROLE ucakbilet_app LOGIN;
   ```
   Şifresini psql'de `\password ucakbilet_app` ile belirle.
3. `db/01_schema.sql` ve `db/02_seed.sql` dosyalarını sırayla çalıştır.
4. Bağlantı dizesini user-secrets'a kaydet. `UcakBiletSatisi` klasöründe:
   ```
   dotnet user-secrets set "ConnectionStrings:UcakBilet" "Host=localhost;Database=ucakbilet;Username=ucakbilet_app;Password=…"
   ```
5. Uygulamayı başlat (`UcakBiletSatisi` klasöründe):
   - Normal mod: `dotnet run` → https://localhost:7037
   - Demo modu (koltuk kilidi 1 dakika): `dotnet run --launch-profile demo`
6. Yarış testi (repo kökünde):
   ```
   dotnet run --project YarisTesti -- 20
   ```

## Roller
- **Admin:** her şey; havayolu ve uçak tipi yönetimi, kullanıcı rolleri, panel.
- **Personel:** uçuş yönetimi, yolcu listeleri, soruları cevaplama.
- **Musteri:** kayıt olan herkes; koltuk kilitleme, bilet satın alma/iptal, soru sorma.
- **Ziyaretçi (rol değil):** satın almaya kadar her şeyi görebilir.

Ayrıntılı anlatım: proje raporu (RAPOR.pdf).
