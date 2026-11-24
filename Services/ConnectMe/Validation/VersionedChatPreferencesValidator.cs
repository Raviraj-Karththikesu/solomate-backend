using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class VersionedChatPreferencesValidator
{
    public static byte[]? ValidateUpdate(
        Guid actorId,
        Guid connectionId,
        VersionedChatPreferencesRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        if (!request.IsPinned.HasValue &&
            !request.IsMuted.HasValue &&
            !request.IsArchived.HasValue &&
            !request.MarkedUnread.HasValue)
        {
            throw new ValidationException(
                "At least one chat preference must be provided.");
        }

        return PreferenceVersionValidator
            .ParseExpectedVersion(
                request.ExpectedVersion);
    }
}
