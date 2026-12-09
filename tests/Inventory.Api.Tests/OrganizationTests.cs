using System.Net;
using System.Net.Http.Json;
using Inventory.Entities;
using Inventory.Entities.Contracts;

namespace Inventory.Api.Tests;

public sealed class OrganizationTests(ApiFixture api)
{
    [Fact]
    public async Task Branches_IsolateCatalogAndFleetInTheApi()
    {
        var admin = await api.ClientForAsync("Administrator");
        var branch = await (await admin.PostAsJsonAsync("/api/companies/1/branches", new { name = ApiFixture.Unique("Sucursal"), address = "Ruta 7 km 30", isEnabled = true }))
            .ReadAsync<BranchResponse>(HttpStatusCode.Created);
        var initialPart = await TestData.CreatePartAsync(admin);
        var initialVehicle = await TestData.CreateVehicleAsync(admin);

        var keeperAccount = await api.CreateUserInBranchesAsync([branch.Id], "StoreKeeper");
        var keeper = await api.LoginAsync(keeperAccount.UserName);
        var mine = await (await keeper.GetAsync("/api/branches/mine")).ReadAsync<MyBranchesResponse>(HttpStatusCode.OK);
        Assert.Equal(branch.Id, mine.ActiveBranchId);
        Assert.Equal(branch.Id, Assert.Single(mine.Branches).Id);

        keeper.DefaultRequestHeaders.Add("X-Branch-Id", "1");
        await (await keeper.GetAsync($"/api/parts/{initialPart.Id}")).AssertProblemAsync(HttpStatusCode.NotFound, "Repuesto no encontrado");
        await (await keeper.GetAsync($"/api/vehicles/{initialVehicle.Id}")).AssertProblemAsync(HttpStatusCode.NotFound, "Vehículo no encontrado");
        var keeperParts = await (await keeper.GetAsync("/api/parts?pageSize=100")).ReadAsync<PageResponse<PartResponse>>(HttpStatusCode.OK);
        Assert.DoesNotContain(keeperParts.Items, part => part.Id == initialPart.Id);
        await (await keeper.PostAsJsonAsync($"/api/parts/{initialPart.Id}/movements", new { type = "Entry", quantity = 1, reason = "Compra" }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "Repuesto no encontrado");

        var branchPart = await TestData.CreatePartAsync(keeper);
        await (await admin.GetAsync($"/api/parts/{branchPart.Id}")).AssertStatusAsync(HttpStatusCode.NotFound);
        admin.DefaultRequestHeaders.Add("X-Branch-Id", branch.Id.ToString());
        await (await admin.GetAsync($"/api/parts/{branchPart.Id}")).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Branches_RejectReferencesAndChangesAcrossBranches()
    {
        var admin = await api.ClientForAsync("Administrator");
        var branch = await (await admin.PostAsJsonAsync("/api/companies/1/branches", new { name = ApiFixture.Unique("Sucursal"), address = "Ruta 40 km 3", isEnabled = true }))
            .ReadAsync<BranchResponse>(HttpStatusCode.Created);
        var part = await TestData.CreatePartAsync(admin);
        var entry = await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Entry", quantity = 5, reason = "Compra" }))
            .ReadAsync<MovementResponse>(HttpStatusCode.Created);
        var order = await TestData.CreateOrderAsync(admin);
        await TestData.ChangeStatusAsync(admin, order.Id, "InProgress");

        var account = await api.CreateUserInBranchesAsync([branch.Id], "StoreKeeper", "WorkshopChief");
        var other = await api.LoginAsync(account.UserName);
        other.DefaultRequestHeaders.Add("X-Branch-Id", "1");
        var ownPart = await TestData.CreatePartAsync(other);
        await (await other.PostAsJsonAsync($"/api/parts/{ownPart.Id}/movements", new { type = "Entry", quantity = 3, reason = "Compra" })).AssertStatusAsync(HttpStatusCode.Created);

        await (await other.PostAsJsonAsync($"/api/parts/{ownPart.Id}/movements", new { type = "Exit", quantity = 1, reason = "Uso", workOrderId = order.Id }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "La orden de trabajo no existe o está cerrada");
        await (await other.PostAsJsonAsync($"/api/movements/{entry.Id}/reversal", new { reason = "Error" }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "Movimiento no encontrado");
        await (await other.PostAsJsonAsync("/api/work-orders", new { vehicleId = order.VehicleId, description = "Cambio de frenos" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "El vehículo no existe o está deshabilitado");
        await (await other.PutAsJsonAsync($"/api/vehicles/{order.VehicleId}", new { plate = ApiFixture.Unique("zz"), internalNumber = "9", brand = "Iveco", model = "Daily", isEnabled = true }))
            .AssertStatusAsync(HttpStatusCode.NotFound);
        await (await other.PutAsJsonAsync($"/api/work-orders/{order.Id}", new { description = "Otra" })).AssertStatusAsync(HttpStatusCode.NotFound);
        await (await other.PutAsJsonAsync($"/api/work-orders/{order.Id}/status", new { status = "Closed" })).AssertStatusAsync(HttpStatusCode.NotFound);
        await (await other.GetAsync($"/api/work-orders/{order.Id}")).AssertStatusAsync(HttpStatusCode.NotFound);
        await (await other.DeleteAsync($"/api/parts/{part.Id}")).AssertStatusAsync(HttpStatusCode.NotFound);
        var foreignHistory = await (await other.GetAsync($"/api/movements?partId={part.Id}")).ReadAsync<PageResponse<MovementResponse>>(HttpStatusCode.OK);
        Assert.Empty(foreignHistory.Items);
        var dashboard = await (await other.GetAsync("/api/dashboard")).ReadAsync<DashboardResponse>(HttpStatusCode.OK);
        Assert.DoesNotContain(dashboard.RecentMovements.Items, movement => movement.PartId == part.Id);

        var stock = await (await admin.GetAsync($"/api/parts/{part.Id}")).ReadAsync<PartResponse>(HttpStatusCode.OK);
        Assert.Equal(5, stock.Stock);
        var unchanged = await (await admin.GetAsync($"/api/work-orders/{order.Id}")).ReadAsync<WorkOrderResponse>(HttpStatusCode.OK);
        Assert.Equal(WorkOrderStatus.InProgress, unchanged.Status);
    }

    [Fact]
    public async Task Roles_FollowTheAccessMatrix()
    {
        var admin = await api.ClientForAsync("Administrator");
        var part = await TestData.CreatePartAsync(admin);
        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Entry", quantity = 5, reason = "Compra" })).AssertStatusAsync(HttpStatusCode.Created);
        var order = await TestData.CreateOrderAsync(admin);

        var mechanic = await api.ClientForAsync("Mechanic");
        await (await mechanic.PutAsJsonAsync($"/api/work-orders/{order.Id}/status", new { status = "InProgress" })).AssertStatusAsync(HttpStatusCode.NoContent);
        await (await mechanic.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Exit", quantity = 1, reason = "Uso", workOrderId = order.Id })).AssertStatusAsync(HttpStatusCode.Created);
        await (await mechanic.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Entry", quantity = 1, reason = "Compra" })).AssertStatusAsync(HttpStatusCode.Forbidden);
        var started = await (await admin.GetAsync($"/api/work-orders/{order.Id}")).ReadAsync<WorkOrderResponse>(HttpStatusCode.OK);
        Assert.NotNull(started.StartedAt);
        var othersOrder = await TestData.CreateOrderAsync(admin);
        await TestData.ChangeStatusAsync(admin, othersOrder.Id, "InProgress");
        await (await mechanic.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Exit", quantity = 1, reason = "Uso", workOrderId = othersOrder.Id }))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "Solo puede registrar salidas en órdenes que usted inició");
        var chiefExit = await api.ClientForAsync("WorkshopChief");
        await (await chiefExit.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Exit", quantity = 1, reason = "Uso", workOrderId = othersOrder.Id })).AssertStatusAsync(HttpStatusCode.Created);
        await (await mechanic.PutAsJsonAsync($"/api/work-orders/{order.Id}/status", new { status = "Closed" })).AssertStatusAsync(HttpStatusCode.NoContent);
        await (await mechanic.PostAsJsonAsync("/api/vehicles", new { plate = ApiFixture.Unique("mx"), internalNumber = "1", brand = "Iveco", model = "Daily", isEnabled = true })).AssertStatusAsync(HttpStatusCode.Forbidden);

        var chief = await api.ClientForAsync("WorkshopChief");
        await (await chief.PostAsJsonAsync("/api/vehicles", new { plate = ApiFixture.Unique("jt"), internalNumber = "2", brand = "Iveco", model = "Daily", isEnabled = true })).AssertStatusAsync(HttpStatusCode.Created);
        await (await chief.PostAsJsonAsync("/api/categories", new { name = ApiFixture.Unique("Cat") })).AssertStatusAsync(HttpStatusCode.Forbidden);

        var keeper = await api.ClientForAsync("StoreKeeper");
        await (await keeper.PostAsJsonAsync("/api/categories", new { name = ApiFixture.Unique("Cat") })).AssertStatusAsync(HttpStatusCode.Created);
        await (await keeper.PostAsJsonAsync("/api/vehicles", new { plate = ApiFixture.Unique("pk"), internalNumber = "3", brand = "Iveco", model = "Daily", isEnabled = true })).AssertStatusAsync(HttpStatusCode.Forbidden);

        var manager = await api.ClientForAsync("Manager");
        await (await manager.GetAsync("/api/audit")).AssertStatusAsync(HttpStatusCode.OK);
        await (await manager.GetAsync("/api/users")).AssertStatusAsync(HttpStatusCode.OK);
        await (await manager.PostAsJsonAsync("/api/roles", new { name = ApiFixture.Unique("Rol"), description = "x" })).AssertStatusAsync(HttpStatusCode.Forbidden);
        await (await (await api.ClientForAsync()).GetAsync("/api/audit")).AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task WorkOrders_RecordClosingAndAuditTrail()
    {
        var admin = await api.ClientForAsync("Administrator");
        var order = await TestData.CreateOrderAsync(admin);
        await TestData.ChangeStatusAsync(admin, order.Id, "InProgress");
        await TestData.ChangeStatusAsync(admin, order.Id, "Closed");

        var closed = await (await admin.GetAsync($"/api/work-orders/{order.Id}")).ReadAsync<WorkOrderResponse>(HttpStatusCode.OK);
        Assert.Equal(WorkOrderStatus.Closed, closed.Status);
        Assert.NotNull(closed.ClosedAt);
        Assert.Equal("Usuario de prueba", closed.ClosedByName);

        var trail = await (await admin.GetAsync($"/api/audit?entityType=WorkOrder&entityId={order.Id}")).ReadAsync<PageResponse<AuditEntryResponse>>(HttpStatusCode.OK);
        Assert.Equal(["WorkOrder.StatusChanged", "WorkOrder.StatusChanged", "WorkOrder.Created"], trail.Items.Select(entry => entry.Action));
        Assert.Equal("En curso a Cerrada", trail.Items[0].Summary);
        Assert.All(trail.Items, entry => Assert.Equal("Usuario de prueba", entry.UserName));
    }

    [Fact]
    public async Task Users_GetBranchesAndChangesAreAudited()
    {
        var admin = await api.ClientForAsync("Administrator");
        var userName = ApiFixture.Unique("local");
        var body = new { displayName = "Encargada", userName, email = $"{userName}@example.test", password = ApiFixture.Password, roles = new[] { "StoreKeeper" }, branchIds = new[] { 999_999 } };
        await (await admin.PostAsJsonAsync("/api/users", body)).AssertProblemAsync(HttpStatusCode.BadRequest, "Uno o más locales no existen");

        var created = await (await admin.PostAsJsonAsync("/api/users", body with { branchIds = new[] { 1 } })).ReadAsync<ManagedUserResponse>(HttpStatusCode.Created);
        Assert.Equal([1], created.BranchIds);
        var trail = await (await admin.GetAsync($"/api/audit?entityType=User&entityId={created.Id}")).ReadAsync<PageResponse<AuditEntryResponse>>(HttpStatusCode.OK);
        Assert.Contains("roles: StoreKeeper; locales: 1", Assert.Single(trail.Items).Summary);
    }

    [Fact]
    public async Task Clients_LinkVehiclesAndOrdersForThirdPartyServices()
    {
        var admin = await api.ClientForAsync("Administrator");
        var name = ApiFixture.Unique("Transportes");
        var client = await (await admin.PostAsJsonAsync("/api/clients", new { name, taxId = "30-12345678-9", contact = "Compras", isEnabled = true }))
            .ReadAsync<ClientResponse>(HttpStatusCode.Created);
        await (await admin.PostAsJsonAsync("/api/clients", new { name = name.ToUpperInvariant(), isEnabled = true }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Ya existe un cliente con ese nombre");

        var vehicle = await (await admin.PostAsJsonAsync("/api/vehicles", new { plate = ApiFixture.Unique("cl"), internalNumber = "EXT-1", brand = "Scania", model = "R450", isEnabled = true, clientId = client.Id }))
            .ReadAsync<VehicleResponse>(HttpStatusCode.Created);
        Assert.Equal(name, vehicle.ClientName);
        await (await admin.PostAsJsonAsync("/api/work-orders", new { vehicleId = vehicle.Id, description = "Service para cliente" })).AssertStatusAsync(HttpStatusCode.Created);

        var orders = await (await admin.GetAsync($"/api/work-orders?clientId={client.Id}")).ReadAsync<PageResponse<WorkOrderResponse>>(HttpStatusCode.OK);
        Assert.Equal(name, Assert.Single(orders.Items).ClientName);
        await (await (await api.ClientForAsync()).PostAsJsonAsync("/api/clients", new { name = ApiFixture.Unique("x"), isEnabled = true })).AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Managers_AdministerAccountsBelowTheirLevel()
    {
        var manager = await api.ClientForAsync("Manager");
        var userName = ApiFixture.Unique("pan");
        var body = new { displayName = "Pañolero", userName, email = $"{userName}@example.test", password = ApiFixture.Password, roles = new[] { "StoreKeeper" }, branchIds = new[] { 1 } };
        var created = await (await manager.PostAsJsonAsync("/api/users", body)).ReadAsync<ManagedUserResponse>(HttpStatusCode.Created);
        await (await manager.PutAsJsonAsync($"/api/users/{created.Id}/status", new { isEnabled = false })).AssertStatusAsync(HttpStatusCode.NoContent);

        var other = ApiFixture.Unique("ger");
        await (await manager.PostAsJsonAsync("/api/users", body with { userName = other, email = $"{other}@example.test", roles = new[] { "Manager" } }))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "Solo un administrador puede asignar los roles Administrador o Gerente");
        await (await manager.PutAsJsonAsync($"/api/users/{created.Id}", new { body.displayName, body.userName, body.email, roles = new[] { "Administrator" }, branchIds = new[] { 1 } }))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "Solo un administrador puede asignar los roles Administrador o Gerente");

        var adminAccount = await api.CreateUserAsync("Administrator");
        await (await manager.PutAsJsonAsync($"/api/users/{adminAccount.Id}/password", new { password = ApiFixture.Password + "x" }))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "Solo un administrador puede modificar cuentas de administradores o gerentes");
    }

    [Fact]
    public async Task CatalogAndFleetChanges_AreAudited()
    {
        var admin = await api.ClientForAsync("Administrator");
        var client = await (await admin.PostAsJsonAsync("/api/clients", new { name = ApiFixture.Unique("Logistica"), isEnabled = true })).ReadAsync<ClientResponse>(HttpStatusCode.Created);
        var vehicle = await TestData.CreateVehicleAsync(admin);
        await (await admin.PutAsJsonAsync($"/api/vehicles/{vehicle.Id}", new { plate = vehicle.Plate, internalNumber = vehicle.InternalNumber, brand = vehicle.Brand, model = vehicle.Model, isEnabled = true, clientId = client.Id }))
            .AssertStatusAsync(HttpStatusCode.NoContent);

        var trail = await (await admin.GetAsync($"/api/audit?entityType=Vehicle&entityId={vehicle.Id}")).ReadAsync<PageResponse<AuditEntryResponse>>(HttpStatusCode.OK);
        Assert.Equal(["Vehicle.Updated", "Vehicle.Created"], trail.Items.Select(entry => entry.Action));
        Assert.Contains(client.Name, trail.Items[0].Summary);

        var part = await TestData.CreatePartAsync(admin);
        await (await admin.DeleteAsync($"/api/parts/{part.Id}")).AssertStatusAsync(HttpStatusCode.NoContent);
        var partTrail = await (await admin.GetAsync($"/api/audit?entityType=Part&entityId={part.Id}")).ReadAsync<PageResponse<AuditEntryResponse>>(HttpStatusCode.OK);
        Assert.Equal(["Part.Deleted", "Part.Created"], partTrail.Items.Select(entry => entry.Action));
    }
}
