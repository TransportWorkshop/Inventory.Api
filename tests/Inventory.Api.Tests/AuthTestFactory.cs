using Inventory.Api.Auth;
using Inventory.Api.Users;
using Inventory.Api.Roles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Inventory.Api.Tests;

public sealed class AuthTestFactory : WebApplicationFactory<Program>
{
    public MemoryUserStore Users { get; } = new();
    public string Password { get; } = Guid.NewGuid().ToString("N");
    public User Account { get; }

    public AuthTestFactory()
    {
        Account = new User
        {
            Email = "admin@example.test",
            NormalizedEmail = User.NormalizeEmail("admin@example.test"),
            DisplayName = "Administrador de prueba",
            Roles = ["Administrator"]
        };
        Account.PasswordHash = new PasswordHasher<User>().HashPassword(Account, Password);
        Users.Accounts.Add(Account);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        TestConfiguration.ConfigureJwt(builder);
        builder.UseSetting("Mongo:ConnectionString", "mongodb://localhost:1/?directConnection=true");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserStore>();
            services.AddSingleton<IUserStore>(Users);
        });
    }
}

public sealed class MemoryUserStore : IUserStore
{
    public List<User> Accounts { get; } = [];
    public List<Role> Roles { get; } =
    [
        new Role { Name = "Administrator", NormalizedName = "ADMINISTRATOR", Description = "Administrador" },
        new Role { Name = "User", NormalizedName = "USER", Description = "Usuario" },
        new Role { Name = "Mechanic", NormalizedName = "MECHANIC", Description = "Mecánico" },
        new Role { Name = "Stockkeeper", NormalizedName = "STOCKKEEPER", Description = "Pañolero" }
    ];
    public bool IsUnavailable { get; set; }

    public Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        EnsureAvailable();
        return Task.CompletedTask;
    }

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        EnsureAvailable();
        return Task.FromResult(Accounts.SingleOrDefault(user => user.NormalizedEmail == normalizedEmail));
    }

    public Task<User?> FindByIdAsync(string id, CancellationToken cancellationToken)
    {
        EnsureAvailable();
        return Task.FromResult(Accounts.SingleOrDefault(user => user.Id == id));
    }

    public Task<User?> FindByUserNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        Task.FromResult(Accounts.SingleOrDefault(user => user.NormalizedUserName == normalizedUserName));

    public Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Role>>(Roles);
    public Task<Role?> FindRoleAsync(string id, CancellationToken cancellationToken) => Task.FromResult(Roles.SingleOrDefault(role => role.Id == id));
    public Task<bool> CreateRoleAsync(Role role, CancellationToken cancellationToken)
    {
        if (Roles.Any(existing => existing.NormalizedName == role.NormalizedName)) return Task.FromResult(false);
        Roles.Add(role);
        return Task.FromResult(true);
    }
    public Task<bool> UpdateRoleDescriptionAsync(string id, string description, CancellationToken cancellationToken)
    {
        var role = Roles.SingleOrDefault(item => item.Id == id);
        if (role is null) return Task.FromResult(false);
        role.Description = description;
        return Task.FromResult(true);
    }

    public Task<bool> CreateAsync(User user, CancellationToken cancellationToken)
    {
        if (Accounts.Any(existing => existing.NormalizedEmail == user.NormalizedEmail || (user.NormalizedUserName is not null && existing.NormalizedUserName == user.NormalizedUserName)))
        {
            return Task.FromResult(false);
        }

        Accounts.Add(user);
        return Task.FromResult(true);
    }

    public Task<(IReadOnlyList<User> Items, long Total)> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        EnsureAvailable();
        IReadOnlyList<User> items = Accounts.OrderBy(user => user.NormalizedEmail, StringComparer.Ordinal).ThenBy(user => user.Id, StringComparer.Ordinal)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        return Task.FromResult((items, (long)Accounts.Count));
    }

    public Task<UserChangeResult> UpdateDetailsAsync(string id, string email, string normalizedEmail, string displayName, string? userName, string? normalizedUserName, string[] roles, CancellationToken cancellationToken)
    {
        EnsureAvailable();
        var user = Accounts.SingleOrDefault(account => account.Id == id);
        if (user is null)
        {
            return Task.FromResult(UserChangeResult.NotFound);
        }
        if (user.Roles.Contains("Administrator") && !roles.Contains("Administrator")) return Task.FromResult(UserChangeResult.SelfRestricted);
        if (Accounts.Any(account => account.Id != id && (account.NormalizedEmail == normalizedEmail || (normalizedUserName is not null && account.NormalizedUserName == normalizedUserName))))
        {
            return Task.FromResult(UserChangeResult.DuplicateEmail);
        }
        user.UserName = userName;
        user.NormalizedUserName = normalizedUserName;
        user.Email = email;
        user.NormalizedEmail = normalizedEmail;
        user.DisplayName = displayName;
        user.Roles = roles;
        return Task.FromResult(UserChangeResult.Success);
    }

    public Task<UserChangeResult> SetEnabledAsync(string id, bool enabled, CancellationToken cancellationToken)
    {
        EnsureAvailable();
        var user = Accounts.SingleOrDefault(account => account.Id == id);
        if (user is null)
        {
            return Task.FromResult(UserChangeResult.NotFound);
        }
        if (!enabled && user.Roles.Contains("Administrator")) return Task.FromResult(UserChangeResult.SelfRestricted);
        user.IsEnabled = enabled;
        return Task.FromResult(UserChangeResult.Success);
    }

    public Task<UserChangeResult> SetPasswordHashAsync(string id, string hash, CancellationToken cancellationToken)
    {
        EnsureAvailable();
        var user = Accounts.SingleOrDefault(account => account.Id == id);
        if (user is null)
        {
            return Task.FromResult(UserChangeResult.NotFound);
        }
        user.PasswordHash = hash;
        return Task.FromResult(UserChangeResult.Success);
    }

    public Task UpdatePasswordHashAsync(string id, string previousHash, string passwordHash, CancellationToken cancellationToken)
    {
        var user = Accounts.Single(user => user.Id == id && user.PasswordHash == previousHash);
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    private void EnsureAvailable()
    {
        if (IsUnavailable)
        {
            throw new TimeoutException("Almacenamiento de prueba no disponible");
        }
    }
}
