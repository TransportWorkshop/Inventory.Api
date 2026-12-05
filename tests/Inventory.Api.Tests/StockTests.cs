using System.Net;
using System.Net.Http.Json;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Tests;

public sealed class StockTests(ApiFixture api)
{
    [Fact]
    public async Task Movements_UpdateStockAndHistoryTogether()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var order = await TestData.CreateOrderAsync(admin);
        await TestData.ChangeStatusAsync(admin, order.Id, "InProgress");

        var entry = await MoveAsync(admin, part.Id, new { type = "Entry", quantity = 10, reason = "Compra" }, HttpStatusCode.Created);
        var exit = await MoveAsync(admin, part.Id, new { type = "Exit", quantity = 4, reason = "Cambio de filtro", workOrderId = order.Id }, HttpStatusCode.Created);
        var adjustment = await MoveAsync(admin, part.Id, new { type = "Adjustment", quantity = -1, reason = "Conteo físico" }, HttpStatusCode.Created);

        Assert.Equal((10, 10), (entry.Quantity, entry.StockAfter));
        Assert.Equal((-4, 6), (exit.Quantity, exit.StockAfter));
        Assert.Equal(order.Id, exit.WorkOrderId);
        Assert.Equal((-1, 5), (adjustment.Quantity, adjustment.StockAfter));
        Assert.Equal(5, (await (await admin.GetAsync($"/api/parts/{part.Id}")).ReadAsync<PartResponse>(HttpStatusCode.OK)).Stock);

