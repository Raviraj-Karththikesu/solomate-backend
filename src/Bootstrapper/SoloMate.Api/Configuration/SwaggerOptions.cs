namespace SoloMate.Api.Configuration;

public sealed class SwaggerOptions
{
    public const string SectionName = "Swagger";

    public string Title { get; init; } = "SoloMate API";

    public string Version { get; init; } = "v1";

    public string Description { get; init; } = "SoloMate modular monolith backend API.";
}
