using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class UpdateProviderListingRequest
{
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

    public Guid? AttractionId
    {
        get => _attractionId;
        init
        {
            _attractionId = value;
            HasAttractionId = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasAttractionId { get; private set; }

    private Guid? _attractionId;

    public string? Title
    {
        get => _title;
        init
        {
            _title = value;
            HasTitle = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasTitle { get; private set; }

    private string? _title;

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

    public decimal? PriceMin
    {
        get => _priceMin;
        init
        {
            _priceMin = value;
            HasPriceMin = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasPriceMin { get; private set; }

    private decimal? _priceMin;

    public decimal? PriceMax
    {
        get => _priceMax;
        init
        {
            _priceMax = value;
            HasPriceMax = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasPriceMax { get; private set; }

    private decimal? _priceMax;

    public string? CurrencyCode
    {
        get => _currencyCode;
        init
        {
            _currencyCode = value;
            HasCurrencyCode = true;
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasCurrencyCode { get; private set; }

    private string? _currencyCode;

    [Required]
    public string? ExpectedVersion { get; init; }
}
