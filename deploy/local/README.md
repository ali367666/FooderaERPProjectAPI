# Foodera — restoranda yerli quraşdırma

Proqram restoranın öz kompüterində işləyir; kassa və ofisiant planşetləri ona restoranın Wi-Fi / kabel
şəbəkəsi ilə qoşulur. İnternet lazım deyil. Restoran kompüterinə Visual Studio, .NET, Node, SQL Server və
Docker **quraşdırılmır** — hamısı paketin içindədir.

Buluda sinxronlaşma hələ yoxdur (bax `docs/offline/Design.md`).

## 1. Bir dəfəlik: lisenziya açarları (yalnız sizdə)

```powershell
dotnet run --project src/API -- --generate-license-keypair
```

- `Licensing:PrivateKeyPem` — yalnız mərkəzi serverdə. Restorana heç vaxt verilmir.
- `Licensing:PublicKeyPem` — ayrıca `.pem` faylında saxlayın, paketə o qoyulur.

Açarları itirməyin: yeni cüt yaratsanız, köhnə açarla imzalanmış lisenziyalar işləməyəcək.

## 2. Paketi yığmaq (sizin kompüterdə)

Lazımdır: .NET SDK, Node.js, PostgreSQL qovluğu (quraşdırılmış və ya "binaries" zip-dən açılmış).

```powershell
.\deploy\local\build-package.ps1 -LicensePublicKeyFile C:\keys\foodera-public.pem
```

Nəticə: `deploy\local\package` qovluğu. Onu fləşkartla restorana aparın.

## 3. Restoranda quraşdırmaq (bir dəfə)

Tələb: Windows 10/11 64-bit, routerdə sabit lokal IP, şəbəkə növü **Private**.

Paket qovluğunu restoran kompüterinə köçürün, `qurasdir.cmd` faylına sağ klik → **Run as administrator**.
Və ya PowerShell-i **administrator** kimi açın, paket qovluğuna keçin:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup.ps1
```

Skript administrator hesabını soruşur, sonra hər şeyi özü qurur. USB/COM ilə qoşulmuş printer və ya tərəzi
varsa `-WithDeviceAgent` əlavə edin və `C:\Foodera\agent\appsettings.json` faylında cihazı yazın
(bax `src/DeviceAgent/README.md`).

Sonra:

1. `http://localhost:3000` → administratorla daxil olun → **Şirkətlər** → restoranın şirkətini yaradın.
   **Company Code mərkəzi serverdəki ilə eyni olmalıdır** — lisenziya açarı şirkəti bu kodla tanıyır.
2. Mərkəzi serverdə: Şirkətlər → Lisenziya → **Yerli** → **Ödənildi, uzat** → **Açar yarat**.
3. Restoranda: `http://localhost:3000/license` → açarı yapışdırın → **Aktivləşdir**.
4. Terminallarda brauzerdə: `http://<server IP>:3000`.

Kompüter yenidən yananda hər şey özü açılır; Windows-a daxil olmaq lazım deyil.

## Hər ay

Ödəniş alanda mərkəzi serverdə **Ödənildi, uzat** → **Açar yarat** → yeni açarı restorana göndərin.
Restoran onu `/license` səhifəsində daxil edir.

## Harada nə var (`C:\Foodera`)

| Qovluq | Nədir |
|---|---|
| `api`, `web`, `agent`, `node`, `pgsql` | proqram (yeniləmədə `pgsql`-dən başqa hamısı dəyişir) |
| `config\appsettings.Local.json` | bu quraşdırmanın ayarları və parolları |
| `data` | baza, şəkillər, açarlar, loglar, ehtiyat nüsxələr |

## Ehtiyat nüsxə

Hər gün saat 03:00-da avtomatik (`data\backups`, son 14). Əl ilə: `C:\Foodera\backup.ps1` (administrator).
**Nüsxələri vaxtaşırı başqa diskə köçürün** — kompüter xarab olsa, eyni diskdəki nüsxə də gedir.

Bazanı nüsxədən qaytarmaq (API dayandırılmış halda; mövcud məlumatın üstünə yazır):

```powershell
C:\Foodera\pgsql\bin\pg_restore.exe -h 127.0.0.1 -U postgres -d foodera --clean --if-exists C:\Foodera\data\backups\foodera-TARIX.dump
```

Parol `config\appsettings.Local.json` faylındadır.

## Silmək

Paket qovluğunda `sil.cmd` → sağ klik → **Run as administrator**, sonra `SIL` yazın. Proqram bütün məlumatları ilə silinir;
əvvəlcə son nüsxə masaüstünə (`Foodera-son-nusxe`) qoyulur. Həmin nüsxədə parollar var, lazım olmayanda silin.

## Yeniləmə

Yeni paketi köçürün və onun qovluğundan (administrator, iş saatından kənar):

```powershell
powershell -ExecutionPolicy Bypass -File .\update.ps1
```

Alınmasa: köhnə proqram `C:\Foodera\previous` qovluğundadır. Xidmətləri dayandırın, qovluqları geri köçürün və
yeniləmədən əvvəl alınmış nüsxəni qaytarın.
