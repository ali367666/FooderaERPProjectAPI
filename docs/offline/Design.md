# Restoran POS-un tam oflayn işləməsi (Səviyyə 3) — Dizayn

Vəziyyət: istifadəçi "davam et" deyib (§11 tövsiyələri ilə). **1-ci mərhələnin kodu yazılıb**, admin tələb edən addımlar hələ sınanmayıb (§12).
§1 işdən əvvəlki vəziyyəti təsvir edir.
Əsas götürülən kod: `postgres-migration` (`b3d498c`). Sənəd `offline-level3` branch-ında commit olunmalıdır.

---

## 0. Bir abzasda

Hər restorana bir kiçik "yerli ofis" (yerli server) qoyulur. Kassa və ofisiantlar internetə yox, ona qoşulur.
İnternet kəsilsə də restoran işləyir. İnternet qayıdanda yerli server yazdıqlarını mərkəzi ofisə (buluda)
göndərir və mərkəzdən yeni menyunu götürür.

```
                    BULUD (mərkəzi server + PostgreSQL)
                    sahib bütün filialları burada görür
                      ▲  satışlar, növbələr      │  menyu, qiymət, istifadəçi
                      │  (yuxarı)                ▼  (aşağı)
  ─ ─ ─ ─ ─ ─ ─ ─ ─ ─ │ ─ internet (kəsilə bilər) ─ ─ ─ ─ ─ ─ ─ ─ ─
                      │
             RESTORAN │  YERLİ SERVER (API + PostgreSQL + web + DeviceAgent)
                      │        │
        kassa ────────┴────────┼──────── ofisiant planşetləri   (Wi-Fi / kabel)
                               │
                  printerlər (IP:9100), siyirtmə, tərəzi, fiskal cihaz
```

Qoşulma istiqaməti həmişə **restorandan buluda**dır. Restoranda router ayarı və sabit xarici IP lazım deyil.

---

## 1. İndi kodda nə var

| Mövzu | Vəziyyət | Fayl |
|---|---|---|
| "Yerli" rejim | Var: `Deployment:Mode=Local` | `src/Infrastructure/Services/DeploymentInfo.cs` |
| Oflayn yoxlanan imzalı lisenziya açarı | Var | `src/Infrastructure/Services/LicenseKeyService.cs`, `src/Application/License/ImportLicenseKeyCommandHandler.cs` |
| Baza özü yenilənir | Var: `Database:MigrateOnStartup` | `src/Infrastructure/Persistence/Extensions/ApplicationBuilderExtensions.cs` |
| Frontend API ünvanını özü tapır (`{host}`) | Var | `FrontEndCode/lib/api.ts` |
| Yerli quraşdırma | Var, **amma Docker tələb edir və köhnəlib**: hələ SQL Server qurur, kod isə PostgreSQL-dir. İndiki halda işləməz. | `deploy/local/docker-compose.yml`, `deploy/local/backup.ps1` |
| USB/COM cihaz körpüsü | Var | `src/DeviceAgent` |
| Çap | API printerin IP:9100 portuna özü yazır | `src/Infrastructure/Services/NetworkPrinterService.cs` |
| Brauzer oflayn növbəsi | Yalnız mağaza modulunda, yalnız satış | `FrontEndCode/lib/store/offline-queue.ts`, `offline-catalog.ts` |
| Serverlər arası sinxronlaşma | **Yoxdur** | — |

Nəticə: tək restoran üçün yerli quraşdırmanın təməli var. Yeni olan iki şeydir: **Docker-siz paket** və
**sinxronlaşma**.

Restoran POS-una brauzer növbəsi **yazılmayacaq**: yerli server olanda kassaya internet lazım deyil, ona yalnız
restoranın öz şəbəkəsi lazımdır.

---

## 2. Açarlar (ən vacib qərar)

### Problem
Cədvəllərdə sıra nömrəsi tam ədəddir (`BaseEntity<int>`, identity). İki restoran oflayn işləyəndə hər ikisi
"Sifariş №501" yaradar və buludda toqquşar. Bu, iki kassirin eyni nömrəli qəbz kitabçasından yazmasına bənzəyir.

### Variantlar

| Variant | İş həcmi | Problem |
|---|---|---|
| A. Hər yerdə GUID | Çox böyük | Bütün cədvəllər, DTO-lar, `:int` marşrutları (198), frontend dəyişir |
| B. Hər yerdə `long` + restoran prefiksi | Böyük | C# kodunda 2300-dən çox `int ...Id` elanı var |
| C. `int` qalır + əlavə `GlobalId` (GUID), sinxronda ID tərcüməsi | Orta, amma daimi mürəkkəblik | FK olmayan istinadlar (`StockMovement.SourceId`, `Notification.ReferenceId`, `AuditLog.EntityId`) asanlıqla səhv tərcümə olunur |
| **D. `int` qalır + bulud hər restorana nömrə bloku verir (tövsiyə)** | **Kiçik** | Ümumi tutum `int` həddi ilə məhduddur |

