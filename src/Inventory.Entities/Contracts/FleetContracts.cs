using System.ComponentModel.DataAnnotations;

namespace Inventory.Entities.Contracts;

public sealed class VehicleRequest
{
    [Required(ErrorMessage = "La patente es obligatoria.")]
    [StringLength(20, ErrorMessage = "La patente no puede superar los 20 caracteres.")]
    [RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "La patente solo admite letras, números y guiones.")]
    public string Plate { get; init; } = string.Empty;

    [Required(ErrorMessage = "El número interno es obligatorio.")]
    [StringLength(50, ErrorMessage = "El número interno no puede superar los 50 caracteres.")]
    public string InternalNumber { get; init; } = string.Empty;

    [Required(ErrorMessage = "La marca es obligatoria.")]
    [StringLength(100, ErrorMessage = "La marca no puede superar los 100 caracteres.")]
    public string Brand { get; init; } = string.Empty;

    [Required(ErrorMessage = "El modelo es obligatorio.")]
    [StringLength(100, ErrorMessage = "El modelo no puede superar los 100 caracteres.")]
    public string Model { get; init; } = string.Empty;

    [Required(ErrorMessage = "Indique si el vehículo está habilitado.")]
    public bool? IsEnabled { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "El cliente no es válido.")]
    public int? ClientId { get; init; }
}

public sealed record VehicleResponse(int Id, string Plate, string InternalNumber, string Brand, string Model, bool IsEnabled, int? ClientId, string? ClientName);

public sealed class CreateWorkOrderRequest
{
    [Required(ErrorMessage = "El vehículo es obligatorio.")]
    [Range(1, int.MaxValue, ErrorMessage = "El vehículo es obligatorio.")]
    public int? VehicleId { get; init; }

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(500, ErrorMessage = "La descripción no puede superar los 500 caracteres.")]
    public string Description { get; init; } = string.Empty;
}

public sealed class UpdateWorkOrderRequest
{
    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(500, ErrorMessage = "La descripción no puede superar los 500 caracteres.")]
    public string Description { get; init; } = string.Empty;
}

public sealed class ChangeWorkOrderStatusRequest
{
    [Required(ErrorMessage = "El estado es obligatorio.")]
    public WorkOrderStatus? Status { get; init; }
}

public sealed record WorkOrderResponse(int Id, int VehicleId, string VehiclePlate, string Description, WorkOrderStatus Status,
    string CreatedByName, DateTimeOffset CreatedAt, string? ClosedByName, DateTimeOffset? ClosedAt, string? ClientName,
    Guid? StartedById, string? StartedByName, DateTimeOffset? StartedAt);
