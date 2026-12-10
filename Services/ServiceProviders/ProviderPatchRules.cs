using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Immutable effective profile field values.
/// Excludes ownership, status and concurrency metadata.
/// </summary>
public sealed record EffectiveProviderProfile(
    string BusinessName,
    string? Description,
    Guid? CategoryId = null,
    string? LocationLabel = null,
    string? ContactEmail = null,
    string? ContactPhone = null);

/// <summary>
/// Immutable effective listing field values.
/// ListingType is retained from the existing record.
/// </summary>
public sealed record EffectiveProviderListing(
    Guid CategoryId,
    string ListingType,
    string Title,
    string? Description,
    string? LocationLabel,
    decimal? PriceMin,
    decimal? PriceMax,
    string? CurrencyCode);

/// <summary>
/// Validated effective field values and change detection.
/// </summary>
public sealed record ProviderPatchResult<T>(
    T Value,
    bool HasChanges);

/// <summary>
/// Resolves supplied PATCH values without modifying
/// tracked entities or performing database writes.
///
/// Authorization, lifecycle, eligibility and concurrency
/// checks remain mandatory in the mutation operation.
/// </summary>
public static class ProviderPatchRules
{
    public static ProviderPatchResult<EffectiveProviderProfile>
        MergeProfile(
            EffectiveProviderProfile existing,
            UpdateProviderProfileRequest request)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(request);

        RequireValid(
            ProviderInputValidator.ValidateProfileUpdate(
                request));

        var effective = existing with
        {
            BusinessName = request.HasBusinessName
                ? request.BusinessName!
                : existing.BusinessName,

            Description = request.HasDescription
                ? request.Description
                : existing.Description,

            // Business details may be cleared by sending null or blank.
            CategoryId = request.HasCategoryId
                ? request.CategoryId
                : existing.CategoryId,

            LocationLabel = request.HasLocationLabel
                ? ProviderInputValidator.CleanOptional(request.LocationLabel)
                : existing.LocationLabel,

            ContactEmail = request.HasContactEmail
                ? ProviderInputValidator.CleanOptional(request.ContactEmail)
                : existing.ContactEmail,

            ContactPhone = request.HasContactPhone
                ? ProviderInputValidator.CleanOptional(request.ContactPhone)
                : existing.ContactPhone
        };

        RequireValid(
            ProviderInputValidator.ValidateEffectiveProfile(
                effective.BusinessName,
                effective.Description));

        RequireValid(
            ProviderInputValidator.ValidateBusinessDetails(
                effective.CategoryId,
                effective.LocationLabel,
                effective.ContactEmail,
                effective.ContactPhone));

        return new ProviderPatchResult<EffectiveProviderProfile>(
            effective,
            effective != existing);
    }

    public static ProviderPatchResult<EffectiveProviderListing>
        MergeListing(
            EffectiveProviderListing existing,
            UpdateProviderListingRequest request)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(request);

        RequireValid(
            ProviderInputValidator.ValidateListingUpdate(
                request));

        var effective = existing with
        {
            CategoryId = request.HasCategoryId
                ? request.CategoryId!.Value
                : existing.CategoryId,

            Title = request.HasTitle
                ? request.Title!
                : existing.Title,

            Description = request.HasDescription
                ? request.Description
                : existing.Description,

            LocationLabel = request.HasLocationLabel
                ? request.LocationLabel
                : existing.LocationLabel,

            PriceMin = request.HasPriceMin
                ? request.PriceMin
                : existing.PriceMin,

            PriceMax = request.HasPriceMax
                ? request.PriceMax
                : existing.PriceMax,

            CurrencyCode = request.HasCurrencyCode
                ? request.CurrencyCode
                : existing.CurrencyCode
        };

        // Validate the entire effective record,
        // including prices retained from persistence.
        RequireValid(
            ProviderInputValidator.ValidateEffectiveListing(
                effective.CategoryId,
                effective.ListingType,
                effective.Title,
                effective.Description,
                effective.LocationLabel,
                effective.PriceMin,
                effective.PriceMax,
                effective.CurrencyCode));

        return new ProviderPatchResult<EffectiveProviderListing>(
            effective,
            effective != existing);
    }

    private static void RequireValid(
        IReadOnlyList<ValidationResult> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }

        var message = string.Join(
            "; ",
            errors.Select(error =>
                error.ErrorMessage ?? "Invalid field."));

        throw new ProviderOperationException(
            ProviderOperationError.InvalidInput,
            message);
    }
}
