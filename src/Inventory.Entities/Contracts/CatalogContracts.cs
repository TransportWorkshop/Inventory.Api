using System.ComponentModel.DataAnnotations;

namespace Inventory.Entities.Contracts;

public sealed class CategoryRequest
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Name { get; init; } = string.Empty;
}

public sealed record CategoryResponse(int Id, string Name, bool IsEnabled);

public sealed class PartRequest
{
    [Required(ErrorMessage = "El código es obligatorio.")]
    [StringLength(50, ErrorMessage = "El código no puede superar los 50 caracteres.")]
    public string Code { get; init; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(200, ErrorMessage = "El nombre no puede superar los 200 caracteres.")]
    public string Name { get; init; } = string.Empty;

    [StringLength(500, ErrorMessage = "La descripción no puede superar los 500 caracteres.")]
    public string? Description { get; init; }

    [Required(ErrorMessage = "La categoría es obligatoria.")]
    [Range(1, int.MaxValue, ErrorMessage = "La categoría es obligatoria.")]
    public int? CategoryId { get; init; }

    [Required(ErrorMessage = "La unidad es obligatoria.")]
    [StringLength(50, ErrorMessage = "La unidad no puede superar los 50 caracteres.")]
    public string Unit { get; init; } = string.Empty;

    [Required(ErrorMessage = "La ubicación es obligatoria.")]
    [StringLength(200, ErrorMessage = "La ubicación no puede superar los 200 caracteres.")]
    public string Location { get; init; } = string.Empty;

    [Required(ErrorMessage = "El stock mínimo es obligatorio.")]
    [Range(0, 1_000_000, ErrorMessage = "El stock mínimo debe estar entre 0 y 1.000.000.")]
    public int? MinimumStock { get; init; }

    [Required(ErrorMessage = "Indique si el repuesto está habilitado.")]
    public bool? IsEnabled { get; init; }
}

public sealed record PartResponse(int Id, string Code, string Name, string Description, int CategoryId, string CategoryName,
    string Unit, string Location, int MinimumStock, int Stock, bool IsEnabled, bool IsLowStock);

public sealed class MovementRequest
{
    [Required(ErrorMessage = "El tipo de movimiento es obligatorio.")]
    public MovementType? Type { get; init; }

    [Required(ErrorMessage = "La cantidad es obligatoria.")]
    [Range(-1_000_000, 1_000_000, ErrorMessage = "La cantidad debe estar entre -1.000.000 y 1.000.000.")]
    public int? Quantity { get; init; }

    [Required(ErrorMessage = "El motivo es obligatorio.")]
    [StringLength(500, ErrorMessage = "El motivo no puede superar los 500 caracteres.")]
    public string Reason { get; init; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "La orden de trabajo no es válida.")]
    public int? WorkOrderId { get; init; }
}

public sealed class ReversalRequest
{
    [Required(ErrorMessage = "El motivo es obligatorio.")]
    [StringLength(500, ErrorMessage = "El motivo no puede superar los 500 caracteres.")]
    public string Reason { get; init; } = string.Empty;
}

public sealed record MovementResponse(int Id, int PartId, string PartCode, string PartName, MovementType Type, int Quantity, int StockAfter,
    string Reason, int? WorkOrderId, int? ReversesId, bool IsReversed, string UserName, DateTimeOffset CreatedAt);

public sealed record DashboardResponse(int PartCount, PageResponse<PartResponse> LowStockParts, PageResponse<MovementResponse> RecentMovements,
    PageResponse<WorkOrderResponse> OpenOrders, PageResponse<WorkOrderResponse> InProgressOrders);
