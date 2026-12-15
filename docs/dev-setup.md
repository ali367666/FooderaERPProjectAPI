# Proqramı yeni kompüterdə qaldırmaq (PostgreSQL)

Lazım olanlar: **Docker Desktop**, **.NET 8 SDK**, **Node.js**.

## 1. Şifrələr faylı

Layihənin əsas qovluğunda `.env.example` faylını `.env` adı ilə kopyalayın və üç şifrəni özünüz yazın
(sınaq kompüteri üçün istənilən sadə söz olar). `.env` heç vaxt GitHub-a getmir.

```powershell
Copy-Item .env.example .env
notepad .env
```

## 2. Xidmətləri qaldırın (PostgreSQL, Redis, MinIO, Seq)

```powershell
docker compose up -d
```

PostgreSQL-i ayrıca quraşdırmaq lazım deyil, Docker onu özü yükləyib işə salır.

## 3. API ayarı

`src/API/appsettings.Development.json` faylı GitHub-a getmir, onu yaradın (və ya işi təhvil verən kəsdən alıb yalnız
şifrəni dəyişin). Vacib sətirlər:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5433;Database=foodera;Username=postgres;Password=POSTGRES_ŞİFRƏSİ"
  },
  "Database": { "MigrateOnStartup": true },
  "Redis": { "ConnectionString": "localhost:6380" }
}
```

`Password` 1-ci addımdakı `POSTGRES_PASSWORD` ilə eyni olmalıdır. Redis məcburi deyil: sətri silsəniz, proqram yaddaşda
keşləyir. `MigrateOnStartup` cədvəlləri ilk açılışda özü yaradır. Baza boş başlayır, köhnə SQL Server məlumatı köçmür.

## 4. İşə salın

API-ni Visual Studio-da açın. Ekranlar üçün:

```powershell
cd FrontEndCode
npm install
npm run dev
```
