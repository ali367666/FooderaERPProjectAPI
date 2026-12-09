using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.StockPurchase.Queries.GetExchangeRate;
using Application.StoreMode.Access;
using Application.StoreMode.Reports.Queries.GetStoreCostLayers;
using Application.Workstation.Dtos.Responce;
using Application.Workstation.Queries;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class StoreCostLayersQueryTests
{
    private readonly IStoreCostingRepository _costing = Substitute.For<IStoreCostingRepository>();
    private readonly IStoreAccessRepository _accessRepo = Substitute.For<IStoreAccessRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public StoreCostLayersQueryTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _accessRepo.GetBranchIdsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<int>());
    }

    private GetStoreCostLayersQueryHandler Handler() => new(_costing, _user, new StoreAccessService(_accessRepo, _user));

    private static StoreCostLayerRow Row(int id, int warehouse, decimal remaining, decimal cost) =>
        new(id, warehouse, "W" + warehouse, 1, "Süd", DateTime.UtcNow, 10m, remaining, cost, "Purchase", "P-" + id, false);

    [Fact]
    public async Task The_layers_are_valued_by_what_is_left_of_each_and_totalled()
    {
        _costing.GetMethodAsync(1, Arg.Any<CancellationToken>()).Returns(StoreCostMethod.Fifo);
        _costing.GetLayersAsync(1, null, null, true, Arg.Any<CancellationToken>())
            .Returns(new List<StoreCostLayerRow> { Row(1, 1, 3m, 1.115m), Row(2, 1, 2m, 2m) });

        var result = await Handler().Handle(new GetStoreCostLayersQuery(null, null, true), default);

        Assert.Equal(1, result.Method);
        Assert.Equal(new[] { 3.35m, 4m }, result.Layers.Select(l => l.Value)); // 3.345 rounds away from zero
        Assert.Equal(5m, result.TotalQuantity);
        Assert.Equal(7.35m, result.TotalValue);
        Assert.Equal("P-1", result.Layers[0].DocumentNo);
    }

    [Fact]
    public async Task While_costing_by_the_average_there_are_no_layers()
    {
        _costing.GetMethodAsync(1, Arg.Any<CancellationToken>()).Returns(StoreCostMethod.Average);
        _costing.GetLayersAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<StoreCostLayerRow>());

        var result = await Handler().Handle(new GetStoreCostLayersQuery(null, null, false), default);

        Assert.Equal(0, result.Method);
        Assert.Empty(result.Layers);
        Assert.Equal(0m, result.TotalValue);
    }

    [Fact]
    public async Task The_filters_are_passed_to_the_repository_for_this_company()
    {
        _costing.GetLayersAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new List<StoreCostLayerRow>());
        await Handler().Handle(new GetStoreCostLayersQuery(null, 8, true), default);
        await _costing.Received(1).GetLayersAsync(1, null, 8, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_user_limited_to_a_branch_sees_only_its_warehouses_and_cannot_ask_for_another()
    {
        _accessRepo.GetBranchIdsAsync(1, 5, Arg.Any<CancellationToken>()).Returns(new List<int> { 10 });
        _accessRepo.GetWarehouseIdsInBranchesAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<int> { 1 });
        _accessRepo.GetWarehouseBranchAsync(1, 2, Arg.Any<CancellationToken>()).Returns(20);
        _costing.GetLayersAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<StoreCostLayerRow> { Row(1, 1, 1m, 1m), Row(2, 2, 1m, 1m) });

        var result = await Handler().Handle(new GetStoreCostLayersQuery(null, null, true), default);
        Assert.Equal(1, Assert.Single(result.Layers).WarehouseId);

        await Assert.ThrowsAsync<BadRequestException>(() => Handler().Handle(new GetStoreCostLayersQuery(2, null, true), default));
    }
}

public class CbarExchangeRateQueryTests
{
    private readonly ICbarExchangeRateService _service = Substitute.For<ICbarExchangeRateService>();

    private GetCbarExchangeRateQueryHandler Handler() => new(_service, NullLogger<GetCbarExchangeRateQueryHandler>.Instance);

    [Fact]
    public async Task The_rate_of_the_day_is_returned()
    {
        var date = new DateTime(2026, 5, 1);
        _service.GetRateAsync("USD", date, Arg.Any<CancellationToken>()).Returns(1.7m);

        var result = await Handler().Handle(new GetCbarExchangeRateQuery("USD", date), default);

        Assert.True(result.Success);
        Assert.Equal(1.7m, result.Data);
    }

    [Fact]
    public async Task A_service_failure_becomes_a_failed_response_with_the_reason()
    {
        _service.GetRateAsync(Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns<decimal>(_ => throw new InvalidOperationException("CBAR cavab vermir"));

        var result = await Handler().Handle(new GetCbarExchangeRateQuery("EUR", DateTime.Today), default);

        Assert.False(result.Success);
        Assert.Contains("CBAR cavab vermir", result.Message);
    }
}

public class WorkstationListQueryTests
{
    [Fact]
    public async Task Workstations_are_listed_for_the_callers_company_and_the_chosen_branch()
    {
        var repo = Substitute.For<IWorkstationRepository>();
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(3);
        var stations = new List<Workstation> { new() { Id = 1, Name = "Kassa" } };
        repo.GetAllByCompanyAsync(3, 7, Arg.Any<CancellationToken>()).Returns(stations);
        var mapper = Substitute.For<IMapper>();
        mapper.Map<List<WorkstationResponse>>(stations).Returns(new List<WorkstationResponse> { new() { Id = 1, Name = "Kassa" } });

        var result = await new GetAllWorkstationsQueryHandler(repo, user, mapper).Handle(new GetAllWorkstationsQuery(7), default);

        Assert.True(result.Success);
        Assert.Equal("Kassa", Assert.Single(result.Data!).Name);
        await repo.Received(1).GetAllByCompanyAsync(3, 7, Arg.Any<CancellationToken>());
    }
}
