using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Inventory.Api.Auth;
using Inventory.Api.Roles;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Tests;

public sealed class RegistrationAndRolesTests
{
    [Fact]
    public async Task Register_AssignsOnlyBasicRole_AndSupportsBothIdentifiers()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        var password = Guid.NewGuid().ToString("N");
        var request = new { displayName = "Persona", userName = "New.User", email = "person@example.test", password };
        var response = await client.PostAsJsonAsync("/api/auth/register", request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<UserResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(user);
        Assert.Equal("New.User", user.UserName);
        Assert.Equal(["User"], user.Roles);
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
        var stored = factory.Users.Accounts.Single(item => item.Id == user.Id);
        Assert.NotEqual(password, stored.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(stored, stored.PasswordHash, password));
        foreach (var identifier in new[] { "PERSON@example.test", "new.user" })
        {
            var login = await client.PostAsJsonAsync("/api/auth/login", new { identifier, password }, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var body = await login.Content.ReadFromJsonAsync<LoginResponse>(TestContext.Current.CancellationToken);
            Assert.NotNull(body);
            Assert.Equal(user.Id, body.User.Id);
            var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(body.AccessToken);
            Assert.DoesNotContain(jwt.Claims, claim => claim.Type is "email" or "name" or "role" or "userName");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/roles", TestContext.Current.CancellationToken)).StatusCode);
        }
        var duplicateName = await client.PostAsJsonAsync("/api/auth/register", new { displayName = "Otra", userName = "NEW.USER", email = "other@example.test", password }, TestContext.Current.CancellationToken);
        var duplicateEmail = await client.PostAsJsonAsync("/api/auth/register", new { displayName = "Otra", userName = "other", email = "PERSON@example.test", password }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, duplicateName.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicateEmail.StatusCode);
        var attemptedAdmin = await client.PostAsJsonAsync("/api/auth/register", new { displayName = "Otra", userName = "attacker", email = "attacker@example.test", password, roles = new[] { "Administrator" } }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, attemptedAdmin.StatusCode);
        Assert.DoesNotContain(factory.Users.Accounts, item => item.UserName == "attacker");
        stored.IsEnabled = false;
        var disabled = await client.PostAsJsonAsync("/api/auth/login", new { identifier = "new.user", password }, TestContext.Current.CancellationToken);
        var problem = await disabled.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, disabled.StatusCode);
        Assert.Equal("Credenciales incorrectas", problem?.Title);
    }

    [Fact]
    public async Task Roles_AreManagedByAdminAndUnknownAssignmentsAreRejected()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/roles", TestContext.Current.CancellationToken)).StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = factory.Account.Email, password = factory.Password }, TestContext.Current.CancellationToken);
        var token = await login.Content.ReadFromJsonAsync<LoginResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        var created = await client.PostAsJsonAsync("/api/roles", new { name = "Auditor", description = "Auditoría" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var role = await created.Content.ReadFromJsonAsync<RoleResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(role);
        var duplicate = await client.PostAsJsonAsync("/api/roles", new { name = "auditor", description = "Otro" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var updated = await client.PutAsJsonAsync($"/api/roles/{role.Id}", new { description = "Descripción nueva" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        var fetched = await client.GetFromJsonAsync<RoleResponse>($"/api/roles/{role.Id}", TestContext.Current.CancellationToken);
        Assert.Equal("Descripción nueva", fetched?.Description);
        var invalid = await client.PostAsJsonAsync("/api/users", new
        {
            details = new { displayName = "Persona", userName = "person", email = "person@example.test", roles = new[] { "Unknown" } },
            password = Guid.NewGuid().ToString("N")
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var openApi = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));
        var operation = openApi.RootElement.GetProperty("paths").GetProperty("/api/roles").GetProperty("post");
        Assert.Contains("Administrator", operation.GetProperty("description").GetString());
        Assert.Equal(0, operation.GetProperty("security")[0].GetProperty("Bearer").GetArrayLength());
    }
}
