namespace SoloMate.Api.Configuration;

public sealed class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "SoloMateCorsPolicy";

    public string[] AllowedOrigins { get; init; } = [];

    public bool AllowCredentials { get; init; }
}
