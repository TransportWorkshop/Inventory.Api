using Inventory.Data;
using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Catalog;

public interface IPartService
{
    Task<PageResponse<PartResponse>> ListAsync(string? search, int? categoryId, bool? isEnabled, bool lowStock, int page, int pageSize, CancellationToken cancellationToken);
    Task<PartResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<PartResponse>> CreateAsync(PartRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, PartRequest request, CancellationToken cancellationToken);
    Task<Result> DeleteAsync(int id, CancellationToken cancellationToken);
}

public sealed class PartService(IPartRepository parts, ICategoryRepository categories, RequestContext context, AuditLog audit) : IPartService
{
    private const string NotFound = "Repuesto no encontrado";
    private const string Duplicate = "El código del repuesto ya existe";
    private const string InvalidCategory = "La categoría no existe o está deshabilitada";
    private const string NoBranch = "No tiene un local habilitado asignado";

    public Task<PageResponse<PartResponse>> ListAsync(string? search, int? categoryId, bool? isEnabled, bool lowStock, int page, int pageSize, CancellationToken cancellationToken) =>
        parts.ListAsync(search, categoryId, isEnabled, lowStock, page, pageSize, cancellationToken);

    public Task<PartResponse?> FindAsync(int id, CancellationToken cancellationToken) => parts.FindAsync(id, cancellationToken);

    public async Task<Result<PartResponse>> CreateAsync(PartRequest request, CancellationToken cancellationToken)
    {
        if (!await categories.IsEnabledAsync(request.CategoryId!.Value, cancellationToken))
        {
            return Result<PartResponse>.Fail(Result.Conflict(InvalidCategory));
        }

        if (context.BranchId is not { } branchId) return Result<PartResponse>.Fail(Result.Conflict(NoBranch));
        var part = new Part { BranchId = branchId };
        Apply(part, request);
        try
        {
            await parts.AddAsync(part, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<PartResponse>.Fail(Result.Conflict(Duplicate));
        }
        await audit.WriteAsync("Part.Created", "Part", part.Id, Describe(part), cancellationToken);
        return (await parts.FindAsync(part.Id, cancellationToken))!;
    }

    public async Task<Result> UpdateAsync(int id, PartRequest request, CancellationToken cancellationToken)
    {
        var part = await parts.GetForUpdateAsync(id, cancellationToken);
        if (part is null) return Result.NotFound(NotFound);
        if (part.CategoryId != request.CategoryId && !await categories.IsEnabledAsync(request.CategoryId!.Value, cancellationToken))
        {
            return Result.Conflict(InvalidCategory);
        }

        Apply(part, request);
        try
        {
            await parts.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
        await audit.WriteAsync("Part.Updated", "Part", id, Describe(part), cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            if (await parts.DeleteAsync(id, cancellationToken) == 0) return Result.NotFound(NotFound);
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return Result.Conflict("El repuesto tiene movimientos registrados; deshabilítelo en lugar de eliminarlo");
        }
        await audit.WriteAsync("Part.Deleted", "Part", id, $"Repuesto {id} eliminado", cancellationToken);
        return Result.Ok();
    }

    private static string Describe(Part part) =>
        $"{part.Code} {part.Name}; mínimo {part.MinimumStock} {part.Unit}; ubicación {part.Location}; {(part.IsEnabled ? "habilitado" : "deshabilitado")}";

    private static void Apply(Part part, PartRequest request)
    {
        part.Code = request.Code.Trim();
        part.Name = request.Name.Trim();
        part.Description = request.Description?.Trim() ?? string.Empty;
        part.CategoryId = request.CategoryId!.Value;
        part.Unit = request.Unit.Trim();
        part.Location = request.Location.Trim();
        part.MinimumStock = request.MinimumStock!.Value;
        part.IsEnabled = request.IsEnabled!.Value;
    }
}
