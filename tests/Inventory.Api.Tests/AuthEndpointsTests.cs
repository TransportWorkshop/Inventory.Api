using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Inventory.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace Inventory.Api.Tests;

public sealed class AuthEndpointsTests
{
    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokenAndSafeUserContract()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        var before = DateTimeOffset.UtcNow;

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = "ADMIN@EXAMPLE.TEST", Password = factory.Password }, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("Bearer", body.TokenType);
        Assert.InRange(body.ExpiresAt, before.AddMinutes(30).AddSeconds(-1), DateTimeOffset.UtcNow.AddMinutes(30));
        Assert.Equal(factory.Account.Id, body.User.Id);
        Assert.Equal(factory.Account.Email, body.User.Email);
        Assert.Equal(factory.Account.DisplayName, body.User.DisplayName);
        Assert.Equal(["Administrator"], body.User.Roles);
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body.AccessToken);
        Assert.Equal("HS256", jwt.Header.Alg);
        Assert.Equal(body.ExpiresAt.UtcDateTime, jwt.ValidTo);
        Assert.Equal(factory.Account.Id, jwt.Subject);
        Assert.Equal("Inventory.Api.Tests", jwt.Issuer);
        Assert.Equal(["Inventory.Api.Tests.Client"], jwt.Audiences);
    }

    [Theory]
    [InlineData("admin@example.test", false)]
    [InlineData("missing@example.test", false)]
    [InlineData("admin@example.test", true)]
    public async Task Login_WithInvalidCredentialsOrDisabledUser_ReturnsSameProblem(string email, bool disabled)
    {
        await using var factory = new AuthTestFactory();
        factory.Account.IsEnabled = !disabled;
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = disabled ? factory.Password : "invalid-password" }, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Credenciales incorrectas", problem?.Title);
        Assert.Equal(401, problem?.Status);
        Assert.Null(problem?.Detail);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("", "password")]
    public async Task Login_WithInvalidInput_ReturnsValidationProblem(string email, string password)
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Datos de entrada inválidos", problem?.Title);
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.Errors);
    }

    [Theory]
    [InlineData("{", "application/json", HttpStatusCode.BadRequest, "Datos de entrada inválidos")]
    [InlineData("invalid", "text/plain", HttpStatusCode.UnsupportedMediaType, "Tipo de contenido no admitido")]
    public async Task Login_WithMalformedOrUnsupportedBody_ReturnsSpanishProblem(string content, string mediaType, HttpStatusCode status, string title)
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        using var body = new StringContent(content, Encoding.UTF8, mediaType);

        var response = await client.PostAsync("/api/auth/login", body, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(title, problem?.Title);
        Assert.Null(problem?.Detail);
    }

    [Fact]
    public async Task Cors_AllowsBearerPreflightAndIncludesOriginOnUnauthorizedResponse()
    {
        await using var baseFactory = new AuthTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:5173"));
        using var client = factory.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/auth/me");
        preflight.Headers.Add("Origin", "http://localhost:5173");
        preflight.Headers.Add("Access-Control-Request-Method", "GET");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await client.SendAsync(preflight, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("http://localhost:5173", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("authorization", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Headers")));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Origin", "http://localhost:5173");
        var unauthorized = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal("http://localhost:5173", Assert.Single(unauthorized.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/auth/admin-check")]
    public async Task ProtectedEndpoint_WithoutToken_ReturnsUnauthorizedProblem(string path)
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Autenticación requerida", problem?.Title);
        Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
    }

    [Fact]
    public async Task Me_WithValidToken_ReturnsCurrentUserAndRoles()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client, factory);
        factory.Account.DisplayName = "Nombre actualizado";
        factory.Account.Roles = ["Mechanic"];

        var response = await client.GetAsync("/api/auth/me", TestContext.Current.CancellationToken);
        var user = await response.Content.ReadFromJsonAsync<UserResponse>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(user);
        Assert.Equal(factory.Account.Id, user.Id);
        Assert.Equal("Nombre actualizado", user.DisplayName);
        Assert.Equal(["Mechanic"], user.Roles);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdminCheck_UsesCurrentRolesRatherThanStaleToken(bool administrator)
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client, factory);
        factory.Account.Roles = administrator ? ["Administrator"] : ["Mechanic"];

        var response = await client.GetAsync("/api/auth/admin-check", TestContext.Current.CancellationToken);

        Assert.Equal(administrator ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden, response.StatusCode);
        if (!administrator)
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
            Assert.Equal("No tiene permisos para realizar esta acción", problem?.Title);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Me_WhenUserDisabledOrDeletedAfterLogin_RejectsExistingToken(bool disabled)
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client, factory);
        if (disabled)
        {
            factory.Account.IsEnabled = false;
        }
        else
        {
            factory.Users.Accounts.Clear();
        }

        var response = await client.GetAsync("/api/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("subject")]
    [InlineData("unsigned")]
    public async Task Me_RejectsInvalidTokens(string defect)
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        var key = defect == "signature" ? Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)) : TestConfiguration.SigningKey;
        var jwt = new JwtSecurityToken(
            defect == "issuer" ? "untrusted" : "Inventory.Api.Tests",
            defect == "audience" ? "untrusted" : "Inventory.Api.Tests.Client",
            [new Claim("sub", defect == "subject" ? "invalid-id" : factory.Account.Id)],
            DateTime.UtcNow.AddMinutes(-60),
            defect == "expired" ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddMinutes(5),
            defect == "unsigned" ? null : new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));

        var response = await client.GetAsync("/api/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("error_description", response.Headers.WwwAuthenticate.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Me_WhenDatabaseUnavailable_ReturnsServiceUnavailableWithoutInternalDetails()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client, factory);
        factory.Users.IsUnavailable = true;

        var response = await client.GetAsync("/api/auth/me", TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Base de datos no disponible", problem?.Title);
        Assert.Null(problem?.Detail);
    }

    [Fact]
    public async Task Login_EnforcesAttemptLimit()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var rejected = await client.PostAsJsonAsync("/api/auth/login",
                new { email = "missing@example.test", password = "invalid-password" }, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        }

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "missing@example.test", password = "invalid-password" }, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("Demasiados intentos. Intente nuevamente más tarde", problem?.Title);
    }

    [Fact]
    public async Task OpenApi_DescribesBearerSchemeAndProtectedOperations()
    {
        await using var factory = new AuthTestFactory();
        using var client = factory.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));
        var root = document.RootElement;
        var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");

        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        foreach (var path in new[] { "/api/auth/me", "/api/auth/admin-check" })
        {
            var security = root.GetProperty("paths").GetProperty(path).GetProperty("get").GetProperty("security");
            Assert.Equal(0, security[0].GetProperty("Bearer").GetArrayLength());
        }
        Assert.False(root.GetProperty("paths").GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
    }

    private static async Task LoginAsync(HttpClient client, AuthTestFactory factory)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = factory.Account.Email, Password = factory.Password }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(TestContext.Current.CancellationToken);
        Assert.NotNull(body);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.AccessToken);
    }
}
