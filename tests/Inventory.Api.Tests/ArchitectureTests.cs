using Inventory.Api.Controllers;
using Inventory.Data;
using Inventory.Data.Repositories;
using Inventory.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Inventory.Api.Tests;

public sealed class ArchitectureTests(ApiFixture api)
{
    [Fact]
    public void ServicesAndControllers_DoNotReceiveTheDbContext()
    {
        var types = typeof(IDashboardService).Assembly.GetTypes().Concat(typeof(ApiControllerBase).Assembly.GetTypes());
        var offenders = types
            .Where(type => type.GetConstructors().Any(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType == typeof(InventoryDbContext))))
            .Select(type => type.FullName)
            .ToArray();
        Assert.Empty(offenders);
    }

    [Fact]
    public void EveryRepositoryInterface_IsRegistered()
    {
        using var scope = api.Factory.Services.CreateScope();
        var interfaces = typeof(IPartRepository).Assembly.GetTypes()
            .Where(type => type.IsInterface && type.Namespace == typeof(IPartRepository).Namespace);
        Assert.All(interfaces, contract => Assert.NotNull(scope.ServiceProvider.GetService(contract)));
    }
}
