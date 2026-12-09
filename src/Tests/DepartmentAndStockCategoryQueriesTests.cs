using Application.Abstractions.Repositories;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Departments.Dtos.Response;
using Application.Departments.Queries.GetAll;
using Application.Departments.Queries.GetById;
using Application.Departments.Queries.GetDepartmentCards;
using Application.StockCategory.Dtos.Request;
using Application.StockCategory.Dtos.Response;
using Application.StockCategory.Queries;
using Application.StockCategory.Queries.GetAll;
using Application.StockCategory.Queries.GetByCompanyId;
using Application.StockCategory.Queries.GetById;
using Application.StockCategory.Queries.GetStockCategoryCards;
using AutoMapper;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Cat = Domain.Entities.WarehouseAndStock.StockCategory;

namespace Tests;

public class DepartmentAndStockCategoryQueriesTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IDepartmentRepository _departments = Substitute.For<IDepartmentRepository>();
    private readonly IStockCategoryRepository _categories = Substitute.For<IStockCategoryRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    public DepartmentAndStockCategoryQueriesTests()
    {
        _user.CompanyId.Returns(1);
        _mapper.Map<List<StockCategoryResponse>>(Arg.Any<object>()).Returns(c =>
            ((List<Cat>)c[0]).Select(x => new StockCategoryResponse { Id = x.Id, Name = x.Name, CompanyId = x.CompanyId, IsActive = x.IsActive, ParentId = x.ParentId }).ToList());
        _mapper.Map<StockCategoryDetailResponse>(Arg.Any<object>()).Returns(c => new StockCategoryDetailResponse { Id = ((Cat)c[0]).Id, Name = ((Cat)c[0]).Name });
    }

    // ---- departments ----

    private static Department Dept(int id, int companyId = 1, bool active = true) => new() { Id = id, CompanyId = companyId, Name = $"D{id}", IsActive = active, Description = "d" };

    [Fact]
    public async Task Departments_are_listed_with_their_employee_counts_for_the_right_company()
    {
        _departments.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Department> { Dept(1), Dept(2, active: false) });
        _departments.GetEmployeeCountsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int> { [1] = 4 });
        _departments.GetAllAsync(9, Arg.Any<CancellationToken>()).Returns(new List<Department> { Dept(5, 9) });
        var h = new GetAllDepartmentsQueryHandler(_departments, _user);

        var own = await h.Handle(new GetAllDepartmentsQuery(9), default);          // tenant: the requested company is ignored
        Assert.Equal(new[] { (1, 4), (2, 0) }, own.Data!.Select(x => (x.Id, x.EmployeeCount)));
        Assert.False(own.Data![1].IsActive);

        _user.IsSuperAdmin.Returns(true);
        var other = await h.Handle(new GetAllDepartmentsQuery(9), default);
        Assert.Equal(new[] { 5 }, other.Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task One_department_is_fetched_inside_the_callers_company_and_a_super_admin_names_the_company()
    {
        _departments.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(Dept(1));
        _departments.GetByIdAsync(1, 9, Arg.Any<CancellationToken>()).Returns(Dept(1, 9));
        var h = new GetDepartmentByIdQueryHandler(_departments, _user);

        Assert.Equal(1, (await h.Handle(new GetDepartmentByIdQuery(1, 9), default)).Data!.CompanyId);
        Assert.False((await h.Handle(new GetDepartmentByIdQuery(2, 1), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(9, (await h.Handle(new GetDepartmentByIdQuery(1, 9), default)).Data!.CompanyId);
    }

    [Fact]
    public async Task Department_and_category_cards_come_from_the_callers_company()
    {
        var dc = new DepartmentCards(3, 2, 10);
        _departments.GetCardsAsync(1, Arg.Any<CancellationToken>()).Returns(dc);
        Assert.Equal(dc, await new GetDepartmentCardsQueryHandler(_departments, _user).Handle(new GetDepartmentCardsQuery(), default));

        var sc = new StockCategoryCards(5, 4, 30);
        _categories.GetCardsAsync(1, Arg.Any<CancellationToken>()).Returns(sc);
        Assert.Equal(sc, await new GetStockCategoryCardsQueryHandler(_categories, _user).Handle(new GetStockCategoryCardsQuery(), default));
    }

    // ---- stock categories ----

    private static Cat C(int id, string name, int companyId = 1, bool active = true, int? parent = null) =>
        new() { Id = id, Name = name, CompanyId = companyId, IsActive = active, ParentId = parent };

    private GetAllStockCategoriesQueryHandler All() => new(_categories, _user, _mapper, NullLogger<GetAllStockCategoriesQueryHandler>.Instance);

    private void Seed()
    {
        _categories.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Cat>
        {
            C(1, "Vegetables"), C(2, "Dairy", active: false), C(3, "Tomatoes", parent: 1), C(4, "Other firm", companyId: 2), C(5, "VEGAN", parent: null),
        });
        _categories.GetItemCountsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int> { [1] = 7 });
    }

    private static GetAllStockCategoriesQuery Q(Action<GetAllStockCategoriesRequest>? tweak = null)
    {
        var r = new GetAllStockCategoriesRequest();
        tweak?.Invoke(r);
        return new GetAllStockCategoriesQuery(r);
    }

    [Fact]
    public async Task A_tenant_user_sees_only_their_own_categories_whatever_company_they_ask_for_and_with_product_counts()
    {
        Seed();

        var r = await All().Handle(Q(x => x.CompanyId = 2), default);

        Assert.Equal(new[] { 1, 2, 3, 5 }, r.Data!.Select(x => x.Id));
        Assert.Equal(7, r.Data!.Single(x => x.Id == 1).ProductCount);
        Assert.Equal(0, r.Data!.Single(x => x.Id == 2).ProductCount);
    }

    [Fact]
    public async Task A_super_admin_sees_every_company_or_narrows_to_one()
    {
        Seed();
        _user.IsSuperAdmin.Returns(true);

        Assert.Equal(5, (await All().Handle(Q(), default)).Data!.Count);
        Assert.Equal(new[] { 4 }, (await All().Handle(Q(x => x.CompanyId = 2), default)).Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task Categories_can_be_filtered_by_active_state_parent_and_a_case_insensitive_search()
    {
        Seed();

        Assert.Equal(new[] { 2 }, (await All().Handle(Q(x => x.IsActive = false), default)).Data!.Select(x => x.Id));
        Assert.Equal(new[] { 3 }, (await All().Handle(Q(x => x.ParentId = 1), default)).Data!.Select(x => x.Id));
        Assert.Equal(new[] { 1, 5 }, (await All().Handle(Q(x => x.SearchTerm = "veg"), default)).Data!.Select(x => x.Id));
        Assert.Equal(new[] { 1, 5 }, (await All().Handle(Q(x => x.SearchTerm = "  "), default)).Data!.Select(x => x.Id).Intersect(new[] { 1, 5 }));   // blank search filters nothing
        Assert.Empty((await All().Handle(Q(x => x.SearchTerm = "zzz"), default)).Data!);
    }

    [Fact]
    public async Task Categories_by_company_use_the_callers_company_and_say_so_when_there_are_none()
    {
        _categories.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Cat> { C(1, "Vegetables") });
        _categories.GetByCompanyIdAsync(9, Arg.Any<CancellationToken>()).Returns(new List<Cat> { C(7, "Elsewhere", 9) });
        var h = new GetStockCategoriesByCompanyIdQueryHandler(_categories, _user, _mapper, NullLogger<GetStockCategoriesByCompanyIdQueryHandler>.Instance);

        Assert.Equal(new[] { 1 }, (await h.Handle(new GetStockCategoriesByCompanyIdQuery(9), default)).Data!.Select(x => x.Id));
        _categories.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Cat>());
        Assert.False((await h.Handle(new GetStockCategoriesByCompanyIdQuery(9), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(new[] { 7 }, (await h.Handle(new GetStockCategoriesByCompanyIdQuery(9), default)).Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task One_category_is_hidden_from_other_companies_unless_super_admin()
    {
        _categories.GetByIdWithChildrenAsync(1, Arg.Any<CancellationToken>()).Returns(C(1, "Vegetables"));
        _categories.GetByIdWithChildrenAsync(2, Arg.Any<CancellationToken>()).Returns(C(2, "Elsewhere", 2));
        var h = new GetStockCategoryByIdQueryHandler(_categories, _user, _mapper, NullLogger<GetStockCategoryByIdQueryHandler>.Instance);

        Assert.True((await h.Handle(new GetStockCategoryByIdQuery(1), default)).Success);
        Assert.False((await h.Handle(new GetStockCategoryByIdQuery(2), default)).Success);
        Assert.False((await h.Handle(new GetStockCategoryByIdQuery(99), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await h.Handle(new GetStockCategoryByIdQuery(2), default)).Success);
    }
}
