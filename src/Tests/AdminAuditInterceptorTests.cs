using Application.Common.Interfaces;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The audit trail of the admin screens: who changed what, with secrets masked.</summary>
public class AdminAuditInterceptorTests
{
    private readonly ICurrentUserService _current = Substitute.For<ICurrentUserService>();
    private readonly AppDbContext _db;

    public AdminAuditInterceptorTests()
    {
        _current.UserId.Returns(7);
        _current.CompanyId.Returns(1);
        _db = new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AdminAuditInterceptor(_current, NullLogger<AdminAuditInterceptor>.Instance))
            .Options);
    }

    private static User NewUser(string name = "ali") =>
        new() { UserName = name, FullName = name, CompanyId = 3, Code = "123456", RfidCardId = "CARD-99", PasswordHash = "HASH-SECRET" };

    [Fact]
    public async Task A_created_user_is_logged_with_the_secrets_masked_and_the_real_id_and_company()
    {
        var user = NewUser();
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var log = Assert.Single(_db.Set<AuditLog>());
        Assert.Equal("Create", log.ActionType);
        Assert.Equal("User", log.EntityName);
        Assert.Equal(user.Id.ToString(), log.EntityId);
        Assert.Equal(3, log.CompanyId);
        Assert.Equal(7, log.UserId);
        Assert.Contains("***", log.NewValues);
        foreach (var secret in new[] { "123456", "CARD-99", "HASH-SECRET" })
            Assert.DoesNotContain(secret, log.NewValues);
    }

    [Fact]
    public async Task An_update_names_only_what_changed_and_never_shows_a_secret()
    {
        var user = NewUser();
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        _db.Set<AuditLog>().RemoveRange(_db.Set<AuditLog>());
        await _db.SaveChangesAsync();

        user.PhoneNumber = "0501234567";
        user.Code = "654321";
        await _db.SaveChangesAsync();

        var log = _db.Set<AuditLog>().Single(l => l.ActionType == "Update");
        Assert.DoesNotContain("654321", log.NewValues);
        Assert.DoesNotContain("123456", log.OldValues);
        Assert.Contains("0501234567", log.NewValues);
        Assert.Contains("yeniləndi", log.Message);
    }

    [Fact]
    public async Task A_save_that_changes_nothing_audited_writes_no_log()
    {
        var user = NewUser();
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        var before = _db.Set<AuditLog>().Count();

        user.SecurityStamp = "new-stamp";                           // ignored noise
        await _db.SaveChangesAsync();

        Assert.Equal(before, _db.Set<AuditLog>().Count());
    }

    [Fact]
    public async Task A_deleted_user_is_logged_with_the_old_values()
    {
        var user = NewUser();
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();

        var log = _db.Set<AuditLog>().Single(l => l.ActionType == "Delete");
        Assert.Equal(user.Id.ToString(), log.EntityId);
        Assert.Contains("ali", log.OldValues);
        Assert.DoesNotContain("HASH-SECRET", log.OldValues);
    }

    [Fact]
    public async Task Nothing_is_logged_when_nobody_is_signed_in()
    {
        _current.UserId.Returns(0);

        _db.Users.Add(NewUser());
        await _db.SaveChangesAsync();

        Assert.Empty(_db.Set<AuditLog>());
    }

    [Fact]
    public async Task Things_that_are_not_admin_screens_are_not_logged()
    {
        _db.Companies.Add(new Company { CompanyCode = "C1", CountryCode = "AZ", Name = "X" });
        await _db.SaveChangesAsync();

        Assert.Empty(_db.Set<AuditLog>());
    }

    [Fact]
    public async Task Giving_and_taking_a_role_is_logged_against_the_users_company()
    {
        var user = NewUser();
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        _db.Set<AuditLog>().RemoveRange(_db.Set<AuditLog>());
        await _db.SaveChangesAsync();

        var link = new IdentityUserRole<int> { UserId = user.Id, RoleId = 5 };
        _db.UserRoles.Add(link);
        await _db.SaveChangesAsync();
        _db.UserRoles.Remove(link);
        await _db.SaveChangesAsync();

        var logs = _db.Set<AuditLog>().Where(l => l.EntityName == "UserRole").OrderBy(l => l.Id).ToList();
        Assert.Equal(new[] { "Create", "Delete" }, logs.Select(l => l.ActionType));
        Assert.All(logs, l => Assert.Equal(3, l.CompanyId));
        Assert.All(logs, l => Assert.Equal(user.Id.ToString(), l.EntityId));
    }

    [Fact]
    public async Task Replacing_a_roles_permissions_is_one_entry_with_what_was_added_and_removed()
    {
        var role = new AppRole { Name = "Ofisiant", NormalizedName = "OFISIANT", CompanyId = 4 };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync();
        var kept = new RolePermission { RoleId = role.Id, PermissionId = 1 };
        var dropped = new RolePermission { RoleId = role.Id, PermissionId = 2 };
        _db.RolePermissions.AddRange(kept, dropped);
        await _db.SaveChangesAsync();
        _db.Set<AuditLog>().RemoveRange(_db.Set<AuditLog>());
        await _db.SaveChangesAsync();

        _db.RolePermissions.RemoveRange(kept, dropped);             // saved by replacing the whole set
        _db.RolePermissions.AddRange(new RolePermission { RoleId = role.Id, PermissionId = 1 }, new RolePermission { RoleId = role.Id, PermissionId = 3 });
        await _db.SaveChangesAsync();

        var log = Assert.Single(_db.Set<AuditLog>().Where(l => l.EntityName == "RolePermission"));
        Assert.Equal(4, log.CompanyId);
        Assert.Contains("[2]", log.OldValues);
        Assert.Contains("[3]", log.NewValues);
    }
}
