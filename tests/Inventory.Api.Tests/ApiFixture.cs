using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Inventory.Entities.Contracts;
using Inventory.Services;
using Inventory.Services.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(Inventory.Api.Tests.ApiFixture))]

namespace Inventory.Api.Tests;

public sealed class ApiFixture : IAsyncLifetime
{
    public const string Password = "Contraseña-de-prueba-segura";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public TestDatabase Database { get; } = new();
    public InventoryApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await Database.InitializeAsync();
        Factory = new InventoryApiFactory(Database.ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    public static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..12]}";

    public Task<ManagedUserResponse> CreateUserAsync(params string[] roles) => CreateUserInBranchesAsync([1], roles);

    public async Task<ManagedUserResponse> CreateUserInBranchesAsync(int[] branchIds, params string[] roles)
    {
        var userName = Unique("user");
        await using var scope = Factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IUserService>().CreateAsync(new CreateUserRequest
        {
            DisplayName = "Usuario de prueba",
            UserName = userName,
            Email = $"{userName}@example.test",
            Password = Password,
            Roles = roles.Length == 0 ? ["User"] : roles,
            BranchIds = branchIds
        }, CancellationToken.None);
        Assert.True(result.Succeeded, result.Error);
        return result.Value!;
    }

    public async Task<HttpClient> ClientForAsync(params string[] roles)
    {
        var user = await CreateUserAsync(roles);
        return await LoginAsync(user.UserName);
    }

    public async Task<HttpClient> LoginAsync(string identifier, string password = Password)
    {
        var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { identifier, password });
        response.EnsureSuccessStatusCode();
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }
}

public sealed class InventoryApiFactory(string connectionString, int authenticationPermitLimit = 10_000) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Inventory", connectionString);
        builder.UseSetting("Jwt:Key", "clave-de-pruebas-de-al-menos-treinta-y-dos-bytes");
        builder.UseSetting("RateLimiting:AuthenticationPermitLimit", authenticationPermitLimit.ToString());
        builder.UseSetting("AccountEmail:FrontendUrl", "http://localhost:3000");
        builder.UseSetting("Email:From", "panol@example.test");
        builder.UseSetting("Email:Host", "smtp.invalid");
        builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(Outbox));
    }

    public TestOutbox Outbox { get; } = new();
}

public sealed class TestOutbox : IEmailSender
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<EmailMessage> messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public EmailMessage LastTo(string address) => messages.Last(message => string.Equals(message.To, address, StringComparison.OrdinalIgnoreCase));
}
