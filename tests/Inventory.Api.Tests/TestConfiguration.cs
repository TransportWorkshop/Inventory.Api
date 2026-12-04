using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;

namespace Inventory.Api.Tests;

internal static class TestConfiguration
{
    public static string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public static void ConfigureJwt(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Key", SigningKey);
        builder.UseSetting("Jwt:Issuer", "Inventory.Api.Tests");
        builder.UseSetting("Jwt:Audience", "Inventory.Api.Tests.Client");
        builder.UseSetting("Jwt:DurationMinutes", "30");
    }
}
