using Domain.Constants;
using Domain.Entities;
using Infrastructure.Repositories;
using Microsoft.AspNetCore.Identity;
using Persistence.Repositories;
using Tests.Postgres;
using Xunit;

namespace Tests;

/// <summary>The lookups that decide which company a request acts on, run as real SQL.</summary>
[Collection(PostgresCollection.Name)]
public class PostgresTenantLookupTests
{
    private readonly PostgresFixture _pg;

    public PostgresTenantLookupTests(PostgresFixture pg) => _pg = pg;

    private static int _next = 90000;
    private static int NextId() => Interlocked.Add(ref _next, 10);

    private static Company NewCompany(int id) => new() { Id = id, CompanyCode = $"C{id}", Name = $"N{id}", CountryCode = "AZ" };

    private static User NewUser(int id, int companyId) =>
        new() { Id = id, CompanyId = companyId, UserName = $"u{id}", FullName = $"U {id}", Code = id.ToString() };

    [Fact]
    public async Task Only_the_super_admin_of_the_company_with_that_code_is_found()
    {
        var company = NextId();
        var other = NextId();
        var superRole = NextId();
        var plainRole = NextId();
        await using (var db = _pg.NewContext())
        {
            db.Companies.AddRange(NewCompany(company), NewCompany(other));
            db.Users.AddRange(NewUser(company + 1, company), NewUser(company + 2, company), NewUser(other + 1, other));
            db.Roles.AddRange(
                new AppRole { Id = superRole, Name = $"sa{superRole}", NormalizedName = AppRoles.CompanySuperAdmin.ToUpperInvariant() },
                new AppRole { Id = plainRole, Name = $"p{plainRole}", NormalizedName = $"P{plainRole}", CompanyId = company });
            db.UserRoles.AddRange(
                new IdentityUserRole<int> { UserId = company + 1, RoleId = superRole },
                new IdentityUserRole<int> { UserId = company + 2, RoleId = plainRole },
                new IdentityUserRole<int> { UserId = other + 1, RoleId = superRole });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();
        var repo = new UserRepository(work, new PlainStaffSecretHasher());

        var found = await repo.GetCompanySuperAdminsByCompanyCodeAsync($"C{company}", default);

        Assert.Equal(company + 1, Assert.Single(found).Id);
        Assert.Empty(await repo.GetCompanySuperAdminsByCompanyCodeAsync("no-such-code", default));
    }

    [Fact]
    public async Task A_branchs_company_is_read_by_the_branch_id()
    {
        var id = NextId();
        await using (var db = _pg.NewContext())
        {
            db.Restaurants.Add(new Restaurant { Id = id, CompanyId = id + 1, Name = "B" });
            await db.SaveChangesAsync();
        }

        await using var work = _pg.NewContext();
        var repo = new RestaurantTableRepository(work);

        Assert.Equal(id + 1, await repo.GetRestaurantCompanyIdAsync(id, default));
        Assert.Null(await repo.GetRestaurantCompanyIdAsync(id + 5, default));
    }
}
