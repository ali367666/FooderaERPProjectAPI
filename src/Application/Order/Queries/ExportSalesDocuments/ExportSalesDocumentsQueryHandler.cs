using System.Globalization;
using System.Text;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Order.Queries.ExportSalesDocuments;

public class ExportSalesDocumentsQueryHandler : SalesDocumentsHandlerBase, IRequestHandler<ExportSalesDocumentsQuery, byte[]>
{
    private readonly ISalesDocumentRepository _documents;
    private const int MaxExportRows = 20000;

    public ExportSalesDocumentsQueryHandler(
        ISalesDocumentRepository documents, ICompanySettingsRepository settings, ICurrentUserService currentUser)
        : base(settings, currentUser)
    {
        _documents = documents;
    }

    public async Task<byte[]> Handle(ExportSalesDocumentsQuery query, CancellationToken ct)
    {
        var filter = await BuildFilterAsync(query.Request, ct);
        var (items, _) = await _documents.GetPageAsync(filter, 0, MaxExportRows, ct);

        var csv = new StringBuilder();
        csv.AppendLine("Çap nömrəsi;Tarix;Saat;Filial;Masa;Ofisiant;Toplam;Endirim;Endirim %;Nağd;Kart;Borc;Qaytarılıb;Status");
        foreach (var r in items)
        {
            var local = BusinessTime.FromUtc(r.DateUtc);
            csv.AppendLine(string.Join(';',
                Text(r.Number), local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                local.ToString("HH:mm", CultureInfo.InvariantCulture), Text(r.RestaurantName), Text(r.TableName), Text(r.WaiterName),
                Number(r.TotalAmount), Number(r.DiscountAmount), Number(r.DiscountPercent), Number(r.CashAmount), Number(r.CardAmount),
                Number(r.CreditAmount), Number(r.ReturnedAmount), r.Status == SalesDocumentStatus.Paid ? "Ödənilib" : "Ləğv edilib"));
        }

        var encoding = new UTF8Encoding(true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(csv.ToString())).ToArray();
    }

    private static string Number(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>A cell a spreadsheet cannot read as a formula or as two columns.</summary>
    private static string Text(string? value)
    {
        var text = (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        if (text.Length > 0 && "=+-@\t".Contains(text[0]))
            text = "'" + text;
        return text.Contains(';') || text.Contains('"') ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }
}
