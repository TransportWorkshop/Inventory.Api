using System.Net;
using System.Net.Http.Json;
using Inventory.Entities.Contracts;

namespace Inventory.Api.Tests;

public static class TestData
{
    public static async Task<CategoryResponse> CreateCategoryAsync(HttpClient admin) =>
        await (await admin.PostAsJsonAsync("/api/categories", new { name = ApiFixture.Unique("Categoría") })).ReadAsync<CategoryResponse>(HttpStatusCode.Created);

    public static async Task<PartResponse> CreatePartAsync(HttpClient admin, int minimumStock = 2)
    {
        var category = await CreateCategoryAsync(admin);
        return await (await admin.PostAsJsonAsync("/api/parts", new { code = ApiFixture.Unique("REP"), name = "Filtro de aceite", description = "Para motores diésel", categoryId = category.Id, unit = "unidad", location = "Estante A-1", minimumStock, isEnabled = true }))
            .ReadAsync<PartResponse>(HttpStatusCode.Created);
    }

    public static async Task<VehicleResponse> CreateVehicleAsync(HttpClient admin) =>
        await (await admin.PostAsJsonAsync("/api/vehicles", new { plate = ApiFixture.Unique("ab"), internalNumber = "INT-07", brand = "Mercedes-Benz", model = "Actros", isEnabled = true })).ReadAsync<VehicleResponse>(HttpStatusCode.Created);

    public static async Task<WorkOrderResponse> CreateOrderAsync(HttpClient admin)
    {
        var vehicle = await CreateVehicleAsync(admin);
        return await (await admin.PostAsJsonAsync("/api/work-orders", new { vehicleId = vehicle.Id, description = "Service de 20.000 km" }))
            .ReadAsync<WorkOrderResponse>(HttpStatusCode.Created);
    }

    public static async Task ChangeStatusAsync(HttpClient admin, int orderId, string status) =>
        await (await admin.PutAsJsonAsync($"/api/work-orders/{orderId}/status", new { status })).AssertStatusAsync(HttpStatusCode.NoContent);
}
