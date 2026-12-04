using Inventory.Api.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Inventory.Api.Tests;

public sealed class AdminInitializerTests
{
    [Fact]
    public async Task Initialize_CreatesHashedAdminAndNeverReplacesExistingUser()
    {
        var users = new MemoryUserStore();
        var hasher = new PasswordHasher<User>();
        var password = Guid.NewGuid().ToString("N");
        var initializer = new AdminInitializer(users, hasher, Options.Create(new BootstrapAdminOptions
        {
            Email = "Admin@Example.test",
            Password = password,
            DisplayName = "Administrador académico",
            UserName = "admin"
        }));

        Assert.Equal(AdminInitializationResult.Created, await initializer.InitializeAsync(TestContext.Current.CancellationToken));
        var user = Assert.Single(users.Accounts);
        var originalHash = user.PasswordHash;
        Assert.Equal("ADMIN@EXAMPLE.TEST", user.NormalizedEmail);
        Assert.NotEqual(password, originalHash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, originalHash, password));
        Assert.Equal(["Administrator"], user.Roles);
        Assert.True(user.IsEnabled);
        user.IsEnabled = false;
        user.Roles = [];

        Assert.Equal(AdminInitializationResult.ExistingEmail, await initializer.InitializeAsync(TestContext.Current.CancellationToken));
        var conflicting = new AdminInitializer(users, hasher, Options.Create(new BootstrapAdminOptions
        {
            Email = "another@example.test",
            Password = password,
            DisplayName = "Otro",
            UserName = "ADMIN"
        }));
        Assert.Equal(AdminInitializationResult.DuplicateUserName, await conflicting.InitializeAsync(TestContext.Current.CancellationToken));
        Assert.Single(users.Accounts);
        Assert.Equal(originalHash, user.PasswordHash);
        Assert.False(user.IsEnabled);
        Assert.Empty(user.Roles);
    }

    [Theory]
    [InlineData("Jwt:Key", "")]
    [InlineData("Jwt:Key", "too-short")]
    [InlineData("Jwt:Issuer", "")]
    [InlineData("Jwt:Audience", "")]
    [InlineData("Jwt:DurationMinutes", "0")]
    [InlineData("Jwt:DurationMinutes", "121")]
    public async Task Startup_RejectsInvalidJwtConfiguration(string key, string value)
    {
        await using var baseFactory = new AuthTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }
}
