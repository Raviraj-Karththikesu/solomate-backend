using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class UpdateProviderProfileRequest
{
    public string? BusinessName
    {
        get => _businessName;
        init
        {
            _businessName = value;
            HasBusinessName = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasBusinessName { get; private set; }

    private string? _businessName;

    public string? Description
    {
        get => _description;
        init
        {
            _description = value;
            HasDescription = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasDescription { get; private set; }

    private string? _description;

    [Required]
    public string? ExpectedVersion { get; init; }
}
