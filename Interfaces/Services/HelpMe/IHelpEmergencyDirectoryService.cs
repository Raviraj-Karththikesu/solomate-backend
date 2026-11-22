using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpEmergencyDirectoryService
{
    Task<IReadOnlyList<EmergencyContactResponseDto>>
        GetVerifiedContactsAsync(
            string countryCode,
            CancellationToken cancellationToken);
}
