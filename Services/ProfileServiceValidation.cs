using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.Exceptions;

namespace Solo_Mate_backend.Services;

internal static class ProfileServiceValidation
{
    internal static void EnsureOwner(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }
    }

    internal static void EnsureValid(
        IReadOnlyList<ValidationResult> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }

        var message = string.Join(
            "; ",
            errors.Select(error =>
                error.ErrorMessage ??
                "Invalid request."));

        throw new ValidationException(message);
    }

    internal static void EnsureResourceId(
        Guid resourceId,
        string fieldName)
    {
        if (resourceId == Guid.Empty)
        {
            throw new ValidationException(
                $"{fieldName} must not be empty.");
        }
    }
}
