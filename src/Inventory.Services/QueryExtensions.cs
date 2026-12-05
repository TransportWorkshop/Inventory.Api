using Inventory.Entities.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services;

internal static class QueryExtensions
{
    public static async Task<PageResponse<T>> ToPageAsync<T>(this IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PageResponse<T>(items, page, pageSize, total);
    }

    public static bool IsUniqueViolation(this Exception exception) =>
        exception.GetBaseException() is SqlException { Number: 2601 or 2627 };
}
