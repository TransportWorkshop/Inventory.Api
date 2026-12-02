using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Inventory.Api.Tests;

public sealed class HealthEndpointsTests
{
    private static WebApplicationFactory<Program> CreateFactory(string connectionString) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("Mongo:ConnectionString", connectionString));

    [Fact]
    public async Task Health_ReturnsOk()
    {
        await using var factory = CreateFactory("mongodb://localhost:1/?directConnection=true");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ready_WhenDatabaseUnavailable_ReturnsProblemDetails()
    {
        await using var factory = CreateFactory("mongodb://localhost:1/?directConnection=true");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/ready", TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Base de datos no disponible", problem?.Title);
    }

    [Fact]
    public async Task Ready_WhenDatabaseAvailable_ReturnsOk()
    {
        var connectionString = Environment.GetEnvironmentVariable("INVENTORY_TEST_MONGO");
        Assert.SkipWhen(string.IsNullOrEmpty(connectionString), "INVENTORY_TEST_MONGO no configurada");

        await using var factory = CreateFactory(connectionString!);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/ready", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/swagger/index.html")]
    public async Task ApiDocumentation_IsAvailable(string path)
    {
        await using var factory = CreateFactory("mongodb://localhost:1/?directConnection=true");
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnknownRoute_ReturnsProblemDetails()
    {
        await using var factory = CreateFactory("mongodb://localhost:1/?directConnection=true");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/missing", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
