namespace SoloMate.BuildingBlocks.Application.Exceptions;

/// <summary>Base type for expected application-layer failures.</summary>
public abstract class ApplicationExceptionBase : Exception
{
    protected ApplicationExceptionBase(string message)
        : base(message)
    {
    }
}
