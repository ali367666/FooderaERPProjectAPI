using Application.Auth.Services;
using Application.Common.Behaviors;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using FluentValidation;
using Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>What stands between a caller and another company's data: the tenant guard, the signed e-mail links and the staff code.</summary>
public class SecurityGateTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private bool _reached;

    private RequestHandlerDelegate<string> Next() => () =>
    {
        _reached = true;
        return Task.FromResult("done");
    };

    // ---- CompanySelectedBehavior ----

    private sealed record CreateThingCommand(Dto Request) : IRequest<string>;
    private sealed record ListThingsQuery(int RestaurantId) : IRequest<string>;
    private sealed class CompanyDto { public int RestaurantId { get; set; } public int CompanyId { get; set; } }
    private sealed record CreateEmployeeCommand(CompanyDto Request) : IRequest<string>;

    // The SuperAdmin's own company is 1; branch 10 belongs to company 1, branch 20 to company 2.
    private Task<string> AsSuperAdmin<T>(T request, int actingCompany = 1, bool superAdmin = true) where T : notnull
    {
        _user.IsSuperAdmin.Returns(superAdmin);
        _user.CompanyId.Returns(actingCompany);
        return new CompanySelectedBehavior<T, string>(_user, _restaurants).Handle(request, Next(), default);
    }

    [Fact]
    public async Task The_superadmin_cannot_create_something_under_a_branch_of_a_company_they_did_not_pick()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => AsSuperAdmin(new CreateThingCommand(new Dto { RestaurantId = 20 })));
        Assert.False(_reached);
    }

    [Fact]
    public async Task Once_that_company_is_picked_the_command_goes_through()
    {
        Assert.Equal("done", await AsSuperAdmin(new CreateThingCommand(new Dto { RestaurantId = 20 }), actingCompany: 2));
    }

    [Fact]
    public async Task A_branch_of_the_company_they_act_on_a_command_carrying_the_company_a_query_and_a_normal_user_are_not_blocked()
    {
        Assert.Equal("done", await AsSuperAdmin(new CreateThingCommand(new Dto { RestaurantId = 10 })));
        Assert.Equal("done", await AsSuperAdmin(new CreateEmployeeCommand(new CompanyDto { RestaurantId = 20, CompanyId = 2 })));
        Assert.Equal("done", await AsSuperAdmin(new ListThingsQuery(20)));
        Assert.Equal("done", await AsSuperAdmin(new CreateThingCommand(new Dto { RestaurantId = 20 }), superAdmin: false));
    }

    // ---- RestaurantOwnershipBehavior ----

    private sealed record Direct(int RestaurantId, int TableId = 0) : IRequest<string>;
    private sealed class Dto { public int? RestaurantId { get; set; } public int TableId { get; set; } }
    private sealed record Wrapped(Dto Request) : IRequest<string>;
    private sealed record NoIds(string Name) : IRequest<string>;

    private Task<string> Guard<T>(T request) where T : notnull =>
        new RestaurantOwnershipBehavior<T, string>(_restaurants, _tables, _user).Handle(request, Next(), default);

    public SecurityGateTests()
    {
        _user.CompanyId.Returns(1);
        _restaurants.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 10, CompanyId = 1 });
        _restaurants.GetByIdAsync(20, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 20, CompanyId = 2 });
        _tables.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantTable { Id = 5, CompanyId = 1 });
    }

    [Fact]
    public async Task A_branch_of_another_company_or_a_missing_one_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Guard(new Direct(20)));
        await Assert.ThrowsAsync<NotFoundException>(() => Guard(new Direct(99)));
        Assert.False(_reached);
    }

    [Fact]
    public async Task The_id_is_found_on_the_request_or_on_its_Request_dto()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Guard(new Wrapped(new Dto { RestaurantId = 20 })));
        Assert.Equal("done", await Guard(new Wrapped(new Dto { RestaurantId = 10 })));
        Assert.Equal("done", await Guard(new Direct(10)));
    }

    [Fact]
    public async Task A_table_of_another_company_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Guard(new Direct(10, TableId: 77)));
        Assert.Equal("done", await Guard(new Direct(10, TableId: 5)));
    }

    [Fact]
    public async Task Requests_without_ids_or_with_no_id_chosen_pass()
    {
        Assert.Equal("done", await Guard(new NoIds("x")));
        Assert.Equal("done", await Guard(new Direct(0)));
        Assert.Equal("done", await Guard(new Wrapped(new Dto { RestaurantId = null })));
    }

    [Fact]
    public async Task The_super_admin_and_the_anonymous_endpoints_are_not_restricted()
    {
        _user.IsSuperAdmin.Returns(true);
        Assert.Equal("done", await Guard(new Direct(20)));

        _user.IsSuperAdmin.Returns(false);
        Assert.Equal("done", await Guard(new Application.Auth.Probe.LoginProbe(20)));

        _user.CompanyId.Returns(0);
        Assert.Equal("done", await Guard(new Direct(20)));
    }

    // ---- MailActionTokenService ----

    private static MailActionTokenService Tokens(string secret = "a-long-secret-for-the-links-0123456789") =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = secret }).Build());

    [Fact]
    public void A_link_token_works_for_its_own_request_only()
    {
        var token = Tokens().GenerateToken(5, TimeSpan.FromHours(1));

        Assert.True(Tokens().IsValid(5, token));
        Assert.False(Tokens().IsValid(6, token));
    }

    [Fact]
    public void A_token_that_is_expired_forged_or_signed_with_another_secret_is_refused()
    {
        var token = Tokens().GenerateToken(5, TimeSpan.FromHours(1));
        var expired = Tokens().GenerateToken(5, TimeSpan.FromSeconds(-5));
        var parts = token.Split('.');
        var longer = $"{long.Parse(parts[0]) + 86400}.{parts[1]}";       // a later expiry with the old signature

        Assert.False(Tokens().IsValid(5, expired));
        Assert.False(Tokens().IsValid(5, longer));
        Assert.False(Tokens().IsValid(5, $"{parts[0]}.{parts[1]}x"));
        Assert.False(Tokens("another-secret-another-secret-0123456789").IsValid(5, token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("nodot")]
    [InlineData("abc.def")]
    [InlineData(".")]
    public void A_malformed_token_is_refused_without_an_error(string? token) =>
        Assert.False(Tokens().IsValid(5, token));

    // ---- StaffCodeResolver ----

    private static UserManager<User> Users() =>
        Substitute.For<UserManager<User>>(Substitute.For<IUserStore<User>>(), null, null, null, null, null, null, null, null);

    [Fact]
    public async Task A_code_opens_only_an_active_user_who_is_not_locked_out()
    {
        var repo = Substitute.For<IUserRepository>();
        var manager = Users();
        var good = new User { Id = 1, IsActive = true };
        var passive = new User { Id = 2, IsActive = false };
        var locked = new User { Id = 3, IsActive = true };
        repo.GetByCompanyAndCodeAsync(1, "1111", Arg.Any<CancellationToken>()).Returns(good);
        repo.GetByCompanyAndCodeAsync(1, "2222", Arg.Any<CancellationToken>()).Returns(passive);
        repo.GetByCompanyAndCodeAsync(1, "3333", Arg.Any<CancellationToken>()).Returns(locked);
        manager.IsLockedOutAsync(locked).Returns(true);
        var resolver = new StaffCodeResolver(repo, manager, NullLogger<StaffCodeResolver>.Instance);

        Assert.Same(good, await resolver.ResolveAsync(1, "1111", default));
        Assert.Null(await resolver.ResolveAsync(1, "2222", default));
        Assert.Null(await resolver.ResolveAsync(1, "3333", default));
        Assert.Null(await resolver.ResolveAsync(1, "9999", default));
        Assert.Null(await resolver.ResolveAsync(2, "1111", default));       // the same code of another company
    }

    // ---- ValidationBehavior ----

    private sealed record Named(string Name) : IRequest<string>;
    private sealed class NameRule : AbstractValidator<Named> { public NameRule() => RuleFor(x => x.Name).NotEmpty().WithMessage("Ad boşdur."); }
    private sealed class LengthRule : AbstractValidator<Named> { public LengthRule() => RuleFor(x => x.Name).MaximumLength(3).WithMessage("Ad uzundur."); }

    [Fact]
    public async Task Every_failed_rule_is_reported_together_and_the_handler_is_not_reached()
    {
        var behavior = new ValidationBehavior<Named, string>(new IValidator<Named>[] { new NameRule(), new LengthRule() });

        var empty = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(new Named(""), Next(), default));
        var tooLong = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(new Named("abcdef"), Next(), default));

        Assert.Equal(new[] { "Ad boşdur." }, empty.Errors.Select(e => e.ErrorMessage));
        Assert.Equal(new[] { "Ad uzundur." }, tooLong.Errors.Select(e => e.ErrorMessage));
        Assert.False(_reached);
        Assert.Equal("done", await behavior.Handle(new Named("abc"), Next(), default));
    }

    [Fact]
    public async Task A_request_without_validators_goes_through()
    {
        var behavior = new ValidationBehavior<Named, string>(Array.Empty<IValidator<Named>>());

        Assert.Equal("done", await behavior.Handle(new Named(""), Next(), default));
    }
}
