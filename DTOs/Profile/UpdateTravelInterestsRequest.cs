using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Profile;

public sealed class UpdateTravelInterestsRequest
{
    [Required]
    public required IReadOnlyCollection<Guid> InterestIds
    {
        get;
        init;
    }
}
