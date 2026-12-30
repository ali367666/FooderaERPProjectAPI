using Application.Abstractions.Repositories;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Domain.Entities;
using Infrastructure.Identity;
using Infrastructure.Options;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Repositories;
using Persistence.UnitOfWork;

using Infrastructure.Persistence;

namespace Infrastructure.DependencyInjection;

public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // First of the hosted services: the others read the database it prepares.
        services.AddHostedService<Infrastructure.Persistence.DatabaseStartupService>();

        // 🔹 DbContext
        services.AddScoped<Infrastructure.Persistence.Interceptors.AdminAuditInterceptor>();
        services.AddScoped<Infrastructure.Persistence.Interceptors.StockLevelChangeInterceptor>();
        services.AddScoped<ICloudDataGuard, Infrastructure.Sync.CloudDataGuard>();
        services.AddScoped<Infrastructure.Persistence.Interceptors.OfflineEditConnectionInterceptor>();
        services.AddScoped<Infrastructure.Persistence.Interceptors.BranchOwnedDataInterceptor>();
        services.AddScoped<Infrastructure.Persistence.Interceptors.SoldDataDeletionInterceptor>();
        services.AddScoped<Infrastructure.Persistence.Interceptors.CacheInvalidationInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseNpgsql(configuration.GetConnectionString("DefaultConnection"))
            .AddInterceptors(
                provider.GetRequiredService<Infrastructure.Persistence.Interceptors.OfflineEditConnectionInterceptor>(),
                // The two checks first: a refused save must leave no trace in the others.
                provider.GetRequiredService<Infrastructure.Persistence.Interceptors.BranchOwnedDataInterceptor>(),
                provider.GetRequiredService<Infrastructure.Persistence.Interceptors.SoldDataDeletionInterceptor>(),
                provider.GetRequiredService<Infrastructure.Persistence.Interceptors.AdminAuditInterceptor>(),
                provider.GetRequiredService<Infrastructure.Persistence.Interceptors.StockLevelChangeInterceptor>(),
                provider.GetRequiredService<Infrastructure.Persistence.Interceptors.CacheInvalidationInterceptor>()));
        services.AddScoped<IIdentityAdminService, IdentityAdminService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ICompanyDefaultsSeeder, Infrastructure.Persistence.Seeds.CompanyDefaultsSeeder>();
        services.AddScoped<IPaymentBankProvisioner, Infrastructure.Services.PaymentBankProvisioner>();
        services.AddScoped<IBarcodeCatalog, Infrastructure.Services.BarcodeCatalog>();
        services.AddScoped<IRestaurantRepository, RestaurantRepository>();

        // 🔹 Identity
        services.AddIdentity<User, AppRole>(options =>
        {
            // 🔐 Password settings
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 6;

            // 👤 User settings
            // Company staff have no email (username + 4-digit code). Uniqueness of the emails that
            // ARE set is checked by IdentityAdminService itself.
            options.User.RequireUniqueEmail = false;

            // 🔒 Lockout (optional amma faydalıdır)
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddErrorDescriber<Infrastructure.Identity.AzerbaijaniIdentityErrorDescriber>()
        .AddDefaultTokenProviders();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IAuthenticatedUserAccessor, AuthenticatedUserAccessor>();
        // 🔹 Repository-lər
        services.AddScoped<ICompanyRepository,       CompanyRepository>();
        services.AddScoped<ICompanySettingsRepository, CompanySettingsRepository>();
        services.AddScoped<IRestaurantSettingsRepository, RestaurantSettingsRepository>();
        services.AddScoped<IStockCategoryRepository, StockCategoryRepository>();
        services.AddScoped<IWarehouseRepository,     WarehouseRepository>();
        services.AddScoped<IUserRepository,          UserRepository>();
        services.AddScoped<IStockItemRepository,     StockItemRepository>();
        services.AddScoped<IWarehouseStockDocumentRepository, WarehouseStockDocumentRepository>();
        services.AddScoped<IWarehouseStockRepository, WarehouseStockRepository>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IRecipeStockDeductionService, RecipeStockDeductionService>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IStockRequestRepository, StockRequestRepository>();
        services.AddScoped<IStockMovementRepository, StockMovementRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IStockRequestLineRepository, StockRequestLineRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IPositionRepository, PositionRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IMenuCategoryRepository, MenuCategoryRepository>();
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();  
        services.AddScoped<IMenuItemRecipeRepository, MenuItemRecipeRepository>();
        services.AddScoped<IRestaurantTableRepository, RestaurantTableRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderLineRepository, OrderLineRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IStockPurchaseRepository, StockPurchaseRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<ISalesDocumentRepository, SalesDocumentRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IEmployeeLeaveRepository, EmployeeLeaveRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.ICashExpenseCategoryRepository, CashExpenseCategoryRepository>();
        services.AddScoped<IReportsRepository, ReportsRepository>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IDiscountRepository, DiscountRepository>();
        services.AddScoped<IAuthTokenIssuer, AuthTokenIssuer>();
        services.AddScoped<IOrderPaymentRepository, OrderPaymentRepository>();
        services.AddScoped<IMailActionTokenService, MailActionTokenService>();
        services.AddSingleton<FileAddress>();
        // A restaurant's own server keeps the files in a folder of its disk; the cloud keeps them in MinIO.
        if (string.IsNullOrWhiteSpace(configuration["Files:LocalPath"]))
            services.AddScoped<IFileStorageService, MinioFileStorageService>();
        else
            services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IRestaurantSectionRepository, RestaurantSectionRepository>();
        services.AddScoped<IQrMenuRepository, QrMenuRepository>();
        services.AddScoped<IStockWriteOffRepository, StockWriteOffRepository>();
        services.AddScoped<IStockAssetRepository, StockAssetRepository>();
        services.AddScoped<IStoreCostingRepository, StoreCostingRepository>();
        services.AddScoped<IStoreExpenseRepository, StoreExpenseRepository>();
        services.AddScoped<ICompanyDepositRepository, CompanyDepositRepository>();
        services.AddScoped<IStoreRepository, StoreRepository>();
        services.AddScoped<IStoreTradeRepository, StoreTradeRepository>();
        services.AddScoped<IStoreReportRepository, StoreReportRepository>();
        services.AddScoped<IStoreCustomerRepository, StoreCustomerRepository>();
        services.AddScoped<IStoreSyncRepository, StoreSyncRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IStoreAccessRepository, StoreAccessRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IStorePricingRepository, StorePricingRepository>();
        services.AddScoped<IStoreWarehouseOpsRepository, StoreWarehouseOpsRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IFiscalReturnRepository, global::Persistence.Repositories.FiscalReturnRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Services.IScaleReader, Infrastructure.Services.TcpScaleReader>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IStoreBulkRepository, global::Persistence.Repositories.StoreBulkRepository>();
        // Fiscal registers, one adapter per brand (Services/Fiscal). The HTTP one needs no code for a new register:
        // it follows the settings saved on the device. Redirects are refused so keys are not sent elsewhere.
        services.AddHttpClient(Infrastructure.Services.Fiscal.CustomHttpFiscalAdapter.ClientName,
                client => client.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<Application.Common.Interfaces.Abstracts.Services.IFiscalAdapter, Infrastructure.Services.Fiscal.CustomHttpFiscalAdapter>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IStockAlertRepository, global::Persistence.Repositories.StockAlertRepository>();
        services.AddScoped<IPrinterRepository, PrinterRepository>();
        services.AddScoped<IPrinterStationTypeRepository, PrinterStationTypeRepository>();
        services.AddScoped<IFiscalDeviceRepository, FiscalDeviceRepository>();
        services.AddScoped<IScaleDeviceRepository, ScaleDeviceRepository>();
        services.AddScoped<IWorkstationRepository, WorkstationRepository>();
        services.AddScoped<IDeliveryIntegrationRepository, DeliveryIntegrationRepository>();
        services.AddScoped<ICashMovementRepository, CashMovementRepository>();
        services.AddScoped<IFinanceRepository, FinanceRepository>();
        services.AddScoped<ISaleReturnRepository, SaleReturnRepository>();
        services.AddScoped<IOrderCancellationRepository, OrderCancellationRepository>();
        services.AddScoped<ILicenseRepository, LicenseRepository>();
        services.AddScoped<IDeviceAccessService, DeviceAccessService>();
        services.Configure<Infrastructure.Options.LicensingOptions>(configuration.GetSection("Licensing"));
        services.Configure<Infrastructure.Options.DeploymentOptions>(configuration.GetSection("Deployment"));
        services.AddSingleton<ILicenseKeyService, LicenseKeyService>();
        services.AddSingleton<ILicenseKeyVault, LicenseKeyVault>();
        services.AddScoped<ILicenseKeyCheck, LicenseKeyCheck>();
        services.AddScoped<IStaffSecretHasher, StaffSecretHasher>();
        services.AddScoped<StoredSecretUpgrader>();
        services.AddSingleton<IDeploymentInfo, DeploymentInfo>();
        services.AddScoped<IPublicUrlProvider, PublicUrlProvider>();
        services.AddMemoryCache();

        // Shared cache for heavy read-only queries. Without a Redis address the same interface runs on plain memory.
        var redis = configuration["Redis:ConnectionString"];
        if (string.IsNullOrWhiteSpace(redis))
            services.AddDistributedMemoryCache();
        else
            services.AddStackExchangeRedisCache(options =>
            {
                // Short timeouts: when Redis is down a request must not wait for it, it just goes to the database.
                options.ConfigurationOptions = StackExchange.Redis.ConfigurationOptions.Parse(redis);
                options.ConfigurationOptions.AbortOnConnectFail = false;
                options.ConfigurationOptions.ConnectTimeout = 300;
                options.ConfigurationOptions.AsyncTimeout = 300;
                options.ConfigurationOptions.SyncTimeout = 300;
                options.InstanceName = "foodera:";
            });
        services.AddSingleton<IQueryCache, DistributedQueryCache>();
        services.AddSingleton<IPosLoginThrottle, PosLoginThrottle>();
        services.AddSingleton<IRegistrationThrottle, RegistrationThrottle>();
        services.AddSingleton<ILoginThrottle, LoginThrottle>();
        services.AddScoped<ISecurityAlert, SecurityAlert>();
        services.AddScoped<ICompanyChangeNotice, Infrastructure.Services.CompanyChangeNotice>();
        services.AddScoped<IKnownPosTerminalRepository, KnownPosTerminalRepository>();
        // Sync between a restaurant's own server and the cloud.
        services.Configure<Infrastructure.Sync.SyncOptions>(configuration.GetSection("Sync"));
        services.AddScoped<IBranchServerRepository, BranchServerRepository>();
        services.AddScoped<ILocalSyncRepository, LocalSyncRepository>();
        services.AddHttpClient<ICloudSyncClient, Infrastructure.Sync.CloudSyncClient>(client => client.Timeout = TimeSpan.FromMinutes(2))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.Configure<Infrastructure.Sync.Updates.UpdateOptions>(configuration.GetSection("Updates"));
        services.AddScoped<IReleaseStore, Infrastructure.Sync.Updates.ReleaseStore>();
        services.AddScoped<IUpdateInbox, Infrastructure.Sync.Updates.UpdateInbox>();
        services.AddScoped<ISyncSnapshotRepository, Infrastructure.Persistence.Repositories.SyncSnapshotRepository>();
        services.AddHttpClient<ICloudFileMirror, Infrastructure.Sync.CloudFileMirror>(client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ISyncUploadRepository, Infrastructure.Persistence.Repositories.SyncUploadRepository>();
        services.AddHostedService<Infrastructure.Sync.SyncWorker>();
        services.AddHostedService<Infrastructure.Sync.Updates.UpdateWorker>();
        services.AddHostedService<LicenseExpiryNotifier>();
        services.AddHostedService<StoreBonusExpiryWorker>();
        services.AddScoped<ICounterpartyRepository, CounterpartyRepository>();
        services.AddScoped<ICounterpartyCategoryRepository, CounterpartyCategoryRepository>();
        services.AddScoped<IMenuItemTypeRepository, MenuItemTypeRepository>();
        services.AddScoped<IMenuItemSetComponentRepository, MenuItemSetComponentRepository>();
        services.AddScoped<IShiftRepository, ShiftRepository>();
        services.AddScoped<INetworkPrinterService, NetworkPrinterService>();
        services.AddScoped<IPrinterDiscoveryService, PrinterDiscoveryService>();

        services.AddHttpClient<ICbarExchangeRateService, CbarExchangeRateService>();

        services.Configure<EmailSettings>(
                configuration.GetSection("EmailSettings"));

        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<CompanyEmailService>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Services.ICompanyEmailService>(sp => sp.GetRequiredService<CompanyEmailService>());
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.ICompanyEmailSettingsRepository, CompanyEmailSettingsRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.IPlatformContactRepository, global::Persistence.Repositories.PlatformContactRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.ICompanyDataResetRepository, global::Persistence.Repositories.CompanyDataResetRepository>();
        services.AddScoped<Application.Common.Interfaces.Abstracts.Repositories.ICompanyPurgeRepository, global::Persistence.Repositories.CompanyPurgeRepository>();


        return services;
    }
}