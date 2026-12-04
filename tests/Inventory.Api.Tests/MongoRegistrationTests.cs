using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Inventory.Api.Auth;
using Inventory.Api.Roles;
using Inventory.Api.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Inventory.Api.Tests;

public sealed class MongoRegistrationTests
{
    [Fact]
    public async Task LegacyUsersAndRegisteredUsersSurviveRepeatedInitializationAndAdminProtection()
    {
        var connectionString = Environment.GetEnvironmentVariable("INVENTORY_TEST_MONGO");
        Assert.SkipWhen(string.IsNullOrEmpty(connectionString), "INVENTORY_TEST_MONGO no configurada");
        using var mongo = new MongoClient(connectionString);
        var databaseName = $"InventoryRegistration_{Guid.NewGuid():N}";
        var database = mongo.GetDatabase(databaseName);
        var cancellationToken = TestContext.Current.CancellationToken;
        var password = Guid.NewGuid().ToString("N");
        var legacyHash = new Microsoft.AspNetCore.Identity.PasswordHasher<User>().HashPassword(new User(), password);
        var legacy = new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() },
            { "email", "legacy@example.test" },
            { "normalizedEmail", "LEGACY@EXAMPLE.TEST" },
            { "displayName", "Administrador anterior" },
            { "passwordHash", legacyHash },
            { "isEnabled", true },
            { "roles", new BsonArray { "Administrator" } },
            { "legacyField", "preservar" }
        };
        var collection = database.GetCollection<BsonDocument>("users");
        await collection.InsertOneAsync(legacy, cancellationToken: cancellationToken);
        var legacyWorker = legacy.DeepClone().AsBsonDocument;
        legacyWorker["_id"] = ObjectId.GenerateNewId();
        legacyWorker["email"] = "legacy.worker@example.test";
        legacyWorker["normalizedEmail"] = "LEGACY.WORKER@EXAMPLE.TEST";
        legacyWorker["roles"] = new BsonArray { "User", "UnregisteredLegacy" };
        await collection.InsertOneAsync(legacyWorker, cancellationToken: cancellationToken);
        WebApplicationFactory<Program> CreateFactory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestConfiguration.ConfigureJwt(builder);
            builder.UseSetting("Mongo:ConnectionString", connectionString);
            builder.UseSetting("Mongo:DatabaseName", databaseName);
        });
        try
        {
            await using var first = CreateFactory();
            using var client = first.CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ready", cancellationToken)).StatusCode);
            var registration = new { displayName = "Trabajador", userName = "worker", email = "worker@example.test", password };
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/auth/register", registration, cancellationToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/auth/register", new { displayName = "Otro", userName = "WORKER", email = "other@example.test", password }, cancellationToken)).StatusCode);
            var legacyWorkerLogin = await client.PostAsJsonAsync("/api/auth/login", new { email = "legacy.worker@example.test", password }, cancellationToken);
            var legacyWorkerResponse = await legacyWorkerLogin.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
            Assert.NotNull(legacyWorkerResponse);
            Assert.Equal(["User"], legacyWorkerResponse.User.Roles);
            var legacyLogin = await client.PostAsJsonAsync("/api/auth/login", new { email = "legacy@example.test", password }, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, legacyLogin.StatusCode);
            var login = await legacyLogin.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
            Assert.NotNull(login);
            Assert.Null(login.User.UserName);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
            var roles = await client.GetFromJsonAsync<RoleResponse[]>("/api/roles", cancellationToken);
            Assert.NotNull(roles);
            Assert.Contains(roles, role => role.Name == "Administrator");
            var basicRole = Assert.Single(roles, role => role.Name == "User");
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/roles/{basicRole.Id}", new { description = "Descripción conservada" }, cancellationToken)).StatusCode);
            var otherAdmin = await client.PostAsJsonAsync("/api/users", new
            {
                details = new { displayName = "Otro administrador", userName = "admin2", email = "admin2@example.test", roles = new[] { "Administrator" } }, password
            }, cancellationToken);
            Assert.Equal(HttpStatusCode.Created, otherAdmin.StatusCode);
            var admin = await otherAdmin.Content.ReadFromJsonAsync<ManagedUserResponse>(cancellationToken);
            Assert.NotNull(admin);
            var disables = await Task.WhenAll(
                client.PutAsJsonAsync($"/api/users/{admin.Id}/status", new { isEnabled = false }, cancellationToken),
                client.PutAsJsonAsync($"/api/users/{login.User.Id}/status", new { isEnabled = false }, cancellationToken));
            Assert.All(disables, response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
            var demote = await client.PutAsJsonAsync($"/api/users/{admin.Id}", new { displayName = "Otro", userName = "admin2", email = "admin2@example.test", roles = new[] { "User" } }, cancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
            var raw = await collection.Find(new BsonDocument("_id", legacy["_id"])).SingleAsync(cancellationToken);
            Assert.Equal("preservar", raw["legacyField"].AsString);
            Assert.False(raw.Contains("userName"));
            var rawWorker = await collection.Find(new BsonDocument("_id", legacyWorker["_id"])).SingleAsync(cancellationToken);
            Assert.Contains("UnregisteredLegacy", rawWorker["roles"].AsBsonArray.Select(value => value.AsString));
            await using var second = CreateFactory();
            using var restarted = second.CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await restarted.GetAsync("/api/ready", cancellationToken)).StatusCode);
            Assert.Equal(4, await collection.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken));
            Assert.Equal(2, await database.GetCollection<Role>("roles").CountDocumentsAsync(FilterDefinition<Role>.Empty, cancellationToken: cancellationToken));
            var persistedRole = await database.GetCollection<Role>("roles").Find(role => role.Id == basicRole.Id).SingleAsync(cancellationToken);
            Assert.Equal("Descripción conservada", persistedRole.Description);
            var userLogin = await restarted.PostAsJsonAsync("/api/auth/login", new { identifier = "WORKER", password }, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, userLogin.StatusCode);
        }
        finally
        {
            await mongo.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }
}
