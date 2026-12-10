using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderInputValidator
{
    public static IReadOnlyList<ValidationResult>
        ValidateProfileCreation(
            CreateProviderProfileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new List<ValidationResult>(
            ValidateEffectiveProfile(
                request.BusinessName,
                request.Description));

        errors.AddRange(ValidateBusinessDetails(
            request.CategoryId,
            request.LocationLabel,
            request.ContactEmail,
            request.ContactPhone));

        return errors;
    }

    /// <summary>Trims optional business text; blank means "not given".</summary>
    public static string? CleanOptional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static readonly System.Text.RegularExpressions.Regex EmailPattern =
        new(@"\A[^\s@]+@[^\s@]+\.[^\s@]+\z",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // Digits with optional leading +, spaces, dashes and brackets; 7 to 15 digits.
    private static readonly System.Text.RegularExpressions.Regex PhonePattern =
        new(@"\A\+?[0-9 ()\-]{7,30}\z",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Optional business details. Category existence and activity are checked
    /// against the database by the mutation repository.
    /// </summary>
    public static IReadOnlyList<ValidationResult> ValidateBusinessDetails(
        Guid? categoryId,
        string? locationLabel,
        string? contactEmail,
        string? contactPhone)
    {
        var errors = new List<ValidationResult>();

        if (categoryId == Guid.Empty)
        {
            errors.Add(new ValidationResult(
                "Business category is invalid.",
                new[] { "CategoryId" }));
        }

        var location = CleanOptional(locationLabel);
        ValidateMaximumLength(location, "LocationLabel", 200, errors);

        var email = CleanOptional(contactEmail);
        ValidateMaximumLength(email, "ContactEmail", 256, errors);
        if (email is not null && !EmailPattern.IsMatch(email))
        {
            errors.Add(new ValidationResult(
                "Business contact email is not a valid email address.",
                new[] { "ContactEmail" }));
        }

        var phone = CleanOptional(contactPhone);
        if (phone is not null)
        {
            var digits = phone.Count(char.IsAsciiDigit);
            if (!PhonePattern.IsMatch(phone) || digits < 7 || digits > 15)
            {
                errors.Add(new ValidationResult(
                    "Business contact phone must be 7 to 15 digits, optionally starting with +.",
                    new[] { "ContactPhone" }));
            }
        }

        return errors;
    }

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

    private static void ValidateMaximumLength(
        string? value,
        string fieldName,
        int maximumLength,
        List<ValidationResult> errors)
    {
        if (value is not null &&
            value.Length > maximumLength)
        {
            errors.Add(new ValidationResult(
                $"{fieldName} cannot exceed {maximumLength} characters.",
                new[] { fieldName }));
        }
    }

    private static void ValidateCurrencyCode(
        string? currencyCode,
        List<ValidationResult> errors)
    {
        if (currencyCode is null)
        {
            return;
        }

        var valid = currencyCode.Length == 3
            && currencyCode.All(character =>
                character >= 'A' && character <= 'Z');

        if (!valid)
        {
            errors.Add(new ValidationResult(
                "Currency code must contain exactly three uppercase ASCII letters.",
                new[] { "CurrencyCode" }));
        }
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

    public static IReadOnlyList<ValidationResult>
        ValidateEffectiveProfile(
            string? businessName,
            string? description)
    {
        var errors = new List<ValidationResult>();

        if (string.IsNullOrWhiteSpace(businessName))
        {
            errors.Add(new ValidationResult(
                "Business name cannot be empty.",
                new[] { "BusinessName" }));
        }

        ValidateMaximumLength(
            businessName,
            "BusinessName",
            150,
            errors);

        ValidateMaximumLength(
            description,
            "Description",
            2000,
            errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult>
        ValidateProfileUpdate(
            UpdateProviderProfileRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.HasBusinessName &&
            request.BusinessName is null)
        {
            errors.Add(new ValidationResult(
                "Business name cannot be cleared.",
                new[] { nameof(request.BusinessName) }));
        }

        // Clearing is not authorized until the field-level
        // clearing policy is approved.
        if (request.HasDescription &&
            request.Description is null)
        {
            errors.Add(new ValidationResult(
                "Description clearing is not currently authorized.",
                new[] { nameof(request.Description) }));
        }

        if (request.BusinessName is not null &&
            string.IsNullOrWhiteSpace(request.BusinessName))
        {
            errors.Add(new ValidationResult(
                "Business name cannot be empty.",
                new[] { nameof(request.BusinessName) }));
        }

        ValidateMaximumLength(
            request.BusinessName,
            nameof(request.BusinessName),
            150,
            errors);

        ValidateMaximumLength(
            request.Description,
            nameof(request.Description),
            2000,
            errors);

        ValidateExpectedVersion(
            request.ExpectedVersion,
            errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult>
        ValidateProfileSubmission(
            SubmitProviderProfileRequest request)
    {
        var errors = ValidateAnnotations(request);

        ValidateExpectedVersion(
            request.ExpectedVersion,
            errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult>
        ValidateListingCreation(
            CreateProviderListingRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.CategoryId == Guid.Empty)
        {
            errors.Add(new ValidationResult(
                "A valid category ID is required.",
                new[] { nameof(request.CategoryId) }));
        }

        ValidateMaximumLength(
            request.ListingType,
            nameof(request.ListingType),
            50,
            errors);

        ValidateMaximumLength(
            request.Title,
            nameof(request.Title),
            150,
            errors);

        ValidateMaximumLength(
            request.Description,
            nameof(request.Description),
            2000,
            errors);

        ValidateMaximumLength(
            request.LocationLabel,
            nameof(request.LocationLabel),
            200,
            errors);

        ValidateCurrencyCode(
            request.CurrencyCode,
            errors);

        errors.AddRange(
            ProviderPricingRules.ValidatePriceRange(
                request.PriceMin,
                request.PriceMax));

        return errors;
    }

    // Validates a complete effective listing after
    // authorized PATCH values have been resolved.
    public static IReadOnlyList<ValidationResult>
        ValidateEffectiveListing(
            Guid categoryId,
            string listingType,
            string title,
            string? description,
            string? locationLabel,
            decimal? priceMin,
            decimal? priceMax,
            string? currencyCode)
    {
        return ValidateListingCreation(
            new CreateProviderListingRequest
            {
                CategoryId = categoryId,
                ListingType = listingType,
                Title = title,
                Description = description,
                LocationLabel = locationLabel,
                PriceMin = priceMin,
                PriceMax = priceMax,
                CurrencyCode = currencyCode
            });
    }

    public static IReadOnlyList<ValidationResult>
        ValidateListingUpdate(
            UpdateProviderListingRequest request)
    {
        var errors = ValidateAnnotations(request);

        if (request.HasCategoryId &&
            request.CategoryId is null)
        {
            errors.Add(new ValidationResult(
                "Category ID cannot be cleared.",
                new[] { nameof(request.CategoryId) }));
        }

        if (request.HasTitle &&
            request.Title is null)
        {
            errors.Add(new ValidationResult(
                "Listing title cannot be cleared.",
                new[] { nameof(request.Title) }));
        }

        // Nullable database fields do not automatically
        // grant permission to clear their values.
        if (request.HasDescription &&
            request.Description is null)
        {
            errors.Add(new ValidationResult(
                "Description clearing is not currently authorized.",
                new[] { nameof(request.Description) }));
        }

        if (request.HasLocationLabel &&
            request.LocationLabel is null)
        {
            errors.Add(new ValidationResult(
                "Location clearing is not currently authorized.",
                new[] { nameof(request.LocationLabel) }));
        }

        if (request.HasPriceMin &&
            request.PriceMin is null)
        {
            errors.Add(new ValidationResult(
                "Minimum price clearing is not currently authorized.",
                new[] { nameof(request.PriceMin) }));
        }

        if (request.HasPriceMax &&
            request.PriceMax is null)
        {
            errors.Add(new ValidationResult(
                "Maximum price clearing is not currently authorized.",
                new[] { nameof(request.PriceMax) }));
        }

        if (request.HasCurrencyCode &&
            request.CurrencyCode is null)
        {
            errors.Add(new ValidationResult(
                "Currency clearing is not currently authorized.",
                new[] { nameof(request.CurrencyCode) }));
        }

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

        ValidateMaximumLength(
            request.Title,
            nameof(request.Title),
            150,
            errors);

        ValidateMaximumLength(
            request.Description,
            nameof(request.Description),
            2000,
            errors);

        ValidateMaximumLength(
            request.LocationLabel,
            nameof(request.LocationLabel),
            200,
            errors);

        ValidateCurrencyCode(
            request.CurrencyCode,
            errors);

        errors.AddRange(
            ProviderPricingRules.ValidatePriceRange(
                request.PriceMin,
                request.PriceMax));

        ValidateExpectedVersion(
            request.ExpectedVersion,
            errors);

        return errors;
    }

    public static IReadOnlyList<ValidationResult>
        ValidateListingSubmission(
            SubmitListingRequest request)
    {
        var errors = ValidateAnnotations(request);

        ValidateExpectedVersion(
            request.ExpectedVersion,
            errors);

        return errors;
    }
}
