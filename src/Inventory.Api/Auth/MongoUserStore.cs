using Inventory.Api.Users;
using Inventory.Api.Roles;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Inventory.Api.Auth;

public sealed class MongoUserStore(IMongoDatabase database) : IUserStore
{
    private readonly IMongoCollection<User> _users = database.GetCollection<User>("users");
    private readonly IMongoCollection<Role> _roles = database.GetCollection<Role>("roles");
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private volatile bool _initialized;

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        await _initializationLock.WaitAsync(cancellationToken);
        try
        {
            if (!_initialized)
            {
                await _users.Indexes.CreateOneAsync(new CreateIndexModel<User>(
                    Builders<User>.IndexKeys.Ascending(user => user.NormalizedEmail),
                    new CreateIndexOptions { Unique = true, Name = "unique_normalized_email" }), cancellationToken: cancellationToken);
                await _users.Indexes.CreateOneAsync(new CreateIndexModel<User>(
                    Builders<User>.IndexKeys.Ascending(user => user.NormalizedUserName),
                    new CreateIndexOptions<User> { Unique = true, Name = "unique_normalized_username", PartialFilterExpression = new BsonDocument("normalizedUserName", new BsonDocument("$type", "string")) }), cancellationToken: cancellationToken);
                await _roles.Indexes.CreateOneAsync(new CreateIndexModel<Role>(
                    Builders<Role>.IndexKeys.Ascending(role => role.NormalizedName),
                    new CreateIndexOptions { Unique = true, Name = "unique_normalized_role_name" }), cancellationToken: cancellationToken);
                foreach (var role in new[]
                {
                    new Role { Name = "Administrator", NormalizedName = "ADMINISTRATOR", Description = "Administrador" },
                    new Role { Name = "User", NormalizedName = "USER", Description = "Usuario básico" }
                })
                {
                    try
                    {
                        await _roles.UpdateOneAsync(item => item.NormalizedName == role.NormalizedName,
                            Builders<Role>.Update.SetOnInsert(item => item.Name, role.Name).SetOnInsert(item => item.NormalizedName, role.NormalizedName).SetOnInsert(item => item.Description, role.Description),
                            new UpdateOptions { IsUpsert = true }, cancellationToken);
                    }
                    catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
                    {
                        var existing = await _roles.Find(item => item.NormalizedName == role.NormalizedName).AnyAsync(cancellationToken);
                        if (!existing) throw;
                    }
                    var existingRole = await _roles.Find(item => item.NormalizedName == role.NormalizedName).SingleAsync(cancellationToken);
                    if (existingRole.Name != role.Name)
                    {
                        throw new MongoConfigurationException("Los roles básicos existentes tienen nombres incompatibles.");
                    }
                }
                _initialized = true;
            }
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public async Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _users.Find(user => user.NormalizedEmail == normalizedEmail).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<User?> FindByUserNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _users.Find(user => user.NormalizedUserName == normalizedUserName).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<User?> FindByIdAsync(string id, CancellationToken cancellationToken) =>
        await _users.Find(user => user.Id == id).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _roles.Find(FilterDefinition<Role>.Empty).SortBy(role => role.NormalizedName).ToListAsync(cancellationToken);
    }

    public async Task<Role?> FindRoleAsync(string id, CancellationToken cancellationToken) =>
        await _roles.Find(role => role.Id == id).SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> CreateRoleAsync(Role role, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        try
        {
            await _roles.InsertOneAsync(role, cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<bool> UpdateRoleDescriptionAsync(string id, string description, CancellationToken cancellationToken) =>
        (await _roles.UpdateOneAsync(role => role.Id == id, Builders<Role>.Update.Set(role => role.Description, description), cancellationToken: cancellationToken)).MatchedCount > 0;

    public async Task<bool> CreateAsync(User user, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        try
        {
            await _users.InsertOneAsync(user, cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<(IReadOnlyList<User> Items, long Total)> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        var total = await _users.CountDocumentsAsync(FilterDefinition<User>.Empty, cancellationToken: cancellationToken);
        var items = await _users.Find(FilterDefinition<User>.Empty).SortBy(user => user.NormalizedEmail).ThenBy(user => user.Id)
            .Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<UserChangeResult> UpdateDetailsAsync(string id, string email, string normalizedEmail, string displayName, string? userName, string? normalizedUserName, string[] roles, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        var update = Builders<User>.Update.Set(user => user.Email, email).Set(user => user.NormalizedEmail, normalizedEmail)
            .Set(user => user.DisplayName, displayName).Set(user => user.UserName, userName).Set(user => user.NormalizedUserName, normalizedUserName).Set(user => user.Roles, roles);
        var filter = Builders<User>.Filter.Eq(user => user.Id, id);
        if (!roles.Contains("Administrator", StringComparer.Ordinal))
        {
            filter &= Builders<User>.Filter.Not(Builders<User>.Filter.AnyEq(user => user.Roles, "Administrator"));
        }
        try
        {
            var result = await _users.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
            if (result.MatchedCount > 0) return UserChangeResult.Success;
            return await FindByIdAsync(id, cancellationToken) is null ? UserChangeResult.NotFound : UserChangeResult.SelfRestricted;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return UserChangeResult.DuplicateEmail;
        }
    }

    public async Task<UserChangeResult> SetEnabledAsync(string id, bool enabled, CancellationToken cancellationToken)
    {
        var filter = Builders<User>.Filter.Eq(user => user.Id, id);
        if (!enabled)
        {
            filter &= Builders<User>.Filter.Not(Builders<User>.Filter.AnyEq(user => user.Roles, "Administrator"));
        }
        var result = await _users.UpdateOneAsync(filter, Builders<User>.Update.Set(user => user.IsEnabled, enabled), cancellationToken: cancellationToken);
        if (result.MatchedCount > 0) return UserChangeResult.Success;
        return await FindByIdAsync(id, cancellationToken) is null ? UserChangeResult.NotFound : UserChangeResult.SelfRestricted;
    }

    public async Task<UserChangeResult> SetPasswordHashAsync(string id, string hash, CancellationToken cancellationToken)
    {
        var result = await _users.UpdateOneAsync(user => user.Id == id, Builders<User>.Update.Set(user => user.PasswordHash, hash), cancellationToken: cancellationToken);
        return result.MatchedCount == 0 ? UserChangeResult.NotFound : UserChangeResult.Success;
    }

    public Task UpdatePasswordHashAsync(string id, string previousHash, string passwordHash, CancellationToken cancellationToken) =>
        _users.UpdateOneAsync(user => user.Id == id && user.PasswordHash == previousHash,
            Builders<User>.Update.Set(user => user.PasswordHash, passwordHash), cancellationToken: cancellationToken);
}
