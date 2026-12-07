using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;

namespace Application.StoreMode.Access;

/// <summary>
/// Which branches the current user may work in. A user with no branch rows is not restricted (the default, so existing users
/// keep working); with rows, the store's registers, shifts, sales, stock and reports are limited to those branches.
/// The platform SuperAdmin is never restricted.
/// </summary>
public sealed class StoreAccessService
{
    private readonly IStoreAccessRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private List<int>? _cache;
    private bool _loaded;

    public StoreAccessService(IStoreAccessRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    /// <summary>The branches the user is limited to, or null when not limited.</summary>
    public async Task<IReadOnlyCollection<int>?> AllowedBranchesAsync(CancellationToken ct)
    {
        if (!_loaded)
        {
            _loaded = true;
            if (!_currentUser.IsSuperAdmin)
            {
                var ids = await _repository.GetBranchIdsAsync(_currentUser.CompanyId, _currentUser.UserId, ct);
                _cache = ids.Count == 0 ? null : ids;
            }
        }
        return _cache;
    }

    public async Task<bool> CanUseBranchAsync(int branchId, CancellationToken ct)
        => await AllowedBranchesAsync(ct) is not { } allowed || allowed.Contains(branchId);

    public async Task EnsureBranchAsync(int branchId, CancellationToken ct)
    {
        if (!await CanUseBranchAsync(branchId, ct))
            throw new BadRequestException("Bu filialda işləməyə icazəniz yoxdur.");
    }

    public async Task EnsureWarehouseAsync(int warehouseId, CancellationToken ct)
    {
        if (await AllowedBranchesAsync(ct) is null) return;
        var branch = await _repository.GetWarehouseBranchAsync(_currentUser.CompanyId, warehouseId, ct);
        if (branch is null || !await CanUseBranchAsync(branch.Value, ct))
            throw new BadRequestException("Bu anbara icazəniz yoxdur.");
    }

    /// <summary>At least one of the warehouses must be the user's (a transfer is worked on from either end).</summary>
    public async Task EnsureAnyWarehouseAsync(CancellationToken ct, params int[] warehouseIds)
    {
        if (await AllowedWarehousesAsync(ct) is not { } allowed) return;
        if (!warehouseIds.Any(allowed.Contains))
            throw new BadRequestException("Bu anbarlara icazəniz yoxdur.");
    }

    /// <summary>The branches a report covers: the one picked, otherwise everything the user may see (null).</summary>
    public async Task<IReadOnlyCollection<int>?> BranchScopeAsync(int? branchId, CancellationToken ct)
    {
        if (branchId is not { } id) return await AllowedBranchesAsync(ct);
        await EnsureBranchAsync(id, ct);
        return new[] { id };
    }

    /// <summary>
    /// The warehouses a report covers. With a branch picked these are its own warehouses and the ones shared by all branches
    /// (still within what the user may see); otherwise the same as <see cref="AllowedWarehousesAsync"/>.
    /// </summary>
    public async Task<HashSet<int>?> WarehouseScopeAsync(int? branchId, CancellationToken ct)
    {
        var allowed = await AllowedWarehousesAsync(ct);
        if (branchId is not { } id) return allowed;
        await EnsureBranchAsync(id, ct);
        var picked = (await _repository.GetWarehouseIdsForBranchAsync(_currentUser.CompanyId, id, ct)).ToHashSet();
        if (allowed is not null) picked.IntersectWith(allowed);
        return picked;
    }

    /// <summary>The warehouses of the allowed branches, or null when not limited.</summary>
    public async Task<HashSet<int>?> AllowedWarehousesAsync(CancellationToken ct)
        => await AllowedBranchesAsync(ct) is { } allowed
            ? (await _repository.GetWarehouseIdsInBranchesAsync(_currentUser.CompanyId, allowed, ct)).ToHashSet()
            : null;
}
