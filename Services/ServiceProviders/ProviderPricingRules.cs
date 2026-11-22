using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderPricingRules
{
    // Maximum representable positive SQL decimal(18,2).
    public const decimal MaximumSupportedPrice =
        9999999999999999.99m;

    private static void ValidatePrice(
        decimal? price,
        string fieldName,
        List<ValidationResult> errors)
    {
        if (!price.HasValue)
        {
            return;
        }

        var value = price.Value;

        if (value < 0)
        {
            errors.Add(new ValidationResult(
                "Price cannot be negative.",
                new[] { fieldName }));

            return;
        }

        if (value > MaximumSupportedPrice)
        {
            errors.Add(new ValidationResult(
                "Price exceeds the supported decimal(18,2) range.",
                new[] { fieldName }));

            return;
        }

        // Compare only. Never persist a silently rounded value.
        if (decimal.Round(value, 2) != value)
        {
            errors.Add(new ValidationResult(
                "Price cannot contain more than two significant decimal places.",
                new[] { fieldName }));
        }
    }

    public static IReadOnlyList<ValidationResult>
        ValidatePriceRange(
            decimal? priceMin,
            decimal? priceMax)
    {
        var errors = new List<ValidationResult>();

        ValidatePrice(priceMin, "PriceMin", errors);
        ValidatePrice(priceMax, "PriceMax", errors);

        if (priceMin.HasValue &&
            priceMax.HasValue &&
            priceMin.Value > priceMax.Value)
        {
            errors.Add(new ValidationResult(
                "Minimum price cannot exceed maximum price.",
                new[] { "PriceMin", "PriceMax" }));
        }

        return errors;
    }

    // Preserved for compatibility with existing regression tests.
    // Do not use this legacy merge method for presence-aware PATCH.
    public static IReadOnlyList<ValidationResult>
        ValidateUpdatedPriceRange(
            decimal? existingPriceMin,
            decimal? existingPriceMax,
            UpdateProviderListingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValidatePriceRange(
            request.PriceMin ?? existingPriceMin,
            request.PriceMax ?? existingPriceMax);
    }
}
