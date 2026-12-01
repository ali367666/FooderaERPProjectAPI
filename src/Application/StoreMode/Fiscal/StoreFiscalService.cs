using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.StoreMode.Fiscal;

/// <summary>Sends a finished sale to the fiscal device when the company uses one and records the answer on the sale.</summary>
public sealed class StoreFiscalService
{
    private readonly IStoreFiscalDevice _device;
    private readonly IStoreRepository _repository;
    private readonly ILogger<StoreFiscalService> _logger;

    public StoreFiscalService(IStoreFiscalDevice device, IStoreRepository repository, ILogger<StoreFiscalService> logger)
    {
        _device = device;
        _repository = repository;
        _logger = logger;
    }

    /// <summary>Never throws: a device problem leaves the sale in place with status Failed and the reason.</summary>
    public async Task RegisterAsync(StoreSale sale, bool force, CancellationToken ct)
    {
        var settings = await _repository.GetOrCreateSettingsAsync(sale.CompanyId, ct);
        if (!sale.IsFiscal && !settings.FiscalEnabled && !force)
        {
            sale.FiscalStatus = StoreFiscalStatus.NotRequired;
            return;
        }

        sale.IsFiscal = true;
        sale.FiscalStatus = StoreFiscalStatus.Pending;
        try
        {
            var result = await _device.RegisterSaleAsync(sale, ct);
            sale.FiscalStatus = result.Success ? StoreFiscalStatus.Confirmed
                : result.Unsupported ? StoreFiscalStatus.NotSupported
                : StoreFiscalStatus.Failed;
            sale.FiscalReceiptNo = result.Success ? result.ReceiptNo : sale.FiscalReceiptNo;
            sale.FiscalError = result.Success ? null : Trim(result.Error);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fiscal registration failed for sale {DocumentNo}", sale.DocumentNo);
            sale.FiscalStatus = StoreFiscalStatus.Failed;
            sale.FiscalError = Trim(ex.Message);
        }

        await _repository.SaveChangesAsync(ct);
    }

    private static string? Trim(string? v) => v is null ? null : v.Length <= 500 ? v : v[..500];
}
