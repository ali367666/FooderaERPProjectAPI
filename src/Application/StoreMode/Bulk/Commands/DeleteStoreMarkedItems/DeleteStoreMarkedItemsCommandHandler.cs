using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Bulk.Dtos.Response;
using Application.StoreMode.Bulk.Models;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.StoreMode.Bulk.Commands.DeleteStoreMarkedItems;

public class DeleteStoreMarkedItemsCommandHandler
    : IRequestHandler<DeleteStoreMarkedItemsCommand, List<StoreBulkResultResponse>>
{
    private readonly IStoreBulkRepository _repository;
    private readonly IIdentityAdminService _identity;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<DeleteStoreMarkedItemsCommandHandler> _logger;

    public DeleteStoreMarkedItemsCommandHandler(
        IStoreBulkRepository repository,
        IIdentityAdminService identity,
        ICurrentUserService currentUser,
        ILogger<DeleteStoreMarkedItemsCommandHandler> logger)
    {
        _repository = repository;
        _identity = identity;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<List<StoreBulkResultResponse>> Handle(
        DeleteStoreMarkedItemsCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var chosen = await StoreBulkSelection.LoadAsync(
            _repository, companyId, command.Request.Items, _currentUser.UserId, ct);

        var results = new List<StoreBulkResultResponse>();
        // Documents first, so a catalog record they used becomes free in the same run.
        foreach (var picked in chosen.OrderByDescending(x => x.Type >= StoreBulkObjectType.Sales))
        {
            // Checked again right before deleting: an earlier deletion or another person may have changed it.
            var record = (await _repository.GetAsync(companyId, picked.Type, new[] { picked.Id }, _currentUser.UserId, ct))
                .FirstOrDefault();
            if (record is null)
                continue;

            results.Add(await DeleteAsync(companyId, record, ct));
        }

        return results;
    }

    private async Task<StoreBulkResultResponse> DeleteAsync(int companyId, StoreBulkRecord record, CancellationToken ct)
    {
        var result = new StoreBulkResultResponse { Type = record.Type, Id = record.Id, Title = record.Title };

        if (!record.IsMarked)
        {
            result.Message = "Əvvəlcə silinməyə işarələyin.";
            return result;
        }

        if (record.BlockReason is not null)
        {
            result.Message = record.BlockReason;
            return result;
        }

        try
        {
            if (record.Type == StoreBulkObjectType.Users)
            {
                var (ok, error) = await _identity.DeleteUserAsync(record.Id, ct);
                if (!ok)
                {
                    result.Message = error;
                    return result;
                }

                await _repository.SetMarksAsync(
                    companyId, new[] { new Dtos.Request.StoreBulkKey { Type = record.Type, Id = record.Id } },
                    false, _currentUser.UserId, ct);
            }
            else
            {
                await _repository.DeleteAsync(companyId, record.Type, record.Id, ct);
            }

            result.Success = true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Bulk delete failed for {Type} {Id}", record.Type, record.Id);
            result.Message = "Silinmədi: bu obyekt başqa məlumatda istifadə olunur.";
        }

        return result;
    }
}
