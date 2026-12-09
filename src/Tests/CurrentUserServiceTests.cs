using System.Security.Claims;
using Domain.Constants;
using Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Who the caller is and which company the request acts on; every tenant check starts from these answers.</summary>
public class CurrentUserServiceTests
{
    private static CurrentUserService For(IEnumerable<Claim>? claims, string? companyHeader = null, bool authenticated = true)
    {
        var context = new DefaultHttpContext();
        if (claims is not null)
            context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "test" : null));
        if (companyHeader is not null)
            context.Request.Headers["X-Company-Id"] = companyHeader;
        return new CurrentUserService(Accessor(context));
    }

    // Not HttpContextAccessor itself: it keeps the current request in one shared slot, so a second user would replace the first.
    private static IHttpContextAccessor Accessor(HttpContext? context)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        return accessor;
    }

    [Fact]
    public void The_user_and_company_come_from_the_token()
    {
        var service = For(new[] { new Claim(ClaimTypes.NameIdentifier, "12"), new Claim("CompanyId", "3") });

        Assert.Equal(12, service.UserId);
        Assert.Equal(3, service.CompanyId);
    }

    [Theory]
    [InlineData("companyId")]
    [InlineData("CompanyId")]
    [InlineData("company_id")]
    [InlineData("Company_id")]
    public void The_company_claim_is_read_under_each_of_its_names(string claim) =>
        Assert.Equal(4, For(new[] { new Claim(claim, "4") }).CompanyId);

    [Theory]
    [InlineData("sub")]
    [InlineData("nameid")]
    [InlineData("uid")]
    [InlineData("userId")]
    [InlineData("UserId")]
    public void The_user_claim_is_read_under_each_of_its_names(string claim) =>
        Assert.Equal(9, For(new[] { new Claim(claim, "9") }).UserId);

    [Fact]
    public void An_anonymous_caller_or_a_broken_claim_is_nobody_and_no_company()
    {
        Assert.Equal(0, For(new[] { new Claim(ClaimTypes.NameIdentifier, "12") }, authenticated: false).UserId);
        Assert.Equal(0, For(new[] { new Claim(ClaimTypes.NameIdentifier, "abc") }).UserId);
        Assert.Equal(0, For(new[] { new Claim(ClaimTypes.NameIdentifier, "-5") }).UserId);
        Assert.Equal(0, For(new[] { new Claim("CompanyId", "x") }).CompanyId);
        Assert.Equal(0, new CurrentUserService(Accessor(null)).UserId);
        Assert.Equal(0, new CurrentUserService(Accessor(null)).CompanyId);
    }

    [Fact]
    public void Only_the_super_admin_can_pick_a_company_with_the_header()
    {
        var superAdmin = For(new[] { new Claim("CompanyId", "1"), new Claim(ClaimTypes.Role, AppRoles.SuperAdmin) }, companyHeader: "7");
        var tenantAdmin = For(new[] { new Claim("CompanyId", "1"), new Claim(ClaimTypes.Role, "Admin") }, companyHeader: "7");

        Assert.Equal(7, superAdmin.CompanyId);
        Assert.Equal(1, tenantAdmin.CompanyId);        // a tenant can never switch company
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("abc")]
    [InlineData("")]
    public void The_super_admin_keeps_their_own_company_when_the_header_is_not_a_company(string header)
    {
        var superAdmin = For(new[] { new Claim("CompanyId", "1"), new Claim(ClaimTypes.Role, AppRoles.SuperAdmin) }, companyHeader: header);

        Assert.Equal(1, superAdmin.CompanyId);
    }

    [Fact]
    public void Permissions_and_roles_are_what_the_token_carries()
    {
        var service = For(new[] { new Claim("Permission", "Orders.Create"), new Claim(ClaimTypes.Role, AppRoles.Waiter) });

        Assert.True(service.HasPermission("Orders.Create"));
        Assert.False(service.HasPermission("Orders.Delete"));
        Assert.True(service.IsInRole(AppRoles.Waiter));
        Assert.False(service.IsInRole("Admin"));
        Assert.False(service.IsSuperAdmin);
    }

    [Fact]
    public void Without_a_request_nothing_is_allowed()
    {
        var service = new CurrentUserService(Accessor(null));

        Assert.False(service.HasPermission("Orders.Create"));
        Assert.False(service.IsInRole(AppRoles.Waiter));
        Assert.False(service.IsSuperAdmin);
    }
}
