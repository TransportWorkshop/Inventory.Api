using System.ComponentModel.DataAnnotations;

namespace Inventory.Entities.Contracts;

public sealed class CompanyRequest
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Indique si la empresa está habilitada.")]
    public bool? IsEnabled { get; init; }
}

public sealed class BranchRequest
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Name { get; init; } = string.Empty;

    [StringLength(200, ErrorMessage = "La dirección no puede superar los 200 caracteres.")]
    public string? Address { get; init; }

    [Required(ErrorMessage = "Indique si el local está habilitado.")]
    public bool? IsEnabled { get; init; }
}

public sealed record BranchResponse(int Id, int CompanyId, string CompanyName, string Name, string Address, bool IsEnabled);

public sealed record CompanyResponse(int Id, string Name, bool IsEnabled, IReadOnlyList<BranchResponse> Branches);

public sealed record MyBranchesResponse(int? ActiveBranchId, IReadOnlyList<BranchResponse> Branches);

public sealed class ClientRequest
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    public string Name { get; init; } = string.Empty;

    [StringLength(20, ErrorMessage = "El CUIT no puede superar los 20 caracteres.")]
    [RegularExpression("^[0-9-]*$", ErrorMessage = "El CUIT solo admite números y guiones.")]
    public string? TaxId { get; init; }

    [StringLength(200, ErrorMessage = "El contacto no puede superar los 200 caracteres.")]
    public string? Contact { get; init; }

    [Required(ErrorMessage = "Indique si el cliente está habilitado.")]
    public bool? IsEnabled { get; init; }
}

public sealed record ClientResponse(int Id, string Name, string TaxId, string Contact, bool IsEnabled);

public sealed record AuditEntryResponse(long Id, DateTimeOffset OccurredAt, string UserName, string Action, string EntityType, string EntityId, string Summary);
