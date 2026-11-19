namespace SoloMate.BuildingBlocks.Application;

/// <summary>Describes a stable application error without transport concerns.</summary>
public sealed record Error(string Code, string Description)
{
    public static readonly Error None = new(string.Empty, string.Empty);
}
