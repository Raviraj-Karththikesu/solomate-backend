using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class PersonalEmergencyContactService
    : IPersonalEmergencyContactService
{
    private readonly IPersonalEmergencyContactRepository
        _repository;

    public PersonalEmergencyContactService(
        IPersonalEmergencyContactRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
    }

    // GET ALL OWN CONTACTS

    public async Task<IReadOnlyList<EmergencyContactResponse>> GetAllAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        var contacts = await _repository.GetAllAsync(
            ownerUserId,
            cancellationToken);

        if (contacts is null)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }

        return contacts;
    }

    // GET A SPECIFIC OWN CONTACT

    public async Task<EmergencyContactResponse> GetByIdAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ProfileServiceValidation.EnsureResourceId(
            contactId,
            nameof(contactId));

        var contact = await _repository.GetByIdAsync(
            ownerUserId,
            contactId,
            cancellationToken);

        if (contact is null)
        {
            throw new NotFoundException(
                "Emergency contact not found.");
        }

        return contact;
    }

    // CREATE OWN CONTACT

    public async Task<EmergencyContactResponse> CreateAsync(
        Guid ownerUserId,
        CreateEmergencyContactRequest request,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ArgumentNullException.ThrowIfNull(request);

        ProfileServiceValidation.EnsureValid(
            ProfileInputValidator.Validate(request));

        var contact = await _repository.CreateAsync(
            ownerUserId,
            request,
            cancellationToken);

        if (contact is null)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }

        return contact;
    }

    // UPDATE OWN CONTACT

    public async Task<EmergencyContactResponse> UpdateAsync(
        Guid ownerUserId,
        Guid contactId,
        UpdateEmergencyContactRequest request,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ProfileServiceValidation.EnsureResourceId(
            contactId,
            nameof(contactId));

        ArgumentNullException.ThrowIfNull(request);

        ProfileServiceValidation.EnsureValid(
            ProfileInputValidator.Validate(request));

        var contact = await _repository.UpdateAsync(
            ownerUserId,
            contactId,
            request,
            cancellationToken);

        if (contact is null)
        {
            throw new NotFoundException(
                "Emergency contact not found.");
        }

        return contact;
    }

    // DELETE OWN CONTACT

    public async Task DeleteAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ProfileServiceValidation.EnsureResourceId(
            contactId,
            nameof(contactId));

        var deleted = await _repository.DeleteAsync(
            ownerUserId,
            contactId,
            cancellationToken);

        if (!deleted)
        {
            throw new NotFoundException(
                "Emergency contact not found.");
        }
    }
}
