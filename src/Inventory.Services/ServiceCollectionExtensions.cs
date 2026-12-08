using Inventory.Data;
using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Services.Accounts;
using Inventory.Services.Catalog;
using Inventory.Services.Fleet;
using Inventory.Services.Organization;
using Inventory.Services.Stock;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Inventory.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInventoryServices(this IServiceCollection services, string connectionString)
    {
        services.AddScoped<RequestContext>();
        services.AddDbContext<InventoryDbContext>(options => options.UseSqlServer(connectionString));
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<InventoryDbContext>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IDatabaseRepository, DatabaseRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IPartRepository, PartRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
        services.AddScoped<IStockMovementRepository, StockMovementRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<AuditLog>();
        services.AddScoped<IAuditService>(provider => provider.GetRequiredService<AuditLog>());
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<AdminInitializer>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IPartService, PartService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IVehicleService, VehicleService>();
        services.AddScoped<IWorkOrderService, WorkOrderService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IDatabaseStatusService, DatabaseStatusService>();
        return services;
    }
}