        var history = await (await admin.GetAsync($"/api/movements?partId={part.Id}")).ReadAsync<PageResponse<MovementResponse>>(HttpStatusCode.OK);
        Assert.Equal([adjustment.Id, exit.Id, entry.Id], history.Items.Select(item => item.Id));
        var byOrder = await (await admin.GetAsync($"/api/movements?workOrderId={order.Id}&type=Exit")).ReadAsync<PageResponse<MovementResponse>>(HttpStatusCode.OK);
        Assert.Equal(exit.Id, Assert.Single(byOrder.Items).Id);
    }

    [Theory]
    [InlineData("Entry", 0, null, "La cantidad debe ser mayor que cero")]
    [InlineData("Exit", 1, null, "Las salidas requieren una orden de trabajo")]
    [InlineData("Entry", 1, 1, "Solo las salidas se vinculan a una orden de trabajo")]
    [InlineData("Adjustment", 0, null, "El ajuste debe tener una cantidad distinta de cero")]
    [InlineData("Reversal", 1, null, "Las reversiones se registran desde el movimiento original")]
    public async Task Movements_RejectInvalidCombinations(string type, int quantity, int? workOrderId, string title)
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type, quantity, reason = "Prueba", workOrderId }))
            .AssertProblemAsync(HttpStatusCode.BadRequest, title);
    }

    [Fact]
    public async Task Movements_RejectInsufficientStockClosedOrdersAndUnknownParts()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var order = await TestData.CreateOrderAsync(admin);
        await MoveAsync(admin, part.Id, new { type = "Entry", quantity = 2, reason = "Compra" }, HttpStatusCode.Created);

        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Exit", quantity = 3, reason = "Uso", workOrderId = order.Id }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Stock insuficiente para registrar el movimiento");
        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Adjustment", quantity = -3, reason = "Conteo" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Stock insuficiente para registrar el movimiento");

        await TestData.ChangeStatusAsync(admin, order.Id, "InProgress");
        await TestData.ChangeStatusAsync(admin, order.Id, "Closed");
        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Exit", quantity = 1, reason = "Uso", workOrderId = order.Id }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "La orden de trabajo no existe o está cerrada");
        await (await admin.PostAsJsonAsync("/api/parts/999999/movements", new { type = "Entry", quantity = 1, reason = "Compra" }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "Repuesto no encontrado");

        await using var db = api.Database.CreateContext();
        Assert.Equal(2, await db.Parts.Where(item => item.Id == part.Id).Select(item => item.Stock).SingleAsync());
        Assert.Equal(1, await db.StockMovements.CountAsync(item => item.PartId == part.Id));
        Assert.Equal(0, await db.WorkOrders.Where(item => item.Id == order.Id).Select(item => item.MovementCount).SingleAsync());
    }

    [Fact]
    public async Task Reversal_RestoresStockOnceAndCannotBeReversed()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var entry = await MoveAsync(admin, part.Id, new { type = "Entry", quantity = 5, reason = "Compra" }, HttpStatusCode.Created);

        var reversal = await (await admin.PostAsJsonAsync($"/api/movements/{entry.Id}/reversal", new { reason = "Carga duplicada" }))
            .ReadAsync<MovementResponse>(HttpStatusCode.Created);
        Assert.Equal((MovementType.Reversal, -5, 0, entry.Id), (reversal.Type, reversal.Quantity, reversal.StockAfter, reversal.ReversesId));

        await (await admin.PostAsJsonAsync($"/api/movements/{entry.Id}/reversal", new { reason = "Otra vez" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "El movimiento ya fue revertido");
        await (await admin.PostAsJsonAsync($"/api/movements/{reversal.Id}/reversal", new { reason = "Deshacer" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Una reversión no puede revertirse");
        await (await admin.PostAsJsonAsync("/api/movements/999999/reversal", new { reason = "x" }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "Movimiento no encontrado");

        var history = await (await admin.GetAsync($"/api/movements?partId={part.Id}")).ReadAsync<PageResponse<MovementResponse>>(HttpStatusCode.OK);
        Assert.True(history.Items.Single(item => item.Id == entry.Id).IsReversed);
    }

    [Fact]
    public async Task Reversal_RejectsWhenStockWasAlreadyConsumed()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var entry = await MoveAsync(admin, part.Id, new { type = "Entry", quantity = 5, reason = "Compra" }, HttpStatusCode.Created);
        await MoveAsync(admin, part.Id, new { type = "Adjustment", quantity = -4, reason = "Conteo" }, HttpStatusCode.Created);

        await (await admin.PostAsJsonAsync($"/api/movements/{entry.Id}/reversal", new { reason = "Error" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Stock insuficiente para revertir el movimiento");
    }

    [Fact]
    public async Task ConcurrentExits_NeverOversellStock()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var order = await TestData.CreateOrderAsync(admin);
        await MoveAsync(admin, part.Id, new { type = "Entry", quantity = 10, reason = "Compra" }, HttpStatusCode.Created);

        var responses = await Task.WhenAll(Enumerable.Range(0, 25).Select(_ =>
            admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Exit", quantity = 1, reason = "Uso", workOrderId = order.Id })));

        Assert.Equal(10, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(15, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        await using var db = api.Database.CreateContext();
        Assert.Equal(0, await db.Parts.Where(item => item.Id == part.Id).Select(item => item.Stock).SingleAsync());
        Assert.Equal(10, await db.StockMovements.CountAsync(item => item.PartId == part.Id && item.Type == MovementType.Exit));
        Assert.Equal(10, await db.WorkOrders.Where(item => item.Id == order.Id).Select(item => item.MovementCount).SingleAsync());
    }

    [Fact]
    public async Task ConcurrentReversals_ApplyOnlyOnce()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var entry = await MoveAsync(admin, part.Id, new { type = "Entry", quantity = 8, reason = "Compra" }, HttpStatusCode.Created);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            admin.PostAsJsonAsync($"/api/movements/{entry.Id}/reversal", new { reason = "Duplicado" })));

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        await using var db = api.Database.CreateContext();
        Assert.Equal(0, await db.Parts.Where(item => item.Id == part.Id).Select(item => item.Stock).SingleAsync());
    }

    [Fact]
    public async Task BasicUsers_CanReadHistoryButNotMoveStock()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        var basic = await api.ClientForAsync();
        await (await basic.GetAsync($"/api/movements?partId={part.Id}")).AssertStatusAsync(HttpStatusCode.OK);
        await (await basic.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Entry", quantity = 1, reason = "x" })).AssertStatusAsync(HttpStatusCode.Forbidden);
        await (await basic.PostAsJsonAsync("/api/movements/1/reversal", new { reason = "x" })).AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private static async Task<MovementResponse> MoveAsync(HttpClient client, int partId, object body, HttpStatusCode expected) =>
        await (await client.PostAsJsonAsync($"/api/parts/{partId}/movements", body)).ReadAsync<MovementResponse>(expected);
}
