# Integra ERP — restoranda yerli quraşdırma

Proqram restoranın öz kompüterində işləyir; kassa və ofisiant planşetləri ona restoranın Wi-Fi / kabel
şəbəkəsi ilə qoşulur. İnternet lazım deyil. Restoran kompüterinə Visual Studio, .NET, Node, SQL Server və
Docker **quraşdırılmır** — hamısı paketin içindədir.

Bulud bağlantısı: paneldə **Bulud bağlantısı** səhifəsi (bax `docs/offline/Design.md`).

## 1. Bir dəfəlik: lisenziya açarları (yalnız sizdə)

```powershell
dotnet run --project src/API -- --generate-license-keypair
```

Avtomatik yeniləmə üçün ayrıca bir cüt açar (bir dəfə):

```powershell
.\deploy\local\new-update-key.ps1 -Folder C:\keys
```

`update-private-key.xml` yalnız sizdə qalır — buluda da verilmir.

- `Licensing:PrivateKeyPem` — yalnız mərkəzi serverdə. Restorana heç vaxt verilmir.
- `Licensing:PublicKeyPem` — ayrıca `.pem` faylında saxlayın, paketə o qoyulur.

Açarları itirməyin: yeni cüt yaratsanız, köhnə açarla imzalanmış lisenziyalar işləməyəcək.

## 2. Paketi yığmaq (sizin kompüterdə)

Lazımdır: .NET SDK, Node.js, PostgreSQL qovluğu (quraşdırılmış və ya "binaries" zip-dən açılmış).

```powershell
.\deploy\local\build-package.ps1 -LicensePublicKeyFile C:\keys\foodera-public.pem -UpdatePublicKeyFile C:\keys\update-public-key.xml
```

Nəticə: `deploy\local\package` qovluğu. Onu fləşkartla restorana aparın.

## 3. Restoranda quraşdırmaq (bir dəfə)

Tələb: Windows 10/11 64-bit, routerdə sabit lokal IP, şəbəkə növü **Private**.

Paket qovluğunu restoran kompüterinə köçürün, `qurasdir.cmd` faylını iki dəfə klikləyin və Windows soruşanda **Yes** deyin.
Və ya PowerShell-i **administrator** kimi açın, paket qovluğuna keçin:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup.ps1
```

Restoran serverində **platforma administratoru yaradılmır**. Skript mərkəzi panelin ünvanını və qoşulma kodunu
soruşur; şirkət, istifadəçilər, menyu buluddan enir. USB/COM ilə qoşulmuş printer və ya tərəzi varsa
`-WithDeviceAgent` əlavə edin və `C:\Foodera\agent\appsettings.json` faylında cihazı yazın
(bax `src/DeviceAgent/README.md`).

Əvvəlcə mərkəzi paneldə (superadmin ilə):

1. **Şirkətlər** → şirkəti, filialı və şirkətin administratorunu yaradın.
2. Lisenziya → **Yerli** → **Ödənildi, uzat** → **Açar yarat**, sonra monitor açarlarını yaradın.
3. **Bulud bağlantısı** → filialı seçin → **Qoşulma kodu yarat**.

Restoranda:

1. Quraşdırma zamanı ünvanı və kodu yazın (alınmasa, sonra `buluda-qos.cmd`).
2. Server kompüterində `http://localhost:3000/license` → lisenziya açarı → **Aktivləşdir**.
3. Hər monitorda `http://<server IP>:3000` → monitor açarı ilə qeydiyyat.

### https və proqramı cihaza "quraşdırmaq" (PWA)

Quraşdırma serverdə öz sertifikat mərkəzini yaradır. Server kompüteri ona özü etibar edir. Hər **yeni cihazda bir dəfə**:
`http://<server IP>:3080` açın, sertifikatı quraşdırın, sonra `https://<server IP>` ünvanı ilə işləyin və brauzerdən
"Quraşdır" seçin. Ünvan dəyişdikdə monitor yenidən qeydiyyat istəyir, ona görə cihazı əvvəldən `https` ilə qeydiyyatdan
keçirin. Server IP-si dəyişsə: `https-yenile.cmd`.

Bulud olmadan sınaq üçün: `setup.ps1 -WithAdministrator` (server öz administratorunu yaradır).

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

Nüsxələr **şifrəlidir** (`.enc`): kompüterdə yalnız açıq açar var, onunla nüsxə yaratmaq olur, oxumaq olmur.
Quraşdırma bitəndə masaüstündə `IntegraERP-berpa-acari.xml` faylı yaranır: **onu USB-yə və ya başqa kompüterə köçürüb bu kompüterdən silin.**
O fayl olmasa, nüsxəni heç kim aça bilməz; onu tapan isə bütün nüsxələri oxuya bilər.
Köhnə quraşdırmada açar yoxdursa: `C:\Foodera\new-backup-key.ps1` (administrator).

Nüsxəni açmaq:

```powershell
C:\Foodera\decrypt-backup.ps1 -File C:\Foodera\data\backups\foodera-TARIX.dump.enc -Key E:\IntegraERP-berpa-acari.xml
```

