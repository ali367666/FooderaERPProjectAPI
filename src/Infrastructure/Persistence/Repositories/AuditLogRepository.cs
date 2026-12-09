using Application.AuditLogs.Dtos.Request;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class AuditLogRepository : IAuditLogRepository
{
    private readonly AppDbContext _context;

    public AuditLogRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<AuditLog>> GetAllAsync(
        string? entityName,
        string? entityId,
        string? actionType,
        int? userId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? search,
        int? companyId,
        CancellationToken cancellationToken)
    {
        var query = _context.AuditLogs.AsNoTracking();

        if (companyId.HasValue)
            query = query.Where(x => x.CompanyId == companyId.Value);

        if (!string.IsNullOrWhiteSpace(entityName))
            query = query.Where(x => x.EntityName.ToLower().Contains(entityName.ToLower()));

        if (!string.IsNullOrWhiteSpace(entityId))
            query = query.Where(x => x.EntityId.ToLower().Contains(entityId.ToLower()));

        if (!string.IsNullOrWhiteSpace(actionType))
            query = query.Where(x => x.ActionType.ToLower().Contains(actionType.ToLower()));

        if (userId.HasValue)
            query = query.Where(x => x.UserId == userId.Value);

        if (fromUtc.HasValue)
            query = query.Where(x => x.CreatedAtUtc >= fromUtc.Value);

        if (toUtc.HasValue)
            query = query.Where(x => x.CreatedAtUtc <= toUtc.Value);

        query = Search(query, search);

        return await query
            .Include(x => x.User)
            .OrderByDescending(x => x.CreatedAtUtc)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<AuditLog> Items, int TotalCount)> GetPageAsync(
        AuditLogPageFilter filter,
        CancellationToken cancellationToken)
    {
        var query = _context.AuditLogs.AsNoTracking();

        if (filter.CompanyId.HasValue)
            query = query.Where(x => x.CompanyId == filter.CompanyId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Id))
        {
            var id = filter.Id.Trim();
            query = query.Where(x => x.Id.ToString().Contains(id));
        }

        if (!string.IsNullOrWhiteSpace(filter.User))
        {
            var user = filter.User.Trim().ToLower();
            query = query.Where(x => x.User != null
                && (x.User.FullName.ToLower().Contains(user) || (x.User.Email != null && x.User.Email.ToLower().Contains(user))));
        }

        if (!string.IsNullOrWhiteSpace(filter.ActionType))
            query = query.Where(x => x.ActionType.ToLower().Contains(filter.ActionType.Trim().ToLower()));

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
            query = query.Where(x => x.EntityName.ToLower().Contains(filter.EntityName.Trim().ToLower()));

        if (!string.IsNullOrWhiteSpace(filter.EntityId))
            query = query.Where(x => x.EntityId.ToLower().Contains(filter.EntityId.Trim().ToLower()));

        if (filter.UserId.HasValue)
            query = query.Where(x => x.UserId == filter.UserId.Value);

        if (filter.FromUtc.HasValue)
            query = query.Where(x => x.CreatedAtUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            query = query.Where(x => x.CreatedAtUtc <= filter.ToUtc.Value);

        query = Search(query, filter.Search);

        var total = await query.CountAsync(cancellationToken);

        var ordered = filter.OldestFirst
            ? query.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id);

        var items = await ordered
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Include(x => x.User)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    private static IQueryable<AuditLog> Search(IQueryable<AuditLog> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var s = search.Trim().ToLower();
        return query.Where(x =>
            (x.Message != null && x.Message.ToLower().Contains(s)) ||
            (x.EntityName != null && x.EntityName.ToLower().Contains(s)) ||
            (x.EntityId != null && x.EntityId.ToLower().Contains(s)) ||
            (x.ActionType != null && x.ActionType.ToLower().Contains(s)) ||
            (x.OldValues != null && x.OldValues.ToLower().Contains(s)) ||
            (x.NewValues != null && x.NewValues.ToLower().Contains(s)) ||
            (x.User != null && x.User.FullName != null && x.User.FullName.ToLower().Contains(s)) ||
            (x.User != null && x.User.Email != null && x.User.Email.ToLower().Contains(s)));
    }

    public async Task<AuditLog?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        return await _context.AuditLogs
            .AsNoTracking()
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task AddAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        await _context.AuditLogs.AddAsync(auditLog, cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}