using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Company.Commands.Create;
using Application.Company.Commands.Delete;
using Application.Company.Dtos.Request;
using AutoMapper;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class CreateCompanyTests
{
    private sealed class Fixture
    {
        public ICompanyRepository Companies = Substitute.For<ICompanyRepository>();
        public IRestaurantRepository Restaurants = Substitute.For<IRestaurantRepository>();
        public ICompanyDepositRepository Deposits = Substitute.For<ICompanyDepositRepository>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();
        public IAuditLogService Audit = Substitute.For<IAuditLogService>();
        public IIdentityAdminService Identity = Substitute.For<IIdentityAdminService>();
        public ICompanyDefaultsSeeder Defaults = Substitute.For<ICompanyDefaultsSeeder>();
        public IMapper Mapper = Substitute.For<IMapper>();

        public Fixture()
        {
            Companies.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Domain.Entities.Company, bool>>>(), Arg.Any<CancellationToken>()).Returns(false);
            Identity.ValidateCompanySuperAdminAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);
            Identity.CreateCompanySuperAdminAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((true, (string?)null));
            Mapper.Map<Domain.Entities.Company>(Arg.Any<object>()).Returns(new Domain.Entities.Company { Id = 5, Name = "Acme", CompanyCode = "ACME", CountryCode = "AZ" });
        }

        public CreateCompanyCommandHandler Handler() =>
            new(Companies, Restaurants, Deposits, User, Audit, Identity, Defaults, Mapper, NullLogger<CreateCompanyCommandHandler>.Instance);
    }

    private static CreateCompanyCommand Cmd(decimal? deposit = null) => new(new CreateCompanyRequest
    {
        CompanyCode = "ACME", Name = "Acme", Country = Country.Azerbaijan,
        OwnerFullName = "Owner", OwnerUserName = "owner", OwnerEmail = "o@acme.az", OwnerPassword = "4821",
        OpeningDepositAmount = deposit
    });

    [Fact]
    public async Task A_new_company_gets_its_owner_defaults_and_a_head_office_seat()
    {
        var f = new Fixture();

        var result = await f.Handler().Handle(Cmd(), default);

        Assert.True(result.Success);
        await f.Identity.Received(1).CreateCompanySuperAdminAsync(5, "Owner", "owner", "o@acme.az", "4821", Arg.Any<CancellationToken>());
        await f.Identity.Received(1).CloneDefaultRolesForCompanyAsync(5, Arg.Any<CancellationToken>());
        await f.Defaults.Received(1).EnsureDefaultsAsync(5, Arg.Any<CancellationToken>());
        await f.Restaurants.Received(1).AddAsync(
            Arg.Is<Domain.Entities.Restaurant>(r => r.CompanyId == 5 && r.IsHeadOffice && r.Name == "Acme"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task When_the_owner_cannot_be_created_the_company_is_taken_back_with_the_reason()
    {
        var f = new Fixture();
        f.Identity.CreateCompanySuperAdminAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((false, (string?)"Username is taken"));

        var result = await f.Handler().Handle(Cmd(), default);

        Assert.False(result.Success);
        Assert.Contains("Username is taken", result.Message);
        f.Companies.Received(1).Delete(Arg.Is<Domain.Entities.Company>(c => c.Id == 5));
        await f.Defaults.DidNotReceive().EnsureDefaultsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
        await f.Restaurants.DidNotReceive().AddAsync(Arg.Any<Domain.Entities.Restaurant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_invalid_owner_is_refused_before_anything_is_saved()
    {
        var f = new Fixture();
        f.Identity.ValidateCompanySuperAdminAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("Kod rəqəm olmalıdır");

        var result = await f.Handler().Handle(Cmd(), default);

        Assert.False(result.Success);
        await f.Companies.DidNotReceive().AddAsync(Arg.Any<Domain.Entities.Company>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_duplicate_company_code_or_name_is_refused()
    {
        var f = new Fixture();
        f.Companies.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Domain.Entities.Company, bool>>>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await f.Handler().Handle(Cmd(), default);

        Assert.False(result.Success);
        await f.Companies.DidNotReceive().AddAsync(Arg.Any<Domain.Entities.Company>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_opening_deposit_is_recorded_rounded_and_flagged_as_opening()
    {
        var f = new Fixture();
        await f.Handler().Handle(Cmd(deposit: 100.005m), default);

        await f.Deposits.Received(1).AddAsync(
            Arg.Is<CompanyDeposit>(d => d.CompanyId == 5 && d.IsOpening && d.Amount == 100.01m), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task No_deposit_row_is_made_without_an_amount()
    {
        var f = new Fixture();
        await f.Handler().Handle(Cmd(), default);
        await f.Deposits.DidNotReceive().AddAsync(Arg.Any<CompanyDeposit>(), Arg.Any<CancellationToken>());
    }
}

public class DeleteCompanyTests
{
    private static (DeleteCompanyCommandHandler Handler, ICompanyPurgeRepository Purge) Build(Domain.Entities.Company? company)
    {
        var repo = Substitute.For<ICompanyRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(company);
        var purge = Substitute.For<ICompanyPurgeRepository>();
        return (new DeleteCompanyCommandHandler(repo, purge, Substitute.For<IAuditLogService>(), NullLogger<DeleteCompanyCommandHandler>.Instance), purge);
    }

    private static Domain.Entities.Company Co(bool archived, string code = "ACME") =>
        new() { Id = 7, Name = "Acme", CompanyCode = code, CountryCode = "AZ", IsArchived = archived };

    [Fact]
    public async Task A_company_that_is_still_running_cannot_be_deleted()
    {
        var (handler, purge) = Build(Co(archived: false));
        var result = await handler.Handle(new DeleteCompanyCommand(7, "Acme"), default);
        Assert.False(result.Success);
        await purge.DidNotReceive().PurgeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("acme")]
    [InlineData("Other")]
    public async Task The_typed_name_must_match_exactly(string? typed)
    {
        var (handler, purge) = Build(Co(archived: true));
        var result = await handler.Handle(new DeleteCompanyCommand(7, typed), default);
        Assert.False(result.Success);
        await purge.DidNotReceive().PurgeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_archived_company_with_the_right_name_is_purged()
    {
        var (handler, purge) = Build(Co(archived: true));
        var result = await handler.Handle(new DeleteCompanyCommand(7, "  Acme "), default);
        Assert.True(result.Success);
        await purge.Received(1).PurgeAsync(7, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_platforms_own_company_is_never_deleted()
    {
        var (handler, purge) = Build(Co(archived: true, PlatformCompany.Code));
        var result = await handler.Handle(new DeleteCompanyCommand(7, "Acme"), default);
        Assert.False(result.Success);
        await purge.DidNotReceive().PurgeAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_company_is_reported()
    {
        var (handler, _) = Build(null);
        Assert.False((await handler.Handle(new DeleteCompanyCommand(7, "Acme"), default)).Success);
    }

    [Fact]
    public async Task A_failing_purge_is_reported_instead_of_thrown()
    {
        var (handler, purge) = Build(Co(archived: true));
        purge.PurgeAsync(7, Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new InvalidOperationException("boom"));
        var result = await handler.Handle(new DeleteCompanyCommand(7, "Acme"), default);
        Assert.False(result.Success);
    }
}
