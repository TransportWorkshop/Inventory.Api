using Microsoft.Data.SqlClient;

namespace Inventory.Services;

internal static class ExceptionExtensions
{
    public static bool IsUniqueViolation(this Exception exception) =>
        exception.GetBaseException() is SqlException { Number: 2601 or 2627 };
}
