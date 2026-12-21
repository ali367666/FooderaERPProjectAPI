# SQL Server → PostgreSQL keçid siyahısı

Kodda aşkar edilmiş, keçiddə yoxlanmalı və ya dəyişdirilməli yerlər (2026-12-04 vəziyyəti, `src/Infrastructure`). Əsas fərq: SQL Server defolt olaraq **hərf böyüklüyünü saymır** (case-insensitive), PostgreSQL isə **sayır**. EF InMemory də hərfə həssasdır, ona görə mövcud testlər bu fərqi göstərmir; real bazada (Testcontainers PostgreSQL) yoxlanmalıdır.

> **Keçid edildi (2026-12-09, `postgres-migration` branch-i):** provayder `UseNpgsql`, SQL Server paketləri çıxarıldı, filtrli indekslər (`"Col" IS NOT NULL`, `"IsOpening" = true`), `nvarchar(max)` → `text`, `StoreStockBalance.RowVersion` → `uint` + `IsRowVersion()` (`xmin`), `CompanyPurgeRepository` Postgres SQL-inə (`TEMP` cədvəllər) yenidən yazıldı, `DateTime` çeviriciləri UTC-yə uyğunlaşdırıldı. Köhnə SQL Server miqrasiyaları silindi, yerinə tək `InitialCreate` yaradıldı. Testlər: `Tests/PostgresDatabaseTests.cs` (miqrasiya boş bazada, modelin miqrasiyalarla uyğunluğu, `xmin` konkurensiyası, şirkətin silinməsi, Azərbaycan hərfləri).
> **Qalır:** 1.4 (unikal indekslərin hərf həssaslığı), 1.5 (sıralama/collation), barkod/token/sənəd nömrəsi qərarları, `IşIQ` kimi `I`/`ı` halı (SQL Server-də də eyni idi). **Canlı baza yarandıqdan sonra miqrasiyaları silmək olmaz.**

## 1. Hərf həssaslığı (ən təhlükəli)

### 1.1 Sadə `==` müqayisələri
SQL Server-də `"Süd" == "süd"` doğrudur, Postgres-də yox. Aşağıdakı yerlərdə ad/kod/barkod təkrarı və ya axtarışı artıq hərf böyüklüyünü saymayan müqayisəyə güvənir:

**Ad üzrə təkrar yoxlaması** (iki ad yalnız hərf böyüklüyü ilə fərqlənsə, Postgres-də təkrar sayılmayacaq):
- `CashExpenseCategoryRepository:27`, `CounterpartyCategoryRepository:39`, `CounterpartyRepository:44`, `DeliveryIntegrationRepository:54`, `DepartmentRepository:46,52`, `FiscalDeviceRepository:39`, `MenuCategoryRepository:41`, `MenuItemTypeRepository:39`, `PrinterRepository:41`, `PrinterStationTypeRepository:39`, `RestaurantSectionRepository:39`, `RestaurantTableRepository:60,87,99`, `ScaleDeviceRepository:39`, `StoreExpenseRepository:27`, `WorkstationRepository:51`
- `RolePositionSync:32,58,60` (vəzifə adı)

**Kod / barkod / sənəd nömrəsi / token / e-poçt axtarışı:**
- `DiscountRepository:23,54` (endirim kodu), `StoreCustomerRepository:37,49` (müştəri kodu/telefon), `UserRepository:33` (istifadəçi kodu), `IdentityAdminService:253,408` (kod)
- `StockItemRepository:101`, `StoreRepository:50,58,90,94` (barkod/SKU; kassada skan edilən kod), `BarcodeCatalog:22,29,37,48`
- `StoreRepository:430` (sənəd nömrəsi), `EmployeeRepository:108-109` (e-poçt/telefon)
- `QrMenuRepository:39` (QR token), `RefreshTokenRepository:26` (token)

Qərar verilməli: hər yer üçün hərf böyüklüyünü saymamaq lazımdırmı? Bəli olarsa, ya `ToLower()` ilə müqayisə, ya Postgres-də `citext` / `nondeterministic collation`, ya da ad üçün normallaşdırılmış sütun (məs. `NormalizedName`).

### 1.2 Artıq `ToLower()` istifadə edən yerlər (yenə də yoxlayın)
SQL-ə `lower(...)` çevrilir, bu iki bazada işləyir. Amma `lower()` Azərbaycan hərflərində (`İ/ı`, `Ə`, `Ş`, `Ç`, `Ğ`, `Ö`, `Ü`) bazanın locale-ından asılıdır: Postgres-də `lower('İ')` ilə .NET `"İ".ToLower()` fərqli nəticə verə bilər. Real bazada həmin hərflərlə test yazılmalıdır.
- `WarehouseRepository:103-120,164-168`, `MenuItemRepository:61-67`, `PositionRepository:58-64`, `StockCategoryRepository:99,108`, `EmployeeRepository:73-77`
- Axtarış: `StockMovementRepository:44-51`, `WarehouseStockDocumentRepository:46-50`, `WarehouseStockRepository:54-57`

