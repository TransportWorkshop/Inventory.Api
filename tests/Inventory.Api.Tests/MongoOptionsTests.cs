using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace Inventory.Api.Tests;

public sealed class MongoOptionsTests
{
    [Theory]
    [InlineData("Mongo:ConnectionString", "")]
    [InlineData("Mongo:ConnectionString", "https://example.test")]
    [InlineData("Mongo:ConnectionString", "mongodb://")]
    [InlineData("Mongo:DatabaseName", "")]
    [InlineData("Mongo:DatabaseName", "bad/name")]
    [InlineData("Mongo:DatabaseName", "bad.name")]
    [InlineData("Mongo:DatabaseName", "this_database_name_is_longer_than_sixty_three_characters_123456789")]
    public async Task Startup_RejectsInvalidMongoOptionsWithoutIncludingConnectionString(string setting, string value)
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestConfiguration.ConfigureJwt(builder);
            builder.UseSetting("Mongo:ConnectionString", "mongodb://localhost:1/?directConnection=true");
            builder.UseSetting("Mongo:DatabaseName", "ValidDatabase");
            builder.UseSetting(setting, value);
        });

        var exception = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
        Assert.DoesNotContain("https://example.test", exception.Message);
        Assert.Contains("Mongo", exception.Message);
    }
}
