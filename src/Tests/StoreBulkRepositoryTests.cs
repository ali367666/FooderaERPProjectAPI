using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Models;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>The bulk-delete page: what may be deleted, what is blocked and why, and that nothing leaks across companies.</summary>
public class StoreBulkRepositoryTests
{
    private const int Company = 1;

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly StoreBulkRepository _repo;

    public StoreBulkRepositoryTests() => _repo = new StoreBulkRepository(_db);

    private static StoreBulkRecord One(IEnumerable<StoreBulkRecord> rows, int id) => rows.Single(r => r.Id == id);

    // ---- users ----

    [Fact]
    public async Task A_user_is_blocked_when_it_is_you_the_head_admin_or_has_history_and_free_otherwise()
    {
        var owner = new AppRole { Id = 1, Name = AppRoles.CompanySuperAdmin, NormalizedName = AppRoles.CompanySuperAdmin.ToUpperInvariant() };
        _db.Roles.Add(owner);
        _db.Users.AddRange(
            new User { Id = 1, UserName = "me", FullName = "Mən", CompanyId = Company },
            new User { Id = 2, UserName = "boss", FullName = "Baş", CompanyId = Company },
            new User { Id = 3, UserName = "busy", FullName = "Məşğul", CompanyId = Company },
            new User { Id = 4, UserName = "free", FullName = "Azad", CompanyId = Company },
            new User { Id = 5, UserName = "far", FullName = "Uzaq", CompanyId = 2 });
        _db.UserRoles.Add(new IdentityUserRole<int> { UserId = 2, RoleId = 1 });
        _db.AuditLogs.Add(new AuditLog { UserId = 3, CompanyId = Company, EntityName = "X", EntityId = "1", ActionType = "Create", Message = "x" });
        await _db.SaveChangesAsync();

        var rows = await _repo.SearchAsync(Company, StoreBulkObjectType.Users, null, null, null, currentUserId: 1, default);

        Assert.Equal(4, rows.Count);                                          // never another company's
        Assert.Equal("Özünüzü silə bilməzsiniz.", One(rows, 1).BlockReason);
        Assert.Equal("Baş administrator silinmir.", One(rows, 2).BlockReason);
        Assert.Contains("tarixçəsi var", One(rows, 3).BlockReason);
        Assert.Null(One(rows, 4).BlockReason);
    }

    // ---- catalogs ----

    [Fact]
    public async Task A_customer_with_a_sale_is_blocked_and_search_matches_name_or_code_in_any_case()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "C-001", Name = "Əli" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 2, CompanyId = Company, Code = "C-002", Name = "Vəli" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 3, CompanyId = 2, Code = "C-003", Name = "Başqa" });
        _db.StoreLedgerEntries.Add(new StoreLedgerEntry { CompanyId = Company, PartyType = StoreLedgerPartyType.Customer, PartyId = 1 });
        await _db.SaveChangesAsync();

        var all = await _repo.SearchAsync(Company, StoreBulkObjectType.Customers, null, null, null, 0, default);
        var byCode = await _repo.SearchAsync(Company, StoreBulkObjectType.Customers, null, null, "  c-002 ", 0, default);

        Assert.Equal(new[] { 1, 2 }, all.Select(r => r.Id).OrderBy(i => i));
        Assert.NotNull(One(all, 1).BlockReason);
        Assert.Null(One(all, 2).BlockReason);
        Assert.Equal(2, Assert.Single(byCode).Id);
    }

    [Fact]
    public async Task GetAsync_returns_only_the_asked_ids_of_this_company()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "A", Name = "A" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 2, CompanyId = Company, Code = "B", Name = "B" });
        _db.StoreCustomers.Add(new StoreCustomer { Id = 3, CompanyId = 2, Code = "C", Name = "C" });
        await _db.SaveChangesAsync();

        var rows = await _repo.GetAsync(Company, StoreBulkObjectType.Customers, new[] { 2, 3 }, 0, default);

        Assert.Equal(2, Assert.Single(rows).Id);
    }

    // ---- marks ----

    [Fact]
    public async Task Marking_is_idempotent_unmarking_removes_and_the_mark_shows_in_the_list()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "A", Name = "A" });
        await _db.SaveChangesAsync();
        var key = new StoreBulkKey { Type = StoreBulkObjectType.Customers, Id = 1 };

        await _repo.SetMarksAsync(Company, new[] { key, key }, true, 9, default);
        await _repo.SetMarksAsync(Company, new[] { key }, true, 9, default);

        Assert.Single(_db.StoreDeletionMarks);
        Assert.True((await _repo.SearchAsync(Company, StoreBulkObjectType.Customers, null, null, null, 0, default)).Single().IsMarked);

        await _repo.SetMarksAsync(Company, new[] { key }, false, 9, default);

        Assert.Empty(_db.StoreDeletionMarks);
    }

    [Fact]
    public async Task Another_companys_marks_are_not_touched_or_shown()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "A", Name = "A" });
        _db.StoreDeletionMarks.Add(new StoreDeletionMark { CompanyId = 2, ObjectType = StoreBulkObjectType.Customers, ObjectId = 1 });
        await _db.SaveChangesAsync();

        Assert.False((await _repo.SearchAsync(Company, StoreBulkObjectType.Customers, null, null, null, 0, default)).Single().IsMarked);
        await _repo.SetMarksAsync(Company, new[] { new StoreBulkKey { Type = StoreBulkObjectType.Customers, Id = 1 } }, false, 9, default);

        Assert.Single(_db.StoreDeletionMarks);
    }

    // ---- deleting ----

    [Fact]
    public async Task Deleting_removes_the_object_and_its_mark_together()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "A", Name = "A" });
        _db.StoreDeletionMarks.Add(new StoreDeletionMark { CompanyId = Company, ObjectType = StoreBulkObjectType.Customers, ObjectId = 1 });
        await _db.SaveChangesAsync();

        await _repo.DeleteAsync(Company, StoreBulkObjectType.Customers, 1, default);

        Assert.Empty(_db.StoreCustomers);
        Assert.Empty(_db.StoreDeletionMarks);
    }

    [Fact]
    public async Task Another_companys_object_is_never_deleted()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = 2, Code = "A", Name = "A" });
        await _db.SaveChangesAsync();

        await _repo.DeleteAsync(Company, StoreBulkObjectType.Customers, 1, default);

        Assert.Single(_db.StoreCustomers);
    }

    [Fact]
    public async Task A_kind_that_cannot_be_deleted_is_refused_and_a_posted_document_type_stays()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _repo.DeleteAsync(Company, StoreBulkObjectType.Users, 1, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _repo.DeleteAsync(Company, StoreBulkObjectType.Expenses, 1, default));
    }
}
