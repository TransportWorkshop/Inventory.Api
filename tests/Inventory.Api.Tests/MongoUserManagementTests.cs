using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Inventory.Api.Auth;
using Inventory.Api.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Inventory.Api.Tests;

public sealed class MongoUserManagementTests
{
    [Fact]
    public async Task Restart_PreservesUsersAndIndexesAndSupportsRealUserManagement()
    {
        var connectionString = Environment.GetEnvironmentVariable("INVENTORY_TEST_MONGO");
        Assert.SkipWhen(string.IsNullOrEmpty(connectionString), "INVENTORY_TEST_MONGO no configurada");
        var databaseName = $"InventoryUsersTest_{Guid.NewGuid():N}";
        var password = Guid.NewGuid().ToString("N");
        var workerPassword = Guid.NewGuid().ToString("N");
        var cancellationToken = TestContext.Current.CancellationToken;
        var mongoClient = new MongoClient(connectionString);
        var database = mongoClient.GetDatabase(databaseName);
        WebApplicationFactory<Program> CreateFactory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestConfiguration.ConfigureJwt(builder);
            builder.UseSetting("Mongo:ConnectionString", connectionString);
            builder.UseSetting("Mongo:DatabaseName", databaseName);
            builder.UseSetting("BootstrapAdmin:Email", "admin@example.test");
            builder.UseSetting("BootstrapAdmin:UserName", "admin");
            builder.UseSetting("BootstrapAdmin:Password", password);
            builder.UseSetting("BootstrapAdmin:DisplayName", "Administrador de prueba");
        });

        try
        {
            string userId;
            string hash;
            await using (var first = CreateFactory())
            {
                using var client = first.CreateClient();
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ready", cancellationToken)).StatusCode);
                using var scope = first.Services.CreateScope();
                var initializer = scope.ServiceProvider.GetRequiredService<AdminInitializer>();
                Assert.Equal(AdminInitializationResult.Created, await initializer.InitializeAsync(cancellationToken));
                Assert.Equal(AdminInitializationResult.ExistingEmail, await initializer.InitializeAsync(cancellationToken));
                var token = await LoginAsync(client, "admin@example.test", password, cancellationToken);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/roles", new { name = "Mechanic", description = "Mecánico" }, cancellationToken)).StatusCode);
                Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/roles", new { name = "Stockkeeper", description = "Pañolero" }, cancellationToken)).StatusCode);
                var create = await client.PostAsJsonAsync("/api/users", new
                {
                    details = new { email = "worker@example.test", userName = "worker", displayName = "Trabajador", roles = new[] { "Mechanic" } },
                    password = workerPassword
                }, cancellationToken);
                Assert.Equal(HttpStatusCode.Created, create.StatusCode);
                var user = await create.Content.ReadFromJsonAsync<ManagedUserResponse>(cancellationToken);
                Assert.NotNull(user);
                userId = user.Id;
                var update = await client.PutAsJsonAsync($"/api/users/{userId}", new
                {
                    email = "worker2@example.test",
                    userName = "worker",
                    displayName = "Actualizado",
                    roles = new[] { "Stockkeeper" }
                }, cancellationToken);
                Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
                var duplicate = await client.PutAsJsonAsync($"/api/users/{userId}", new
                {
                    email = "ADMIN@example.test",
                    userName = "worker",
                    displayName = "Otro",
                    roles = new[] { "Mechanic" }
                }, cancellationToken);
                Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
                var stored = await database.GetCollection<User>("users").Find(user => user.Id == userId).SingleAsync(cancellationToken);
                hash = stored.PasswordHash;
            }

            await using (var second = CreateFactory())
            {
                using var client = second.CreateClient();
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ready", cancellationToken)).StatusCode);
                using var scope = second.Services.CreateScope();
                Assert.Equal(AdminInitializationResult.ExistingEmail, await scope.ServiceProvider.GetRequiredService<AdminInitializer>().InitializeAsync(cancellationToken));
                var token = await LoginAsync(client, "admin@example.test", password, cancellationToken);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var page = await client.GetFromJsonAsync<UserPageResponse>("/api/users?page=1&pageSize=10", cancellationToken);
                Assert.NotNull(page);
                Assert.Equal(2, page.Total);
                var user = Assert.Single(page.Items, item => item.Id == userId);
                Assert.Equal("worker2@example.test", user.Email);
                Assert.Equal("Actualizado", user.DisplayName);
                Assert.Equal(["Stockkeeper"], user.Roles);
                var stored = await database.GetCollection<User>("users").Find(item => item.Id == userId).SingleAsync(cancellationToken);
                Assert.Equal(hash, stored.PasswordHash);
                var indexes = await (await database.GetCollection<User>("users").Indexes.ListAsync(cancellationToken)).ToListAsync(cancellationToken);
                Assert.Single(indexes, index => index["name"] == "unique_normalized_email");
                var status = await client.PutAsJsonAsync($"/api/users/{userId}/status", new { isEnabled = false }, cancellationToken);
                Assert.Equal(HttpStatusCode.NoContent, status.StatusCode);
                var changePassword = await client.PutAsJsonAsync($"/api/users/{userId}/password", new { password = Guid.NewGuid().ToString("N") }, cancellationToken);
                Assert.Equal(HttpStatusCode.NoContent, changePassword.StatusCode);
                stored = await database.GetCollection<User>("users").Find(item => item.Id == userId).SingleAsync(cancellationToken);
                Assert.False(stored.IsEnabled);
                Assert.NotEqual(hash, stored.PasswordHash);
            }
        }
        finally
        {
            await mongoClient.DropDatabaseAsync(databaseName, CancellationToken.None);
            mongoClient.Dispose();
        }
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password, CancellationToken cancellationToken)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
        Assert.NotNull(login);
        return login.AccessToken;
    }
}
