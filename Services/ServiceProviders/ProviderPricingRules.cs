using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderPricingRules
{
    public static IReadOnlyList<ValidationResult> ValidatePriceRange(
        decimal? priceMin,
        decimal? priceMax)
    {
        var errors = new List<ValidationResult>();

        if (priceMin is < 0)
        {
            errors.Add(new ValidationResult(
                "Minimum price cannot be negative.",
                new[] { "PriceMin" }));
        }

        if (priceMax is < 0)
        {
            errors.Add(new ValidationResult(
                "Maximum price cannot be negative.",
                new[] { "PriceMax" }));
        }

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

    public static IReadOnlyList<ValidationResult> ValidateUpdatedPriceRange(
        decimal? existingPriceMin,
        decimal? existingPriceMax,
        UpdateProviderListingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var effectivePriceMin =
            request.PriceMin ?? existingPriceMin;

        var effectivePriceMax =
            request.PriceMax ?? existingPriceMax;

        return ValidatePriceRange(
            effectivePriceMin,
            effectivePriceMax);
    }
}
