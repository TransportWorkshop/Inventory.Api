using Inventory.Data;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Catalog;

public interface ICategoryService
{
    Task<PageResponse<CategoryResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken);
    Task<CategoryResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<CategoryResponse>> CreateAsync(CategoryRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, CategoryRequest request, CancellationToken cancellationToken);
    Task<Result> SetEnabledAsync(int id, bool isEnabled, CancellationToken cancellationToken);
}

public sealed class CategoryService(InventoryDbContext db) : ICategoryService
{
    private const string NotFound = "Categoría no encontrada";
    private const string Duplicate = "Ya existe una categoría con ese nombre";

    public Task<PageResponse<CategoryResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Categories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(category => category.Name.Contains(search.Trim()));
        if (isEnabled.HasValue) query = query.Where(category => category.IsEnabled == isEnabled.Value);
        return query.OrderBy(category => category.Name).ThenBy(category => category.Id)
            .Select(category => new CategoryResponse(category.Id, category.Name, category.IsEnabled))
            .ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<CategoryResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Categories.AsNoTracking().Where(category => category.Id == id)
            .Select(category => new CategoryResponse(category.Id, category.Name, category.IsEnabled))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<Result<CategoryResponse>> CreateAsync(CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = new Category { Name = request.Name.Trim() };
        db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new CategoryResponse(category.Id, category.Name, category.IsEnabled);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<CategoryResponse>.Fail(Result.Conflict(Duplicate));
        }
    }

    public async Task<Result> UpdateAsync(int id, CategoryRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var name = request.Name.Trim();
            var changed = await db.Categories.Where(category => category.Id == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(category => category.Name, name), cancellationToken);
            return changed == 0 ? Result.NotFound(NotFound) : Result.Ok();
        }
        catch (Exception exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
    }

    public async Task<Result> SetEnabledAsync(int id, bool isEnabled, CancellationToken cancellationToken)
    {
        var changed = await db.Categories.Where(category => category.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(category => category.IsEnabled, isEnabled), cancellationToken);
        return changed == 0 ? Result.NotFound(NotFound) : Result.Ok();
    }
}
