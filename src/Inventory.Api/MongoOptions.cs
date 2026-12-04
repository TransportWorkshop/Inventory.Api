using System.ComponentModel.DataAnnotations;
using System.Text;
using MongoDB.Driver;

namespace Inventory.Api;

public sealed class MongoOptions
{
    public const string SectionName = "Mongo";

    [Required]
    public string ConnectionString { get; init; } = string.Empty;

    [Required]
    public string DatabaseName { get; init; } = string.Empty;

    public static bool IsValidConnectionString(MongoOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return false;
        }

        try
        {
            _ = MongoClientSettings.FromConnectionString(options.ConnectionString);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or MongoConfigurationException)
        {
            return false;
        }
    }

    public static bool IsValidDatabaseName(MongoOptions options) =>
        !string.IsNullOrWhiteSpace(options.DatabaseName)
        && Encoding.UTF8.GetByteCount(options.DatabaseName) <= 63
        && !options.DatabaseName.Any(character => char.IsWhiteSpace(character) || character is '/' or '\\' or '.' or '"' or '$' or '*' or '<' or '>' or ':' or '|' or '?' or '\0');
}