### D necə işləyir
Mətbəə hər restorana ayrı nömrə aralığı olan qəbz kitabçası verir: birinə 1 000 001–1 100 000, o birinə
1 100 001–1 200 000.

- Bulud öz identity sayğacını blok qədər irəli atır və aralığı restorana verir.
- Yerli baza həmin cədvəlin sayğacını bu aralığa qurur.
- Yerli serverdə hər cədvəl üçün cari blok + ehtiyat bloklar saxlanır, azalanda internet olan kimi yenisi alınır.
- ID restoranda və buludda **eynidir**: tərcümə yoxdur, API və frontend dəyişmir.

Tutum: hər cədvəldə **bütün restoranlar birlikdə** təxminən 2,1 milyard sətir. Adi bulud sistemindəki `int`
həddi ilə eynidir. Blok ölçüsü tənzimlənir (ilkin təklif: 100 000, 2 ehtiyat).

Risklər:
- Oflayn müddətdə bütün bloklar bitsə, yeni sətir yazılmaz. Ona görə ehtiyat böyük götürülür və ekranda xəbərdarlıq olur.
- Blok verilərkən buludda eyni anda yazılan sətirlərlə toqquşma olmamalıdır (sayğac kilidlənməlidir). İcrada real PostgreSQL ilə yoxlanmalıdır.
- ID-lər artıq restoranlar arasında yaradılma ardıcıllığını göstərmir. "Ən böyük ID = ən yeni" fərz edən kod axtarılmalıdır. **Hələ yoxlamamışam.**

### Sənəd nömrələri
- `OrderNumber` = `ORD-{tarix-millisaniyə}` və şirkət üzrə unikaldır (`CreateOrderCommandHandler`). İki filial eyni
  millisaniyədə eyni nömrə yarada bilər → nömrəyə filial kodu əlavə olunmalıdır.
- `ReceiptNumber`, `SP-{id}`, `XR-{id}` ID əsaslıdır → bloklarla təkrarlanmır.

---

## 3. Kim nəyin sahibidir

Qayda: **hər məlumatın bir sahibi var.** Sahib dəyişir, o biri tərəf yalnız oxuyur.
Sahiblik **filial** üzrədir: eyni şirkətdə bir filial yerli serverli, digəri yalnız buludda ola bilər.

| Məlumat | Sahib | İstiqamət |
|---|---|---|
| Sifariş, sətirlər, ödəniş, ləğv, qaytarma | Restoran | yuxarı |
| Növbə, kassa hərəkəti | Restoran | yuxarı |
| Filial anbarı: qalıq, hərəkət, alış, silinmə, sayım | Restoran | yuxarı |
| Rezervasiya | Restoran | yuxarı |
| Printer, tərəzi, fiskal cihaz, iş stansiyası (LAN ünvanları) | Restoran | yuxarı |
| Audit jurnalı, bildirişlər | Yarandığı yer | yuxarı |
| Menyu, qiymət, resept, endirim | Bulud | aşağı |
| İstifadəçi, rol, icazə, işçi, vəzifə | Bulud | aşağı |
| Masa, zal, anbar, filial, şirkət ayarları | Bulud | aşağı |
| Müştəri/qarşı tərəf | Bulud (restoranda yalnız yeni əlavə) | aşağı + yeni sətir yuxarı |
| Refresh token, giriş cəhdləri, tanınan POS terminalları | Yerli | sinxron olunmur |

Bütün cədvəllərin tam siyahısı 2-ci mərhələdə çıxarılacaq (bazada təxminən 120 cədvəl var).

### Qarışıq hallar

| Hal | Həll |
|---|---|
| `RestaurantTable`: konfiqurasiya buluddan, amma "dolu" bayrağı və tez satış/çatdırılma üçün virtual masalar restoranda yaranır | Virtual masalar restoranındır; `IsOccupied` yuxarı gedir, aşağı gələn yazı onu əzmir |
| `Counterparty.CurrentDebtAmount` (bir neçə filial) | Cəm göndərilmir; `CounterpartyDebtEntry` sətirləri göndərilir, cəm onlardan hesablanır. Oflayn filial başqa filialın borcunu gecikmə ilə görür |
| `Discount.UsedCount` / `MaxUsageCount` | Eyni üsul. Limit oflayn filiallarda bir az aşıla bilər — qəbul edirik |
| Mərkəzi anbardan filiala stok sorğusu (iki tərəfli təsdiq) | 1-ci versiyada **internet tələb edir** |
| `CompanyEmailSettings` | Sinxron olunmur (parol bulud açarı ilə şifrlənib). Yerli server e-poçt göndərmir |
| Mağaza modulu (`Store*` cədvəlləri) | 1-ci versiyaya daxil deyil (təklif) |

