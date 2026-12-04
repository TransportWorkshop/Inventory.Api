using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Inventory.Api.Tests;

public sealed class MongoDatabaseTests : IAsyncDisposable
{
    private const string DatabaseName = "TransportWorkshopTests";

    private readonly string _connectionString;
    private readonly WebApplicationFactory<Program> _factory;

    public MongoDatabaseTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("INVENTORY_TEST_MONGO");
        Assert.SkipWhen(string.IsNullOrEmpty(connectionString), "INVENTORY_TEST_MONGO no configurada");

        _connectionString = connectionString!;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestConfiguration.ConfigureJwt(builder);
            builder.UseSetting("Mongo:ConnectionString", _connectionString);
            builder.UseSetting("Mongo:DatabaseName", DatabaseName);
        });
    }

    [Fact]
    public async Task Ready_WhenReplicaSetAvailable_ReturnsReplicaSetName()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/ready", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<ReadyResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(DatabaseName, body?.Database);
        Assert.False(string.IsNullOrEmpty(body?.ReplicaSet));
    }

    [Fact]
    public async Task Transaction_PersistsCommittedWritesAndDiscardsAbortedWrites()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var mongoClient = _factory.Services.GetRequiredService<IMongoClient>();
        var database = _factory.Services.GetRequiredService<IMongoDatabase>();
        var collectionName = $"transactions_{Guid.NewGuid():N}";
        await database.CreateCollectionAsync(collectionName, cancellationToken: cancellationToken);
        var collection = database.GetCollection<BsonDocument>(collectionName);

        try
        {
            using (var session = await mongoClient.StartSessionAsync(cancellationToken: cancellationToken))
            {
                session.StartTransaction();
                await collection.InsertOneAsync(session, new BsonDocument("state", "committed"), cancellationToken: cancellationToken);
                await session.CommitTransactionAsync(cancellationToken);

                session.StartTransaction();
                await collection.InsertOneAsync(session, new BsonDocument("state", "aborted"), cancellationToken: cancellationToken);
                await session.AbortTransactionAsync(cancellationToken);
            }

            using var independentClient = new MongoClient(_connectionString);
            var stored = await independentClient
                .GetDatabase(DatabaseName)
                .GetCollection<BsonDocument>(collectionName)
                .Find(FilterDefinition<BsonDocument>.Empty)
                .ToListAsync(cancellationToken);

            Assert.Equal(["committed"], stored.Select(document => document["state"].AsString));
        }
        finally
        {
            await database.DropCollectionAsync(collectionName, cancellationToken);
        }
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private sealed record ReadyResponse(string Status, string Database, string ReplicaSet);
}
