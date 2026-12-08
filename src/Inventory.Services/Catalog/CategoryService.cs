using Inventory.Data.Repositories;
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

public sealed class CategoryService(ICategoryRepository categories, AuditLog audit) : ICategoryService
{
    private const string NotFound = "Categoría no encontrada";
    private const string Duplicate = "Ya existe una categoría con ese nombre";

    public Task<PageResponse<CategoryResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken) =>
        categories.ListAsync(search, isEnabled, page, pageSize, cancellationToken);

    public Task<CategoryResponse?> FindAsync(int id, CancellationToken cancellationToken) => categories.FindAsync(id, cancellationToken);

    public async Task<Result<CategoryResponse>> CreateAsync(CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = new Category { Name = request.Name.Trim() };
        try
        {
            await categories.AddAsync(category, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<CategoryResponse>.Fail(Result.Conflict(Duplicate));
        }
        await audit.WriteAsync("Category.Created", "Category", category.Id, $"Categoría {category.Name}", cancellationToken);
        return new CategoryResponse(category.Id, category.Name, category.IsEnabled);
    }

    public async Task<Result> UpdateAsync(int id, CategoryRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        try
        {
            if (await categories.RenameAsync(id, name, cancellationToken) == 0) return Result.NotFound(NotFound);
        }
        catch (Exception exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
        await audit.WriteAsync("Category.Updated", "Category", id, $"Nombre: {name}", cancellationToken);
        return Result.Ok();
    }

    public async Task<Result> SetEnabledAsync(int id, bool isEnabled, CancellationToken cancellationToken)
    {
        if (await categories.SetEnabledAsync(id, isEnabled, cancellationToken) == 0) return Result.NotFound(NotFound);
        await audit.WriteAsync(isEnabled ? "Category.Enabled" : "Category.Disabled", "Category", id, isEnabled ? "Categoría habilitada" : "Categoría deshabilitada", cancellationToken);
        return Result.Ok();
    }
}
