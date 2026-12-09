using Domain.Enums;

namespace Application.Common.Helpers;

/// <summary>
/// What users call the entities and fields of the code, for validation messages and the audit log.
/// A name that is not listed stays as it is.
/// </summary>
public static class AzerbaijaniNames
{
    private static readonly Dictionary<string, string> Entities = new(StringComparer.Ordinal)
    {
        ["User"] = "İstifadəçi",
        ["Role"] = "Rol",
        ["Printer"] = "Printer",
        ["PrinterStationType"] = "Printer stansiyası növü",
        ["MenuItemType"] = "Menyu məhsulu növü",
        ["RestaurantSection"] = "Zal",
        ["DeliveryIntegration"] = "Çatdırılma inteqrasiyası",
        ["ScaleDevice"] = "Tərəzi",
        ["FiscalDevice"] = "Fiskal cihaz",
        ["Workstation"] = "Kassa",
    };

    private static readonly Dictionary<string, string> Fields = new(StringComparer.Ordinal)
    {
        ["Address"] = "Ünvan",
        ["Amount"] = "Məbləğ",
        ["ApiKey"] = "API açarı",
        ["AvatarUrl"] = "Şəkil",
        ["Barcode"] = "Barkod",
        ["Brand"] = "Marka",
        ["CanAccessAdminPanel"] = "Admin panelə giriş",
        ["CanAccessFrontOffice"] = "POS-a giriş",
        ["Capacity"] = "Tutum",
        ["CategoryFontSize"] = "Kateqoriya şriftinin ölçüsü",
        ["CategoryId"] = "Kateqoriya",
        ["Code"] = "Kod",
        ["CompanyCode"] = "Şirkət kodu",
        ["CompanyId"] = "Şirkət",
        ["ConfirmName"] = "Təsdiq adı",
        ["ConnectionInfo"] = "Qoşulma məlumatı",
        ["Count"] = "Say",
        ["Country"] = "Ölkə",
        ["CountryCode"] = "Ölkə kodu",
        ["CountryName"] = "Ölkə adı",
        ["DepartmentId"] = "Şöbə",
        ["DepositAmount"] = "Depozit məbləği",
        ["Description"] = "Təsvir",
        ["DriverUserId"] = "Sürücü",
        ["DurationMinutes"] = "Müddət",
        ["Email"] = "E-poçt",
        ["EmailOrUserName"] = "E-poçt və ya istifadəçi adı",
        ["EmployeeId"] = "İşçi",
        ["ExportColumns"] = "İxrac sütunları",
        ["ExportDelimiter"] = "İxrac ayırıcısı",
        ["ExportExtension"] = "İxrac faylının növü",
        ["ExportHeader"] = "İxrac başlığı",
        ["ExternalVenueId"] = "Xarici məkan kodu",
        ["FirstName"] = "Ad",
        ["FullName"] = "Ad və soyad",
        ["GuestCount"] = "Adam sayı",
        ["GuestName"] = "Qonağın adı",
        ["GuestPhone"] = "Qonağın telefonu",
        ["HireDate"] = "İşə qəbul tarixi",
        ["Id"] = "Qeyd",
        ["IpAddress"] = "IP ünvanı",
        ["IsActive"] = "Aktivlik",
        ["IsBanquet"] = "Banket zalı",
        ["IsChiefPrinter"] = "Baş printer",
        ["IsPrimary"] = "Əsas printer",
        ["Items"] = "Məhsullar",
        ["Language"] = "Dil",
        ["LastName"] = "Soyad",
        ["Lines"] = "Sətirlər",
        ["LogoUrl"] = "Loqo",
        ["MenuCategoryId"] = "Menyu kateqoriyası",
        ["MenuItemId"] = "Menyu məhsulu",
        ["Name"] = "Ad",
        ["Note"] = "Qeyd",
        ["OpensDrawer"] = "Pul qutusunu açma",
        ["OrderId"] = "Sifariş",
        ["OrderLineId"] = "Sifariş sətri",
        ["OwnerCode"] = "Sahibin kodu",
        ["PaidAmount"] = "Ödənilən məbləğ",
        ["ParentId"] = "Üst kateqoriya",
        ["Password"] = "Parol",
        ["PasswordHash"] = "Parol",
        ["PaymentMethod"] = "Ödəniş üsulu",
        ["Phone"] = "Telefon",
        ["Port"] = "Port",
        ["Portion"] = "Porsiya",
        ["Prefix"] = "Prefiks",
        ["PreparationType"] = "Hazırlanma növü",
        ["Price"] = "Qiymət",
        ["PrimaryPhoneNumber"] = "Əsas telefon",
        ["Provider"] = "Provayder",
        ["Quantity"] = "Miqdar",
        ["ReadCommand"] = "Oxuma əmri",
        ["ReadHost"] = "Oxuma ünvanı",
        ["ReadPattern"] = "Oxuma şablonu",
        ["ReadPort"] = "Oxuma portu",
        ["ReceiptFontSize"] = "Qəbz şriftinin ölçüsü",
        ["Request"] = "Sorğu",
        ["RequestingWarehouseId"] = "Sorğu edən anbar",
        ["RequiresRotatingPin"] = "Dəyişən PIN tələbi",
        ["ReservationDate"] = "Rezerv tarixi",
        ["ReservationTime"] = "Rezerv saatı",
        ["RestaurantId"] = "Filial",
        ["RfidCardId"] = "Kart",
        ["SecondPhone"] = "İkinci telefon",
        ["SecondaryPhoneNumber"] = "İkinci telefon",
        ["Settings"] = "Tənzimləmələr",
        ["StartNumber"] = "Başlanğıc nömrə",
        ["StationTypeId"] = "Stansiya növü",
        ["Status"] = "Status",
        ["StockItemId"] = "Stok məhsulu",
        ["SupplyingWarehouseId"] = "Təchiz edən anbar",
        ["TableId"] = "Masa",
        ["TaxNumber"] = "VÖEN",
        ["TaxOfficeCode"] = "Vergi orqanının kodu",
        ["TransparencyLevel"] = "Şəffaflıq",
        ["Type"] = "Növ",
        ["Unit"] = "Ölçü vahidi",
        ["UnitId"] = "Ölçü vahidi",
        ["UserName"] = "İstifadəçi adı",
        ["Value"] = "Dəyər",
        ["WaiterId"] = "Ofisiant",
        ["WarehouseId"] = "Anbar",
        ["WebhookSecret"] = "Webhook açarı",
        ["Website"] = "Veb sayt",
        ["WhatsApp"] = "WhatsApp",
        ["WorkHours"] = "İş saatları",
        ["WorkplaceType"] = "İş yerinin növü",
    };

