using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;
namespace Solo_Mate_backend.Repositories.ServiceProviders;
/// <summary>
/// Owner-scoped listing mutation preparation using
/// Serializable SQL Server transactions.
/// Approved draft mutations are supported; submission remains gated.
/// </summary>
public sealed class ProviderListingMutationRepository
    : IProviderListingMutationRepository
{
    private readonly AppDbContext _context;
    public ProviderListingMutationRepository(
        AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }
    public async Task<ProviderListingDto> CreateOwnedDraftAsync(
        Guid authenticatedUserId,
        CreateProviderListingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return await ProviderMutationTransaction.ExecuteAsync(
            _context,
            async (context, token) =>
            {
                var profile = await ProviderMutationAccess
                    .RequireOwnedProfileAsync(
                        context, authenticatedUserId, token);
                RequireValid(
                    ProviderInputValidator
                        .ValidateListingCreation(request));
                var categoryId = request.CategoryId!.Value;
                ProviderListingMutationPolicy
                    .RequireCreationAllowed(profile.Status);

                // Validate category eligibility within the
                // same Serializable transaction.
                await RequireActiveCategoryAsync(
                    context, categoryId, token);
                await RequireActiveAttractionAsync(
                    context, request.AttractionId, token);
                var listing = new ProviderListing
                {
                    ListingId = Guid.NewGuid(),
                    ProviderId = profile.ProviderId,
                    CategoryId = categoryId,
                    AttractionId = request.AttractionId,
                    ListingType = request.ListingType,
                    Title = request.Title,
                    Description = request.Description,
                    LocationLabel = request.LocationLabel,
                    PriceMin = request.PriceMin,
                    PriceMax = request.PriceMax,
                    CurrencyCode = request.CurrencyCode,
                    Status = "Draft",
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                context.ProviderListings.Add(listing);
                await context.SaveChangesAsync(token);
                ProviderConcurrencyRules.EncodePersistedVersion(
                    listing.RowVersion);
                return await ProjectAsync(
                    context, authenticatedUserId,
                    listing.ListingId, token);
            },
            cancellationToken);
    }
    public async Task<ProviderListingDto> UpdateOwnedAsync(
        Guid authenticatedUserId,
        Guid listingId,
        UpdateProviderListingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return await ProviderMutationTransaction.ExecuteAsync(
            _context,
            async (context, token) =>
            {
                var profile = await ProviderMutationAccess
                    .RequireOwnedProfileAsync(
                        context, authenticatedUserId, token);
                var listing = await RequireOwnedListingAsync(
                    context, profile.ProviderId,
                    listingId, token);
                var expectedVersion =
                    ProviderConcurrencyRules.RequireMatch(
                        request.ExpectedVersion,
                        listing.RowVersion);
                var patch = ProviderPatchRules.MergeListing(
                    ToEffectiveListing(listing), request);
                var attractionChanged =
                    request.HasAttractionId &&
                    request.AttractionId != listing.AttractionId;

                // Eligibility applies to changes and no-ops.
                ProviderListingMutationPolicy
                    .RequireUpdateAllowed(
                        profile.Status,
                        listing.Status,
                        patch.HasChanges || attractionChanged);

                // Validate the effective category even when
                // the request does not change CategoryId.
                await RequireActiveCategoryAsync(
                    context, patch.Value.CategoryId, token);
                if (attractionChanged)
                {
                    await RequireActiveAttractionAsync(
                        context, request.AttractionId, token);
                }
                if (!patch.HasChanges && !attractionChanged)
                {
                    return await ProjectAsync(
                        context, authenticatedUserId,
                        listing.ListingId, token);
                }
                context.Entry(listing)
                    .Property(item => item.RowVersion)
                    .OriginalValue = expectedVersion;
                listing.CategoryId = patch.Value.CategoryId;
                if (attractionChanged)
                {
                    listing.AttractionId = request.AttractionId;
                }
                listing.Title = patch.Value.Title;
                listing.Description = patch.Value.Description;
                listing.LocationLabel = patch.Value.LocationLabel;
                listing.PriceMin = patch.Value.PriceMin;
                listing.PriceMax = patch.Value.PriceMax;
                listing.CurrencyCode = patch.Value.CurrencyCode;
                // Ownership, ListingType and Status are protected.
                listing.UpdatedAt = GetMutationTimestamp(listing);
                await context.SaveChangesAsync(token);
                RequireNewVersion(
                    expectedVersion, listing.RowVersion);
                return await ProjectAsync(
                    context, authenticatedUserId,
                    listing.ListingId, token);
            },
            cancellationToken);
    }
    public async Task<ProviderListingDto> SubmitOwnedAsync(
        Guid authenticatedUserId,
        Guid listingId,
        SubmitListingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return await ProviderMutationTransaction.ExecuteAsync(
            _context,
            async (context, token) =>
            {
                var profile = await ProviderMutationAccess
                    .RequireOwnedProfileAsync(
                        context, authenticatedUserId, token);
                var listing = await RequireOwnedListingAsync(
                    context, profile.ProviderId,
                    listingId, token);
                RequireValid(
                    ProviderInputValidator
                        .ValidateListingSubmission(request));
                var expectedVersion =
                    ProviderConcurrencyRules.RequireMatch(
                        request.ExpectedVersion,
                        listing.RowVersion);
                RequireValid(
                    ProviderInputValidator.ValidateEffectiveListing(
                        listing.CategoryId,
                        listing.ListingType,
                        listing.Title,
                        listing.Description,
                        listing.LocationLabel,
                        listing.PriceMin,
                        listing.PriceMax,
                        listing.CurrencyCode));
                await RequireActiveCategoryAsync(
                    context, listing.CategoryId, token);
                // Evidence and notification policies are pending.
                // Submission also requires an approved provider.
                // Preserve the unresolved submission policy gate below.
                ProviderListingMutationPolicy
                    .RequireCreationAllowed(profile.Status);
                ProviderListingMutationPolicy
                    .RequireSubmissionAllowed(
                        listing.Status,
                        listing.Description,
                        listing.LocationLabel);
                context.Entry(listing)
                    .Property(item => item.RowVersion)
                    .OriginalValue = expectedVersion;
                // Providers cannot publish directly.
                listing.Status = "PendingReview";
                listing.UpdatedAt = GetMutationTimestamp(listing);
                await context.SaveChangesAsync(token);
                RequireNewVersion(
                    expectedVersion, listing.RowVersion);
                return await ProjectAsync(
                    context, authenticatedUserId,
                    listing.ListingId, token);
            },
            cancellationToken);
    }
    private static async Task<ProviderListing>
        RequireOwnedListingAsync(
            AppDbContext context,
            Guid providerId,
            Guid listingId,
            CancellationToken cancellationToken)
    {
        if (listingId == Guid.Empty)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "A valid listing ID is required.");
        }
        var listing = await context.ProviderListings
            .AsTracking()
            .SingleOrDefaultAsync(
                item =>
                    item.ListingId == listingId &&
                    item.ProviderId == providerId,
                cancellationToken);
        return listing ??
            throw new ProviderOperationException(
                ProviderOperationError.NotFound,
                "Listing not found.");
    }
    private static async Task RequireActiveCategoryAsync(
        AppDbContext context,
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        if (categoryId == Guid.Empty)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "A valid service category is required.");
        }
        var active = await context.ServiceCategories
            .AsNoTracking()
            .AnyAsync(
                category =>
                    category.CategoryId == categoryId &&
                    category.IsActive,
                cancellationToken);
        if (!active)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "The selected service category is unavailable.");
        }
    }
    /// <summary>
    /// A listing may point at one catalogue place (or none). The place must
    /// exist and be active: providers cannot attach content to a hidden or
    /// unknown place.
    /// </summary>
    private static async Task RequireActiveAttractionAsync(
        AppDbContext context,
        Guid? attractionId,
        CancellationToken cancellationToken)
    {
        if (attractionId is null)
        {
            return;
        }

        var active = attractionId != Guid.Empty &&
            await context.Attractions
                .AsNoTracking()
                .AnyAsync(
                    attraction =>
                        attraction.AttractionId == attractionId &&
                        attraction.IsActive,
                    cancellationToken);
        if (!active)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "The selected place is unavailable.");
        }
    }

    private static EffectiveProviderListing ToEffectiveListing(
        ProviderListing listing)
    {
        return new EffectiveProviderListing(
            listing.CategoryId,
            listing.ListingType,
            listing.Title,
            listing.Description,
            listing.LocationLabel,
            listing.PriceMin,
            listing.PriceMax,
            listing.CurrencyCode);
    }
    private static async Task<ProviderListingDto> ProjectAsync(
        AppDbContext context,
        Guid authenticatedUserId,
        Guid listingId,
        CancellationToken cancellationToken)
    {
        var repository = new ProviderListingRepository(context);
        var result = await repository.GetOwnedListingAsync(
            authenticatedUserId,
            listingId,
            cancellationToken);
        return result ??
            throw new InvalidOperationException(
                "Unable to project the persisted owned listing.");
    }
    private static DateTimeOffset GetMutationTimestamp(
        ProviderListing listing)
    {
        var now = DateTimeOffset.UtcNow;
        if (listing.UpdatedAt > now)
        {
            now = listing.UpdatedAt;
        }
        return now.ToUniversalTime();
    }
    private static void RequireNewVersion(
        byte[] expectedVersion,
        byte[]? persistedVersion)
    {
        ProviderConcurrencyRules.EncodePersistedVersion(
            persistedVersion);
        if (expectedVersion.AsSpan()
                .SequenceEqual(persistedVersion!))
        {
            throw new InvalidOperationException(
                "A persisted listing change did not generate a new rowversion.");
        }
    }
    private static void RequireValid(
        IReadOnlyList<ValidationResult> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }
        throw new ProviderOperationException(
            ProviderOperationError.InvalidInput,
            string.Join(
                "; ",
                errors.Select(error =>
                    error.ErrorMessage ?? "Invalid field.")));
    }
}