Bazanı açılmış nüsxədən qaytarmaq (API dayandırılmış halda; mövcud məlumatın üstünə yazır):

```powershell
C:\Foodera\pgsql\bin\pg_restore.exe -h 127.0.0.1 -U postgres -d foodera --clean --if-exists C:\Foodera\data\backups\foodera-TARIX.dump
```

Parol `config\appsettings.Local.json` faylındadır. İlk administratorun parolu orada saxlanmır (ilk açılışdan sonra silinir);
baza sıfırlanıb administrator yenidən yaradılacaqsa, `Seed:SuperAdminPassword` müvəqqəti geri yazılmalıdır.

## Təhlükəsizlik

- API öz ayrıca Windows hesabı ilə (`NT SERVICE\FooderaApi`) işləyir; şəbəkəyə baxan veb proqram (`LocalService`) `config` və `data\keys` fayllarını oxuya bilmir.
- Firewall yalnız restoranın öz şəbəkəsinə (`LocalSubnet`) açıqdır.
- Köhnə quraşdırma növbəti `update.ps1` ilə eyni qorumanı alır.
- Diski BitLocker ilə şifrələmək tövsiyə olunur: kompüterə fiziki giriş olarsa, başqa qorunma kömək etmir.

## Silmək

Paket qovluğunda `sil.cmd` → sağ klik → **Run as administrator**, sonra `SIL` yazın. Proqram bütün məlumatları ilə silinir;
əvvəlcə son nüsxə masaüstünə (`IntegraERP-son-nusxe`) qoyulur. Həmin nüsxədə parollar var, lazım olmayanda silin.

## Yeniləmə

### Avtomatik (restoran buluda qoşulubsa və paket açarla yığılıbsa)

Sizin kompüterdə:

```powershell
.\deploy\local\build-package.ps1 -LicensePublicKeyFile C:\keys\foodera-public.pem -UpdatePublicKeyFile C:\keys\update-public-key.xml -Output C:\build\package
```

```powershell
.\deploy\local\publish-update.ps1 -Package C:\build\package -PrivateKeyFile C:\keys\update-private-key.xml -Output C:\build\release
```

1. **Əvvəl bulud serverini** yeni versiyaya keçirin.
2. `C:\build\release` içindəki üç faylı bulud serverində bir qovluğa qoyun və `appsettings`-də `Updates:Path` həmin qovluğu göstərsin.
3. Restoran serveri paketi özü yükləyir və admin paneldə "Yeni versiya hazırdır" yazısı çıxır. Administrator
   **server kompüterində** **İndi yenilə** basır (açıq növbə olmamalıdır). 7 gün basılmasa, gecə 04:00–06:00 arasında
   özü quraşdırılır.
   Yeni versiya açılmasa, köhnə proqram və baza özü qaytarılır. Loq: `C:\Foodera\data\logs\update.log`.

Alınmayan buraxılış ikinci dəfə yoxlanmır: düzəldib daha böyük versiya nömrəsi ilə yenidən dərc edin.
Bulud yenilənib restoran hələ yenilənməyibsə, satış davam edir, sinxron isə yeniləmədən sonra bərpa olunur.

### Əl ilə

Yeni paketi köçürün və onun qovluğundan (administrator, iş saatından kənar):

```powershell
powershell -ExecutionPolicy Bypass -File .\update.ps1
```

Alınmasa skript köhnə proqramı və bazanı özü qaytarır.

## Tətbiq kimi quraşdırmaq (ikonla, ayrıca pəncərə)

Hər kompüterdə lazım olan ekranı Chrome və ya Edge-də açın, sonra menyu → **"Səhifəni tətbiq kimi quraşdır"**
(Edge: Tətbiqlər → "Bu saytı tətbiq kimi quraşdır"):

| Kompüter | Açılan ünvan | Tətbiqin adı |
|---|---|---|
| Admin | `/dashboard` | Foodera İdarəetmə |
| Kassa, ofisiant ekranı | `/pos-login` | Foodera POS |
| Mətbəx monitoru | `/pos/kitchen` | Foodera Mətbəx |

`localhost` və HTTPS ünvanlarında brauzer quraşdırma düyməsini özü də göstərir; digər kompüterlərdə (IP ünvanı ilə)
menyudan edilir.

### "Çıxış" düyməsi pəncərəni bağlasın

Brauzer səhifəyə öz pəncərəsini bağlamağa çox vaxt icazə vermir. Hər **kassada bir dəfə**, kassada işləyən Windows
istifadəçisi ilə (administrator kimi yox): `pos-exit.ps1` və `kassa-cixis.cmd` fayllarını eyni qovluğa köçürün və
`kassa-cixis.cmd` faylını iki dəfə klikləyin. İlk dəfə **Çıxış** basanda brauzer icazə soruşur: "həmişə icazə ver"
işarələyin (bu seçim yalnız `https` və `localhost` ünvanlarında görünür). Yalnız tətbiq kimi açılmış pəncərə bağlanır.
Silmək: `powershell -ExecutionPolicy Bypass -File .\pos-exit.ps1 -Remove`.
