using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Solo_Mate_backend.Services.Authentication;

internal static class AuthDatabaseConflictDetector
{
    public static bool IsUniqueConstraintViolation(
        DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        Exception? current = exception.InnerException;

        while (current is not null)
        {
            if (current is SqlException sqlException)
            {
                foreach (SqlError error in sqlException.Errors)
                {
                    if (error.Number is 2601 or 2627)
                    {
                        return true;
                    }
                }
            }

            current = current.InnerException;
        }

        return false;
    }

    public static bool IsConcurrencyConflict(
        DbUpdateException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception is DbUpdateConcurrencyException;
    }
}
