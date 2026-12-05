using System.Net;
using System.Net.Http.Json;
using Inventory.Entities.Contracts;

namespace Inventory.Api.Tests;

public sealed class CatalogTests(ApiFixture api)
{
    [Fact]
    public async Task Categories_EnforcePermissionsUniquenessAndStatus()
    {
        var admin = await api.ClientForAsync("Administrator");
        var basic = await api.ClientForAsync();
        var name = ApiFixture.Unique("Frenos");

        var category = await (await admin.PostAsJsonAsync("/api/categories", new { name })).ReadAsync<CategoryResponse>(HttpStatusCode.Created);
        await (await admin.PostAsJsonAsync("/api/categories", new { name = name.ToUpperInvariant() }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Ya existe una categoría con ese nombre");
        await (await basic.PostAsJsonAsync("/api/categories", new { name = ApiFixture.Unique("x") })).AssertStatusAsync(HttpStatusCode.Forbidden);

        await (await admin.PutAsJsonAsync($"/api/categories/{category.Id}/status", new { isEnabled = false })).AssertStatusAsync(HttpStatusCode.NoContent);
        var page = await (await basic.GetAsync($"/api/categories?search={name}&isEnabled=false")).ReadAsync<PageResponse<CategoryResponse>>(HttpStatusCode.OK);
        Assert.Equal(category.Id, Assert.Single(page.Items).Id);
        await (await admin.PutAsJsonAsync("/api/categories/999999", new { name = "x" })).AssertProblemAsync(HttpStatusCode.NotFound, "Categoría no encontrada");
    }

    [Fact]
    public async Task Parts_SupportFullCrudWithValidationAndUniqueCode()
    {
        var admin = await api.ClientForAsync("Administrator");
        var category = await TestData.CreateCategoryAsync(admin);
        var code = ApiFixture.Unique("FIL");

        var created = await (await admin.PostAsJsonAsync("/api/parts", PartBody(code, category.Id))).ReadAsync<PartResponse>(HttpStatusCode.Created);
        Assert.Equal(code, created.Code);
        Assert.Equal(0, created.Stock);
        Assert.Equal(category.Name, created.CategoryName);
        Assert.True(created.IsLowStock);

        await (await admin.PostAsJsonAsync("/api/parts", PartBody(code.ToLowerInvariant(), category.Id)))
            .AssertProblemAsync(HttpStatusCode.Conflict, "El código del repuesto ya existe");

        var invalid = await (await admin.PostAsJsonAsync("/api/parts", new { code = "", name = "", categoryId = 0, unit = "", location = "", minimumStock = -1 }))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "Datos de entrada inválidos");
        foreach (var field in new[] { "code", "name", "categoryId", "unit", "location", "minimumStock", "isEnabled" })
        {
            Assert.True(invalid.GetProperty("errors").TryGetProperty(field, out _), field);
        }

        var update = PartBody(code, category.Id) with { Name = "Filtro editado", MinimumStock = 0 };
        await (await admin.PutAsJsonAsync($"/api/parts/{created.Id}", new { update.Code, update.Name, update.CategoryId, update.Unit, update.Location, update.MinimumStock, update.IsEnabled, stock = 500 }))
            .AssertStatusAsync(HttpStatusCode.NoContent);
        var fetched = await (await admin.GetAsync($"/api/parts/{created.Id}")).ReadAsync<PartResponse>(HttpStatusCode.OK);
        Assert.Equal("Filtro editado", fetched.Name);
        Assert.Equal(0, fetched.Stock);

        var search = await (await admin.GetAsync($"/api/parts?search={code[4..]}")).ReadAsync<PageResponse<PartResponse>>(HttpStatusCode.OK);
        Assert.Contains(search.Items, part => part.Id == created.Id);

        await (await admin.DeleteAsync($"/api/parts/{created.Id}")).AssertStatusAsync(HttpStatusCode.NoContent);
        await (await admin.GetAsync($"/api/parts/{created.Id}")).AssertProblemAsync(HttpStatusCode.NotFound, "Repuesto no encontrado");
    }

    [Fact]
    public async Task Parts_RejectDisabledCategoriesAndProtectHistory()
    {
        var admin = await api.ClientForAsync("Administrator");
        var category = await TestData.CreateCategoryAsync(admin);
        await (await admin.PutAsJsonAsync($"/api/categories/{category.Id}/status", new { isEnabled = false })).AssertStatusAsync(HttpStatusCode.NoContent);
        await (await admin.PostAsJsonAsync("/api/parts", PartBody(ApiFixture.Unique("P"), category.Id)))
            .AssertProblemAsync(HttpStatusCode.Conflict, "La categoría no existe o está deshabilitada");

        var part = await TestData.CreatePartAsync(admin);
        await (await admin.PostAsJsonAsync($"/api/parts/{part.Id}/movements", new { type = "Entry", quantity = 3, reason = "Compra" })).AssertStatusAsync(HttpStatusCode.Created);
        await (await admin.DeleteAsync($"/api/parts/{part.Id}"))
            .AssertProblemAsync(HttpStatusCode.Conflict, "El repuesto tiene movimientos registrados; deshabilítelo en lugar de eliminarlo");

        var basic = await api.ClientForAsync();
        await (await basic.GetAsync($"/api/parts/{part.Id}")).AssertStatusAsync(HttpStatusCode.OK);
        await (await basic.PutAsJsonAsync($"/api/parts/{part.Id}", PartBody(part.Code, part.CategoryId))).AssertStatusAsync(HttpStatusCode.Forbidden);
        await (await basic.DeleteAsync($"/api/parts/{part.Id}")).AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private static PartBodyModel PartBody(string code, int categoryId) =>
        new(code, "Filtro de aceite", "Para motores diésel", categoryId, "unidad", "Estante A-1", 5, true);

    private sealed record PartBodyModel(string Code, string Name, string Description, int CategoryId, string Unit, string Location, int MinimumStock, bool IsEnabled);
}
