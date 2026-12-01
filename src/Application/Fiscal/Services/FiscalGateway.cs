using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Application.Fiscal.Services;

public class FiscalGateway : IFiscalGateway
{
    private readonly IEnumerable<IFiscalAdapter> _adapters;
    private readonly IFiscalDeviceRepository _devices;
    private readonly ILogger<FiscalGateway> _logger;

    public FiscalGateway(
        IEnumerable<IFiscalAdapter> adapters, IFiscalDeviceRepository devices, ILogger<FiscalGateway> logger)
    {
        _adapters = adapters;
        _devices = devices;
        _logger = logger;
    }

    public Task<FiscalResult> RegisterSaleAsync(
        int companyId, int restaurantId, FiscalReceipt receipt, CancellationToken ct) =>
        SendAsync(companyId, restaurantId, (adapter, device) => adapter.RegisterSaleAsync(device, receipt, ct), ct);

    public Task<FiscalResult> RegisterReturnAsync(
        int companyId, int restaurantId, FiscalReceipt receipt, string? originalReceiptNo, CancellationToken ct) =>
        SendAsync(
            companyId, restaurantId,
            (adapter, device) => adapter.RegisterReturnAsync(device, receipt, originalReceiptNo, ct), ct);

    public Task<FiscalResult> CheckConnectionAsync(Domain.Entities.FiscalDevice device, CancellationToken ct)
    {
        var adapter = AdapterFor(device.Provider);
        return adapter is null
            ? Task.FromResult(NoAdapter(device.Provider))
            : SafeAsync(() => adapter.CheckConnectionAsync(Connection(device), ct), device.Id);
    }

    private async Task<FiscalResult> SendAsync(
        int companyId,
        int restaurantId,
        Func<IFiscalAdapter, FiscalDeviceConnection, Task<FiscalResult>> send,
        CancellationToken ct)
    {
        try
        {
            var active = (await _devices.GetAllByRestaurantAsync(companyId, restaurantId, ct))
                .Where(x => x.IsActive)
                .OrderBy(x => x.Id)
                .ToList();
            if (active.Count == 0)
                return FiscalResult.NotSupported("Bu filial üçün aktiv fiskal cihaz qeydiyyatdan keçməyib.");

            // A branch may keep an old register beside the connected one: the first that can be talked to is used.
            var device = active.FirstOrDefault(x => AdapterFor(x.Provider) is not null);
            if (device is null)
                return NoAdapter(active[0].Provider);

            return await SafeAsync(() => send(AdapterFor(device.Provider)!, Connection(device)), device.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fiscal operation failed for restaurant {RestaurantId}", restaurantId);
            return FiscalResult.Failed(ex.Message);
        }
    }

    private async Task<FiscalResult> SafeAsync(Func<Task<FiscalResult>> call, int deviceId)
    {
        try
        {
            return await call();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fiscal device {DeviceId} failed", deviceId);
            return FiscalResult.Failed(ex.Message);
        }
    }

    private IFiscalAdapter? AdapterFor(FiscalDeviceProvider provider) =>
        _adapters.FirstOrDefault(x => x.Provider == provider);

    private static FiscalResult NoAdapter(FiscalDeviceProvider provider) =>
        FiscalResult.NotSupported($"\"{BrandName(provider)}\" markası üçün inteqrasiya hələ qoşulmayıb.");

    private static string BrandName(FiscalDeviceProvider provider) => provider switch
    {
        FiscalDeviceProvider.Other => "Digər",
        FiscalDeviceProvider.CustomHttp => "Veb (HTTP) cihaz",
        FiscalDeviceProvider.TotalOmitech => "Total/Omitech",
        _ => provider.ToString()
    };

    private static FiscalDeviceConnection Connection(Domain.Entities.FiscalDevice device) =>
        new(device.Id, device.Name, device.Provider, device.ConnectionInfo, device.Settings);
}
