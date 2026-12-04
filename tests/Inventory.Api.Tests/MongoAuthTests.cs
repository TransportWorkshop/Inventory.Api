using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Inventory.Api.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Inventory.Api.Tests;

public sealed class MongoAuthTests
{
    [Fact]
    public async Task Authentication_PersistsHashEnforcesUniqueEmailAndChecksCurrentUserState()
    {
        var connectionString = Environment.GetEnvironmentVariable("INVENTORY_TEST_MONGO");
        Assert.SkipWhen(string.IsNullOrEmpty(connectionString), "INVENTORY_TEST_MONGO no configurada");
        var databaseName = $"TransportWorkshopAuthTests_{Guid.NewGuid():N}";
        var password = Guid.NewGuid().ToString("N");
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestConfiguration.ConfigureJwt(builder);
            builder.UseSetting("Mongo:ConnectionString", connectionString);
            builder.UseSetting("Mongo:DatabaseName", databaseName);
            builder.UseSetting("BootstrapAdmin:Email", "admin@example.test");
            builder.UseSetting("BootstrapAdmin:UserName", "admin");
            builder.UseSetting("BootstrapAdmin:Password", password);
            builder.UseSetting("BootstrapAdmin:DisplayName", "Administrador de prueba");
        });
        using var client = factory.CreateClient();
        var database = factory.Services.GetRequiredService<IMongoDatabase>();
        var mongoClient = factory.Services.GetRequiredService<IMongoClient>();

        try
        {
            using var scope = factory.Services.CreateScope();
            var initializer = scope.ServiceProvider.GetRequiredService<AdminInitializer>();
            Assert.Equal(AdminInitializationResult.Created, await initializer.InitializeAsync(cancellationToken));
            Assert.Equal(AdminInitializationResult.ExistingEmail, await initializer.InitializeAsync(cancellationToken));
            var users = database.GetCollection<User>("users");
            var stored = await users.Find(user => user.NormalizedEmail == "ADMIN@EXAMPLE.TEST").SingleAsync(cancellationToken);
            Assert.NotEqual(password, stored.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success,
                new PasswordHasher<User>().VerifyHashedPassword(stored, stored.PasswordHash, password));
            var indexDocuments = await (await users.Indexes.ListAsync(cancellationToken)).ToListAsync(cancellationToken);
            var index = Assert.Single(indexDocuments, document => document["name"] == "unique_normalized_email");
            Assert.True(index["unique"].AsBoolean);
            Assert.Equal(1, index["key"]["normalizedEmail"].AsInt32);
            var duplicate = new User
            {
                Email = "ADMIN@example.test",
                NormalizedEmail = User.NormalizeEmail("ADMIN@example.test"),
                PasswordHash = stored.PasswordHash
            };
            Assert.False(await factory.Services.GetRequiredService<IUserStore>().CreateAsync(duplicate, cancellationToken));
            await Assert.ThrowsAsync<MongoWriteException>(() => users.InsertOneAsync(duplicate, cancellationToken: cancellationToken));
            Assert.Equal(1, await users.CountDocumentsAsync(FilterDefinition<User>.Empty, cancellationToken: cancellationToken));

            var login = await client.PostAsJsonAsync("/api/auth/login",
                new { email = "ADMIN@EXAMPLE.TEST", password }, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var body = await login.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
            Assert.NotNull(body);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.AccessToken);
            var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", cancellationToken);
            Assert.NotNull(me);
            Assert.Equal(stored.Id, me.Id);
            Assert.Equal(["Administrator"], me.Roles);
            Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/auth/admin-check", cancellationToken)).StatusCode);

            await users.UpdateOneAsync(user => user.Id == stored.Id, Builders<User>.Update.Set(user => user.Roles, []), cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/auth/admin-check", cancellationToken)).StatusCode);
            await users.UpdateOneAsync(user => user.Id == stored.Id, Builders<User>.Update.Set(user => user.IsEnabled, false), cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me", cancellationToken)).StatusCode);
            client.DefaultRequestHeaders.Authorization = null;
            var disabledLogin = await client.PostAsJsonAsync("/api/auth/login", new { email = stored.Email, password }, cancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, disabledLogin.StatusCode);
        }
        finally
        {
            await mongoClient.DropDatabaseAsync(databaseName, CancellationToken.None);
        }
    }
}
