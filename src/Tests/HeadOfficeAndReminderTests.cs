using System.Reflection;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Restaurant.Commands.SetHeadOffice;
using Infrastructure.Services;
using NSubstitute;
using Xunit;

namespace Tests;

public class SetHeadOfficeTests
{
    private static (SetHeadOfficeCommandHandler Handler, IRestaurantRepository Repo) Build(Domain.Entities.Restaurant? restaurant, bool canAccess = true)
    {
        var repo = Substitute.For<IRestaurantRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(restaurant);
        var user = Substitute.For<ICurrentUserService>();
        // The tenant rule is an extension: a caller of company 2 may touch company 2 only.
        user.IsSuperAdmin.Returns(false);
        user.CompanyId.Returns(canAccess ? 2 : 99);
        return (new SetHeadOfficeCommandHandler(repo, user), repo);
    }

    private static Domain.Entities.Restaurant Branch(bool active = true) => new() { Id = 5, CompanyId = 2, Name = "B", IsActive = active };

    [Fact]
    public async Task The_chosen_branch_becomes_the_head_office()
    {
        var (handler, repo) = Build(Branch());
        var result = await handler.Handle(new SetHeadOfficeCommand(5), default);
        Assert.True(result.Success);
        await repo.Received(1).SetHeadOfficeAsync(2, 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_branch_or_one_of_another_company_is_not_found()
    {
        var (missing, _) = Build(null);
        Assert.False((await missing.Handle(new SetHeadOfficeCommand(5), default)).Success);

        var (foreign, repo) = Build(Branch(), canAccess: false);
        Assert.False((await foreign.Handle(new SetHeadOfficeCommand(5), default)).Success);
        await repo.DidNotReceive().SetHeadOfficeAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_inactive_branch_cannot_be_the_head_office()
    {
        var (handler, repo) = Build(Branch(active: false));
        Assert.False((await handler.Handle(new SetHeadOfficeCommand(5), default)).Success);
        await repo.DidNotReceive().SetHeadOfficeAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}

public class ExpiryReminderStageTests
{
    private static int? Stage(int daysLeft) =>
        (int?)typeof(LicenseExpiryNotifier).GetMethod("StageFor", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, new object[] { daysLeft });

    [Theory]
    [InlineData(30, null)]
    [InlineData(11, null)]
    [InlineData(10, 10)]
    [InlineData(7, 10)]
    [InlineData(5, 5)]
    [InlineData(4, 5)]
    [InlineData(3, 3)]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(-3, 0)]
    public void The_reminder_stage_follows_the_days_left(int daysLeft, int? expected)
    {
        Assert.Equal(expected, Stage(daysLeft));
    }
}
