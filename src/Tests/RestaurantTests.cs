using System.Linq.Expressions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Restaurant.Commands.Create;
using Application.Restaurant.Commands.Delete;
using Application.Restaurant.Commands.SetHeadOffice;
using Application.Restaurant.Commands.Update;
using Application.Restaurant.Dtos.Request;
using AutoMapper;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class RestaurantTests
{
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly Restaurant _existing = new() { Id = 5, CompanyId = 1, Name = "Old", Description = "d", IsActive = true };
    private Expression<Func<Restaurant, bool>>? _lastPredicate;

    public RestaurantTests()
    {
        _user.CompanyId.Returns(1);
        _companies.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        _companies.ExistsAsync(2, Arg.Any<CancellationToken>()).Returns(true);
        _restaurants.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(_existing);
        _restaurants.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 6, CompanyId = 2, IsActive = true });
        _restaurants.ExistsAsync(Arg.Do<Expression<Func<Restaurant, bool>>>(p => _lastPredicate = p), Arg.Any<CancellationToken>()).Returns(false);
        _mapper.Map<Restaurant>(Arg.Any<object>()).Returns(c =>
        {
            var r = (CreateRestaurantRequest)c[0];
            return new Restaurant { Id = 77, Name = r.Name, CompanyId = r.CompanyId };
        });
    }

    private Task<Application.Common.Responce.BaseResponse<Application.Restaurant.Dtos.Responce.CreateRestaurantResponse>> Create(Action<CreateRestaurantRequest>? tweak = null)
    {
        var r = new CreateRestaurantRequest { Name = "Branch", CompanyId = 2 };
        tweak?.Invoke(r);
        return new CreateRestaurantCommandHandler(_restaurants, _companies, _user, _audit, _mapper, NullLogger<CreateRestaurantCommandHandler>.Instance)
            .Handle(new CreateRestaurantCommand(r), default);
    }

    private Task<Application.Common.Responce.BaseResponse> Update(int id = 5, Action<UpdateRestaurantRequest>? tweak = null)
    {
        var r = new UpdateRestaurantRequest { Name = "New", Description = "nd", Address = "a", Phone = "p", Email = "e", CompanyId = 1 };
        tweak?.Invoke(r);
        return new UpdateRestaurantCommandHandler(_restaurants, _companies, _user, _audit, NullLogger<UpdateRestaurantCommandHandler>.Instance)
            .Handle(new UpdateRestaurantCommand(id, r), default);
    }

    private Task<Application.Common.Responce.BaseResponse> Delete(int id = 5)
        => new DeleteRestaurantCommandHandler(_restaurants, _user, _audit, NullLogger<DeleteRestaurantCommandHandler>.Instance)
            .Handle(new DeleteRestaurantCommand(id), default);

    // ---- create ----

    [Fact]
    public async Task A_branch_is_created_in_the_callers_company()
    {
        var r = await Create();

        Assert.True(r.Success);
        Assert.Equal(77, r.Data!.Id);
        await _restaurants.Received(1).AddAsync(Arg.Is<Restaurant>(x => x.CompanyId == 1), Arg.Any<CancellationToken>());
        await _restaurants.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_creates_in_the_chosen_company_which_must_exist()
    {
        _user.IsSuperAdmin.Returns(true);

        await Create();
        await _restaurants.Received(1).AddAsync(Arg.Is<Restaurant>(x => x.CompanyId == 2), Arg.Any<CancellationToken>());

        Assert.False((await Create(x => x.CompanyId = 99)).Success);
        await _restaurants.Received(1).AddAsync(Arg.Any<Restaurant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_duplicate_name_in_the_same_company_is_refused()
    {
        _restaurants.ExistsAsync(Arg.Any<Expression<Func<Restaurant, bool>>>(), Arg.Any<CancellationToken>()).Returns(true);

        var r = await Create();

        Assert.False(r.Success);
        await _restaurants.DidNotReceive().AddAsync(Arg.Any<Restaurant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_duplicate_check_looks_at_this_company_and_this_name_only()
    {
        await Create();
        var same = _lastPredicate!.Compile();

        Assert.True(same(new Restaurant { CompanyId = 1, Name = "Branch" }));
        Assert.False(same(new Restaurant { CompanyId = 2, Name = "Branch" }));
        Assert.False(same(new Restaurant { CompanyId = 1, Name = "Other" }));
    }

    [Fact]
    public async Task A_failing_audit_does_not_undo_the_creation()
    {
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("down"));

        Assert.True((await Create()).Success);
    }

    // ---- update ----

    [Fact]
    public async Task Updating_changes_the_branch_and_keeps_the_active_flag_when_not_sent()
    {
        var r = await Update();

        Assert.True(r.Success);
        Assert.Equal(("New", "nd", "a", "p", "e", true), (_existing.Name, _existing.Description, _existing.Address, _existing.Phone, _existing.Email, _existing.IsActive));
        _restaurants.Received(1).Update(_existing);

        await Update(tweak: x => x.IsActive = false);
        Assert.False(_existing.IsActive);
    }

    [Fact]
    public async Task Updating_refuses_a_missing_or_foreign_branch_and_a_taken_name()
    {
        Assert.False((await Update(99)).Success);
        Assert.False((await Update(6)).Success);

        _restaurants.ExistsAsync(Arg.Any<Expression<Func<Restaurant, bool>>>(), Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Update()).Success);
        Assert.Equal("Old", _existing.Name);
    }

    [Fact]
    public async Task The_name_check_ignores_the_branch_itself_and_other_companies()
    {
        await Update();
        var taken = _lastPredicate!.Compile();

        Assert.True(taken(new Restaurant { Id = 9, CompanyId = 1, Name = "New" }));
        Assert.False(taken(new Restaurant { Id = 5, CompanyId = 1, Name = "New" }));
        Assert.False(taken(new Restaurant { Id = 9, CompanyId = 2, Name = "New" }));
    }

    [Fact]
    public async Task A_tenant_cannot_move_a_branch_to_another_company_but_a_super_admin_can()
    {
        await Update(tweak: x => x.CompanyId = 2);
        Assert.Equal(1, _existing.CompanyId);

        _user.IsSuperAdmin.Returns(true);
        await Update(tweak: x => x.CompanyId = 2);
        Assert.Equal(2, _existing.CompanyId);

        Assert.False((await Update(tweak: x => x.CompanyId = 99)).Success);
    }

    // ---- delete ----

    [Fact]
    public async Task A_branch_of_the_callers_company_is_deleted()
    {
        Assert.True((await Delete()).Success);

        _restaurants.Received(1).Delete(_existing);
        await _restaurants.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_head_office_cannot_be_deleted_while_the_company_has_other_branches()
    {
        _existing.IsHeadOffice = true;
        _restaurants.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Restaurant> { _existing, new() { Id = 8, CompanyId = 1 } });

        var r = await Delete();

        Assert.False(r.Success);
        Assert.Contains("baş ofis", r.Message);
        _restaurants.DidNotReceive().Delete(Arg.Any<Restaurant>());
    }

    [Fact]
    public async Task The_only_branch_even_if_it_is_the_head_office_can_be_deleted()
    {
        _existing.IsHeadOffice = true;
        _restaurants.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Restaurant> { _existing });

        Assert.True((await Delete()).Success);
    }

    [Fact]
    public async Task The_head_office_cannot_be_deactivated_or_moved_to_another_company_while_it_has_siblings()
    {
        _existing.IsHeadOffice = true;
        _restaurants.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Restaurant> { _existing, new() { Id = 8, CompanyId = 1 } });

        Assert.False((await Update(tweak: x => x.IsActive = false)).Success);
        Assert.True(_existing.IsActive);

        _user.IsSuperAdmin.Returns(true);
        Assert.False((await Update(tweak: x => x.CompanyId = 2)).Success);
        Assert.Equal(1, _existing.CompanyId);

        Assert.True((await Update()).Success);      // an ordinary edit is fine
    }

    [Fact]
    public async Task A_branch_that_has_data_cannot_be_deleted_and_the_answer_says_why()
    {
        _restaurants.IsInUseAsync(5, Arg.Any<CancellationToken>()).Returns(true);

        var r = await Delete();

        Assert.False(r.Success);
        Assert.Contains("deaktiv", r.Message);
        _restaurants.DidNotReceive().Delete(Arg.Any<Restaurant>());
        await _restaurants.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_or_foreign_branch_is_not_deleted()
    {
        Assert.False((await Delete(99)).Success);
        Assert.False((await Delete(6)).Success);

        _restaurants.DidNotReceive().Delete(Arg.Any<Restaurant>());
    }

    // ---- head office ----

    private Task<Application.Common.Responce.BaseResponse> SetHead(int id)
        => new SetHeadOfficeCommandHandler(_restaurants, _user).Handle(new SetHeadOfficeCommand(id), default);

    [Fact]
    public async Task An_active_branch_becomes_the_head_office_of_its_company()
    {
        Assert.True((await SetHead(5)).Success);

        await _restaurants.Received(1).SetHeadOfficeAsync(1, 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_passive_missing_or_foreign_branch_cannot_be_the_head_office()
    {
        _existing.IsActive = false;
        Assert.False((await SetHead(5)).Success);
        Assert.False((await SetHead(99)).Success);
        Assert.False((await SetHead(6)).Success);

        await _restaurants.DidNotReceiveWithAnyArgs().SetHeadOfficeAsync(default, default, default);
    }
}
