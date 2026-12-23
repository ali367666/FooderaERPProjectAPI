using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CompanySettings.Commands.SetKitchenApproval;
using Application.CompanySettings.Commands.SetModules;
using Application.CompanySettings.Commands.SetPaymentBanks;
using Application.CompanySettings.Commands.SetSalesLock;
using Application.CompanySettings.Commands.SetStoreCorrections;
using Application.CompanySettings.Commands.SetStoreCostMethod;
using Application.CompanySettings.Commands.Update;
using Application.CompanySettings.Dtos;
using Application.CompanySettings.Queries;
using Application.CompanySettings.Queries.GetCompanyPaymentBanks;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>
/// A company's settings: what the company's own admin may change (receipts, printing, the look) and what only the platform may
/// (modules, kitchen approval, locks, costing method, banks). Real settings repository on the InMemory database.
/// </summary>
public class CompanySettingsHandlerTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICompanySettingsRepository _settings;
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMapper _mapper = new MapperConfiguration(c => c.AddMaps(typeof(UpdateCompanySettingsCommandHandler).Assembly), Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance).CreateMapper();

    public CompanySettingsHandlerTests()
    {
        _settings = new CompanySettingsRepository(_db);
        _user.CompanyId.Returns(1);
        _user.IsSuperAdmin.Returns(false);
        _companies.TenantExistsAsync(1, Arg.Any<CancellationToken>()).Returns(true);
        _companies.TenantExistsAsync(2, Arg.Any<CancellationToken>()).Returns(true);
    }

    private CompanySettings Stored(int companyId = 1) => _db.CompanySettings.AsNoTracking().Single(s => s.CompanyId == companyId);

    // ---- the platform-only switches ----

    [Fact]
    public async Task Only_the_super_admin_may_use_the_platform_switches()
    {
        var kitchen = new SetKitchenApprovalCommandHandler(_companies, _settings, _user);
        var lockSales = new SetSalesLockCommandHandler(_companies, _settings, _user);
        var corrections = new SetStoreCorrectionsCommandHandler(_companies, _settings, _user);
        var costing = new SetStoreCostMethodCommandHandler(_companies, _settings, Substitute.For<IStoreCostingRepository>(), _user);
        var banks = new SetCompanyPaymentBanksCommandHandler(_companies, Substitute.For<IPaymentBankProvisioner>(), _user);

        Assert.False((await kitchen.Handle(new SetKitchenApprovalCommand(1, false), default)).Success);
        Assert.False((await lockSales.Handle(new SetSalesLockCommand(1, true), default)).Success);
        Assert.False((await corrections.Handle(new SetStoreCorrectionsCommand(1, true), default)).Success);
        Assert.False((await costing.Handle(new SetStoreCostMethodCommand(1, StoreCostMethod.Fifo), default)).Success);
        Assert.False((await banks.Handle(new SetCompanyPaymentBanksCommand(1, new() { "ABB" }), default)).Success);
        Assert.Empty(_db.CompanySettings);
    }

    [Fact]
    public async Task The_switches_create_the_settings_row_when_there_is_none_and_set_their_flag()
    {
        _user.IsSuperAdmin.Returns(true);

        Assert.True((await new SetKitchenApprovalCommandHandler(_companies, _settings, _user).Handle(new SetKitchenApprovalCommand(1, false), default)).Success);
        Assert.True((await new SetSalesLockCommandHandler(_companies, _settings, _user).Handle(new SetSalesLockCommand(1, true), default)).Success);
        Assert.True((await new SetStoreCorrectionsCommandHandler(_companies, _settings, _user).Handle(new SetStoreCorrectionsCommand(1, true), default)).Success);

        var row = Stored();
        Assert.False(row.KitchenApprovalRequired);
        Assert.True(row.SalesEditLocked);
        Assert.True(row.StoreCorrectionsAllowed);
        Assert.Single(_db.CompanySettings);                  // one row, not one per switch
    }

    [Fact]
    public async Task A_switch_can_be_turned_back_and_the_message_says_which_way()
    {
        _user.IsSuperAdmin.Returns(true);
        var handler = new SetSalesLockCommandHandler(_companies, _settings, _user);

        var locked = await handler.Handle(new SetSalesLockCommand(1, true), default);
        var opened = await handler.Handle(new SetSalesLockCommand(1, false), default);

        Assert.False(Stored().SalesEditLocked);
        Assert.NotEqual(locked.Message, opened.Message);
    }

    [Fact]
    public async Task A_switch_for_a_company_that_does_not_exist_is_refused_and_creates_nothing()
    {
        _user.IsSuperAdmin.Returns(true);

        Assert.False((await new SetKitchenApprovalCommandHandler(_companies, _settings, _user).Handle(new SetKitchenApprovalCommand(99, false), default)).Success);
        Assert.False((await new SetSalesLockCommandHandler(_companies, _settings, _user).Handle(new SetSalesLockCommand(99, true), default)).Success);
        Assert.False((await new SetStoreCorrectionsCommandHandler(_companies, _settings, _user).Handle(new SetStoreCorrectionsCommand(99, true), default)).Success);
        Assert.Empty(_db.CompanySettings);
    }

    [Fact]
    public async Task One_companys_switch_does_not_touch_another_companys_settings()
    {
        _user.IsSuperAdmin.Returns(true);
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 2 });
        _db.SaveChanges();

        await new SetSalesLockCommandHandler(_companies, _settings, _user).Handle(new SetSalesLockCommand(1, true), default);

        Assert.True(Stored(1).SalesEditLocked);
        Assert.False(Stored(2).SalesEditLocked);
    }

    // ---- the costing method ----

    [Theory]
    [InlineData(StoreCostMethod.Fifo)]
    [InlineData(StoreCostMethod.Lifo)]
    [InlineData(StoreCostMethod.Average)]
    public async Task The_cost_method_is_prepared_from_the_old_to_the_new_before_it_is_stored(StoreCostMethod method)
    {
        _user.IsSuperAdmin.Returns(true);
        var costing = Substitute.For<IStoreCostingRepository>();

        var result = await new SetStoreCostMethodCommandHandler(_companies, _settings, costing, _user).Handle(new SetStoreCostMethodCommand(1, method), default);

        Assert.True(result.Success);
        Assert.Equal(method, Stored().StoreCostMethod);
        await costing.Received(1).PrepareMethodChangeAsync(1, StoreCostMethod.Average, method, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Switching_from_fifo_to_lifo_hands_over_the_previous_method_and_the_messages_differ()
    {
        _user.IsSuperAdmin.Returns(true);
        var costing = Substitute.For<IStoreCostingRepository>();
        var handler = new SetStoreCostMethodCommandHandler(_companies, _settings, costing, _user);

        var fifo = await handler.Handle(new SetStoreCostMethodCommand(1, StoreCostMethod.Fifo), default);
        var lifo = await handler.Handle(new SetStoreCostMethodCommand(1, StoreCostMethod.Lifo), default);

        await costing.Received(1).PrepareMethodChangeAsync(1, StoreCostMethod.Fifo, StoreCostMethod.Lifo, Arg.Any<CancellationToken>());
        Assert.Contains("FIFO", fifo.Message);
        Assert.Contains("LIFO", lifo.Message);
    }

    [Fact]
    public async Task An_unknown_cost_method_is_refused_before_anything_is_prepared()
    {
        _user.IsSuperAdmin.Returns(true);
        var costing = Substitute.For<IStoreCostingRepository>();

        var result = await new SetStoreCostMethodCommandHandler(_companies, _settings, costing, _user).Handle(new SetStoreCostMethodCommand(1, (StoreCostMethod)7), default);

        Assert.False(result.Success);
        await costing.DidNotReceive().PrepareMethodChangeAsync(Arg.Any<int>(), Arg.Any<StoreCostMethod>(), Arg.Any<StoreCostMethod>(), Arg.Any<CancellationToken>());
    }

    // ---- the payment banks ----

    [Fact]
    public async Task The_super_admin_gives_a_company_exactly_the_banks_named_and_a_missing_list_means_none()
    {
        _user.IsSuperAdmin.Returns(true);
        var provisioner = Substitute.For<IPaymentBankProvisioner>();
        var handler = new SetCompanyPaymentBanksCommandHandler(_companies, provisioner, _user);

        await handler.Handle(new SetCompanyPaymentBanksCommand(1, new() { "ABB", "Kapital" }), default);
        await handler.Handle(new SetCompanyPaymentBanksCommand(1, null!), default);

        await provisioner.Received(1).SetAsync(1, Arg.Is<IReadOnlyCollection<string>>(n => n.SequenceEqual(new[] { "ABB", "Kapital" })), Arg.Any<CancellationToken>());
        await provisioner.Received(1).SetAsync(1, Arg.Is<IReadOnlyCollection<string>>(n => n.Count == 0), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_bank_list_is_for_the_super_admin_only()
    {
        var provisioner = Substitute.For<IPaymentBankProvisioner>();
        provisioner.GetAsync(1, Arg.Any<CancellationToken>()).Returns(new List<PaymentBankStatus> { new("ABB", true), new("Kapital", false) });
        var handler = new GetCompanyPaymentBanksQueryHandler(provisioner, _user);

        await Assert.ThrowsAsync<Application.Common.Exceptions.BadRequestException>(() => handler.Handle(new GetCompanyPaymentBanksQuery(1), default));

        _user.IsSuperAdmin.Returns(true);
        var banks = await handler.Handle(new GetCompanyPaymentBanksQuery(1), default);
        Assert.Equal(new[] { ("ABB", true), ("Kapital", false) }, banks.Select(b => (b.Name, b.Enabled)).ToArray());
    }

    // ---- the modules ----

    private static SetCompanyModulesRequest Modules(bool on, bool? department = null) => new()
    {
        ModuleFilial = on, ModuleAnbar = on, ModuleRezervasyon = on, ModuleMasaBolge = on, ModulePaket = on, ModuleOtel = on, ModuleFitnes = on,
        ModuleDataSecimi = on, ModuleQiymetSor = on, ModuleKompleks = on, ModuleDepartment = department,
    };

    [Fact]
    public async Task The_platform_sets_every_module_and_a_missing_department_flag_keeps_the_old_value()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, ModuleDepartment = true });
        _db.SaveChanges();
        var handler = new SetCompanyModulesCommandHandler(_companies, _settings);

        await handler.Handle(new SetCompanyModulesCommand(1, Modules(false)), default);

        var off = Stored();
        Assert.False(off.ModuleFilial || off.ModuleAnbar || off.ModuleRezervasyon || off.ModuleMasaBolge || off.ModulePaket || off.ModuleOtel
            || off.ModuleFitnes || off.ModuleDataSecimi || off.ModuleQiymetSor || off.ModuleKompleks);
        Assert.True(off.ModuleDepartment);                  // not sent, not touched

        await handler.Handle(new SetCompanyModulesCommand(1, Modules(true, department: false)), default);
        var on = Stored();
        Assert.True(on.ModuleKompleks && on.ModulePaket);
        Assert.False(on.ModuleDepartment);                  // sent, so changed
    }

    [Fact]
    public async Task Modules_of_a_company_that_does_not_exist_are_refused()
    {
        var result = await new SetCompanyModulesCommandHandler(_companies, _settings).Handle(new SetCompanyModulesCommand(99, Modules(true)), default);

        Assert.False(result.Success);
        Assert.Empty(_db.CompanySettings);
    }

    // ---- reading and updating the settings ----

    private GetCompanySettingsQueryHandler Reader() => new(_settings, _user, _mapper);

    private UpdateCompanySettingsCommandHandler Writer() => new(_settings, _user, _mapper);

    [Fact]
    public async Task Reading_a_company_that_never_saved_settings_creates_the_defaults_once()
    {
        var first = await Reader().Handle(new GetCompanySettingsQuery(), default);
        await Reader().Handle(new GetCompanySettingsQuery(), default);

        Assert.True(first.Success);
        Assert.Equal(1, first.Data!.CompanyId);
        Assert.Single(_db.CompanySettings);
    }

    [Fact]
    public async Task A_company_admin_reads_only_their_own_settings_the_super_admin_the_one_they_name()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, Slogan = "Bir" });
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 2, Slogan = "İki" });
        _db.SaveChanges();

        Assert.Equal("Bir", (await Reader().Handle(new GetCompanySettingsQuery(2), default)).Data!.Slogan);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal("İki", (await Reader().Handle(new GetCompanySettingsQuery(2), default)).Data!.Slogan);
        Assert.Equal("Bir", (await Reader().Handle(new GetCompanySettingsQuery(), default)).Data!.Slogan);   // none named: their own
    }

    [Fact]
    public async Task An_update_saves_the_text_trimmed_and_clamps_the_numbers_to_their_range()
    {
        var request = new UpdateCompanySettingsRequest
        {
            Slogan = "  Dadlı  ", ReceiptHeaderText = "   ", ReceiptFooterText = "  Sağ olun ", ThemePrimaryColor = " #ff0000 ",
            ReceiptLogoWidth = 500, ReceiptGiftNoteFontSize = 2, ReceiptPaperWidth = 70, DefaultVatPercent = 18m,
        };

        var result = await Writer().Handle(new UpdateCompanySettingsCommand(request, null), default);

        Assert.True(result.Success);
        var row = Stored();
        Assert.Equal(("Dadlı", null, "Sağ olun", "#ff0000"), (row.Slogan, row.ReceiptHeaderText, row.ReceiptFooterText, row.ThemePrimaryColor));
        Assert.Equal((100, 12, 80, 18m), (row.ReceiptLogoWidth, row.ReceiptGiftNoteFontSize, row.ReceiptPaperWidth, row.DefaultVatPercent));
        Assert.Equal("Dadlı", result.Data!.Slogan);
    }

    [Theory]
    [InlineData("square", "square")]
    [InlineData("round", "round")]
    [InlineData("hexagon", null)]
    public async Task Only_the_known_corner_styles_are_kept(string sent, string? stored)
    {
        await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { ThemeRadius = sent }, null), default);

        Assert.Equal(stored, Stored().ThemeRadius);
    }

    [Fact]
    public async Task The_pos_sign_in_panel_keeps_its_name_colours_and_picture_and_answers_them()
    {
        var result = await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest
        {
            LoginDisplayName = "  Dadlı Ev  ",
            LoginNameColor = "#FF0000",
            LoginPanelColor = " #112233 ",
            LoginPanelImageUrl = " /files/fon.jpg ",
        }, null), default);

        var row = Stored();
        Assert.Equal("Dadlı Ev", row.LoginDisplayName);
        Assert.Equal("#ff0000", row.LoginNameColor);
        Assert.Equal("#112233", row.LoginPanelColor);
        Assert.Equal("/files/fon.jpg", row.LoginPanelImageUrl);
        Assert.Equal("Dadlı Ev", result.Data!.LoginDisplayName);
        Assert.Equal("#112233", result.Data.LoginPanelColor);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#zzzzzz")]
    [InlineData("#112233;background:url(x)")]
    [InlineData("   ")]
    public async Task A_pos_sign_in_colour_that_is_not_rrggbb_is_not_kept(string sent)
    {
        await Writer().Handle(new UpdateCompanySettingsCommand(
            new UpdateCompanySettingsRequest { LoginNameColor = sent, LoginPanelColor = sent, LoginDisplayName = "   " }, null), default);

        var row = Stored();
        Assert.Null(row.LoginNameColor);
        Assert.Null(row.LoginPanelColor);
        Assert.Null(row.LoginDisplayName);
    }

    [Theory]
    [InlineData("name", "name")]
    [InlineData("category", "category")]
    [InlineData("whatever", "order")]
    public async Task The_receipt_sort_is_one_of_the_known_modes_otherwise_order(string sent, string stored)
    {
        await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { ReceiptSortMode = sent }, null), default);

        Assert.Equal(stored, Stored().ReceiptSortMode);
    }

    [Fact]
    public async Task A_company_admin_always_changes_their_own_company_whatever_company_is_in_the_request()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, Slogan = "Bir" });
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 2, Slogan = "İki" });
        _db.SaveChanges();

        await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { Slogan = "Yeni" }, 2), default);

        Assert.Equal("Yeni", Stored(1).Slogan);
        Assert.Equal("İki", Stored(2).Slogan);
    }

    [Fact]
    public async Task The_super_admin_can_update_the_company_they_name()
    {
        _user.IsSuperAdmin.Returns(true);
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 2, Slogan = "İki" });
        _db.SaveChanges();

        await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { Slogan = "Yeni" }, 2), default);

        Assert.Equal("Yeni", Stored(2).Slogan);
    }

    [Fact]
    public async Task A_company_admin_cannot_switch_modules_on_by_sending_them_with_the_settings()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, ModuleFilial = false, ModulePaket = false, ModuleAnbar = true });
        _db.SaveChanges();
        var request = new UpdateCompanySettingsRequest { ModuleFilial = true, ModulePaket = true, ModuleAnbar = false, Slogan = "Yeni" };

        await Writer().Handle(new UpdateCompanySettingsCommand(request, null), default);

        var row = Stored();
        Assert.False(row.ModuleFilial);
        Assert.False(row.ModulePaket);
        Assert.True(row.ModuleAnbar);
        Assert.Equal("Yeni", row.Slogan);                   // the rest of the settings still saved
    }

    [Fact]
    public async Task The_super_admin_can_change_the_modules_through_the_settings_too()
    {
        _user.IsSuperAdmin.Returns(true);
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 2, ModulePaket = false });
        _db.SaveChanges();

        await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { ModulePaket = true }, 2), default);

        Assert.True(Stored(2).ModulePaket);
    }

    [Fact]
    public async Task An_update_never_touches_the_platform_switches()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, SalesEditLocked = true, StoreCorrectionsAllowed = true, KitchenApprovalRequired = false, StoreCostMethod = StoreCostMethod.Fifo });
        _db.SaveChanges();

        await Writer().Handle(new UpdateCompanySettingsCommand(new UpdateCompanySettingsRequest { Slogan = "x" }, null), default);

        var row = Stored();
        Assert.True(row.SalesEditLocked);
        Assert.True(row.StoreCorrectionsAllowed);
        Assert.False(row.KitchenApprovalRequired);
        Assert.Equal(StoreCostMethod.Fifo, row.StoreCostMethod);
    }

    // ---- the public branding ----

    private GetCompanySettingsBrandingQueryHandler Branding(ILicenseRepository? license = null, IPlatformContactRepository? contacts = null) =>
        new(_settings, Substitute.For<IRestaurantSettingsRepository>(), license ?? Substitute.For<ILicenseRepository>(), contacts ?? Substitute.For<IPlatformContactRepository>());

    [Fact]
    public async Task The_sign_in_screen_gets_our_phone_and_hours_from_the_admin_panels_contacts()
    {
        var contacts = Substitute.For<IPlatformContactRepository>();
        contacts.GetAsync(Arg.Any<CancellationToken>()).Returns(new PlatformContact { Name = "Integra", Phone = " +994 50 123 45 67 ", WorkHours = " 7/24 " });

        var response = (await Branding(contacts: contacts).Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;

        Assert.Equal("+994 50 123 45 67", response.ServicePhone);
        Assert.Equal("7/24", response.ServiceWorkHours);
    }

    [Fact]
    public async Task Without_contacts_or_with_blank_ones_the_sign_in_screen_gets_no_phone_or_hours()
    {
        var none = (await Branding().Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;
        var contacts = Substitute.For<IPlatformContactRepository>();
        contacts.GetAsync(Arg.Any<CancellationToken>()).Returns(new PlatformContact { Name = "Integra", Phone = "  ", WorkHours = " " });
        var blank = (await Branding(contacts: contacts).Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;

        Assert.Null(none.ServicePhone);
        Assert.Null(blank.ServicePhone);
        Assert.Null(none.ServiceWorkHours);
        Assert.Null(blank.ServiceWorkHours);
    }

    [Fact]
    public async Task A_company_with_no_settings_yet_shows_the_main_modules_so_nothing_disappears()
    {
        var response = (await Branding().Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;

        Assert.True(response.ModuleFilial && response.ModuleAnbar && response.ModuleRezervasyon && response.ModuleMasaBolge);
    }

    [Fact]
    public async Task The_branding_carries_the_saved_look_the_modules_and_the_shift_mode()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, Slogan = "Dadlı", ModulePaket = true, ModuleAnbar = false, OpeningTime = null });
        _db.SaveChanges();

        var response = (await Branding().Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;

        Assert.Equal(("Dadlı", true, false, true), (response.Slogan, response.ModulePaket, response.ModuleAnbar, response.WorksWithShifts));
    }

    [Fact]
    public async Task A_company_that_works_by_the_day_does_not_work_with_shifts()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, OpeningTime = TimeSpan.FromHours(6) });
        _db.SaveChanges();

        var response = (await Branding().Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;

        Assert.False(response.WorksWithShifts);
        Assert.Equal(TimeSpan.FromHours(6), response.OpeningTime);
    }

    [Fact]
    public async Task In_complex_mode_the_branchs_own_modules_win_over_the_companys()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, ModuleKompleks = true, ModulePaket = false, ModuleOtel = false, ModuleAnbar = true, ModuleFilial = true });
        _db.SaveChanges();
        var branches = Substitute.For<IRestaurantSettingsRepository>();
        branches.GetByRestaurantIdAsync(5, Arg.Any<CancellationToken>()).Returns(new RestaurantSettings { RestaurantId = 5, ModulePaket = true, ModuleOtel = true, ModuleAnbar = false });
        var handler = new GetCompanySettingsBrandingQueryHandler(_settings, branches, Substitute.For<ILicenseRepository>(), Substitute.For<IPlatformContactRepository>());

        var branch = (await handler.Handle(new GetCompanySettingsBrandingQuery(1, 5), default)).Data!;
        var company = (await handler.Handle(new GetCompanySettingsBrandingQuery(1), default)).Data!;

        Assert.True(branch.ModulePaket && branch.ModuleOtel);
        Assert.False(branch.ModuleAnbar);
        Assert.True(branch.ModuleFilial);                    // the branch module stays a company-level choice
        Assert.False(company.ModulePaket);                   // no branch asked: the company's own
    }

    [Fact]
    public async Task Outside_complex_mode_a_branch_changes_nothing()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = 1, ModuleKompleks = false, ModulePaket = false });
        _db.SaveChanges();
        var branches = Substitute.For<IRestaurantSettingsRepository>();
        branches.GetByRestaurantIdAsync(5, Arg.Any<CancellationToken>()).Returns(new RestaurantSettings { RestaurantId = 5, ModulePaket = true });
        var handler = new GetCompanySettingsBrandingQueryHandler(_settings, branches, Substitute.For<ILicenseRepository>(), Substitute.For<IPlatformContactRepository>());

        var response = (await handler.Handle(new GetCompanySettingsBrandingQuery(1, 5), default)).Data!;

        Assert.False(response.ModulePaket);
        await branches.DidNotReceive().GetByRestaurantIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}
