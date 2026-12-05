using System.ComponentModel.DataAnnotations;

namespace Inventory.Entities.Contracts;

public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed class StatusRequest
{
    [Required(ErrorMessage = "Indique si el registro está habilitado.")]
    public bool? IsEnabled { get; init; }
}
