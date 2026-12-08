using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Inventory.Entities.Contracts;

namespace Inventory.Api.Tests;

public sealed class AuthTests(ApiFixture api)
{
    [Fact]
    public async Task Register_AssignsBasicRoleOnServerAndAllowsLoginWithEmailOrUserName()
    {
        var userName = ApiFixture.Unique("registro");
        var client = api.Factory.CreateClient();

        var registered = await (await client.PostAsJsonAsync("/api/auth/register", new
        {
            displayName = "Persona Registrada",
            userName,
            email = $"{userName}@example.test",
            password = ApiFixture.Password,
            roles = new[] { "Administrator" }
        })).ReadAsync<UserResponse>(HttpStatusCode.Created);

        Assert.Equal(["User"], registered.Roles);
        await (await client.PostAsJsonAsync("/api/auth/login", new { identifier = userName, password = ApiFixture.Password }))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "Confirme su correo antes de ingresar. Revise su bandeja de entrada o pida un enlace nuevo.");

        var mail = api.Factory.Outbox.LastTo($"{userName}@example.test");
        Assert.DoesNotContain(ApiFixture.Password, mail.TextBody);
        var link = new Uri(mail.TextBody.Split('\n').Single(line => line.StartsWith("http://localhost:3000/confirmar?", StringComparison.Ordinal)));
        var query = System.Web.HttpUtility.ParseQueryString(link.Query);
        Assert.Equal(registered.Id.ToString(), query["usuario"]);
        await (await client.PostAsJsonAsync("/api/auth/confirm-email", new { userId = registered.Id, code = query["codigo"] + "x" }))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "El enlace de confirmación no es válido o venció. Pida uno nuevo.");
        await (await client.PostAsJsonAsync("/api/auth/confirm-email", new { userId = registered.Id, code = query["codigo"] })).AssertStatusAsync(HttpStatusCode.NoContent);

        foreach (var identifier in new[] { userName.ToUpperInvariant(), $"{userName}@EXAMPLE.test" })
        {
            var login = await (await client.PostAsJsonAsync("/api/auth/login", new { identifier, password = ApiFixture.Password }))
                .ReadAsync<LoginResponse>(HttpStatusCode.OK);
            Assert.Equal("Bearer", login.TokenType);
            Assert.True(login.ExpiresAt > DateTimeOffset.UtcNow);
            Assert.Equal(registered.Id, login.User.Id);
        }

        using var raw = await client.PostAsJsonAsync("/api/auth/login", new { identifier = userName, password = ApiFixture.Password });
        var body = await raw.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ResendConfirmation_OnlyMailsPendingAccountsAndHidesWhetherTheyExist()
    {
        var userName = ApiFixture.Unique("reenvio");
        var client = api.Factory.CreateClient();
        await (await client.PostAsJsonAsync("/api/auth/register", new { displayName = "Pendiente", userName, email = $"{userName}@example.test", password = ApiFixture.Password }))
            .AssertStatusAsync(HttpStatusCode.Created);
        var first = api.Factory.Outbox.LastTo($"{userName}@example.test");

        await (await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email = $"{userName}@example.test" })).AssertStatusAsync(HttpStatusCode.Accepted);
        Assert.NotSame(first, api.Factory.Outbox.LastTo($"{userName}@example.test"));
        await (await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email = "nadie@example.test" })).AssertStatusAsync(HttpStatusCode.Accepted);

        var confirmed = await api.CreateUserAsync();
        await (await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email = confirmed.Email })).AssertStatusAsync(HttpStatusCode.Accepted);
        Assert.Throws<InvalidOperationException>(() => api.Factory.Outbox.LastTo(confirmed.Email));
    }

    [Fact]
    public async Task Register_RejectsDuplicatesAndInvalidInputWithSpanishProblems()
    {
        var existing = await api.CreateUserAsync();
        var client = api.Factory.CreateClient();

        await (await client.PostAsJsonAsync("/api/auth/register", new
        {
            displayName = "Otra persona",
            userName = ApiFixture.Unique("otro"),
            email = existing.Email.ToUpperInvariant(),
            password = ApiFixture.Password
        })).AssertProblemAsync(HttpStatusCode.Conflict, "El correo o nombre de usuario ya existe");

        var problem = await (await client.PostAsJsonAsync("/api/auth/register", new { displayName = "", userName = "a b", email = "no-es-correo", password = "corta" }))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "Datos de entrada inválidos");
        var errors = problem.GetProperty("errors");
        Assert.Equal("El correo no tiene un formato válido.", errors.GetProperty("email")[0].GetString());
        Assert.Equal("La contraseña debe tener entre 12 y 256 caracteres.", errors.GetProperty("password")[0].GetString());
        Assert.True(errors.TryGetProperty("userName", out _));
        Assert.True(errors.TryGetProperty("displayName", out _));
    }

    [Fact]
    public async Task Login_ReturnsSameProblemForUnknownWrongPasswordAndDisabledAccounts()
    {
        var disabled = await api.CreateUserAsync();
        var admin = await api.ClientForAsync("Administrator");
        await (await admin.PutAsJsonAsync($"/api/users/{disabled.Id}/status", new { isEnabled = false })).AssertStatusAsync(HttpStatusCode.NoContent);
        var active = await api.CreateUserAsync();
        var client = api.Factory.CreateClient();

        foreach (var (identifier, password) in new[] { ("no-existe", ApiFixture.Password), (active.UserName, "Contraseña-incorrecta"), (disabled.UserName, ApiFixture.Password) })
        {
            await (await client.PostAsJsonAsync("/api/auth/login", new { identifier, password }))
                .AssertProblemAsync(HttpStatusCode.Unauthorized, "Credenciales incorrectas");
        }
    }

    [Fact]
    public async Task Login_LocksAccountAfterRepeatedFailuresWithoutRevealingIt()
    {
        var user = await api.CreateUserAsync();
        var client = api.Factory.CreateClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await (await client.PostAsJsonAsync("/api/auth/login", new { identifier = user.UserName, password = "Contraseña-incorrecta" }))
                .AssertStatusAsync(HttpStatusCode.Unauthorized);
        }

        await (await client.PostAsJsonAsync("/api/auth/login", new { identifier = user.UserName, password = ApiFixture.Password }))
            .AssertProblemAsync(HttpStatusCode.Unauthorized, "Credenciales incorrectas");
    }

    [Fact]
    public async Task Me_ReturnsCurrentUserAndReflectsRoleChangesWithoutNewToken()
    {
        var user = await api.CreateUserAsync();
        var client = await api.LoginAsync(user.UserName);
        var me = await (await client.GetAsync("/api/auth/me")).ReadAsync<UserResponse>(HttpStatusCode.OK);
        Assert.Equal(user.Id, me.Id);
        Assert.Equal(user.Email, me.Email);
        Assert.Equal(["User"], me.Roles);
        await (await client.GetAsync("/api/users")).AssertProblemAsync(HttpStatusCode.Forbidden, "No tiene permisos para realizar esta acción");

        var admin = await api.ClientForAsync("Administrator");
        await (await admin.PutAsJsonAsync($"/api/users/{user.Id}", new
        {
            displayName = user.DisplayName,
            userName = user.UserName,
            email = user.Email,
            roles = new[] { "User", "Administrator" }
        })).AssertStatusAsync(HttpStatusCode.NoContent);

        await (await client.GetAsync("/api/users")).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExistingToken_IsRejectedAfterDisableOrPasswordChange()
    {
        var admin = await api.ClientForAsync("Administrator");
        var disabled = await api.CreateUserAsync();
        var disabledClient = await api.LoginAsync(disabled.UserName);
        var changed = await api.CreateUserAsync();
        var changedClient = await api.LoginAsync(changed.UserName);

        await (await admin.PutAsJsonAsync($"/api/users/{disabled.Id}/status", new { isEnabled = false })).AssertStatusAsync(HttpStatusCode.NoContent);
        await (await admin.PutAsJsonAsync($"/api/users/{changed.Id}/password", new { password = "Nueva-contraseña-segura" })).AssertStatusAsync(HttpStatusCode.NoContent);

        await (await disabledClient.GetAsync("/api/auth/me")).AssertProblemAsync(HttpStatusCode.Unauthorized, "Autenticación requerida");
        await (await changedClient.GetAsync("/api/auth/me")).AssertProblemAsync(HttpStatusCode.Unauthorized, "Autenticación requerida");
        await api.LoginAsync(changed.UserName, "Nueva-contraseña-segura");
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/parts")]
    [InlineData("/api/categories")]
    [InlineData("/api/movements")]
    [InlineData("/api/vehicles")]
    [InlineData("/api/work-orders")]
    [InlineData("/api/dashboard")]
    [InlineData("/api/users")]
    [InlineData("/api/roles")]
    public async Task ProtectedEndpoints_WithoutToken_ReturnUnauthorizedProblem(string path)
    {
        await (await api.Factory.CreateClient().GetAsync(path)).AssertProblemAsync(HttpStatusCode.Unauthorized, "Autenticación requerida");
    }

    [Fact]
    public async Task Me_RejectsTamperedAndForeignTokens()
    {
        var client = await api.ClientForAsync();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var parts = token.Split('.');
        var payload = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Base64UrlDecode(parts[1]))!;
        payload["aud"] = JsonSerializer.SerializeToElement("otro-cliente");
        var tampered = $"{parts[0]}.{Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload))}.{parts[2]}";

        foreach (var value in new[] { tampered, "no-es-un-token", token[..^4] + "AAAA" })
        {
            var anonymous = api.Factory.CreateClient();
            anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", value);
            await (await anonymous.GetAsync("/api/auth/me")).AssertStatusAsync(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Login_EnforcesAttemptLimit()
    {
        await using var factory = new InventoryApiFactory(api.Database.ConnectionString, authenticationPermitLimit: 2);
        var client = factory.CreateClient();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await (await client.PostAsJsonAsync("/api/auth/login", new { identifier = "nadie", password = "x" })).AssertStatusAsync(HttpStatusCode.Unauthorized);
        }

        await (await client.PostAsJsonAsync("/api/auth/login", new { identifier = "nadie", password = "x" }))
            .AssertProblemAsync(HttpStatusCode.TooManyRequests, "Demasiados intentos. Intente nuevamente más tarde");
    }

    [Fact]
    public async Task Login_WithMalformedBody_ReturnsSpanishValidationProblem()
    {
        using var content = new StringContent("{malformado", Encoding.UTF8, "application/json");
        var problem = await (await api.Factory.CreateClient().PostAsync("/api/auth/login", content))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "Datos de entrada inválidos");
        Assert.DoesNotContain("JSON", problem.GetRawText(), StringComparison.Ordinal);
    }

    private static byte[] Base64UrlDecode(string value) =>
        Convert.FromBase64String(value.Replace('-', '+').Replace('_', '/').PadRight(value.Length + (4 - value.Length % 4) % 4, '='));

    private static string Base64UrlEncode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