### Restoranda oflayn menyu dəyişikliyi?
**Təklif: yox.** Menyu və qiymət yalnız buluddan. Əks halda iki yerdə eyni qiymət dəyişər və kimin haqlı olduğunu
proqram bilməz. Sahib internet olanda dəyişir, restoran bir neçə saniyəyə götürür.

### Konfliktlər
Sahiblik qaydası sayəsində normal işdə konflikt yaranmır. Bunun üçün:
- bulud panelində yerli serverli filialın restorana aid məlumatı **yalnız oxunan** olmalıdır
  (MediatR pipeline yoxlaması; bənzər nümunə: `StoreAuditBehavior`);
- yerli paneldə menyu/istifadəçi dəyişmək bağlı olmalıdır.

---

## 4. Sinxronlaşma mexanizmi

### Dəyişiklik jurnalı ("göndəriləcəklər qutusu")
PostgreSQL **trigger**-i hər əlavə/dəyişmə/silməni eyni tranzaksiyada `sync_outbox` cədvəlinə yazır:
`(cədvəl, ID, əməliyyat, sıra)`.

Niyə trigger, EF interceptor yox: kodda `ExecuteUpdate` yolları var (`OrderRepository`, `RestaurantRepository`,
`WorkstationRepository`, `NotificationRepository`) və onlar interceptor-dan yan keçir. Kodda "soft delete"
(`IsDeleted`) yoxdur, sətirlər həqiqətən silinir — trigger silməni də tutur.

### Göndərmə
1. Arxa fon xidməti bir neçə saniyədən bir qutudakıları oxuyur.
2. Sətrin **hazırkı vəziyyətini** göndərir (silinibsə "silindi" işarəsi).
3. Paket bir ardıcıl baza görüntüsündən yığılır və qəbul edən tərəfdə **bir tranzaksiyada**, cədvəllərin asılılıq
   sırası ilə tətbiq olunur (əvvəl sifariş, sonra sətirləri).
4. Bulud "aldım" deyəndən sonra qutudan silinir.

| Tələb | Həll |
|---|---|
| Təkrar göndərmə (cavab itdi) | ID üzrə "varsa yenilə, yoxsa yarat" — iki dəfə gəlsə də nəticə eynidir. Hər paketin ID-si var |
| Təkrar cəhd | Artan fasilə ilə (5 san → 5 dəq). Təsdiqsiz heç nə qutudan çıxmır |
| Xətalı sətir | Ayrıca siyahıya düşür, səbəbi göstərilir, qalan növbə dayanmır. Səssiz atılmır |
| Geri əks-səda | Gələn məlumat tətbiq olunanda trigger söndürülür (tranzaksiya ayarı) |
| Aşağı istiqamət | Buludda da eyni jurnal; restoran "harada qalmışam" göstəricisi ilə çəkir. Kiçik üst-üstə düşmə ilə oxunur ki, gec commit olunan sətir buraxılmasın |
| Bulud tərəfdə yan təsirlər | Qəbuldan sonra keş təmizlənməli (`IQueryCache.InvalidateAsync`, `perf-cache` işi), bildiriş/audit təkrar yaranmamalıdır |

### Təhlükəsizlik
- Hər yerli serverin öz tokeni var (cütləşmə zamanı alınır, buluddan ləğv edilə bilir). Yalnız HTTPS.
- Bulud gələn **hər sətrin** həmin restoranın şirkət/filialına aid olduğunu yoxlayır.
- Aşağıya yalnız o şirkətin istifadəçiləri gedir (parol hash-i və kodla — oflayn giriş üçün lazımdır).
  Platforma SuperAdmin-i heç vaxt göndərilmir.

---

## 5. Yerli quraşdırma paketi (Visual Studio, SQL Server, Docker olmadan)

Proqram bizim kompüterdə yığılır, restorana hazır qovluq gedir.

```
C:\Foodera\
  api\      self-contained API (.exe, .NET quraşdırmaq lazım deyil)
  agent\    self-contained DeviceAgent (yalnız USB/COM cihaz olanda)
  web\      Next.js "standalone" yığımı
  node\     portativ node.exe
  pgsql\    PostgreSQL (zip binar versiyası)
  data\     baza, şəkillər, açarlar, loglar, ehtiyat nüsxə — yeniləmə buna toxunmur
  config\   appsettings.Local.json (ilk quraşdırmada yaradılır, parollar təsadüfi)
  setup.ps1, start.bat, backup.ps1, update.ps1
```

