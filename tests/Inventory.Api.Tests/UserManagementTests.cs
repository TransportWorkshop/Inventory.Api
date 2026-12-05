using System.Net;
using System.Net.Http.Json;
using Inventory.Entities.Contracts;
using Inventory.Services.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Inventory.Api.Tests;

public sealed class UserManagementTests(ApiFixture api)
{
    [Fact]
    public async Task Admin_CreatesListsUpdatesAndControlsUsers()
    {
        var admin = await api.ClientForAsync("Administrator");
        var userName = ApiFixture.Unique("gestion");

        var created = await (await admin.PostAsJsonAsync("/api/users", new
        {
            displayName = "Mecánico Uno",
            userName,
            email = $"{userName}@example.test",
            password = ApiFixture.Password,
            roles = new[] { "user" }
        })).ReadAsync<ManagedUserResponse>(HttpStatusCode.Created);
        Assert.Equal(["User"], created.Roles);
        Assert.True(created.IsEnabled);

        await (await admin.PostAsJsonAsync("/api/users", new
        {
            displayName = "Duplicado",
            userName = userName.ToUpperInvariant(),
            email = "otro@example.test",
            password = ApiFixture.Password,
            roles = new[] { "User" }
        })).AssertProblemAsync(HttpStatusCode.Conflict, "El correo o nombre de usuario ya existe");

        await (await admin.PostAsJsonAsync("/api/users", new
        {
            displayName = "Rol inválido",
            userName = ApiFixture.Unique("rol"),
            email = $"{ApiFixture.Unique("rol")}@example.test",
            password = ApiFixture.Password,
            roles = new[] { "Inexistente" }
        })).AssertProblemAsync(HttpStatusCode.BadRequest, "Uno o más roles no existen");

        await (await admin.PutAsJsonAsync($"/api/users/{created.Id}", new
        {
            displayName = "Mecánico Editado",
            userName,
            email = $"editado-{userName}@example.test",
            roles = new[] { "User", "Administrator" }
        })).AssertStatusAsync(HttpStatusCode.NoContent);

        var fetched = await (await admin.GetAsync($"/api/users/{created.Id}")).ReadAsync<ManagedUserResponse>(HttpStatusCode.OK);
        Assert.Equal("Mecánico Editado", fetched.DisplayName);
        Assert.Equal(["Administrator", "User"], fetched.Roles);

        var page = await (await admin.GetAsync("/api/users?page=1&pageSize=100")).ReadAsync<PageResponse<ManagedUserResponse>>(HttpStatusCode.OK);
        Assert.True(page.Total >= 2);
        await (await admin.GetAsync($"/api/users/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "Usuario no encontrado");
        await (await admin.GetAsync("/api/users?pageSize=500")).AssertProblemAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Admin_CannotLockThemselvesOutOrLeaveNoEnabledAdministrator()
    {
        var adminAccount = await api.CreateUserAsync("Administrator");
        var admin = await api.LoginAsync(adminAccount.UserName);

        await (await admin.PutAsJsonAsync($"/api/users/{adminAccount.Id}/status", new { isEnabled = false }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "No puede deshabilitar su propia cuenta");
        await (await admin.PutAsJsonAsync($"/api/users/{adminAccount.Id}", new
        {
            displayName = adminAccount.DisplayName,
            userName = adminAccount.UserName,
            email = adminAccount.Email,
            roles = new[] { "User" }
        })).AssertProblemAsync(HttpStatusCode.Conflict, "No puede quitarse a sí mismo el rol de administrador");
        await (await admin.PutAsJsonAsync($"/api/users/{adminAccount.Id}/status", new { })).AssertProblemAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LastEnabledAdministrator_IsProtectedInIsolatedDatabase()
    {
        await using var database = new TestDatabase();
        await database.InitializeAsync();
        await using var factory = new InventoryApiFactory(database.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserService>();
        var first = (await users.CreateAsync(Account("primero", "Administrator"), CancellationToken.None)).Value!;
        var second = (await users.CreateAsync(Account("segundo", "Administrator"), CancellationToken.None)).Value!;

        Assert.True((await users.SetEnabledAsync(second.Id, first.Id, false, CancellationToken.None)).Succeeded);
        var result = await users.UpdateAsync(first.Id, second.Id, Account("primero", "User"), CancellationToken.None);
        Assert.Equal("Debe quedar al menos un administrador habilitado", result.Error);
    }

    [Fact]
    public async Task AdminInitializer_CreatesFirstAdministratorOnceAndNeverModifiesAccounts()
    {
        await using var database = new TestDatabase();
        await database.InitializeAsync();
        await using var factory = new InventoryApiFactory(database.ConnectionString);
        var options = new BootstrapAdminOptions { DisplayName = "Administración", UserName = "admin", Email = "admin@example.test", Password = ApiFixture.Password };

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<AdminInitializer>();
            Assert.Equal(AdminInitializationResult.Created, await initializer.InitializeAsync(options, CancellationToken.None));
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<AdminInitializer>();
            var changed = new BootstrapAdminOptions { DisplayName = "Otro", UserName = "admin", Email = "admin@example.test", Password = "Otra-contraseña-segura" };
            Assert.Equal(AdminInitializationResult.AdministratorExists, await initializer.InitializeAsync(changed, CancellationToken.None));
        }

        await using var db = database.CreateContext();
        var stored = await db.Users.SingleAsync();
        Assert.Equal("Administración", stored.DisplayName);
        Assert.NotEqual(ApiFixture.Password, stored.PasswordHash);
        Assert.StartsWith("AQAAAA", stored.PasswordHash);
    }

    [Fact]
    public async Task Roles_AreManagedByAdministratorsOnly()
    {
        var admin = await api.ClientForAsync("Administrator");
        var name = ApiFixture.Unique("Panol").Replace("-", "_");
        var role = await (await admin.PostAsJsonAsync("/api/roles", new { name, description = "Pañol" })).ReadAsync<RoleResponse>(HttpStatusCode.Created);
        await (await admin.PostAsJsonAsync("/api/roles", new { name = name.ToUpperInvariant(), description = "Duplicado" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Ya existe un rol con ese nombre");
        await (await admin.PutAsJsonAsync($"/api/roles/{role.Id}", new { description = "Pañol central" })).AssertStatusAsync(HttpStatusCode.NoContent);
        var roles = await (await admin.GetAsync("/api/roles")).ReadAsync<RoleResponse[]>(HttpStatusCode.OK);
        Assert.Contains(roles, item => item.Name == name && item.Description == "Pañol central");

        var basic = await api.ClientForAsync();
        await (await basic.GetAsync("/api/roles")).AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private static CreateUserRequest Account(string userName, string role) => new()
    {
        DisplayName = userName,
        UserName = userName,
        Email = $"{userName}@example.test",
        Password = ApiFixture.Password,
        Roles = [role]
    };
}
