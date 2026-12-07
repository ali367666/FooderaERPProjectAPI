using Application.AuditLogs.Dtos.Request;
using Application.AuditLogs.Dtos.Response;
using Application.AuditLogs.Queries.GetAll;
using Application.AuditLogs.Queries.GetById;
using Application.AuditLogs.Queries.GetPage;
using Application.CashMovement.Commands.UploadCashAttachment;
using Application.CashMovement.Dtos.Response;
using Application.CashMovement.Queries;
using Application.CashMovement.Queries.GetCashExpenseCategories;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;
using Cash = Domain.Entities.CashMovement;

namespace Tests;

public class CashListAttachmentAndAuditLogQueriesTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public CashListAttachmentAndAuditLogQueriesTests() => _user.CompanyId.Returns(1);

    // ---- cash movements ----

    [Fact]
    public async Task The_cash_movements_of_a_branch_are_listed_for_the_period_with_who_made_them()
    {
        var repo = Substitute.For<ICashMovementRepository>();
        var from = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(1);
        var at = from.AddHours(9);
        repo.GetAllByRestaurantAsync(1, 4, from, to, Arg.Any<CancellationToken>()).Returns(new List<Cash>
        {
            new() { Id = 1, RestaurantId = 4, Type = CashMovementType.Withdrawal, Amount = 25m, Reason = "Ice", Category = "Supplies", AttachmentUrl = "/f/1.png", CreatedByUserId = 8, CreatedByUser = new User { FullName = "Ali Aliyev" }, CreatedAtUtc = at },
            new() { Id = 2, RestaurantId = 4, Type = CashMovementType.Deposit, Amount = 100m },
        });

        var r = await new GetAllCashMovementsQueryHandler(repo, _user).Handle(new GetAllCashMovementsQuery(4, from, to), default);

        Assert.Equal(2, r.Count);
        Assert.Equal((CashMovementType.Withdrawal, 25m, "Ice", "Supplies", "/f/1.png", "Ali Aliyev", at), (r[0].Type, r[0].Amount, r[0].Reason, r[0].Category, r[0].AttachmentUrl, r[0].CreatedByUserName, r[0].CreatedAtUtc));
        Assert.Null(r[1].CreatedByUserName);
    }

    [Fact]
    public async Task An_attachment_is_stored_under_a_cash_name_with_its_extension_and_the_address_is_returned()
    {
        var files = Substitute.For<IFileStorageService>();
        files.UploadAsync(Arg.Any<Stream>(), "cash.pdf", "application/pdf", Arg.Any<CancellationToken>()).Returns("/uploads/abc.pdf");
        using var content = new MemoryStream(new byte[] { 1, 2, 3 });

        var url = await new UploadCashAttachmentCommandHandler(files).Handle(new UploadCashAttachmentCommand(content, ".pdf", "application/pdf"), default);

        Assert.Equal("/uploads/abc.pdf", url);
    }

    [Fact]
    public async Task Expense_categories_are_listed_for_the_callers_company()
    {
        var categories = Substitute.For<ICashExpenseCategoryRepository>();
        var mapper = Substitute.For<IMapper>();
        var rows = new List<CashExpenseCategory> { new() { Id = 1, Name = "Supplies" } };
        categories.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(rows);
        mapper.Map<List<CashExpenseCategoryResponse>>(rows).Returns(new List<CashExpenseCategoryResponse> { new(1, "Supplies") });

        var r = await new GetCashExpenseCategoriesQueryHandler(categories, mapper, _user).Handle(new GetCashExpenseCategoriesQuery(), default);

        Assert.Equal("Supplies", r.Single().Name);
    }

    // ---- audit log ----

    private readonly IAuditLogRepository _logs = Substitute.For<IAuditLogRepository>();

    private static AuditLog Log(long id, int? companyId = 1, User? user = null) => new()
    {
        Id = id, EntityName = "Order", EntityId = "5", ActionType = "Update", Message = "m", CompanyId = companyId, UserId = user is null ? null : 3,
        User = user, IsSuccess = true, OldValues = "{}", NewValues = "{\"a\":1}", CorrelationId = "c-1",
    };

    [Fact]
    public async Task A_tenant_user_always_reads_only_their_own_companys_audit_trail()
    {
        _logs.GetAllAsync(default, default, default, default, default, default, default, default, default).ReturnsForAnyArgs(new List<AuditLog> { Log(1) });
        var h = new GetAuditLogsQueryHandler(_logs, _user);

        var r = await h.Handle(new GetAuditLogsQuery("Order", "5", "Update", 3, null, null, "x", CompanyId: 9), default);

        Assert.Single(r.Data!);
        await _logs.Received(1).GetAllAsync("Order", "5", "Update", 3, null, null, "x", 1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_reads_one_chosen_company_or_everything()
    {
        _logs.GetAllAsync(default, default, default, default, default, default, default, default, default).ReturnsForAnyArgs(new List<AuditLog>());
        _user.IsSuperAdmin.Returns(true);
        var h = new GetAuditLogsQueryHandler(_logs, _user);

        await h.Handle(new GetAuditLogsQuery(null, null, null, null, null, null, null, 9), default);
        await h.Handle(new GetAuditLogsQuery(null, null, null, null, null, null, null, 0), default);
        await h.Handle(new GetAuditLogsQuery(null, null, null, null, null, null, null), default);

        await _logs.Received(1).GetAllAsync(null, null, null, null, null, null, null, 9, Arg.Any<CancellationToken>());
        await _logs.Received(2).GetAllAsync(null, null, null, null, null, null, null, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_who_did_it_part_is_trimmed_and_empty_for_a_system_entry()
    {
        _logs.GetAllAsync(default, default, default, default, default, default, default, default, default).ReturnsForAnyArgs(new List<AuditLog>
        {
            Log(1, user: new User { FullName = "  Ali Aliyev ", Email = " ali@x.az " }),
            Log(2, user: new User { FullName = " ", Email = "" }),
            Log(3),
        });

        var r = (await new GetAuditLogsQueryHandler(_logs, _user).Handle(new GetAuditLogsQuery(null, null, null, null, null, null, null), default)).Data!;

        Assert.Equal(("Ali Aliyev", "ali@x.az"), (r[0].UserFullName, r[0].UserEmail));
        Assert.Equal((null, null), (r[1].UserFullName, r[1].UserEmail));
        Assert.Equal((null, null), (r[2].UserFullName, r[2].UserEmail));
        Assert.Equal(("Order", "5", "Update", "c-1", true), (r[0].EntityName, r[0].EntityId, r[0].ActionType, r[0].CorrelationId, r[0].IsSuccess));
    }

    [Fact]
    public async Task One_log_entry_is_hidden_from_other_companies_and_from_platform_level_entries_unless_super_admin()
    {
        _logs.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Log(1));
        _logs.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Log(2, companyId: 2));
        _logs.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(Log(3, companyId: null));
        var h = new GetAuditLogByIdQueryHandler(_logs, _user);

        Assert.True((await h.Handle(new GetAuditLogByIdQuery(1), default)).Success);
        Assert.False((await h.Handle(new GetAuditLogByIdQuery(2), default)).Success);
        Assert.False((await h.Handle(new GetAuditLogByIdQuery(3), default)).Success);
        Assert.False((await h.Handle(new GetAuditLogByIdQuery(99), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await h.Handle(new GetAuditLogByIdQuery(2), default)).Success);
        Assert.True((await h.Handle(new GetAuditLogByIdQuery(3), default)).Success);
    }

    [Fact]
    public async Task The_audit_page_is_clamped_scoped_to_the_company_and_reports_the_total()
    {
        AuditLogPageFilter? seen = null;
        _logs.GetPageAsync(Arg.Do<AuditLogPageFilter>(f => seen = f), Arg.Any<CancellationToken>()).Returns((new List<AuditLog> { Log(1), Log(2) }, 57));
        var h = new GetAuditLogPageQueryHandler(_logs, _user);

        var r = await h.Handle(new GetAuditLogPageQuery(new AuditLogPageFilter { Page = -4, PageSize = 9999, CompanyId = 9 }), default);

        Assert.Equal((1, 200, 1), (seen!.Page, seen.PageSize, seen.CompanyId));      // a tenant is pinned to their own company
        Assert.Equal((2, 57, 1, 200), (r.Data!.Items.Count, r.Data.TotalCount, r.Data.Page, r.Data.PageSize));

        await h.Handle(new GetAuditLogPageQuery(new AuditLogPageFilter { PageSize = 0 }), default);
        Assert.Equal(1, seen.PageSize);
    }

    [Fact]
    public async Task A_super_admin_picks_the_company_of_the_page_or_sees_all()
    {
        AuditLogPageFilter? seen = null;
        _logs.GetPageAsync(Arg.Do<AuditLogPageFilter>(f => seen = f), Arg.Any<CancellationToken>()).Returns((new List<AuditLog>(), 0));
        _user.IsSuperAdmin.Returns(true);
        var h = new GetAuditLogPageQueryHandler(_logs, _user);

        await h.Handle(new GetAuditLogPageQuery(new AuditLogPageFilter { CompanyId = 9 }), default);
        Assert.Equal(9, seen!.CompanyId);

        await h.Handle(new GetAuditLogPageQuery(new AuditLogPageFilter { CompanyId = 0 }), default);
        Assert.Null(seen.CompanyId);

        await h.Handle(new GetAuditLogPageQuery(new AuditLogPageFilter()), default);
        Assert.Null(seen.CompanyId);
    }
}
