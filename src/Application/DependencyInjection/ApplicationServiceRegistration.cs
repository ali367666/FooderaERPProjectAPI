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

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);

            // A request passes through these in this order.
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(RestaurantOwnershipBehavior<,>));
            cfg.AddOpenBehavior(typeof(OrderPolicyBehavior<,>));
            cfg.AddOpenBehavior(typeof(PartialPaymentGuardBehavior<,>));
            cfg.AddOpenBehavior(typeof(StoreAuditBehavior<,>));
            cfg.AddOpenBehavior(typeof(StoreWarehouseNotificationBehavior<,>));
            cfg.AddOpenBehavior(typeof(StockLevelAlertBehavior<,>));
        });

        services.AddScoped<IStaffCodeResolver, StaffCodeResolver>();
        services.AddScoped<IOrderPaymentService, OrderPaymentService>();
        services.AddScoped<IBanquetTableChecker, BanquetTableChecker>();
        services.AddScoped<IPublicMenuBuilder, PublicMenuBuilder>();
        services.AddScoped<DepartmentResolver>();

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
