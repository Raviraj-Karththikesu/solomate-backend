using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class ProfileManagementService
    : IProfileManagementService
{
    private readonly IProfileManagementRepository
        _profileRepository;

    private readonly IProfileService
        _identityService;

    public ProfileManagementService(
        IProfileManagementRepository profileRepository,
        IProfileService identityService)
    {
        _profileRepository = profileRepository;
        _identityService = identityService;
    }

    // PRESERVE EXISTING IDENTITY FUNCTIONALITY

    public Task<ProfileIdentityResponse> GetIdentityAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(userId);

        return _identityService.GetIdentityAsync(
            userId,
            cancellationToken);
    }

    // GET EXISTING FULL PROFILE

    public async Task<ProfileResponse> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(userId);

        var profile =
            await _profileRepository.GetProfileAsync(
                userId,
                cancellationToken);

        if (profile is null)
        {
            throw new NotFoundException(
                "Traveler profile not found.");
        }

        return profile;
    }

    // EXPLICIT PROFILE CREATION

    public async Task<ProfileResponse> CreateProfileAsync(
        Guid userId,
        CreateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(userId);

        ArgumentNullException.ThrowIfNull(request);

        ProfileServiceValidation.EnsureValid(
            ProfileInputValidator.Validate(request));

        var result =
            await _profileRepository.CreateProfileAsync(
                userId,
                request.DisplayName,
                request.CountryCode,
                request.City,
                request.Bio,
                cancellationToken);

        return result.Status switch
        {
            ProfileWriteStatus.Created
                when result.Profile is not null
                    => result.Profile,

            ProfileWriteStatus.NotFound
                => throw new NotFoundException(
                    "Traveler account not found."),

            ProfileWriteStatus.Conflict
                => throw new ProfileConflictException(
                    "A profile already exists."),

            _ => throw new InvalidOperationException(
                "Unexpected profile creation result.")
        };
    }

    // UPDATE PROFILE WITH EXPECTED ROWVERSION

    public async Task<ProfileResponse> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(userId);

        ArgumentNullException.ThrowIfNull(request);

        ProfileServiceValidation.EnsureValid(
            ProfileInputValidator.Validate(request));

        if (!ProfileInputValidator.TryDecodeRowVersion(
                request.RowVersion,
                out var expectedRowVersion))
        {
            throw new ValidationException(
                "RowVersion must be a valid Base64-encoded eight-byte value.");
        }

        var result =
            await _profileRepository.UpdateProfileAsync(
                userId,
                request.DisplayName,
                request.CountryCode,
                request.City,
                request.Bio,
                expectedRowVersion,
                cancellationToken);

        return result.Status switch
        {
            ProfileWriteStatus.Updated
                when result.Profile is not null
                    => result.Profile,

            ProfileWriteStatus.NotFound
                => throw new NotFoundException(
                    "Traveler profile not found."),

            ProfileWriteStatus.Conflict
                => throw new ProfileConflictException(
                    "The profile has changed. Retrieve the latest profile before updating."),

            _ => throw new InvalidOperationException(
                "Unexpected profile update result.")
        };
    }
}
