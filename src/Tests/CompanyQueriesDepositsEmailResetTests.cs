using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Company.Commands.Update;
using Application.Company.Dtos.Request;
using Application.Company.Dtos.Responce;
using Application.Company.Queries;
using Application.Company.Queries.GetCompanies;
using Application.Company.Queries.GetCompanyByCode;
using Application.Company.Queries.GetCompanyById;
using Application.CompanyDataReset.Commands.ResetCompanyData;
using Application.CompanyDataReset.Dtos.Request;
using Application.CompanyDataReset.Dtos.Response;
using Application.CompanyDataReset.Queries.GetCompanyDataSummary;
using Application.CompanyDeposits.Commands.AddCompanyDeposit;
using Application.CompanyDeposits.Dtos.Request;
using Application.CompanyDeposits.Queries.GetCompanyDeposits;
using Application.CompanyEmail.Commands.DeleteCompanyEmailSettings;
using Application.CompanyEmail.Commands.SaveCompanyEmailSettings;
using Application.CompanyEmail.Commands.SendTestEmail;
using Application.CompanyEmail.Dtos.Request;
using Application.CompanyEmail.Dtos.Response;
using Application.CompanyEmail.Queries.GetCompanyEmailSettings;
using AutoMapper;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Firm = Domain.Entities.Company;

namespace Tests;

public class CompanyQueriesDepositsEmailResetTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    public CompanyQueriesDepositsEmailResetTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(42);
    }

    private static Firm Co(int id, string code = "ACME", string name = "Acme") => new() { Id = id, CompanyCode = code, Name = name, Country = Country.Azerbaijan, CountryCode = "AZ" };

    // ---- reading companies ----

    [Fact]
    public async Task A_company_admin_sees_only_their_own_company_and_a_super_admin_sees_all_with_their_figures()
    {
        _companies.GetAllAsync(false, Arg.Any<CancellationToken>()).Returns(new List<Firm> { Co(1), Co(2, "B", "B Co") });
        _mapper.Map<List<GetAllCompaniesResponse>>(Arg.Any<object>()).Returns(c =>
            ((List<Firm>)c[0]).Select(x => new GetAllCompaniesResponse { Id = x.Id, Name = x.Name }).ToList());
        _companies.GetStatsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, CompanyStatsRow> { [2] = new() { RestaurantCount = 3 } });
        var h = new GetCompaniesQueryHandler(_companies, _user, _mapper, NullLogger<GetCompaniesQueryHandler>.Instance);

        var own = await h.Handle(new GetCompaniesQuery(), default);
        Assert.Equal(new[] { 1 }, own.Select(x => x.Id));

        _user.IsSuperAdmin.Returns(true);
        var all = await h.Handle(new GetCompaniesQuery(), default);
        Assert.Equal(2, all.Count);
        Assert.Equal(3, all.Single(x => x.Id == 2).Stats.RestaurantCount);
        Assert.Equal(0, all.Single(x => x.Id == 1).Stats.RestaurantCount);

        _companies.GetAllAsync(false, Arg.Any<CancellationToken>()).Returns(new List<Firm>());
        Assert.Empty(await h.Handle(new GetCompaniesQuery(), default));
    }

    [Fact]
    public async Task A_company_is_looked_up_by_id_and_by_code_and_the_platform_company_is_off_limits_by_id()
    {
        _companies.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Co(1));
        _companies.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Co(2, PlatformCompany.Code, "Platform"));
        _mapper.Map<GetCompanyByIdResponse>(Arg.Any<object>()).Returns(c => new GetCompanyByIdResponse { Id = ((Firm)c[0]).Id });
        var byId = new GetCompanyByIdQueryHandler(_companies, _mapper, NullLogger<GetCompanyByIdQueryHandler>.Instance);

        Assert.True((await byId.Handle(new GetCompanyByIdQuery(1), default)).Success);
        var platform = await byId.Handle(new GetCompanyByIdQuery(2), default);
        Assert.False(platform.Success);
        Assert.Equal(PlatformCompany.Message, platform.Message);
        Assert.False((await byId.Handle(new GetCompanyByIdQuery(99), default)).Success);

        var workstations = Substitute.For<IWorkstationRepository>();
        _companies.GetByCompanyCodeAsync("ACME", Arg.Any<CancellationToken>()).Returns(Co(1));
        workstations.GetActiveByCompanyAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Workstation> { new() { Id = 5, Name = "Kassa 1" } });
        _mapper.Map<GetCompanyByCodeResponse>(Arg.Any<object>()).Returns(new GetCompanyByCodeResponse { CompanyId = 1, CompanyName = "Acme" });
        _mapper.Map<List<GetCompanyByCodeResponse.WorkstationLookupItem>>(Arg.Any<object>())
            .Returns(c => ((List<Workstation>)c[0]).Select(w => new GetCompanyByCodeResponse.WorkstationLookupItem { Id = w.Id, Name = w.Name }).ToList());
        var byCode = new GetCompanyByCodeQueryHandler(_companies, workstations, _mapper, NullLogger<GetCompanyByCodeQueryHandler>.Instance);

        var found = await byCode.Handle(new GetCompanyByCodeQuery("ACME"), default);
        Assert.Equal("Kassa 1", found.Data!.Workstations.Single().Name);
        Assert.False((await byCode.Handle(new GetCompanyByCodeQuery("NOPE"), default)).Success);
    }

    // ---- updating a company ----

    private UpdateCompanyCommandHandler UpdateCo() => new(_companies, _audit, NullLogger<UpdateCompanyCommandHandler>.Instance);

    [Fact]
    public async Task Updating_a_company_changes_only_the_filled_fields_resolves_the_country_code_and_audits()
    {
        var c = Co(1);
        c.Description = "old"; c.TaxNumber = "111";
        _companies.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(c);

        var r = await UpdateCo().Handle(new UpdateCompanyCommand(1, new UpdateCompanyRequest { Name = "  ", Description = "new", TaxNumber = "", Country = Country.Turkey }), default);

        Assert.True(r.Success);
        Assert.Equal(("Acme", "new", "111", Country.Turkey), (c.Name, c.Description, c.TaxNumber, c.Country));
        Assert.Equal("TUR", c.CountryCode);
        await _companies.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(Arg.Is<AuditLogEntry>(e => e.EntityName == "Company" && e.ActionType == "Update" && e.OldValues!.Contains("old")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_company_the_platform_company_or_an_unknown_country_cannot_be_updated()
    {
        _companies.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(Co(2, PlatformCompany.Code));
        _companies.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(Co(1));

        Assert.False((await UpdateCo().Handle(new UpdateCompanyCommand(99, new UpdateCompanyRequest()), default)).Success);
        Assert.Equal(PlatformCompany.Message, (await UpdateCo().Handle(new UpdateCompanyCommand(2, new UpdateCompanyRequest { Name = "X" }), default)).Message);
        Assert.False((await UpdateCo().Handle(new UpdateCompanyCommand(1, new UpdateCompanyRequest { Country = (Country)99 }), default)).Success);
        await _companies.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- deposits ----

    private readonly ICompanyDepositRepository _deposits = Substitute.For<ICompanyDepositRepository>();

    [Fact]
    public async Task The_first_deposit_is_the_opening_one_and_later_ones_are_additional()
    {
        var h = new AddCompanyDepositCommandHandler(_deposits, _user);
        CompanyDeposit? added = null;
        await _deposits.AddAsync(Arg.Do<CompanyDeposit>(d => added = d), Arg.Any<CancellationToken>());

        var first = await h.Handle(new AddCompanyDepositCommand(new AddCompanyDepositRequest { Amount = 100.005m, Note = "  start " }), default);
        Assert.True(first.Success);
        Assert.Equal(("Başlanğıc depozit qeyd olundu.", true, 100.01m, "start", 1, 42), (first.Message, added!.IsOpening, added.Amount, added.Note, added.CompanyId, added.CreatedByUserId));

        _deposits.HasOpeningAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        var next = await h.Handle(new AddCompanyDepositCommand(new AddCompanyDepositRequest { Amount = 20m, Note = " " }), default);
        Assert.Equal(("Əlavə depozit qeyd olundu.", false, (string?)null), (next.Message, added.IsOpening, added.Note));
    }

    [Fact]
    public async Task A_deposit_of_nothing_is_refused()
    {
        var h = new AddCompanyDepositCommandHandler(_deposits, _user);

        Assert.False((await h.Handle(new AddCompanyDepositCommand(new AddCompanyDepositRequest { Amount = 0m }), default)).Success);
        Assert.False((await h.Handle(new AddCompanyDepositCommand(new AddCompanyDepositRequest { Amount = 0.004m }), default)).Success);   // rounds to zero
        Assert.False((await h.Handle(new AddCompanyDepositCommand(new AddCompanyDepositRequest { Amount = -5m }), default)).Success);
        await _deposits.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task The_deposit_summary_separates_the_opening_amount_from_the_additional_ones_and_names_who_added_them()
    {
        var at = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _deposits.GetByCompanyAsync(1, Arg.Any<CancellationToken>()).Returns(new List<CompanyDeposit>
        {
            new() { Id = 1, Amount = 100m, IsOpening = true, CreatedByUserId = 42, CreatedAtUtc = at },
            new() { Id = 2, Amount = 30m, CreatedByUserId = 43 },
            new() { Id = 3, Amount = 20m },
        });
        _deposits.GetUserNamesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, string> { [42] = "Ali" });

        var r = await new GetCompanyDepositsQueryHandler(_deposits, _user).Handle(new GetCompanyDepositsQuery(), default);

        Assert.Equal((100m, at, 150m, 50m), (r.OpeningAmount, r.OpeningAtUtc, r.TotalAmount, r.AdditionalAmount));
        Assert.Equal(new string?[] { "Ali", null, null }, r.Entries.Select(e => e.CreatedByUserName));

        _deposits.GetByCompanyAsync(1, Arg.Any<CancellationToken>()).Returns(new List<CompanyDeposit>());
        var empty = await new GetCompanyDepositsQueryHandler(_deposits, _user).Handle(new GetCompanyDepositsQuery(), default);
        Assert.Null(empty.OpeningAmount);
        Assert.Equal(0m, empty.TotalAmount);
    }

    // ---- company e-mail settings ----

    private readonly ICompanyEmailSettingsRepository _mailSettings = Substitute.For<ICompanyEmailSettingsRepository>();
    private readonly ICompanyEmailService _mail = Substitute.For<ICompanyEmailService>();

    private SaveCompanyEmailSettingsCommandHandler SaveMail()
    {
        _mapper.Map<CompanyEmailSettingsDto>(Arg.Any<object>()).Returns(c => new CompanyEmailSettingsDto { IsConfigured = true, Email = ((CompanyEmailSettings)c[0]).Email, SenderName = ((CompanyEmailSettings)c[0]).SenderName });
        _mail.Protect(Arg.Any<string>()).Returns(c => "enc:" + c.Arg<string>());
        return new(_mailSettings, _mail, _mapper, _user);
    }

    private static SaveCompanyEmailSettingsCommand Save(string email, string? password, string? sender = null) =>
        new(new SaveCompanyEmailSettingsRequest { Email = email, AppPassword = password, SenderName = sender });

    [Fact]
    public async Task Saving_mail_settings_the_first_time_needs_a_password_and_stores_it_protected_without_spaces()
    {
        CompanyEmailSettings? added = null;
        await _mailSettings.AddAsync(Arg.Do<CompanyEmailSettings>(s => added = s), Arg.Any<CancellationToken>());

        await Assert.ThrowsAsync<BadRequestException>(() => SaveMail().Handle(Save("hotel@example.com", ""), default));

        var r = await SaveMail().Handle(Save(" hotel@example.com ", "abcd efgh ijkl", " Hotel\r\nDesk "), default);

        Assert.Equal(("hotel@example.com", "Hotel  Desk", "enc:abcdefghijkl", 1), (added!.Email, added.SenderName, added.ProtectedPassword, added.CompanyId));
        Assert.Equal("hotel@example.com", r.Email);
        await _mailSettings.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Changing_only_the_sender_keeps_the_password_but_a_new_address_needs_a_new_one()
    {
        var existing = new CompanyEmailSettings { CompanyId = 1, Email = "hotel@example.com", ProtectedPassword = "enc:old" };
        _mailSettings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(existing);

        await SaveMail().Handle(Save("HOTEL@example.com", null, "Front desk"), default);          // same address, any case
        Assert.Equal(("enc:old", "Front desk"), (existing.ProtectedPassword, existing.SenderName));

        await Assert.ThrowsAsync<BadRequestException>(() => SaveMail().Handle(Save("other@example.com", null), default));

        await SaveMail().Handle(Save("other@example.com", "newpass"), default);
        Assert.Equal(("other@example.com", "enc:newpass"), (existing.Email, existing.ProtectedPassword));
        await _mailSettings.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Mail_settings_refuse_a_bad_address_an_overlong_sender_and_an_overlong_password()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => SaveMail().Handle(Save("not-an-email", "pw"), default));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveMail().Handle(Save("a@b.com", "pw", new string('x', 101)), default));
        await Assert.ThrowsAsync<BadRequestException>(() => SaveMail().Handle(Save("a@b.com", new string('p', 101)), default));
        await _mailSettings.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Mail_settings_can_be_read_deleted_and_tested()
    {
        _mapper.Map<CompanyEmailSettingsDto>(Arg.Any<object>()).Returns(new CompanyEmailSettingsDto { IsConfigured = true, Email = "a@b.com" });
        var read = new GetCompanyEmailSettingsQueryHandler(_mailSettings, _mapper, _user);
        Assert.False((await read.Handle(new GetCompanyEmailSettingsQuery(), default)).IsConfigured);     // nothing saved

        var settings = new CompanyEmailSettings { CompanyId = 1, Email = "a@b.com", ProtectedPassword = "x" };
        _mailSettings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(settings);
        Assert.True((await read.Handle(new GetCompanyEmailSettingsQuery(), default)).IsConfigured);

        await new DeleteCompanyEmailSettingsCommandHandler(_mailSettings, _user).Handle(new DeleteCompanyEmailSettingsCommand(), default);
        _mailSettings.Received(1).Remove(settings);

        _mailSettings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns((CompanyEmailSettings?)null);
        await new DeleteCompanyEmailSettingsCommandHandler(_mailSettings, _user).Handle(new DeleteCompanyEmailSettingsCommand(), default);   // nothing to delete: no error
        _mailSettings.Received(1).Remove(Arg.Any<CompanyEmailSettings>());

        var test = new SendTestEmailCommandHandler(_mail, _user);
        await test.Handle(new SendTestEmailCommand(new SendTestEmailRequest { To = " me@example.com " }), default);
        await _mail.Received(1).SendTestAsync(1, "me@example.com", Arg.Any<CancellationToken>());
        await Assert.ThrowsAsync<BadRequestException>(() => test.Handle(new SendTestEmailCommand(new SendTestEmailRequest { To = "nope" }), default));
    }

    // ---- company data reset ----

    private readonly ICompanyDataResetRepository _reset = Substitute.For<ICompanyDataResetRepository>();

    private static ResetCompanyDataCommand Reset(int companyId, string confirm, bool operations, bool catalogs) =>
        new(new ResetCompanyDataRequest { CompanyId = companyId, ConfirmName = confirm, Operations = operations, Catalogs = catalogs });

    [Fact]
    public async Task A_company_admin_may_only_reach_their_own_company_data_and_a_missing_company_is_not_found()
    {
        _reset.GetCompanyNameAsync(1, Arg.Any<CancellationToken>()).Returns("Acme");
        var summary = new GetCompanyDataSummaryQueryHandler(_reset, _user);
        _reset.CountOperationsAsync(1, Arg.Any<CancellationToken>()).Returns(new List<CompanyDataCountResponse> { new() { Name = "Orders", Count = 5 } });

        var own = await summary.Handle(new GetCompanyDataSummaryQuery(1), default);
        Assert.Equal(("Acme", 5), (own.CompanyName, own.Operations.Single().Count));

        await Assert.ThrowsAsync<BadRequestException>(() => summary.Handle(new GetCompanyDataSummaryQuery(2), default));

        _user.IsSuperAdmin.Returns(true);
        _reset.GetCompanyNameAsync(2, Arg.Any<CancellationToken>()).Returns((string?)null);
        await Assert.ThrowsAsync<NotFoundException>(() => summary.Handle(new GetCompanyDataSummaryQuery(2), default));
    }

    [Fact]
    public async Task Resetting_company_data_needs_the_exact_company_name_and_catalogs_cannot_go_while_operations_remain()
    {
        _reset.GetCompanyNameAsync(1, Arg.Any<CancellationToken>()).Returns("Acme");
        var h = new ResetCompanyDataCommandHandler(_reset, _user, Substitute.For<ICompanyPurgeRepository>(),
            Substitute.For<IIdentityAdminService>(), Substitute.For<ICompanyDefaultsSeeder>(), Substitute.For<IRestaurantRepository>());

        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(Reset(1, "acme", true, false), default));    // case matters
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(Reset(2, "Acme", true, false), default));    // another company

        _reset.CountOperationsAsync(1, Arg.Any<CancellationToken>()).Returns(new List<CompanyDataCountResponse> { new() { Name = "Orders", Count = 2 } });
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(Reset(1, "Acme", false, true), default));    // catalogs only, but orders exist
        await _reset.DidNotReceiveWithAnyArgs().ResetAsync(default, default, default, default, default);

        var done = new List<CompanyDataCountResponse> { new() { Name = "Orders", Count = 2 } };
        _reset.ResetAsync(1, true, true, 42, Arg.Any<CancellationToken>()).Returns(done);
        Assert.Same(done, await h.Handle(Reset(1, " Acme ", true, true), default));                                // confirmation is trimmed
    }

    [Fact]
    public async Task Catalogs_alone_may_be_reset_when_no_operations_are_left()
    {
        _reset.GetCompanyNameAsync(1, Arg.Any<CancellationToken>()).Returns("Acme");
        _reset.CountOperationsAsync(1, Arg.Any<CancellationToken>()).Returns(new List<CompanyDataCountResponse> { new() { Name = "Orders", Count = 0 } });
        _reset.ResetAsync(1, false, true, 42, Arg.Any<CancellationToken>()).Returns(new List<CompanyDataCountResponse>());

        var r = await new ResetCompanyDataCommandHandler(_reset, _user, Substitute.For<ICompanyPurgeRepository>(),
            Substitute.For<IIdentityAdminService>(), Substitute.For<ICompanyDefaultsSeeder>(), Substitute.For<IRestaurantRepository>()).Handle(Reset(1, "Acme", false, true), default);

        Assert.Empty(r);
        await _reset.Received(1).ResetAsync(1, false, true, 42, Arg.Any<CancellationToken>());
    }
}