| Hissə | Qərar | Qeyd |
|---|---|---|
| PostgreSQL | `initdb` + `pg_ctl register` (Windows xidməti), yalnız `localhost`-dan qəbul edir | Zip versiyasının əlavə tələbləri (VC++ runtime) təmiz kompüterdə yoxlanmalıdır |
| API, DeviceAgent | `dotnet publish --self-contained`, Windows xidməti | `UseWindowsService` üçün kiçik kod dəyişikliyi (`Program.cs`-də yox, extension-da) |
| Frontend | Node + `output: "standalone"` | Statik ixrac uyğun deyil: `[id]` dinamik səhifələr və `app/pos/@modal` var |
| Node-u avtomatik açmaq | 1-ci versiyada `start.bat` / Task Scheduler; sonra xidmət sarğısı | |
| Fayllar (MinIO) | MinIO əvəzinə disk saxlayıcısı (`IFileStorageService`-in ikinci realizasiyası), eyni `/{bucket}/` yolu ilə | Menyu şəkilləri aşağı sinxronda endirilməlidir |
| Redis | Lazım deyil — ünvan boş olanda yaddaş keşi işləyir | Redis bulud tərəfinə aiddir |
| Seq | Lazım deyil — fayl logu | |
| Şəbəkə | Server sabit lokal IP; Firewall-da 3000 və 5167 | |

### Boş baza ilə start və ilk istifadəçi
İndi hər startda `SeedIdentityAsync` defolt şirkət, SuperAdmin və rollar yaradır.

- **1-ci mərhələ (sinxronsuz):** bu olduğu kimi qalır, SuperAdmin `appsettings`-dən yaranır (`Seed:*`).
- **Sinxronlu yerli serverdə** seed **işləməməlidir** (bulud ID-ləri ilə toqquşar). Axın:
  1. Quraşdırma bitir, brauzerdə "Qoşulma" səhifəsi açılır.
  2. Buluddakı paneldə filial üçün **birdəfəlik kod** yaradılır (`DeviceRegistrationCode` ideyası kimi).
  3. Restoranda kod daxil edilir → server tokenini, nömrə bloklarını və ilkin məlumatı alır.
  4. İşçilər adi istifadəçi adı/kodu ilə girir. Yerli SuperAdmin lazım olmur.

İlk qoşulma internet tələb edir. Sonra yox.

### Fon işləri
`LicenseExpiryNotifier` və `StoreBonusExpiryWorker` hər iki tərəfdə işləməməlidir; məlumat dəyişən iş yalnız
sahib tərəfdə.

---

## 6. Yeniləmə

- **1-ci versiya:** `update.ps1` — ehtiyat nüsxə → xidmətləri dayandır → proqram qovluqlarını dəyiş → işə sal
  (migrasiya özü tətbiq olunur) → yoxla. Alınmasa köhnə qovluq + nüsxə geri.
- **Sonra:** yerli server yeni versiyanı buluddan özü götürür (imzalı paket), yalnız iş saatından kənarda.

Versiya qaydaları:
- Əvvəl bulud yenilənir, sonra restoranlar. Bulud bir neçə köhnə versiyanı qəbul etməlidir.
- Migrasiyalar əlavə xarakterli olmalıdır (sütunu dərhal silmək/adını dəyişmək olmaz).
- Canlı baza yarandıqdan sonra migrasiya **silinmir**.

---

## 7. Lisenziya və cihaz qeydiyyatı

- **Cihaz qeydiyyatı** (`/device-register`, `TrustedDevice`): yerli rejimdə tələb olunmur
  (`DeviceAccessService` yerlidə yalnız arxivi və lisenziya açarını yoxlayır). Dəyişiklik lazım deyil.
- **Lisenziya:** imzalı açar internetsiz yoxlanır. Əlavə ediləcək:
  - internet olanda uzadılmış açar sinxronla özü gəlsin (əl ilə göndərmək lazım olmasın);
  - bitəndə qısa güzəşt müddəti (təklif: 7 gün) — restoran xidmət ortasında bağlanmasın.
- İndi lisenziya **şirkət** üzrədir və `DeploymentType.Local` bütün şirkəti "yerli" sayır. Hibriddə şirkətin həm
  bulud girişi, həm yerli serverləri olmalıdır → buludda ayrıca "filial serveri" qeydi lazımdır
  (şirkət, filial, token, son sinxron vaxtı, versiya).
- Kompüterin saatını geri çəkməklə müddəti uzatmaq mümkündür; sinxronda bulud vaxtı ilə müqayisə edib
  xəbərdarlıq edəcəyik.

