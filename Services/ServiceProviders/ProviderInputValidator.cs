using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderInputValidator
{
    private static List<ValidationResult> ValidateAnnotations(
        object request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new List<ValidationResult>();

        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            errors,
            validateAllProperties: true);

        return errors;
    }

    private static void ValidateExpectedVersion(
        string? version,
        List<ValidationResult> errors)
    {
        // Missing values are handled by RequiredAttribute.
        if (string.IsNullOrWhiteSpace(version))
        {
            return;
        }

        Span<byte> bytes = stackalloc byte[8];

        var valid =
            version.Length == 12 &&
            Convert.TryFromBase64String(
                version, bytes, out var written) &&
            written == 8 &&
            string.Equals(
                Convert.ToBase64String(bytes),
                version,
                StringComparison.Ordinal);

        if (!valid)
        {
            errors.Add(new ValidationResult(
                "Expected version must be a valid Base64-encoded 8-byte rowversion.",
                new[] { "ExpectedVersion" }));
        }
    }

    public static IReadOnlyList<ValidationResult> ValidateProfileUpdate(
        UpdateProviderProfileRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.BusinessName is not null &&
            string.IsNullOrWhiteSpace(request.BusinessName))
        {
            errors.Add(new ValidationResult(
                "Business name cannot be empty.",
                new[] { nameof(request.BusinessName) }));
        }

        ValidateExpectedVersion(request.ExpectedVersion, errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult> ValidateProfileSubmission(
        SubmitProviderProfileRequest request)
    {
        var errors = ValidateAnnotations(request);

        ValidateExpectedVersion(request.ExpectedVersion, errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult> ValidateListingCreation(
        CreateProviderListingRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.CategoryId == Guid.Empty)
        {
            errors.Add(new ValidationResult(
                "A valid category ID is required.",
                new[] { nameof(request.CategoryId) }));
        }

        if (request.PriceMin is < 0)
        {
            errors.Add(new ValidationResult(
                "Minimum price cannot be negative.",
                new[] { nameof(request.PriceMin) }));
        }

        if (request.PriceMax is < 0)
        {
            errors.Add(new ValidationResult(
                "Maximum price cannot be negative.",
                new[] { nameof(request.PriceMax) }));
        }

        if (request.PriceMin.HasValue &&
            request.PriceMax.HasValue &&
            request.PriceMin.Value > request.PriceMax.Value)
        {
            errors.Add(new ValidationResult(
                "Minimum price cannot exceed maximum price.",
                new[]
                {
                    nameof(request.PriceMin),
                    nameof(request.PriceMax)
                }));
        }

        return errors;
    }

    public static IReadOnlyList<ValidationResult> ValidateListingUpdate(
        UpdateProviderListingRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.CategoryId == Guid.Empty)
        {
            errors.Add(new ValidationResult(
                "Category ID cannot be empty.",
                new[] { nameof(request.CategoryId) }));
        }

        if (request.Title is not null &&
            string.IsNullOrWhiteSpace(request.Title))
        {
            errors.Add(new ValidationResult(
                "Listing title cannot be empty.",
                new[] { nameof(request.Title) }));
        }

        if (request.PriceMin is < 0)
        {
            errors.Add(new ValidationResult(
                "Minimum price cannot be negative.",
                new[] { nameof(request.PriceMin) }));
        }

        if (request.PriceMax is < 0)
        {
            errors.Add(new ValidationResult(
                "Maximum price cannot be negative.",
                new[] { nameof(request.PriceMax) }));
        }

        if (request.PriceMin.HasValue &&
            request.PriceMax.HasValue &&
            request.PriceMin.Value > request.PriceMax.Value)
        {
            errors.Add(new ValidationResult(
                "Minimum price cannot exceed maximum price.",
                new[]
                {
                    nameof(request.PriceMin),
                    nameof(request.PriceMax)
                }));
        }

        ValidateExpectedVersion(request.ExpectedVersion, errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult> ValidateListingSubmission(
        SubmitListingRequest request)
    {
        var errors = ValidateAnnotations(request);

        ValidateExpectedVersion(request.ExpectedVersion, errors);

        return errors;
    }
}
