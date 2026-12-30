using Application.Fiscal;
using Application.Fiscal.Services;
using Application.Auth.Services;
using Application.Banquets.Services;
using Application.Common.Behaviors;
using Application.Common.Helpers;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Mappings.Marker;
using Application.Notifications;
using Application.Notifications.StockLevels;
using Application.Orders.Services;
using Application.PublicMenu.Services;
using Application.StoreMode;
using Application.StoreMode.Access;
using Application.StoreMode.Approvals;
using Application.StoreMode.Customers;
using Application.StoreMode.Fiscal;
using Application.StoreMode.Notifications;
using Application.StoreMode.Pricing;
using Application.StoreMode.Returns;
using Application.StoreMode.Sales;
using Application.StoreMode.Trade;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Application.DependencyInjection;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        var assembly = typeof(ApplicationAssemblyReference).Assembly;

        services.AddAutoMapper(cfg => { }, assembly);
        services.AddValidatorsFromAssembly(assembly);
        // Rules without their own WithMessage answer in Azerbaijani too.
        ValidatorOptions.LanguageManager = new AzerbaijaniLanguageManager();
        ValidatorOptions.DisplayNameResolver = (_, member, _) => member is null ? null : AzerbaijaniNames.Field(member.Name);

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);

            // A request passes through these in this order.
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(CompanySelectedBehavior<,>));
            cfg.AddOpenBehavior(typeof(RestaurantOwnershipBehavior<,>));
            cfg.AddOpenBehavior(typeof(OrderPolicyBehavior<,>));
            cfg.AddOpenBehavior(typeof(PartialPaymentGuardBehavior<,>));
            cfg.AddOpenBehavior(typeof(StoreAuditBehavior<,>));
            cfg.AddOpenBehavior(typeof(RestaurantFiscalBehavior<,>));
            cfg.AddOpenBehavior(typeof(ReturnFiscalBehavior<,>));
            cfg.AddOpenBehavior(typeof(StoreWarehouseNotificationBehavior<,>));
            cfg.AddOpenBehavior(typeof(CompanyChangeNotificationBehavior<,>));
            cfg.AddOpenBehavior(typeof(StockLevelAlertBehavior<,>));
            cfg.AddOpenBehavior(typeof(CachingBehavior<,>));
        });

        services.AddScoped<IStaffCodeResolver, StaffCodeResolver>();
        services.AddScoped<IOrderPaymentService, OrderPaymentService>();
        services.AddScoped<IBanquetTableChecker, BanquetTableChecker>();
        services.AddScoped<IPublicMenuBuilder, PublicMenuBuilder>();
        services.AddScoped<DepartmentResolver>();

        // Fiscal registers: the adapters themselves (one per brand) are registered by the infrastructure.
        services.AddScoped<IFiscalGateway, FiscalGateway>();
        services.AddScoped<IRestaurantFiscalService, RestaurantFiscalService>();
        services.AddScoped<IReturnFiscalService, ReturnFiscalService>();
        services.AddScoped<IStoreFiscalDevice, GatewayStoreFiscalDevice>();

        services.AddScoped<StockNotifier>();
        services.AddScoped<StockLevelChangeQueue>();

        services.AddScoped<StoreAccessService>();
        services.AddScoped<StoreApprovalService>();
        services.AddScoped<StoreBonusExpiryService>();
        services.AddScoped<StoreFiscalService>();
        services.AddScoped<StoreNotifier>();
        services.AddScoped<StorePaymentService>();
        services.AddScoped<StorePricingService>();
        services.AddScoped<StoreReturnProcessor>();
        services.AddScoped<StoreSaleProcessor>();

        return services;
    }
}