---

## 8. İnternet olmayanda nə işləyir

| İşləyir | İşləmir / gecikir |
|---|---|
| Sifariş, masa, hesab, ödənişin qeydi | Sahibin buluddakı hesabatı (son sinxrona qədər köhnə) |
| Mətbəx və çek çapı, siyirtmə, tərəzi | Menyu/istifadəçi yeniləmələri |
| Növbə, gün sonu hesabatı, yerli hesabatlar | E-poçt, CBAR valyuta kursu |
| Filial anbarı | Mərkəzi anbar sorğuları |
| | Wolt/Bolt webhook-ları buluda gəlir (indi yalnız log yazılır, sifarişə çevrilmir) |
| | Bank POS terminalı və fiskal cihazın onlayn ötürməsi cihazın öz bağlantısından asılıdır — **bilmirəm**, konkret cihazla yoxlanmalıdır |

Ekranda həmişə görünməlidir: "İnternet var/yox · göndərilməyən: N · son sinxron: vaxt".

---

## 9. Mərhələ planı

| № | Mərhələ | Nəticə (necə yoxlanır) | Həcm |
|---|---|---|---|
| 1 | **Docker-siz yerli paket**, sinxronsuz: publish, PostgreSQL, standalone web, disk faylları, Windows xidməti, ehtiyat nüsxə; köhnə `deploy/local` əvəz olunur | Təmiz Windows kompüterdə qurulur; **real printer, siyirtmə, tərəzi sınanır** | Orta |
| 2 | Təməl: filial serveri qeydi, kodla cütləşmə, nömrə blokları, `sync_outbox` + trigger, cədvəl sahibliyi siyahısı | İki yerli baza + bir bulud bazası, ID toqquşmur | Orta |
| 3 | Aşağı sinxron: ilkin yükləmə + dəyişikliklər + şəkillər | Boş yerli server kodla menyunu alır | Orta |
| 4 | Yuxarı sinxron | İnternet kəs → satış et → qoş → buludda görünür, təkrar yoxdur | Böyük |
| 5 | Oxunan-only qoruma, sinxron vəziyyəti ekranı, lisenziyanın avtomatik uzadılması | | Orta |
| 6 | Avtomatik yeniləmə, ehtiyat nüsxənin buluda göndərilməsi, quraşdırıcı (.exe) | | Orta |

Qeydlər:
- 1-ci mərhələdə test restoranında yaranan məlumat hibridə keçəndə **atılacaq** (nömrələr blok qaydası ilə deyil).
- Testlər yalnız siz istəyəndə, sonda. Amma 4-cü mərhələ pul məlumatı daşıyır; onun sonunda ən azı
  "internet kəs-qoş" ssenarisinin real PostgreSQL ilə yoxlanmasını tövsiyə edirəm.
- Yeni ekranların tərcümə mətnləri Qadir-indir.

---

## 10. Risklər

| Risk | Tədbir |
|---|---|
| Yerli server kompüteri xarab olur — restoran dayanır | UPS; gündəlik nüsxə (ikinci diskə və buluda); ehtiyat kompüterə bərpa təlimatı. Göndərilməyən satışlar yalnız o kompüterdədir |
| Restoranın Wi-Fi-ı kəsilir | Server, kassa və printerlər kabellə |
| Uzun oflayn: nömrə bloku bitir | Ehtiyat bloklar + xəbərdarlıq |
| Sinxron səhvi səssiz məlumat itirir | Qutudan yalnız təsdiqdən sonra silmək; xətalı sətirlər siyahısı; gündəlik say/məbləğ tutuşdurması |
| Versiya fərqi | Protokol versiyası; uyğunsuzdursa sinxron dayanır, satış davam edir |
| Parol hash-ləri restoran kompüterindədir | Yalnız öz şirkəti; kompüterdə giriş parolu, disk şifrləməsi |
| Sadə HTTP (LAN): bəzi brauzer funksiyaları yoxdur (`crypto.randomUUID` — `app/store/*`, `app/dashboard/store/wholesale`) | Düzəltmək və ya yerli sertifikat. Restoran POS girişində bu artıq nəzərə alınıb (`lib/services/pos-auth-service.ts`) |
| Yeniləmə restoranda yarıda qalır | Geri qayıtma addımı, iş saatında yeniləməmək |

---

## 11. Razılaşdırılmalı qərarlar

1. **Açarlar:** nömrə blokları (D). — *tövsiyə: bəli*
2. **Menyu/qiymət restoranda oflayn dəyişməsin**, yalnız buluddan. — *tövsiyə: bəli*
3. **Əvvəl 1-ci mərhələ** (paket + real cihaz sınağı), sonra sinxron. — *tövsiyə: bəli*
4. **1-ci versiyada yalnız restoran POS**; mağaza modulu və mərkəzi anbar sorğuları sonra. — *tövsiyə: bəli*

