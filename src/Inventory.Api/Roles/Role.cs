using System.ComponentModel.DataAnnotations;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Inventory.Api.Roles;

public sealed class Role
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("normalizedName")]
    public string NormalizedName { get; set; } = string.Empty;

    [BsonElement("description")]
    public string Description { get; set; } = string.Empty;
}

public sealed class CreateRoleRequest
{
    [Required]
    [StringLength(50, MinimumLength = 1)]
    [RegularExpression("^[A-Za-z0-9_-]+$")]
    public string Name { get; init; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Description { get; init; } = string.Empty;
}

public sealed class UpdateRoleRequest
{
    [Required]
    [StringLength(200)]
    public string Description { get; init; } = string.Empty;
}

public sealed record RoleResponse(string Id, string Name, string Description)
{
    public static RoleResponse FromRole(Role role) => new(role.Id, role.Name, role.Description);
}
