using System.Globalization;
using System.Text;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.ExportStoreProducts;

public class ExportStoreProductsQueryHandler : IRequestHandler<ExportStoreProductsQuery, string>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    public const string Header = "Ad;SKU;Barkod;Kateqoriya;Brend;Vahid;Alış qiyməti;Satış qiyməti;Topdan qiymət;ƏDV %;Minimum stok;IMEI/serial;Aktiv";

    public ExportStoreProductsQueryHandler(IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<string> Handle(ExportStoreProductsQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var categories = (await _repository.GetCategoriesAsync(companyId, ct)).ToDictionary(c => c.Id, c => c.Name);
        var sb = new StringBuilder().AppendLine(Header);

        var skip = 0;
        while (true)
        {
            var (items, _) = await _repository.SearchProductsAsync(companyId, null, null, null, skip, 500, ct);
            if (items.Count == 0) break;
            foreach (var p in items)
            {
                var primary = p.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode);
                sb.AppendLine(string.Join(';', new[]
                {
                    Cell(p.Name), Cell(p.Sku), Cell(string.Join('|', primary)),
                    Cell(p.CategoryId is { } c && categories.TryGetValue(c, out var cn) ? cn : null),
                    Cell(p.Brand), UnitLabel(p.Unit), Num(p.PurchasePrice), Num(p.SalePrice), Num(p.WholesalePrice),
                    Num(p.VatPercent), Num(p.MinimumStock), p.TracksSerial ? "1" : "0", p.IsActive ? "1" : "0",
                }));
            }
            skip += items.Count;
            if (items.Count < 500) break;
        }
        return sb.ToString();
    }

    private static string UnitLabel(UnitOfMeasure u) => u switch
    {
        UnitOfMeasure.Kg => "kq", UnitOfMeasure.Gram => "qram", UnitOfMeasure.Liter => "litr", UnitOfMeasure.Ml => "ml", _ => "ədəd",
    };

    private static string Cell(string? v)
    {
        v ??= string.Empty;
        // a cell starting with = + - @ would run as a formula when opened in Excel
        if (v.Length > 0 && "=+-@".Contains(v[0]) && !decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out _)) v = "'" + v;
        return v.Contains(';') || v.Contains('"') || v.Contains('\n') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    private static string Num(decimal? v) => v?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
}
