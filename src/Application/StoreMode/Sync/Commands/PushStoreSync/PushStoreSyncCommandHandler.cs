using Application.StoreMode.Sales.Commands.CreateStoreSale;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Sync.Dtos.Response;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Notifications;
using Domain.Constants;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Application.StoreMode.Sync.Commands.PushStoreSync;

public class PushStoreSyncCommandHandler : StoreSyncHandlerBase, IRequestHandler<PushStoreSyncCommand, List<StoreSyncOperationResult>>
{
    private readonly IStoreSyncRepository _sync;
    private readonly ICurrentUserService _currentUser;
    private readonly IServiceScopeFactory _scopes;
    private readonly StoreNotifier _notifier;
    private readonly ILogger<PushStoreSyncCommandHandler> _logger;
    private const int MaxOperations = 100;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public PushStoreSyncCommandHandler(
        IStoreSyncRepository sync, ICurrentUserService currentUser, IServiceScopeFactory scopes, StoreNotifier notifier, ILogger<PushStoreSyncCommandHandler> logger)
    {
        _sync = sync;
        _currentUser = currentUser;
        _scopes = scopes;
        _notifier = notifier;
        _logger = logger;
    }

    public async Task<List<StoreSyncOperationResult>> Handle(PushStoreSyncCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        if (string.IsNullOrWhiteSpace(dto.DeviceId))
            throw new BadRequestException("Cihaz identifikatoru boşdur.");
        if (dto.Operations.Count > MaxOperations)
            throw new BadRequestException($"Bir dəfəyə ən çox {MaxOperations} əməliyyat göndərilə bilər.");

        var results = new List<StoreSyncOperationResult>();
        foreach (var op in dto.Operations)
        {
            var record = await _sync.GetByOperationAsync(companyId, op.OperationId, ct);
            if (record is { Status: StoreSyncStatus.Synced })
            {
                // Already done: answer the same, change nothing.
                results.Add(Map(record));
                continue;
            }

            if (record is null)
            {
                record = new StoreSyncOperation
                {
                    CompanyId = companyId,
                    OperationId = op.OperationId,
                    DeviceId = dto.DeviceId.Trim(),
                    Type = op.Type,
                    ClientCreatedAtUtc = op.CreatedAtUtc,
                    CreatedByUserId = _currentUser.UserId,
                };
                await _sync.AddAsync(record, ct);
            }

            record.AttemptCount++;
            record.Status = StoreSyncStatus.Syncing;

            try
            {
                switch (op.Type)
                {
                    case "Sale":
                        var request = op.Payload.Deserialize<CreateStoreSaleRequest>(Json)
                            ?? throw new BadRequestException("Satışın məlumatı oxunmadı.");
                        request.OperationId = op.OperationId;
                        request.Approval = null; // a manager's password is never kept on a device
                        // Its own scope: a refused sale must leave nothing half-tracked behind for the next one.
                        using (var scope = _scopes.CreateScope())
                        {
                            var sale = await scope.ServiceProvider.GetRequiredService<IMediator>()
                                .Send(new CreateStoreSaleCommand(request), ct);
                            record.ResultDocumentNo = sale.DocumentNo;
                            record.ResultEntityId = sale.Id;
                        }
                        break;
                    default:
                        throw new BadRequestException($"Əməliyyat növü dəstəklənmir: {op.Type}");
                }

                record.Status = StoreSyncStatus.Synced;
                record.Error = null;
            }
            catch (BadRequestException ex)
            {
                // Stock or serial gone: a person has to decide (adjust stock, or cancel on the till's side).
                var needsPerson = ex.Message.Contains("anbarda kifayət qədər yoxdur") || ex.Message.Contains("satışa hazır deyil") || ex.Message.Contains("tapılmadı");
                record.Status = needsPerson ? StoreSyncStatus.Conflict : StoreSyncStatus.Failed;
                record.Error = Trim(ex.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Sync operation {OperationId} failed", op.OperationId);
                record.Status = StoreSyncStatus.Failed;
                record.Error = "Gözlənilməyən xəta; yenidən cəhd edin.";
            }

            record.ProcessedAtUtc = DateTime.UtcNow;
            await _sync.SaveChangesAsync(ct);

            if (record.Status is StoreSyncStatus.Conflict or StoreSyncStatus.Failed)
            {
                _logger.LogWarning("Sync {Status}: {OperationId} from {Device}: {Error}", record.Status, record.OperationId, record.DeviceId, record.Error);
                await _notifier.NotifyHoldersAsync(
                    AppPermissions.StoreReportView,
                    "Sinxronizasiya xətası",
                    $"{record.DeviceId} cihazından gələn satış qəbul edilmədi: {record.Error}",
                    "StoreSyncError", record.Id, "StoreSyncOperation", ct);
            }

            results.Add(Map(record));
        }

        return results;
    }

    private static string? Trim(string? v) => v is null ? null : v.Length <= 1000 ? v : v[..1000];
}