Hələ bilmirəm: test restoranındakı printer/tərəzi/fiskal cihaz modelləri; server kompüterinin gücü; neçə filial
gözlənilir; fiskal cihazın oflayn davranışı.

---

## 12. 1-ci mərhələnin vəziyyəti

Fayllar: `deploy/local/` (`build-package.ps1`, `setup.ps1`, `update.ps1`, `backup.ps1`, `README.md`). Köhnə Docker
quraşdırması silinib (git tarixçəsində qalır).

**Sınanıb** (paket yığılıb, müvəqqəti baza və portlarda işə salınıb): paketdəki PostgreSQL ilə baza yaradılması,
`setup.ps1`-in ayar faylı ilə API-nin açılması və migrasiya, giriş, şəkil yükləmə/oxuma, fayl logu, veb səhifələrin açılması.

**Sınanmayıb** (administrator və təmiz kompüter lazımdır): Windows xidmətləri, qovluq icazələri, Task Scheduler,
firewall, yenidən yanandan sonra öz-özünə açılma, `backup.ps1`, `update.ps1`, DeviceAgent xidməti, lisenziya
açarının daxil edilməsi, başqa cihazdan qoşulma, real printer/siyirtmə/tərəzi.

Sandbox sınağında tapıldı: bazanın ilk hazırlanması 30 saniyədən uzun çəkdiyi üçün Windows API xidmətini dayandırırdı.
Hazırlıq `DatabaseStartupService`-ə köçürülüb (xidmət əvvəl "işləyirəm" deyir). Sandbox-da təkrar sınaq keçdi: `setup.ps1` sonadək işlədi (baza, API xidməti, veb tapşırığı, nüsxə tapşırığı).
Brauzerdən giriş və Windows yenidən yanandan sonra özü açılma da sandbox-da keçdi (istifadəçi yoxladı).
`backup.ps1` sandbox-da işlədi (nüsxə yarandı; nüsxədən bərpa yoxlanmayıb).
Lisenziya açarının daxil edilməsi də keçdi (sandbox üçün ayrıca sınaq açarı ilə).
`uninstall.ps1` sandbox-da işlədi (son nüsxə masaüstünə düşdü, proqram silindi).
Hələ yoxlanmayıb: `update.ps1`, başqa cihazdan qoşulma, DeviceAgent, real cihazlar.

---

## 13. 2-ci mərhələnin vəziyyəti (təməl)

**Yazılıb:** filial serveri qeydi və birdəfəlik qoşulma kodu; nömrə blokları (ehtiyatla, arxa fonda yenilənir);
`SyncOutboxEntries` + trigger (yalnız qoşulmuş restoran serverində); cədvəl sahibliyi siyahısı
(`src/Infrastructure/Sync/SyncTableCatalog.cs`); migrasiya `AddBranchSync`.

| Ünvan | Harada | Kim |
|---|---|---|
| `POST /api/sync/pairing-codes` `{restaurantId}` | bulud | SuperAdmin |
| `GET /api/sync/servers/{companyId}`, `DELETE /api/sync/servers/{id}` | bulud | SuperAdmin |
| `POST /api/sync/pair`, `POST /api/sync/id-blocks` | bulud | restoran serveri (kod / token) |
| `POST /api/sync/connect` `{cloudUrl, code, serverName}`, `GET /api/sync/status` | restoran | SuperAdmin |

**Yoxlanıb** (müvəqqəti PostgreSQL: bir bulud + iki restoran bazası): nömrələr toqquşmur, kod bir dəfə işləyir,
əlavə/dəyişmə/silmə jurnala düşür, buluddan tətbiq olunan sətir geri yazılmır, blok bitəndə ehtiyata keçilir.

**Yoxdur:** ekranlar (yalnız API); məlumatın özü hələ göndərilmir (3 və 4-cü mərhələ); HTTPS ilə real bulud.

**3-cü mərhələdə nəzərə alınmalı:** restoran serveri hələ öz seed sətirlərini (şirkət, rollar, vəzifələr) yaradır —
buluddan gələnlərlə toqquşacaq; buludda "məlumatları sıfırla" silmələri də aşağı getməlidir.

---

## 14. 3-cü mərhələnin vəziyyəti (buluddan aşağı)

**§4-dən fərq:** aşağı istiqamətdə jurnal (trigger) işlədilmir. Restoran hər dəqiqə cədvəllərin son aldığı "barmaq
izini" (hash) göndərir, bulud yalnız dəyişən cədvəlləri **bütöv** qaytarır. Şirkətin bu məlumatı kiçikdir; silinmələr,
təkrar göndərmə və ardıcıllıq problemləri öz-özünə həll olunur.

