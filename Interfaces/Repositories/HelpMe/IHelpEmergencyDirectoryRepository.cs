using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelpEmergencyDirectoryRepository
{
    Task<IReadOnlyList<EmergencyContactResponseDto>>
        GetVerifiedActiveContactsAsync(
            string countryCode,
            CancellationToken cancellationToken);
}
