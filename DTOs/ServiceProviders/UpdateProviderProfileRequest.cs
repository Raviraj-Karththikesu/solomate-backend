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

    public Guid? CategoryId
    {
        get => _categoryId;
        init
        {
            _categoryId = value;
            HasCategoryId = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasCategoryId { get; private set; }

    private Guid? _categoryId;

    public string? LocationLabel
    {
        get => _locationLabel;
        init
        {
            _locationLabel = value;
            HasLocationLabel = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasLocationLabel { get; private set; }

    private string? _locationLabel;

    public string? ContactEmail
    {
        get => _contactEmail;
        init
        {
            _contactEmail = value;
            HasContactEmail = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasContactEmail { get; private set; }

    private string? _contactEmail;

    public string? ContactPhone
    {
        get => _contactPhone;
        init
        {
            _contactPhone = value;
            HasContactPhone = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasContactPhone { get; private set; }

    private string? _contactPhone;

    [Required]
    public string? ExpectedVersion { get; init; }
}
