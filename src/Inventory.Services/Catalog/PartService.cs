using System.Linq.Expressions;
using Inventory.Data;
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

public sealed class PartService(InventoryDbContext db) : IPartService
{
    private const string NotFound = "Repuesto no encontrado";
    private const string Duplicate = "El código del repuesto ya existe";
    private const string InvalidCategory = "La categoría no existe o está deshabilitada";

    internal static readonly Expression<Func<Part, PartResponse>> ToResponse = part => new PartResponse(part.Id, part.Code, part.Name,
        part.Description, part.CategoryId, part.Category.Name, part.Unit, part.Location, part.MinimumStock, part.Stock, part.IsEnabled,
        part.Stock <= part.MinimumStock);

    public Task<PageResponse<PartResponse>> ListAsync(string? search, int? categoryId, bool? isEnabled, bool lowStock, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Parts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(part => part.Code.Contains(term) || part.Name.Contains(term));
        }
        if (categoryId.HasValue) query = query.Where(part => part.CategoryId == categoryId.Value);
        if (isEnabled.HasValue) query = query.Where(part => part.IsEnabled == isEnabled.Value);
        if (lowStock) query = query.Where(part => part.IsEnabled && part.Stock <= part.MinimumStock);
        return query.OrderBy(part => part.Code).ThenBy(part => part.Id).Select(ToResponse).ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<PartResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Parts.AsNoTracking().Where(part => part.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken);

    public async Task<Result<PartResponse>> CreateAsync(PartRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Categories.AnyAsync(category => category.Id == request.CategoryId && category.IsEnabled, cancellationToken))
        {
            return Result<PartResponse>.Fail(Result.Conflict(InvalidCategory));
        }

        var part = new Part();
        Apply(part, request);
        db.Parts.Add(part);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<PartResponse>.Fail(Result.Conflict(Duplicate));
        }
        return (await FindAsync(part.Id, cancellationToken))!;
    }

    public async Task<Result> UpdateAsync(int id, PartRequest request, CancellationToken cancellationToken)
    {
        var part = await db.Parts.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (part is null) return Result.NotFound(NotFound);
        if (part.CategoryId != request.CategoryId
            && !await db.Categories.AnyAsync(category => category.Id == request.CategoryId && category.IsEnabled, cancellationToken))
        {
            return Result.Conflict(InvalidCategory);
        }

        Apply(part, request);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok();
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
    }

    public async Task<Result> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await db.Parts.Where(part => part.Id == id).ExecuteDeleteAsync(cancellationToken);
            return deleted == 0 ? Result.NotFound(NotFound) : Result.Ok();
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return Result.Conflict("El repuesto tiene movimientos registrados; deshabilítelo en lugar de eliminarlo");
        }
    }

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
