using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Inventory.Api.Auth;
using Inventory.Api.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Tests;

public sealed class UserEndpointsTests
{
    [Fact]
    public async Task Admin_CreatesListsUpdatesAndControlsUserWithoutExposingPassword()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, factory.Account.Email, factory.Password);
        var password = Guid.NewGuid().ToString("N");
        var newPassword = Guid.NewGuid().ToString("N");
        var create = await client.PostAsJsonAsync("/api/users", new
        {
            details = new { email = "worker@example.test", userName = "worker", displayName = "Trabajador", roles = new[] { "Mechanic" } },
            password
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<ManagedUserResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(created);
        Assert.True(created.IsEnabled);
        Assert.Equal(["Mechanic"], created.Roles);
        Assert.NotNull(create.Headers.Location);
        var payload = await create.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("password", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(password, payload);
        var stored = factory.Users.Accounts.Single(user => user.Id == created.Id);
        Assert.NotEqual(password, stored.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(stored, stored.PasswordHash, password));

        var duplicate = await client.PostAsJsonAsync("/api/users", new
        {
            details = new { email = "WORKER@example.test", userName = "other", displayName = "Otro", roles = new[] { "Mechanic" } },
            password
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("application/problem+json", duplicate.Content.Headers.ContentType?.MediaType);

        var firstPage = await client.GetFromJsonAsync<UserPageResponse>("/api/users?page=1&pageSize=1", TestContext.Current.CancellationToken);
        var secondPage = await client.GetFromJsonAsync<UserPageResponse>("/api/users?page=2&pageSize=1", TestContext.Current.CancellationToken);
        Assert.NotNull(firstPage);
        Assert.NotNull(secondPage);
        Assert.Equal(2, firstPage.Total);
        Assert.Equal(factory.Account.Id, Assert.Single(firstPage.Items).Id);
        Assert.Equal(created.Id, Assert.Single(secondPage.Items).Id);
        var fetched = await client.GetFromJsonAsync<ManagedUserResponse>($"/api/users/{created.Id}", TestContext.Current.CancellationToken);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(created.Email, fetched.Email);
        Assert.Equal(created.Roles, fetched.Roles);

        var update = await client.PutAsJsonAsync($"/api/users/{created.Id}", new
        {
            email = "new@example.test",
            userName = "worker",
            displayName = "Nombre nuevo",
            roles = new[] { "Mechanic", "Stockkeeper" }
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal("NEW@EXAMPLE.TEST", stored.NormalizedEmail);
        Assert.Equal(["Mechanic", "Stockkeeper"], stored.Roles);
        var duplicateUpdate = await client.PutAsJsonAsync($"/api/users/{created.Id}", new
        {
            email = factory.Account.Email.ToUpperInvariant(),
            userName = "worker",
            displayName = "Nombre",
            roles = new[] { "Mechanic" }
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, duplicateUpdate.StatusCode);
        Assert.Equal("new@example.test", stored.Email);

        using var worker = factory.CreateClient();
        await AuthenticateAsync(worker, "new@example.test", password);
        var forbidden = await worker.GetAsync("/api/users", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var changePassword = await client.PutAsJsonAsync($"/api/users/{created.Id}/password", new { password = newPassword }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, changePassword.StatusCode);
        Assert.NotEqual(newPassword, stored.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<User>().VerifyHashedPassword(stored, stored.PasswordHash, newPassword));
        using var freshClient = factory.CreateClient();
        var oldLogin = await LoginAsync(freshClient, "new@example.test", password);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        var newLogin = await LoginAsync(freshClient, "new@example.test", newPassword);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await worker.GetAsync("/api/auth/me", TestContext.Current.CancellationToken)).StatusCode);

        var disabled = await client.PutAsJsonAsync($"/api/users/{created.Id}/status", new { isEnabled = false }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await worker.GetAsync("/api/auth/me", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(freshClient, "new@example.test", newPassword)).StatusCode);
        var enabled = await client.PutAsJsonAsync($"/api/users/{created.Id}/status", new { isEnabled = true }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await worker.GetAsync("/api/auth/me", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task UserManagement_RejectsUnauthenticatedInvalidAndSelfLockoutRequests()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users", TestContext.Current.CancellationToken)).StatusCode);
        await AuthenticateAsync(client, factory.Account.Email, factory.Password);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/users?page=0&pageSize=101", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/users/not-an-id", TestContext.Current.CancellationToken)).StatusCode);
        var invalid = await client.PostAsJsonAsync("/api/users", new
        {
            details = new { email = "invalid", displayName = "", roles = new[] { "Bad role" } },
            password = "short"
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        var missingStatus = await client.PutAsJsonAsync($"/api/users/{factory.Account.Id}/status", new { }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, missingStatus.StatusCode);
        var disableSelf = await client.PutAsJsonAsync($"/api/users/{factory.Account.Id.ToUpperInvariant()}/status", new { isEnabled = false }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, disableSelf.StatusCode);
        var demoteSelf = await client.PutAsJsonAsync($"/api/users/{factory.Account.Id.ToUpperInvariant()}", new
        {
            email = factory.Account.Email,
            userName = "admin",
            displayName = factory.Account.DisplayName,
            roles = new[] { "Mechanic" }
        }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, demoteSelf.StatusCode);
        Assert.True(factory.Account.IsEnabled);
        Assert.Equal(["Administrator"], factory.Account.Roles);
        var missing = await client.PutAsJsonAsync("/api/users/507f1f77bcf86cd799439011/password", new { password = Guid.NewGuid().ToString("N") }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task OpenApi_UserEndpointsRequireBearer()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));
        var paths = document.RootElement.GetProperty("paths");
        foreach (var (path, method) in new[] { ("/api/users", "get"), ("/api/users", "post"), ("/api/users/{id}", "get"), ("/api/users/{id}", "put"), ("/api/users/{id}/status", "put"), ("/api/users/{id}/password", "put") })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.Equal(0, operation.GetProperty("security")[0].GetProperty("Bearer").GetArrayLength());
        }
    }

    private static async Task AuthenticateAsync(HttpClient client, string email, string password)
    {
        var response = await LoginAsync(client, email, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(body);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.AccessToken);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password }, TestContext.Current.CancellationToken);
}
