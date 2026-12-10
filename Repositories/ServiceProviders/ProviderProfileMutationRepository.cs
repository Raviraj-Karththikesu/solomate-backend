using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;
namespace Solo_Mate_backend.Repositories.ServiceProviders;
/// <summary>
/// Implements owner-scoped profile mutation preparation
/// inside a Serializable transaction.
///
/// Persistence remains fail-closed until the applicable
/// centralized mutation policies receive approval.
/// </summary>
public sealed class ProviderProfileMutationRepository
    : IProviderProfileMutationRepository
{
    private readonly AppDbContext _context;
    public ProviderProfileMutationRepository(
        AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }
    public async Task<ProviderProfileDto> CreateOwnedAsync(
        Guid authenticatedUserId,
        CreateProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await ProviderMutationTransaction.ExecuteAsync(
                _context,
                async (context, token) =>
                {
                    await ProviderMutationAccess
                        .RequireActiveProviderAsync(
                            context,
                            authenticatedUserId,
                            token);

                    RequireValid(
                        ProviderInputValidator
                            .ValidateProfileCreation(request));

                    var exists = await context.ProviderProfiles
                        .AsNoTracking()
                        .AnyAsync(
                            item => item.OwnerUserId ==
                                authenticatedUserId,
                            token);

                    if (exists)
                    {
                        throw new ProviderOperationException(
                            ProviderOperationError.Conflict,
                            "A provider profile already exists.");
                    }

                    await RequireActiveCategoryAsync(
                        context,
                        request.CategoryId,
                        token);

                    var profile = new ProviderProfile
                    {
                        ProviderId = Guid.NewGuid(),
                        OwnerUserId = authenticatedUserId,
                        BusinessName = request.BusinessName!,
                        Description = request.Description,

                        CategoryId = request.CategoryId,

                        LocationLabel = ProviderInputValidator
                            .CleanOptional(request.LocationLabel),

                        ContactEmail = ProviderInputValidator
                            .CleanOptional(request.ContactEmail),

                        ContactPhone = ProviderInputValidator
                            .CleanOptional(request.ContactPhone),
                        Status = "Draft",
                        SubmittedAt = null,
                        UpdatedAt = DateTimeOffset.UtcNow
                    };

                    context.ProviderProfiles.Add(profile);

                    await context.SaveChangesAsync(token);

                    ProviderConcurrencyRules
                        .EncodePersistedVersion(
                            profile.RowVersion);

                    return await ProjectAsync(
                        context, profile, token);
                },
                cancellationToken);
        }
        catch (DbUpdateException error)
            when (error.InnerException is
                Microsoft.Data.SqlClient.SqlException sql &&
                sql.Number is 2601 or 2627 or 1205)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Profile creation conflicts with another operation.");
        }
        catch (Microsoft.Data.SqlClient.SqlException error)
            when (error.Number == 1205)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Concurrent profile creation conflict. Reload and retry.");
        }
    }

    public async Task<ProviderProfileDto> UpdateOwnedAsync(
        Guid authenticatedUserId,
        UpdateProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return await ProviderMutationTransaction
            .ExecuteAsync(
                _context,
                async (context, token) =>
                {
                    var profile = await ProviderMutationAccess
                        .RequireOwnedProfileAsync(
                            context,
                            authenticatedUserId,
                            token);
                    var expectedVersion =
                        ProviderConcurrencyRules.RequireMatch(
                            request.ExpectedVersion,
                            profile.RowVersion);
                    var existing =
                        new EffectiveProviderProfile(
                            profile.BusinessName,
                            profile.Description,
                            profile.CategoryId,
                            profile.LocationLabel,
                            profile.ContactEmail,
                            profile.ContactPhone);
                    var patch =
                        ProviderPatchRules.MergeProfile(
                            existing,
                            request);
                    // Mandatory policy boundary.
                    // No mutations may bypass this check.
                    ProviderProfileMutationPolicy
                        .RequireUpdateAllowed(
                            profile.Status,
                            patch.HasChanges);
                    // This path is prepared for a future
                    // explicitly approved eligibility policy.
                    if (!patch.HasChanges)
                    {
                        // Preserve UpdatedAt and RowVersion.
                        // Do not call SaveChangesAsync.
                        return await ProjectAsync(
                            context,
                            profile,
                            token);
                    }
                    context.Entry(profile)
                        .Property(item => item.RowVersion)
                        .OriginalValue = expectedVersion;
                    profile.BusinessName =
                        patch.Value.BusinessName;
                    profile.Description =
                        patch.Value.Description;

                    if (patch.Value.CategoryId != profile.CategoryId)
                    {
                        await RequireActiveCategoryAsync(
                            context,
                            patch.Value.CategoryId,
                            token);
                    }

                    profile.CategoryId =
                        patch.Value.CategoryId;

                    profile.LocationLabel =
                        patch.Value.LocationLabel;

                    profile.ContactEmail =
                        patch.Value.ContactEmail;

                    profile.ContactPhone =
                        patch.Value.ContactPhone;
                    profile.UpdatedAt =
                        GetMutationTimestamp(profile);
                    await context.SaveChangesAsync(token);
                    RequireNewVersion(
                        expectedVersion,
                        profile.RowVersion);
                    return await ProjectAsync(
                        context,
                        profile,
                        token);
                },
                cancellationToken);
    }
    public async Task<ProviderProfileDto> SubmitOwnedAsync(
        Guid authenticatedUserId,
        SubmitProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return await ProviderMutationTransaction
            .ExecuteAsync(
                _context,
                async (context, token) =>
                {
                    var profile = await ProviderMutationAccess
                        .RequireOwnedProfileAsync(
                            context,
                            authenticatedUserId,
                            token);
                    RequireValid(
                        ProviderInputValidator
                            .ValidateProfileSubmission(
                                request));
                    var expectedVersion =
                        ProviderConcurrencyRules.RequireMatch(
                            request.ExpectedVersion,
                            profile.RowVersion);
                    RequireValid(
                        ProviderInputValidator
                            .ValidateEffectiveProfile(
                                profile.BusinessName,
                                profile.Description));
                    // Reject invalid lifecycle transitions
                    // and unresolved evidence requirements.
                    ProviderProfileMutationPolicy
                        .RequireSubmissionAllowed(
                            profile.Status,
                            profile.Description);
                    // Prepared transition only.
                    // The policy above currently blocks
                    // all otherwise eligible submissions.
                    context.Entry(profile)
                        .Property(item => item.RowVersion)
                        .OriginalValue = expectedVersion;
                    var now =
                        GetMutationTimestamp(profile);
                    profile.Status = "PendingReview";
                    profile.SubmittedAt = now;
                    profile.UpdatedAt = now;
                    await context.SaveChangesAsync(token);
                    RequireNewVersion(
                        expectedVersion,
                        profile.RowVersion);
                    return await ProjectAsync(
                        context,
                        profile,
                        token);
                },
                cancellationToken);
    }
    private static async Task<ProviderProfileDto>
        ProjectAsync(
            AppDbContext context,
            ProviderProfile profile,
            CancellationToken cancellationToken)
    {
        // Read provider-visible feedback only.
        // Never retrieve internal administrative notes.
        var feedback =
            await context.ProviderReviewDecisions
                .AsNoTracking()
                .Where(review =>
                    review.ProviderId == profile.ProviderId)
                .OrderByDescending(review =>
                    review.CreatedAt)
                .ThenByDescending(review =>
                    review.DecisionId)
                .Select(review =>
                    review.Reason)
                .FirstOrDefaultAsync(cancellationToken);

        var categoryName = profile.CategoryId is { } categoryId
            ? await context.ServiceCategories
                .AsNoTracking()
                .Where(category => category.CategoryId == categoryId)
                .Select(category => category.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        return new ProviderProfileDto
        {
            ProviderId = profile.ProviderId,
            BusinessName = profile.BusinessName,
            Description = profile.Description,
            CategoryId = profile.CategoryId,
            CategoryName = categoryName,
            LocationLabel = profile.LocationLabel,
            ContactEmail = profile.ContactEmail,
            ContactPhone = profile.ContactPhone,
            Status = profile.Status,
            Version =
                ProviderConcurrencyRules
                    .EncodePersistedVersion(
                        profile.RowVersion),
            ReviewFeedback = feedback,
            // No editable fields advertised until
            // the exact edit policy receives approval.
            AllowedEditFields = ProviderProfileMutationPolicy.GetAllowedEditFields(profile.Status)
        };
    }
    /// <summary>A chosen business category must exist and be active.</summary>
    private static async Task RequireActiveCategoryAsync(
        AppDbContext context,
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        if (categoryId is not { } id)
        {
            return;
        }

        var active = await context.ServiceCategories
            .AsNoTracking()
            .AnyAsync(
                category => category.CategoryId == id && category.IsActive,
                cancellationToken);

        if (!active)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "Choose an active business category.");
        }
    }

    private static DateTimeOffset GetMutationTimestamp(
        ProviderProfile profile)
    {
        var now = DateTimeOffset.UtcNow;
        if (profile.UpdatedAt > now)
        {
            now = profile.UpdatedAt;
        }
        if (profile.SubmittedAt is { } submittedAt &&
            submittedAt > now)
        {
            now = submittedAt;
        }
        return now.ToUniversalTime();
    }
    private static void RequireNewVersion(
        byte[] expectedVersion,
        byte[]? persistedVersion)
    {
        ProviderConcurrencyRules
            .EncodePersistedVersion(persistedVersion);
        if (expectedVersion.AsSpan()
                .SequenceEqual(persistedVersion!))
        {
            throw new InvalidOperationException(
                "A persisted profile change did not generate a new rowversion.");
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
                    error.ErrorMessage ??
                    "Invalid field.")));
    }
}
