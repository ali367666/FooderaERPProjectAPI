using System.Globalization;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ImportStorePurchaseFromTerminal;

public class ImportStorePurchaseFromTerminalCommandHandler
    : IRequestHandler<ImportStorePurchaseFromTerminalCommand, StorePurchaseTerminalImportResponse>
{
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly IMediator _mediator;

    public ImportStorePurchaseFromTerminalCommandHandler(IStoreRepository store, ICurrentUserService currentUser, IMediator mediator)
    {
        _store = store;
        _currentUser = currentUser;
        _mediator = mediator;
    }

    public async Task<StorePurchaseTerminalImportResponse> Handle(ImportStorePurchaseFromTerminalCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var result = new StorePurchaseTerminalImportResponse();
        var lines = new Dictionary<int, SaveStorePurchaseLineRequest>();
        var number = 0;

        foreach (var raw in command.Text.TrimStart('﻿').Split('\n'))
        {
            number++;
            var row = raw.Trim('\r', ' ', '\t');
            if (row.Length == 0)
                continue;

            // Terminals unload with ; tab or , between the columns; a comma only separates when nothing else does (it may be a decimal comma).
            var separator = row.Contains(';') ? ';' : row.Contains('\t') ? '\t' : ',';
            var cells = row.Split(separator, StringSplitOptions.TrimEntries);
            var code = cells[0].Trim('"');
            if (cells.Length < 2 || !TryNumber(cells[1], out var quantity))
            {
                // A header row (names, not numbers) is no scan; anything else is reported.
                if (number > 1)
                    result.Skipped.Add($"Sətir {number}: miqdar oxunmadı (\"{row}\").");
                continue;
            }
            if (quantity <= 0)
            {
                result.Skipped.Add($"Sətir {number}: miqdar 0-dan böyük olmalıdır.");
                continue;
            }

            var product = code.Length == 0 ? null : await _store.FindProductByCodeAsync(companyId, code, ct);
            if (product is null || !product.IsActive)
            {
                result.Skipped.Add($"Sətir {number}: \"{code}\" kodlu məhsul tapılmadı.");
                continue;
            }
            if (product.TracksSerial)
            {
                result.Skipped.Add($"Sətir {number}: \"{product.Name}\" IMEI/serial ilə izlənir, onu alış sənədində əl ilə yazın.");
                continue;
            }
            if (product.Unit == Domain.Enums.UnitOfMeasure.Piece && quantity != Math.Floor(quantity))
            {
                result.Skipped.Add($"Sətir {number}: \"{product.Name}\" ədədlə alınır, miqdar tam olmalıdır.");
                continue;
            }

            decimal? price = cells.Length > 2 && TryNumber(cells[2], out var given) && given >= 0 ? given : null;
            if (lines.TryGetValue(product.Id, out var existing))
            {
                existing.Quantity += quantity;
                if (price is { } p)
                    existing.UnitPrice = p;
            }
            else
            {
                lines[product.Id] = new SaveStorePurchaseLineRequest
                {
                    ProductId = product.Id,
                    Quantity = quantity,
                    UnitPrice = price ?? product.PurchasePrice,
                };
            }
        }

        result.Lines = lines.Count;
        if (lines.Count == 0)
            return result;

        var request = new SaveStorePurchaseRequest
        {
            SupplierId = command.SupplierId,
            WarehouseId = command.WarehouseId,
            SupplierInvoiceNo = command.SupplierInvoiceNo,
            Note = "Terminaldan boşaldıldı",
            Lines = lines.Values.ToList(),
        };
        result.Purchase = await _mediator.Send(new SaveStorePurchaseCommand(null, request), ct);
        return result;
    }

    private static bool TryNumber(string text, out decimal value)
        => decimal.TryParse(text.Trim('"').Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out value);
}
