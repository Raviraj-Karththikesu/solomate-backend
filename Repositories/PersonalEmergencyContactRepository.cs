using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class PersonalEmergencyContactRepository
    : IPersonalEmergencyContactRepository
{
    private readonly AppDbContext _dbContext;

    public PersonalEmergencyContactRepository(
        AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // READ ALL OWN CONTACTS

    public async Task<IReadOnlyList<EmergencyContactResponse>?> GetAllAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return null;
        }

        var contacts = await _dbContext
            .PersonalEmergencyContacts
            .AsNoTracking()
            .Where(item =>
                item.OwnerUserId == ownerUserId)
            .OrderBy(item => item.Name)
            .ThenBy(item => item.ContactId)
            .Select(item => new EmergencyContactResponse
            {
                ContactId = item.ContactId,
                Name = item.Name,
                PhoneNumber = item.PhoneNumber,
                CountryCode = item.CountryCode
            })
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return contacts.AsReadOnly();
    }

    // READ ONE OWN CONTACT

    public Task<EmergencyContactResponse?> GetByIdAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default)
    {
        return (
            from user in ProfileOwnerAccess
                .EligibleTravelers(
                    _dbContext,
                    ownerUserId)

            join contact in _dbContext
                .PersonalEmergencyContacts
                .AsNoTracking()

                on user.UserId equals contact.OwnerUserId

            where contact.ContactId == contactId

            select new EmergencyContactResponse
            {
                ContactId = contact.ContactId,
                Name = contact.Name,
                PhoneNumber = contact.PhoneNumber,
                CountryCode = contact.CountryCode
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    // CREATE CONTACT

    public async Task<EmergencyContactResponse?> CreateAsync(
        Guid ownerUserId,
        CreateEmergencyContactRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return null;
        }

        var contact = new PersonalEmergencyContact
        {
            ContactId = Guid.NewGuid(),

            // Never obtain ownership from client data.
            OwnerUserId = ownerUserId,

            Name = request.Name,

            PhoneNumber = request.PhoneNumber,

            CountryCode = request.CountryCode
        };

        _dbContext.PersonalEmergencyContacts.Add(
            contact);

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return Map(contact);
        }
        finally
        {
            _dbContext.Entry(contact).State =
                EntityState.Detached;
        }
    }

    // UPDATE OWN CONTACT

    public async Task<EmergencyContactResponse?> UpdateAsync(
        Guid ownerUserId,
        Guid contactId,
        UpdateEmergencyContactRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return null;
        }

        var affectedRows = await _dbContext
            .PersonalEmergencyContacts

            .Where(item =>
                item.OwnerUserId == ownerUserId &&
                item.ContactId == contactId)

            .ExecuteUpdateAsync(
                setters => setters

                    .SetProperty(
                        item => item.Name,
                        request.Name)

                    .SetProperty(
                        item => item.PhoneNumber,
                        request.PhoneNumber)

                    .SetProperty(
                        item => item.CountryCode,
                        request.CountryCode),

                cancellationToken);

        if (affectedRows == 0)
        {
            return null;
        }

        if (affectedRows != 1)
        {
            throw new DbUpdateConcurrencyException(
                "Unexpected emergency contact update count.");
        }

        var response = new EmergencyContactResponse
        {
            ContactId = contactId,
            Name = request.Name,
            PhoneNumber = request.PhoneNumber,
            CountryCode = request.CountryCode
        };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }

    // DELETE OWN CONTACT

    public async Task<bool> DeleteAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return false;
        }

        var affectedRows = await _dbContext
            .PersonalEmergencyContacts

            .Where(item =>
                item.OwnerUserId == ownerUserId &&
                item.ContactId == contactId)

            .ExecuteDeleteAsync(
                cancellationToken);

        if (affectedRows > 1)
        {
            throw new DbUpdateConcurrencyException(
                "Unexpected emergency contact delete count.");
        }

        await transaction.CommitAsync(
            cancellationToken);

        return affectedRows == 1;
    }

    private static EmergencyContactResponse Map(
        PersonalEmergencyContact contact)
    {
        return new EmergencyContactResponse
        {
            ContactId = contact.ContactId,
            Name = contact.Name,
            PhoneNumber = contact.PhoneNumber,
            CountryCode = contact.CountryCode
        };
    }
}