- Ünvanlar: bulud `POST /api/sync/snapshot` (server tokeni); restoran `POST /api/sync/download` ("indi yenilə",
  SuperAdmin); `GET /api/sync/status` son yükləməni və xətanı göstərir.
- Restoranın özünün dəyişdiyi sütunlar əzilmir: `SyncTableCatalog.KeptColumns` (masa "dolu", borc, endirim sayı,
  maya dəyəri, yeməyin printeri).
- Buludda silinən, amma restoranda satışda işlənmiş sətir saxlanılır.
- Bulud və restoran **eyni versiyada** (eyni son migrasiya) olmalıdır.
- Qoşulma yalnız təmiz quraşdırmaya (öz şirkəti və sifarişi olmayan) mümkündür.
- Qoşulmuş server öz seed sətirlərini yaratmır. Cədvəllər yazılarkən `session_replication_role = replica` işlədilir
  (baza sahibinin hüququ lazımdır; yerli quraşdırmada var).

**Yoxlanıb** (bir bulud + iki restoran, müvəqqəti bazalar): menyu/istifadəçi/rol/masa/şəkil gəlir; başqa şirkətin
məlumatı gəlmir; qiymət dəyişməsi və yeni yemək gəlir; restoranın öz sətirləri və "dolu" bayrağı qalır; yenidən
açılma əlavə sətir yaratmır.

**Yoxlanmayıb:** restoranda işçinin kodla girişi və lisenziya açarı qoşulmadan sonra; real internet/HTTPS; böyük menyu.

**Açıq qalıb:** restoranda menyu/istifadəçi redaktəsi hələ bağlanmayıb (dəyişiklik növbəti yükləmədə əzilir — 5-ci
mərhələ); buluddakı "məlumatları sıfırla" restoranın öz sətirlərinə təsir etmir.

---

## 15. 4-cü mərhələnin vəziyyəti (buluda yuxarı)

- Ünvanlar: bulud `POST /api/sync/upload` (server tokeni); restoran `POST /api/sync/send` ("indi göndər", SuperAdmin).
  Arxa fonda hər dəqiqə: əvvəl göndərir, sonra yükləyir.
- Qutudan yalnız bulud təsdiqlədikdən sonra silinir; eyni dəyişiklik iki dəfə gəlsə nəticə eynidir.
- Bulud yalnız bu filialın nömrə aralığındakı, öz şirkət/filialına aid və başqa şirkətə istinad etməyən sətri qəbul edir.
  Buluddan gəlmiş sətirlərdən restoran yalnız masanın "dolu" bayrağını dəyişə bilir.
- Qəbul edilməyən sətir səbəbi ilə restoranda qalır və 10 dəqiqədən bir yenidən yoxlanır (`failedChanges`).
- Buluddakı müştərinin borcu yeni borc yazısı gələndə bir dəfə artırılır.
- Sifariş nömrəsinə 4 simvolluq sonluq əlavə edildi (iki filial eyni millisaniyədə eyni nömrə yaratmasın).

**Yoxlanıb** (bir bulud + iki restoran): internet kəs → satış → qoş → buludda var; təkrar yoxdur; dəyişmə və silinmə
gedir; başqa filialın/şirkətin məlumatına yazmaq rədd olunur.

**Məlum boşluqlar (real restorandan əvvəl):**
- Filialın buludda əvvəldən olan anbar qalığı və açıq sənədləri restorana yüklənmir.
- Şirkət üzrə unikal adlar (məs. iki filialda "Kassa 1" iş stansiyası) buludda rədd olunur.
- Buludda silinmiş yemək restoranda satılıbsa, həmin sətir buluda yazıla bilmir (siyahıda qalır).
- Anbar malının maya dəyəri və endirimin istifadə sayı buluda ötürülmür.
- Buluddakı hesabat ekranlarında gələn satışların görünüşü ayrıca yoxlanmayıb.

---

## 16. 5-ci mərhələnin vəziyyəti (ekranlar və qoruma)

- **Ekran** `/dashboard/cloud-sync` ("Bulud bağlantısı", yalnız SuperAdmin): restoran serverində qoşulma forması,
  vəziyyət (gözləyən / rədd edilən), "İndi yenilə"; buludda filial üçün kod yaratmaq və serveri ayırmaq.
- **Qoşulmuş restoran serverində** menyu, işçi, rol, masa, anbar və ayar dəyişiklikləri rədd olunur
  (`CloudOwnedDataFilter`). İstisna: yeməyin printerini seçmək.
