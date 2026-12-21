using Domain.Constants;
using Xunit;

namespace Tests;

/// <summary>One person's own grants and removals on top of what their job title gives.</summary>
public class UserPermissionRulesTests
{
    private static HashSet<string> Roles(params string[] p) => new(p);

    [Fact]
    public void A_grant_adds_a_permission_the_roles_do_not_give()
    {
        var effective = Roles("Order.View");
        UserPermissionRules.Apply(effective, new[] { "Order.Cancel" }, Array.Empty<string>(), null);

        Assert.Equal(new[] { "Order.Cancel", "Order.View" }, effective.OrderBy(x => x));
    }

    [Fact]
    public void A_removal_takes_away_what_the_roles_give()
    {
        var effective = Roles("Order.View", "Order.Cancel");
        UserPermissionRules.Apply(effective, Array.Empty<string>(), new[] { "Order.Cancel" }, null);

        Assert.Equal(new[] { "Order.View" }, effective.ToArray());
    }

    [Fact]
    public void A_removal_wins_over_a_grant_of_the_same_permission()
    {
        var effective = Roles();
        UserPermissionRules.Apply(effective, new[] { "Order.Cancel" }, new[] { "Order.Cancel" }, null);

        Assert.Empty(effective);
    }

    [Fact]
    public void A_grant_beyond_what_the_company_can_hold_is_ignored()
    {
        var effective = Roles("Order.View");
        UserPermissionRules.Apply(effective, new[] { "Order.Cancel", "Platform.Admin" }, Array.Empty<string>(), new HashSet<string> { "Order.View", "Order.Cancel" });

        Assert.Contains("Order.Cancel", effective);
        Assert.DoesNotContain("Platform.Admin", effective);
    }

    [Fact]
    public void Without_own_rules_the_roles_stay_as_they_are()
    {
        var effective = Roles("Order.View");
        UserPermissionRules.Apply(effective, Array.Empty<string>(), Array.Empty<string>(), new HashSet<string>());

        Assert.Equal(new[] { "Order.View" }, effective.ToArray());
    }
}
