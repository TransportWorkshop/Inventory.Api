using System.Net;
using System.Net.Http.Json;
using Inventory.Entities;
using Inventory.Entities.Contracts;

namespace Inventory.Api.Tests;

public sealed class FleetTests(ApiFixture api)
{
    [Fact]
    public async Task Vehicles_EnforceUniquePlateAndPermissions()
    {
        var admin = await api.ClientForAsync("Administrator");
        var vehicle = await TestData.CreateVehicleAsync(admin);
        Assert.Equal(vehicle.Plate.ToUpperInvariant(), vehicle.Plate);

        await (await admin.PostAsJsonAsync("/api/vehicles", VehicleBody(vehicle.Plate.ToLowerInvariant())))
            .AssertProblemAsync(HttpStatusCode.Conflict, "La patente ya existe");
        await (await admin.PutAsJsonAsync($"/api/vehicles/{vehicle.Id}", VehicleBody(vehicle.Plate) with { Model = "Actros 2646", IsEnabled = false }))
            .AssertStatusAsync(HttpStatusCode.NoContent);
        var fetched = await (await admin.GetAsync($"/api/vehicles/{vehicle.Id}")).ReadAsync<VehicleResponse>(HttpStatusCode.OK);
        Assert.Equal(("Actros 2646", false), (fetched.Model, fetched.IsEnabled));

        await (await admin.PostAsJsonAsync("/api/work-orders", new { vehicleId = vehicle.Id, description = "Service" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "El vehículo no existe o está deshabilitado");
        var basic = await api.ClientForAsync();
        await (await basic.PostAsJsonAsync("/api/vehicles", VehicleBody(ApiFixture.Unique("AB")))).AssertStatusAsync(HttpStatusCode.Forbidden);
        await (await basic.GetAsync("/api/vehicles")).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WorkOrders_FollowStatusTransitionsAndLockWhenClosed()
    {
        var admin = await api.ClientForAsync("Administrator");
        var order = await TestData.CreateOrderAsync(admin);
        Assert.Equal(WorkOrderStatus.Open, order.Status);
        Assert.Equal("Usuario de prueba", order.CreatedByName);

        await (await admin.PutAsJsonAsync($"/api/work-orders/{order.Id}/status", new { status = "Closed" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Transición de estado inválida");
        await TestData.ChangeStatusAsync(admin, order.Id, "InProgress");
        await (await admin.PutAsJsonAsync($"/api/work-orders/{order.Id}", new { description = "Cambio de pastillas" })).AssertStatusAsync(HttpStatusCode.NoContent);
        await TestData.ChangeStatusAsync(admin, order.Id, "Closed");
        await (await admin.PutAsJsonAsync($"/api/work-orders/{order.Id}", new { description = "Otro" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Una orden cerrada no puede modificarse");
        await (await admin.PutAsJsonAsync($"/api/work-orders/{order.Id}/status", new { status = "Open" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Transición de estado inválida");
        await (await admin.PutAsJsonAsync($"/api/work-orders/{order.Id}/status", new { status = "Unknown" })).AssertProblemAsync(HttpStatusCode.BadRequest);

        var closed = await (await admin.GetAsync($"/api/work-orders?vehicleId={order.VehicleId}&status=Closed")).ReadAsync<PageResponse<WorkOrderResponse>>(HttpStatusCode.OK);
        Assert.Equal(("Cambio de pastillas", WorkOrderStatus.Closed), (Assert.Single(closed.Items).Description, closed.Items[0].Status));
    }

    [Fact]
    public async Task Dashboard_ReportsRealLowStockMovementsAndActiveOrders()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin, minimumStock: 1_000_000);
        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Entry", quantity = 1, reason = "Compra" })).AssertStatusAsync(HttpStatusCode.Created);
        var order = await TestData.CreateOrderAsync(admin);

        var dashboard = await (await (await api.ClientForAsync()).GetAsync("/api/dashboard")).ReadAsync<DashboardResponse>(HttpStatusCode.OK);
        Assert.True(dashboard.PartCount >= 1);
        Assert.True(dashboard.LowStockParts.Total >= 1);
        Assert.True(dashboard.OpenOrders.Total >= 1);
        Assert.True(dashboard.RecentMovements.Total >= 1);
        Assert.All(dashboard.LowStockParts.Items, item => Assert.True(item.IsLowStock));
        Assert.All(dashboard.OpenOrders.Items, item => Assert.Equal(WorkOrderStatus.Open, item.Status));
        Assert.True(order.Id > 0);
    }

    private static VehicleBodyModel VehicleBody(string plate) => new(plate, "INT-07", "Mercedes-Benz", "Actros", true);

    private sealed record VehicleBodyModel(string Plate, string InternalNumber, string Brand, string Model, bool IsEnabled);
}