- **Buludda** öz serveri olan filialın satış, növbə, anbar məlumatı yalnız oxunur (`BranchOwnedDataInterceptor`).
  `ExecuteUpdate`/`ExecuteDelete` yolları bu yoxlamadan keçmir.

**Yoxlanıb:** qorumalar müvəqqəti bazalarda (46 yoxlama); frontend yığılır və tip yoxlamasından keçir.
**Brauzerdə yoxlanıb (2026-12-13):** buludda kod yaratmaq; restoranda qoşulmaq, vəziyyət, "İndi yenilə";
qoşulmuş restoranda menyu kateqoriyası əlavə etməyin rədd olunması.
**Brauzerdə yoxlanmayıb:** buludda server siyahısı və "Ayır" düyməsi (API ilə yoxlanıb).

**Qalıb:** §15-dəki boşluqlar; lisenziyanın avtomatik uzadılması; düymələrin gizlədilməsi (indi basanda xəta
yazısı çıxır); tərcümələr (Qadir).

---

## 17. §15-dəki boşluqların bağlanması

- Kassa (iş stansiyası) adı artıq filial üzrə unikaldır. İki filialın eyni adlı yeni müştərisi buludda
  "Ad (filial)" kimi saxlanır.
- Restoran serveri işləyən şirkətdə buludda yemək, endirim, müştəri, masa, mal, anbar və xərc kateqoriyası
  **silinmir**, deaktiv edilir (satış hələ gəlməmiş ola bilər).
- İlk qoşulmada filialın buluddakı öz sətirləri (anbar qalığı, sənədlər və s.) restorana yüklənir; restoran onları
  dəyişə bilir.
- Mal maya dəyəri və endirimin istifadə sayı buluda gedir. Qeyd: maya dəyərində son yazan qalib gəlir; endirim
  limiti hər filialda ayrıca sayılır.
- Buludda ödəniş qeyd olunanda lisenziya yükləmə ilə özü uzanır (`POST /api/sync/license`; buludda gizli açar
  olmalıdır).

**Yoxlanıb** (67 yoxlama, müvəqqəti bazalar), o cümlədən buludsuz tam satış: növbə aç → sifariş → mətbəx →
süfrəyə ver → nağd ödə → növbəni bağla → buluda qoş.

**Hələ yoxdur:** avtomatik yeniləmə və quraşdırıcı (6-cı mərhələ, bulud yerləşdirilməlidir); əsl kompüter,
printer və şəbəkə sınağı; POS **ekranından** internetsiz satış (yuxarıdakı sınaq API ilədir).

---

## 18. 6-cı mərhələ: quraşdırıcı və avtomatik yeniləmə

- **Quraşdırma:** `qurasdir.cmd` iki klik (Windows icazəsini özü istəyir). Ayrıca `.exe` quraşdırıcı yoxdur.
- **Buraxılış:** `publish-update.ps1` paketi zip edir və **tərtibatçının kompüterində** RSA ilə imzalayır.
  Bulud yalnız üç faylı paylayır (`Updates:Path`); gizli açar onda yoxdur.
- **Restoran:** API yeni versiyanı yükləyir (`/api/sync/release`), "Foodera Update" tapşırığı saat 04:00-da imzanı
  yenidən yoxlayır (açar `C:\Foodera`-da, xidmətin dəyişə bilmədiyi yerdə), açıq növbə varsa gözləyir.
- **Geri qayıtma:** yeni versiya açılmasa `update.ps1` köhnə proqramı və bazanın nüsxəsini qaytarır.

**Yoxlanıb** (85 yoxlama): imzalama → buluddan yükləmə → yoxlamalar (dəyişdirilmiş paket/təsvir, başqa açar, açıq
növbə, eyni versiya) → tətbiq tapşırığı; əsl paket yığılıb imzalanıb.
**Yoxlanmayıb** (administrator və təmiz Windows lazımdır): `setup.ps1`, əsl `update.ps1` (xidmətlər, geri
qayıtma), tapşırığın saatında işə düşməsi, `qurasdir.cmd` iki kliki. Sınaqda `update.ps1` əvəzedici skript idi.

**Sonradan:** yeniləmə ayrıca fon işindədir (yavaş internetdə satışı ləngitmir); qoşulmuş restoranda buluddan idarə
olunan ekranlarda xəbərdarlıq zolağı var; qorumada iki bölmə (mal, işçi), xərc kateqoriyası və profil şəkli açıq qalmışdı, bağlandı.

**Məlum, düzəldilməyib:** buluddan gəlmiş müştərinin adını/telefonunu restoranda dəyişmək olur, amma növbəti
yükləmə onu buluddakı ilə əvəz edir.

