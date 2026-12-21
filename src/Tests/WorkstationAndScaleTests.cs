using System.Linq.Expressions;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.ScaleDevice.Commands;
using Application.ScaleDevice.Commands.ReadWeight;
using Application.ScaleDevice.Dtos;
using AutoMapper;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Scale = Domain.Entities.ScaleDevice;

namespace Tests;

public class WorkstationAndScaleTests
{
    private readonly IWorkstationRepository _workstations = Substitute.For<IWorkstationRepository>();
    private readonly IScaleDeviceRepository _scales = Substitute.For<IScaleDeviceRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IScaleReader _reader = Substitute.For<IScaleReader>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private Expression<Func<Restaurant, bool>>? _predicate;

    public WorkstationAndScaleTests()
    {
        _user.CompanyId.Returns(1);
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 2, CompanyId = 1 });
        _restaurants.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 3, CompanyId = 2 });
        _restaurants.ExistsAsync(Arg.Do<Expression<Func<Restaurant, bool>>>(p => _predicate = p), Arg.Any<CancellationToken>())
            .Returns(c => ((Expression<Func<Restaurant, bool>>)c[0]).Compile()(new Restaurant { Id = 2, CompanyId = 1 }));
        _mapper.Map<Application.Workstation.Dtos.Responce.WorkstationResponse>(Arg.Any<object>())
            .Returns(c => new Application.Workstation.Dtos.Responce.WorkstationResponse { Name = ((Workstation)c[0]).Name });
    }

    // ---- workstations ----

    private Task<Application.Common.Responce.BaseResponse<Application.Workstation.Dtos.Responce.WorkstationResponse>> CreateWs(int? restaurantId = 2, string name = " Till 1 ", int? companyId = null)
        => new Application.Workstation.Commands.Create.CreateWorkstationCommandHandler(_workstations, _restaurants, _user, _mapper,
                NullLogger<Application.Workstation.Commands.Create.CreateWorkstationCommandHandler>.Instance)
            .Handle(new Application.Workstation.Commands.Create.CreateWorkstationCommand(
                new Application.Workstation.Dtos.Request.CreateWorkstationRequest { Name = name, RestaurantId = restaurantId, IsActive = true, CompanyId = companyId }), default);

    private Task<Application.Common.Responce.BaseResponse<Application.Workstation.Dtos.Responce.WorkstationResponse>> UpdateWs(int id = 5, int? restaurantId = 2, string name = " Till 2 ")
        => new Application.Workstation.Commands.Update.UpdateWorkstationCommandHandler(_workstations, _restaurants, _user, _mapper,
                NullLogger<Application.Workstation.Commands.Update.UpdateWorkstationCommandHandler>.Instance)
            .Handle(new Application.Workstation.Commands.Update.UpdateWorkstationCommand(id,
                new Application.Workstation.Dtos.Request.UpdateWorkstationRequest { Name = name, RestaurantId = restaurantId, IsActive = false }), default);

    [Fact]
    public async Task A_workstation_is_created_in_the_callers_company_with_a_trimmed_name()
    {
        var r = await CreateWs();

        Assert.True(r.Success);
        await _workstations.Received(1).AddAsync(Arg.Is<Workstation>(w => w.CompanyId == 1 && w.Name == "Till 1" && w.RestaurantId == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_workstation_without_a_branch_is_allowed_but_a_foreign_branch_or_duplicate_name_is_not()
    {
        Assert.True((await CreateWs(restaurantId: null)).Success);

        // the branch check is scoped to the caller's company
        Assert.False((await CreateWs(restaurantId: 3)).Success);
        var check = _predicate!.Compile();
        Assert.True(check(new Restaurant { Id = 3, CompanyId = 1 }));
        Assert.False(check(new Restaurant { Id = 3, CompanyId = 2 }));

        _workstations.ExistsByNameAsync(1, Arg.Any<int?>(), "Till 1", Arg.Is<int?>(x => x == null), Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await CreateWs()).Success);
        await _workstations.Received(1).AddAsync(Arg.Any<Workstation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_names_the_company_of_the_terminal_and_the_branch_must_belong_to_it()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(0);
        _restaurants.ExistsAsync(Arg.Do<Expression<Func<Restaurant, bool>>>(p => _predicate = p), Arg.Any<CancellationToken>()).Returns(true);

        var r = await CreateWs(restaurantId: 2, companyId: 2);

        Assert.True(r.Success);
        await _workstations.Received(1).AddAsync(Arg.Is<Workstation>(w => w.CompanyId == 2), Arg.Any<CancellationToken>());
        Assert.True(_predicate!.Compile()(new Restaurant { Id = 2, CompanyId = 2 }));
        Assert.False(_predicate.Compile()(new Restaurant { Id = 2, CompanyId = 1 }));
    }

    [Fact]
    public async Task A_terminal_needs_a_company_and_only_the_super_admin_can_choose_one()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(0);
        Assert.False((await CreateWs(restaurantId: null)).Success);

        _user.IsSuperAdmin.Returns(false);
        _user.CompanyId.Returns(1);
        Assert.True((await CreateWs(restaurantId: null, companyId: 2)).Success);
        await _workstations.Received(1).AddAsync(Arg.Is<Workstation>(w => w.CompanyId == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_workstation_checks_the_branch_against_the_terminals_own_company()
    {
        var ws = new Workstation { Id = 5, CompanyId = 1, Name = "Old", IsActive = true };
        _workstations.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(ws);

        await UpdateWs();

        Assert.True(_predicate!.Compile()(new Restaurant { Id = 2, CompanyId = 1 }));
        Assert.False(_predicate.Compile()(new Restaurant { Id = 2, CompanyId = 2 }));
    }

    [Fact]
    public async Task Updating_a_workstation_changes_it_and_refuses_missing_or_taken_names()
    {
        var ws = new Workstation { Id = 5, CompanyId = 1, Name = "Old", IsActive = true };
        _workstations.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(ws);

        Assert.False((await UpdateWs(99)).Success);

        _workstations.ExistsByNameAsync(1, Arg.Any<int?>(), "Till 2", Arg.Is<int?>(5), Arg.Any<CancellationToken>()).Returns(true);
        Assert.False((await UpdateWs()).Success);
        Assert.Equal("Old", ws.Name);

        _workstations.ExistsByNameAsync(1, Arg.Any<int?>(), "Till 2", Arg.Is<int?>(5), Arg.Any<CancellationToken>()).Returns(false);
        Assert.True((await UpdateWs()).Success);
        Assert.Equal(("Till 2", 2, false), (ws.Name, ws.RestaurantId, ws.IsActive));
        _workstations.Received(1).Update(ws);
    }

    [Fact]
    public async Task Deleting_a_workstation_removes_only_the_callers_own()
    {
        var ws = new Workstation { Id = 5, CompanyId = 1 };
        _workstations.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(ws);
        var h = new Application.Workstation.Commands.Delete.DeleteWorkstationCommandHandler(_workstations, _user,
            NullLogger<Application.Workstation.Commands.Delete.DeleteWorkstationCommandHandler>.Instance);

        Assert.True((await h.Handle(new Application.Workstation.Commands.Delete.DeleteWorkstationCommand(5), default)).Success);
        _workstations.Received(1).Delete(ws);

        Assert.False((await h.Handle(new Application.Workstation.Commands.Delete.DeleteWorkstationCommand(99), default)).Success);
        _workstations.Received(1).Delete(Arg.Any<Workstation>());
    }

    // ---- scales ----

    private Task<ScaleDeviceResponse> CreateScale(Action<CreateScaleDeviceRequest>? tweak = null)
    {
        var r = new CreateScaleDeviceRequest { RestaurantId = 2, Name = " Scale 1 ", Brand = " ", ReadHost = "192.168.1.50", ReadPort = 4001 };
        tweak?.Invoke(r);
        return new CreateScaleDeviceCommandHandler(_scales, _restaurants, _user).Handle(new CreateScaleDeviceCommand(r), default);
    }

    [Fact]
    public async Task A_scale_is_created_in_the_callers_company_with_cleaned_fields()
    {
        var r = await CreateScale();

        Assert.Equal("Scale 1", r.Name);
        Assert.Null(r.Brand);
        await _scales.Received(1).AddAsync(Arg.Is<Scale>(s => s.CompanyId == 1 && s.RestaurantId == 2 && s.ReadHost == "192.168.1.50"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_scale_cannot_be_created_for_a_branch_of_another_company()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateScale(x => x.RestaurantId = 3));
        await Assert.ThrowsAsync<NotFoundException>(() => CreateScale(x => x.RestaurantId = 99));

        await _scales.DidNotReceive().AddAsync(Arg.Any<Scale>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_without_a_picked_company_creates_the_scale_in_the_branchs_company()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(0);

        await CreateScale(x => x.RestaurantId = 3);

        await _scales.Received(1).AddAsync(Arg.Is<Scale>(s => s.CompanyId == 2 && s.RestaurantId == 3), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bad_scale_settings_or_a_duplicate_name_are_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale(x => x.ExportColumns = "plu,bogus"));
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale(x => x.ExportDelimiter = "#"));
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale(x => x.ExportExtension = "xls"));
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale(x => x.ReadHost = "8.8.8.8"));
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale(x => x.ReadPort = 70000));
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale(x => x.ReadPattern = "(unclosed"));

        _scales.ExistsByNameAsync(2, "Scale 1", null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => CreateScale());
        await _scales.DidNotReceive().AddAsync(Arg.Any<Scale>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("10.1.2.3", true)]
    [InlineData("192.168.0.9", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("scale.local", false)]
    [InlineData("::1", false)]
    public void Only_addresses_of_the_internal_network_are_accepted(string host, bool expected)
        => Assert.Equal(expected, Application.ScaleDevice.ScaleSettingsRule.IsLocalNetworkAddress(host));

    [Fact]
    public async Task Updating_and_deleting_a_scale_need_one_of_the_companys_own()
    {
        var device = new Scale { Id = 5, CompanyId = 1, RestaurantId = 2, Name = "Old" };
        _scales.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(device);
        var update = new UpdateScaleDeviceCommandHandler(_scales, _user);

        var r = await update.Handle(new UpdateScaleDeviceCommand(new UpdateScaleDeviceRequest { Id = 5, Name = " New ", IsActive = false }), default);
        Assert.Equal(("New", false), (r.Name, device.IsActive));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            update.Handle(new UpdateScaleDeviceCommand(new UpdateScaleDeviceRequest { Id = 99, Name = "x" }), default));

        _scales.ExistsByNameAsync(2, "Dup", 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            update.Handle(new UpdateScaleDeviceCommand(new UpdateScaleDeviceRequest { Id = 5, Name = "Dup" }), default));

        var delete = new DeleteScaleDeviceCommandHandler(_scales, _user);
        await delete.Handle(new DeleteScaleDeviceCommand(5), default);
        _scales.Received(1).Delete(device);
        await Assert.ThrowsAsync<NotFoundException>(() => delete.Handle(new DeleteScaleDeviceCommand(99), default));
    }

    // ---- reading the weight ----

    private Task<ScaleWeightResponse> Read(Scale? device, string answer = "1.250 kg\r\n")
    {
        _scales.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(device);
        _reader.ReadAsync(default!, default, default, default!, default).ReturnsForAnyArgs(answer);
        return new ReadScaleWeightCommandHandler(_scales, _reader, _user).Handle(new ReadScaleWeightCommand(5), default);
    }

    private static Scale Device(Action<Scale>? tweak = null)
    {
        var d = new Scale { Id = 5, CompanyId = 1, IsActive = true, ReadHost = "192.168.1.50", ReadPort = 4001 };
        tweak?.Invoke(d);
        return d;
    }

    [Theory]
    [InlineData("1.250 kg\r\n", 1.25)]
    [InlineData("0,5\n", 0.5)]
    [InlineData("  12\r\n", 12)]
    public async Task The_weight_is_read_from_the_scales_answer(string answer, double expected)
    {
        var r = await Read(Device(), answer);

        Assert.Equal((decimal)expected, r.Weight);
    }

    [Fact]
    public async Task A_custom_pattern_decides_where_the_weight_is()
    {
        var r = await Read(Device(d => d.ReadPattern = @"W:(?<weight>\d+\.\d+)"), "ST,GS,W:3.400,kg");

        Assert.Equal(3.4m, r.Weight);
    }

    [Fact]
    public async Task An_unreadable_answer_a_missing_scale_an_inactive_one_or_no_address_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Read(Device(), "error"));
        await Assert.ThrowsAsync<NotFoundException>(() => Read(null));
        await Assert.ThrowsAsync<BadRequestException>(() => Read(Device(d => d.IsActive = false)));
        await Assert.ThrowsAsync<BadRequestException>(() => Read(Device(d => d.ReadHost = null)));
        await Assert.ThrowsAsync<BadRequestException>(() => Read(Device(d => d.ReadPort = null)));
        await Assert.ThrowsAsync<BadRequestException>(() => Read(Device(d => d.ReadHost = "8.8.8.8")));
    }
}
