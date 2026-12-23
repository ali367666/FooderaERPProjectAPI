using Application.Common.Helpers;
using System.Text.Json;
using Application.Common.Interfaces;
using Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// Writes the audit trail of the administration screens (users, roles and their permissions, devices,
/// printers, branch sections...) from the saved changes themselves, so no screen can be forgotten.
/// Only changes made by a signed-in user are logged, secrets are masked, and a failed audit write
/// never fails the change that was already saved.
/// </summary>
public sealed class AdminAuditInterceptor : SaveChangesInterceptor
{
    private const string Mask = "***";

    private static readonly Dictionary<Type, string> Audited = new()
    {
        [typeof(User)] = "User",
        [typeof(AppRole)] = "Role",
        [typeof(Printer)] = "Printer",
        [typeof(PrinterStationType)] = "PrinterStationType",
        [typeof(MenuItemType)] = "MenuItemType",
        [typeof(RestaurantSection)] = "RestaurantSection",
        [typeof(DeliveryIntegration)] = "DeliveryIntegration",
        [typeof(ScaleDevice)] = "ScaleDevice",
        [typeof(FiscalDevice)] = "FiscalDevice",
        [typeof(Workstation)] = "Workstation",
    };

    private static readonly HashSet<string> Secrets = new(StringComparer.Ordinal)
    {
        "PasswordHash", "Code", "ProtectedCode", "RfidCardId", "ApiKey", "WebhookSecret", "Settings",
    };

    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        "SecurityStamp", "ConcurrencyStamp", "AccessFailedCount", "LockoutEnd", "NormalizedUserName",
        "NormalizedEmail", "NormalizedName", "CreatedAtUtc", "CreatedByUserId", "LastModifiedAtUtc",
        "LastModifiedByUserId", "LastSeenAtUtc",
    };

    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<AdminAuditInterceptor> _logger;
    private readonly List<Change> _pending = new();

    public AdminAuditInterceptor(ICurrentUserService currentUser, ILogger<AdminAuditInterceptor> logger)
    {
        _currentUser = currentUser;
        _logger = logger;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        WriteAsync(eventData.Context, CancellationToken.None).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await WriteAsync(eventData.Context, cancellationToken);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending.Clear();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    private void Capture(DbContext? context)
    {
        _pending.Clear();
        if (context is null || _currentUser.UserId <= 0)
            return;

        var entries = context.ChangeTracker.Entries().ToList();

        foreach (var entry in entries)
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (Audited.TryGetValue(entry.Metadata.ClrType, out var name))
                CaptureEntity(entry, name);
            else if (entry.Entity is IdentityUserRole<int> userRole && entry.State != EntityState.Modified)
                CaptureUserRole(userRole, entry.State);
        }

        CaptureRolePermissions(entries);
    }

    private void CaptureEntity(EntityEntry entry, string name)
    {
        var properties = entry.Properties.Where(p => !Ignored.Contains(p.Metadata.Name)).ToList();

        if (entry.State == EntityState.Added)
        {
            // The id exists only after the save, so the values are read then.
            _pending.Add(new Change(name, "Create", entry, null, null, $"{AzerbaijaniNames.Entity(name)} yaradıldı."));
            return;
        }

        var oldValues = Snapshot(properties, p => p.OriginalValue);
        var id = Key(entry);
        var companyId = CompanyOf(entry);

        if (entry.State == EntityState.Deleted)
        {
            _pending.Add(new Change(name, "Delete", null, id, companyId, $"{AzerbaijaniNames.Entity(name)} silindi.") { OldValues = oldValues });
            return;
        }

        var changed = properties
            .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
            .Select(p => Label(p.Metadata.Name))
            .ToList();
        if (changed.Count == 0)
            return;

        _pending.Add(new Change(name, "Update", null, id, companyId, $"{AzerbaijaniNames.Entity(name)} yeniləndi: {string.Join(", ", changed)}.")
        {
            OldValues = oldValues,
            NewValues = Snapshot(properties, p => p.CurrentValue),
        });
    }

    private void CaptureUserRole(IdentityUserRole<int> userRole, EntityState state)
    {
        var added = state == EntityState.Added;
        var values = JsonSerializer.Serialize(new { userRole.UserId, userRole.RoleId });

        _pending.Add(new Change(
            "UserRole",
            added ? "Create" : "Delete",
            null,
            userRole.UserId.ToString(),
            null,
            added ? $"İstifadəçiyə rol təyin edildi. Rol: {userRole.RoleId}." : $"İstifadəçidən rol silindi. Rol: {userRole.RoleId}.")
        {
            UserOfCompany = userRole.UserId,
            OldValues = added ? null : values,
            NewValues = added ? values : null,
        });
    }

    /// <summary>
    /// A role's permissions are saved by replacing the whole set, so one entry per role says what was
    /// actually granted and taken away.
    /// </summary>
    private void CaptureRolePermissions(List<EntityEntry> entries)
    {
        var byRole = entries
            .Where(e => e.Entity is RolePermission)
            .GroupBy(e => ((RolePermission)e.Entity).RoleId);

        foreach (var role in byRole)
        {
            var before = role.Where(e => e.State != EntityState.Added)
                .Select(e => ((RolePermission)e.Entity).PermissionId).ToHashSet();
            var after = role.Where(e => e.State != EntityState.Deleted)
                .Select(e => ((RolePermission)e.Entity).PermissionId).ToHashSet();

            var removed = before.Except(after).Order().ToList();
            var added = after.Except(before).Order().ToList();
            if (removed.Count == 0 && added.Count == 0)
                continue;

            _pending.Add(new Change(
                "RolePermission", "Update", null, role.Key.ToString(), null,
                $"Rolun icazələri dəyişdirildi. Əlavə edilən: {added.Count}, silinən: {removed.Count}.")
            {
                RoleOfCompany = role.Key,
                OldValues = JsonSerializer.Serialize(new { RemovedPermissionIds = removed }),
                NewValues = JsonSerializer.Serialize(new { AddedPermissionIds = added }),
            });
        }
    }

    private async Task WriteAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null || _pending.Count == 0)
            return;

        // Taken out first: saving the audit rows runs this interceptor again.
        var changes = _pending.ToList();
        _pending.Clear();

        var logs = new List<AuditLog>();
        try
        {
            foreach (var change in changes)
            {
                var companyId = change.CompanyId;
                var entityId = change.EntityId;
                var newValues = change.NewValues;

                if (change.Created is { } created)
                {
                    entityId = Key(created);
                    companyId = CompanyOf(created);
                    newValues = Snapshot(
                        created.Properties.Where(p => !Ignored.Contains(p.Metadata.Name)), p => p.CurrentValue);
                }
                else if (change.UserOfCompany is { } userId)
                {
                    companyId = await context.Set<User>().Where(x => x.Id == userId)
                        .Select(x => (int?)x.CompanyId).FirstOrDefaultAsync(cancellationToken);
                }
                else if (change.RoleOfCompany is { } roleId)
                {
                    companyId = await context.Set<AppRole>().Where(x => x.Id == roleId)
                        .Select(x => x.CompanyId).FirstOrDefaultAsync(cancellationToken);
                }

                logs.Add(new AuditLog
                {
                    EntityName = change.EntityName,
                    EntityId = entityId ?? "0",
                    ActionType = change.ActionType,
                    OldValues = change.OldValues,
                    NewValues = newValues,
                    Message = change.Message.Length <= 500 ? change.Message : change.Message[..500],
                    UserId = _currentUser.UserId,
                    CompanyId = companyId ?? _currentUser.CompanyId,
                    IsSuccess = true,
                });
            }

            context.Set<AuditLog>().AddRange(logs);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            foreach (var log in logs)
                context.Entry(log).State = EntityState.Detached;

            _logger.LogError(ex, "Audit log could not be written for {Count} change(s).", changes.Count);
        }
    }

    private static string Snapshot(IEnumerable<PropertyEntry> properties, Func<PropertyEntry, object?> value) =>
        JsonSerializer.Serialize(properties.ToDictionary(
            p => Label(p.Metadata.Name),
            p => Secrets.Contains(p.Metadata.Name) && value(p) is not null ? Mask : value(p)));

    private static string Label(string property) => AzerbaijaniNames.Field(property);

    private static string Key(EntityEntry entry) =>
        string.Join(":", entry.Metadata.FindPrimaryKey()!.Properties.Select(p => entry.Property(p.Name).CurrentValue));

    private static int? CompanyOf(EntityEntry entry) =>
        entry.Metadata.FindProperty("CompanyId") is null ? null : entry.Property("CompanyId").CurrentValue as int?;

    private sealed record Change(
        string EntityName,
        string ActionType,
        EntityEntry? Created,
        string? EntityId,
        int? CompanyId,
        string Message)
    {
        public string? OldValues { get; init; }
        public string? NewValues { get; init; }
        public int? UserOfCompany { get; init; }
        public int? RoleOfCompany { get; init; }
    }
}