    public static string Entity(string name) => Entities.GetValueOrDefault(name, name);

    public static string Field(string name) => Fields.GetValueOrDefault(name, name);

    /// <summary>A status, type or yes/no value as an audit entry words it.</summary>
    public static string Value(object? value) => value switch
    {
        null => string.Empty,
        bool yes => yes ? "bəli" : "xeyr",
        OrderStatus status => status switch
        {
            OrderStatus.Draft => "Qaralama",
            OrderStatus.Open => "Açıq",
            OrderStatus.InPreparation => "Hazırlanır",
            OrderStatus.Ready => "Hazırdır",
            OrderStatus.Served => "Süfrəyə verilib",
            OrderStatus.Paid => "Ödənilib",
            OrderStatus.Cancelled => "Ləğv edilib",
            _ => status.ToString()
        },
        OrderLineStatus status => status switch
        {
            OrderLineStatus.Pending => "Gözləyir",
            OrderLineStatus.InPreparation => "Hazırlanır",
            OrderLineStatus.Ready => "Hazırdır",
            OrderLineStatus.Served => "Süfrəyə verilib",
            OrderLineStatus.Cancelled => "Ləğv edilib",
            _ => status.ToString()
        },
        StockRequestStatus status => status switch
        {
            StockRequestStatus.Draft => "Qaralama",
            StockRequestStatus.Submitted => "Göndərilib",
            StockRequestStatus.Approved => "Təsdiqlənib",
            StockRequestStatus.Rejected => "Rədd edilib",
            StockRequestStatus.Cancelled => "Ləğv edilib",
            StockRequestStatus.Fulfilled => "İcra edilib",
            _ => status.ToString()
        },
        PreparationType type => type switch
        {
            PreparationType.None => "Hazır məhsul",
            PreparationType.Kitchen => "Mətbəx",
            PreparationType.Bar => "Bar",
            _ => type.ToString()
        },
        StockItemType type => type switch
        {
            StockItemType.RawMaterial => "Xammal",
            StockItemType.FinishedGood => "Hazır məhsul",
            StockItemType.NonFood => "Qeyri-ərzaq",
            _ => type.ToString()
        },
        WarehouseType type => type switch
        {
            WarehouseType.HeadOffice => "Baş ofis",
            WarehouseType.Restaurant => "Filial",
            WarehouseType.Vehicle => "Maşın",
            _ => type.ToString()
        },
        UnitOfMeasure unit => unit switch
        {
            UnitOfMeasure.Piece => "ədəd",
            UnitOfMeasure.Kg => "kq",
            UnitOfMeasure.Gram => "qram",
            UnitOfMeasure.Liter => "litr",
            UnitOfMeasure.Ml => "ml",
            _ => unit.ToString()
        },
        EmployeeWorkplaceType place => place switch
        {
            EmployeeWorkplaceType.HeadOffice => "Baş ofis",
            EmployeeWorkplaceType.Restaurant => "Filial",
            _ => place.ToString()
        },
        PaymentMethod method => method switch
        {
            PaymentMethod.Cash => "Nağd",
            PaymentMethod.Card => "Kart",
            PaymentMethod.Credit => "Nisyə",
            _ => method.ToString()
        },
        _ => value.ToString() ?? string.Empty
    };
}
