using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StockCategory.Commands.Create;
using Application.StockCategory.Commands.Delete;
using Application.StockCategory.Commands.Update;
using Application.StockCategory.Dtos.Request;
using Application.StockCategory.Dtos.Response;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Category = Domain.Entities.WarehouseAndStock.StockCategory;

namespace Tests;

public class StockCategoryTests
{
    private readonly IStockCategoryRepository _repo = Substitute.For<IStockCategoryRepository>();
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    public StockCategoryTests()
    {
        _user.CompanyId.Returns(1);
        _companies.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        _mapper.Map<CreateStockCategoryResponse>(Arg.Any<object>()).Returns(new CreateStockCategoryResponse());
    }

    private Category Cat(int id, int? parent = null, int company = 1, string name = "C")
    {
        var c = new Category { Id = id, CompanyId = company, ParentId = parent, Name = name + id };
        _repo.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(c);
        return c;
    }

    private Task<Application.Common.Responce.BaseResponse<CreateStockCategoryResponse>> Create(Action<CreateStockCategoryRequest>? tweak = null)
    {
        var r = new CreateStockCategoryRequest { Name = " Dairy ", Description = " ", IsActive = true };
        tweak?.Invoke(r);
        return new CreateStockCategoryCommandHandler(_repo, _companies, _audit, _mapper, NullLogger<CreateStockCategoryCommandHandler>.Instance, _user)
            .Handle(new CreateStockCategoryCommand(r), default);
    }

    private Task<Application.Common.Responce.BaseResponse<CreateStockCategoryResponse>> Update(int id, Action<UpdateStockCategoryRequest>? tweak = null)
    {
        var r = new UpdateStockCategoryRequest { Name = " New ", IsActive = true };
        tweak?.Invoke(r);
        return new UpdateStockCategoryCommandHandler(_repo, _companies, _audit, _mapper, NullLogger<UpdateStockCategoryCommandHandler>.Instance, _user)
            .Handle(new UpdateStockCategoryCommand(id, r), default);
    }

    [Fact]
    public async Task A_category_is_created_trimmed_under_the_callers_company()
    {
        var r = await Create();

        Assert.True(r.Success);
        await _repo.Received(1).AddAsync(Arg.Is<Category>(c => c.CompanyId == 1 && c.Name == "Dairy" && c.Description == null && c.ParentId == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_category_can_sit_under_a_parent_of_the_same_company_only()
    {
        Cat(10);
        Cat(11, company: 2);

        Assert.True((await Create(r => r.ParentId = 10)).Success);
        Assert.False((await Create(r => r.ParentId = 11)).Success);
        Assert.False((await Create(r => r.ParentId = 99)).Success);
    }

    [Fact]
    public async Task A_duplicate_name_or_unknown_company_is_refused_on_create()
    {
        _repo.ExistsByNameAsync("Dairy", 1, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Create()).Success);

        _repo.ExistsByNameAsync("Dairy", 1, Arg.Any<CancellationToken>()).Returns(false);
        _companies.ExistsAsync(1, Arg.Any<CancellationToken>()).Returns(false);
        Assert.False((await Create()).Success);
        await _repo.DidNotReceive().AddAsync(Arg.Any<Category>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_changes_the_category()
    {
        var c = Cat(5);
        Cat(10);

        var r = await Update(5, x => { x.ParentId = 10; x.IsActive = false; x.Description = " d "; });

        Assert.True(r.Success);
        Assert.Equal("New", c.Name);
        Assert.Equal(10, c.ParentId);
        Assert.False(c.IsActive);
        Assert.Equal("d", c.Description);
        _repo.Received(1).Update(c);
    }

    [Fact]
    public async Task A_missing_category_or_one_of_another_company_cannot_be_updated()
    {
        Assert.False((await Update(99)).Success);
        Cat(6, company: 2);
        Assert.False((await Update(6)).Success);
    }

    [Fact]
    public async Task Keeping_its_own_name_is_fine_but_a_name_used_by_another_is_not()
    {
        var c = Cat(5, name: "Dairy");   // named "Dairy5"
        _repo.ExistsByNameAsync(Arg.Any<string>(), 1, Arg.Any<CancellationToken>()).Returns(true);

        Assert.True((await Update(5, x => x.Name = "dairy5")).Success);
        Assert.False((await Update(5, x => x.Name = "Other")).Success);
        Assert.Equal("dairy5", c.Name);
    }

    [Fact]
    public async Task A_category_cannot_be_its_own_parent()
    {
        Cat(5);
        Assert.False((await Update(5, x => x.ParentId = 5)).Success);
    }

    [Fact]
    public async Task A_category_cannot_be_moved_under_its_own_descendant()
    {
        var top = Cat(1);
        Cat(2, parent: 1);
        Cat(3, parent: 2);

        Assert.False((await Update(1, x => x.ParentId = 3)).Success);   // 1 -> 3 -> 2 -> 1 would be a loop
        Assert.False((await Update(1, x => x.ParentId = 2)).Success);
        Assert.Null(top.ParentId);

        Assert.True((await Update(3, x => x.ParentId = 1)).Success);    // moving a branch up is fine
    }

    [Fact]
    public async Task A_parent_of_another_company_is_refused_on_update()
    {
        Cat(5);
        Cat(11, company: 2);
        Assert.False((await Update(5, x => x.ParentId = 11)).Success);
    }

    private DeleteStockCategoryCommandHandler Deleter()
        => new(_repo, _audit, NullLogger<DeleteStockCategoryCommandHandler>.Instance, _user);

    [Fact]
    public async Task An_empty_category_without_children_is_deleted()
    {
        var c = Cat(5);
        _repo.GetItemCountsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int>());

        Assert.True((await Deleter().Handle(new DeleteStockCategoryCommand(5), default)).Success);
        _repo.Received(1).Delete(c);
    }

    [Fact]
    public async Task A_category_with_sub_categories_or_stock_items_cannot_be_deleted()
    {
        var c = Cat(5);
        _repo.HasChildrenAsync(5, Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await Deleter().Handle(new DeleteStockCategoryCommand(5), default)).Success);

        _repo.HasChildrenAsync(5, Arg.Any<CancellationToken>()).Returns(false);
        _repo.GetItemCountsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int> { [5] = 3 });
        var r = await Deleter().Handle(new DeleteStockCategoryCommand(5), default);

        Assert.False(r.Success);
        Assert.Contains("stok maddəsi", r.Message);
        _repo.DidNotReceive().Delete(c);
    }

    [Fact]
    public async Task A_missing_category_or_one_of_another_company_is_not_deleted()
    {
        Assert.False((await Deleter().Handle(new DeleteStockCategoryCommand(99), default)).Success);
        var foreign = Cat(6, company: 2);
        Assert.False((await Deleter().Handle(new DeleteStockCategoryCommand(6), default)).Success);
        _repo.DidNotReceive().Delete(foreign);
    }
}