### 1.3 `Contains(...)` axtarışları, `ToLower()` olmadan
SQL Server-də `LIKE` hərf böyüklüyünü saymır, Postgres-də `LIKE` sayır: istifadəçi "süd" yazanda "Süd" tapılmayacaq. Postgres-də `EF.Functions.ILike` və ya `ToLower()` lazımdır.
- `AnalyticsRepository:410-413` (sifariş nömrəsi, masa adı, ofisiant adı)
- `AuditLogRepository:84-90,125-132` (audit filtri və axtarışı)
- `SalesDocumentRepository:33-35`
- `StoreBulkRepository:85,126,148,169,190,201,223,253,267,297,311,337,355,371,387`

### 1.4 Unikal indekslər
Unikal indekslər (`CompanyId + Name/Code/Sku/Barcode/DocumentNo`) Postgres-də hərfə həssasdır: `Süd` və `süd` eyni anda daxil ola bilər. Siyahı: `CashExpenseCategory`, `Discount.Code`, `StoreCustomer.Code`, `StoreExpenseItem.Name`, `StoreProduct.Sku`, `StoreProductBarcode.Barcode`, `Store*.DocumentNo`. Müəyyən edin ki, hansı hərfə həssas olmamalıdır.

### 1.5 Sıralama
`OrderBy(x => x.Name)` kimi 36 yer var. Postgres-in sıralaması bazanın collation-ından asılıdır (Azərbaycan hərfləri `Ç, Ə, Ş...` düzgün sıralanmaya bilər). Bazanı yaradanda collation seçilməlidir.


> **Düzəldildi (2026-12-04):** 1.1-dəki ad təkrarı yoxlamaları (15 repozitoriya + `RolePositionSync`), endirim/müştəri/istifadəçi kodu və mağaza SKU axtarışları, 1.3-dəki bütün `Contains` axtarışları (`AnalyticsRepository`, `AuditLogRepository`, `SalesDocumentRepository`, `StoreBulkRepository`) indi hər iki tərəfi `ToLower()` edir. `Tests/CaseInsensitiveLookupTests.cs` bunu hərfə həssas InMemory-də yoxlayır.
> **Qalır:** barkodlar (`StockItemRepository`, `StoreRepository` barkod, `BarcodeCatalog`: dəqiq müqayisə qəsdən saxlanıb), tokenlər (`QrToken`, `RefreshToken`: hərfə həssas qalmalıdır), `Employee` e-poçt/telefon, `StoreCustomer.Phone`, sənəd nömrələri (`DocumentNo`), unikal indekslər (1.4), sıralama (1.5), 1.2 və Azərbaycan hərfləri (real bazada test).

## 2. SQL Server-ə xas sintaksis

- `UseSqlServer` → `UseNpgsql`: `Infrastructure/DependencyInjection/InfrastructureServiceRegistration.cs:33`
- **Filtrli unikal indekslər** `HasFilter("[Col] IS NOT NULL")`: Postgres kvadrat mötərizəni qəbul etmir, `"Col"` kimi yazılmalıdır. 15 yer: `MenuItemConfiguration:48-49`, `PositionConfiguration:33`, `RestaurantTableConfiguration:53`, `StockItemConfiguration:61`, `UserConfiguration:55,59`, `CompanyDepositConfiguration:21`, `DiscountConfiguration:22`, `StoreCashShiftConfiguration:23`, `StoreProductConfiguration:30`, `AppDbContext:179`
- **`nvarchar(max)`**: `AuditLogConfiguration:35,38` → Postgres-də `text`
- **Xam SQL**: `CompanyPurgeRepository:53-82` (müvəqqəti cədvəllər, `[k]`, `[Id]`, `DELETE FROM`). Tam yenidən yazılmalıdır.
- **`RowVersion`**: `StoreStockBalanceConfiguration:14` (`IsRowVersion`). Postgres-də `xmin` sistem sütunu (`UseXminAsConcurrencyToken`) və ya əl ilə versiya. Testlərdə yalnız `Tests/InMemoryAppDbContext.cs` dəyişir.
- **Miqrasiyalar**: mövcud SQL Server miqrasiyaları köçmür, yenidən yaradılmalıdır.

## 3. Tarix və vaxt
- Npgsql `timestamptz` yalnız UTC `DateTime` qəbul edir (`Kind=Utc`). `DateTime.Now`/`Kind=Unspecified` yazılan 4 yer var (`BusinessTime` olmayanlar). Yoxlayın.
- Bütün `DateTime` sahələrinin `UtcNow` ilə yazılması təsdiqlənməlidir (kod `BusinessTime.ToUtc` istifadə edir, bu yaxşıdır).

## 4. Keçiddən sonra yazılacaq testlər (Testcontainers PostgreSQL)
1. Hər 1.1 bəndi üçün: `Süd` var → `süd` və `  SÜD ` təkrar sayılırmı?
2. Azərbaycan hərfləri: `İ/ı`, `Ə`, `Ş`, `Ç`, `Ğ`, `Ö`, `Ü` ilə `ToLower` müqayisəsi.
3. `ExecuteUpdate` yolları: `NotificationRepository.MarkAllReadAsync` (istifadəçi/şirkət filtri).
4. `RowVersion`/`xmin` konkurensiya: satış, alış, inventarizasiya, stok.
5. `CompanyPurgeRepository` (şirkət məlumatlarının sıfırlanması) tam axın.
6. Axtarışlar (1.3): hərf böyüklüyündən asılı olmayaraq tapılır.
