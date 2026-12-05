using System.Net;
using System.Text.Json;

namespace Inventory.Api.Tests;

public sealed class PlatformTests(ApiFixture api)
{
    [Fact]
    public async Task HealthAndReadiness_ReportAppliedMigrations()
    {
        var client = api.Factory.CreateClient();
        await (await client.GetAsync("/api/health")).AssertStatusAsync(HttpStatusCode.OK);
        Assert.Contains("ready", await client.GetStringAsync("/api/ready"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Readiness_WhenDatabaseIsMissing_ReturnsProblemWithoutDetails()
    {
        await using var factory = new InventoryApiFactory(
            "Server=(localdb)\\MSSQLLocalDB;Database=InventoryTests_inexistente_" + Guid.NewGuid().ToString("N") + ";Trusted_Connection=True;Connect Timeout=3");
        var problem = await (await factory.CreateClient().GetAsync("/api/ready")).AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "Base de datos no disponible");
        Assert.DoesNotContain("localdb", problem.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OpenApi_DescribesBearerSchemeOnProtectedOperationsOnly()
    {
        var document = JsonDocument.Parse(await api.Factory.CreateClient().GetStringAsync("/openapi/v1.json")).RootElement;
        Assert.Equal("bearer", document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString());
        var paths = document.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/parts").GetProperty("get").TryGetProperty("security", out _));
        Assert.True(paths.GetProperty("/api/parts/{id}").GetProperty("delete").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/health").GetProperty("get").TryGetProperty("security", out _));
        await (await api.Factory.CreateClient().GetAsync("/swagger/index.html")).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnknownRoute_ReturnsSpanishProblem()
    {
        await (await api.Factory.CreateClient().GetAsync("/api/no-existe")).AssertProblemAsync(HttpStatusCode.NotFound, "Recurso no encontrado");
    }
}
