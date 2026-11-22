namespace Solo_Mate_backend.Services.HelpMe.Validation;

public sealed class HelpValidationResult
{
    internal HelpValidationResult(
        IEnumerable<HelpValidationError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        Errors = Array.AsReadOnly(
            errors.Distinct().ToArray());
    }

    public IReadOnlyList<HelpValidationError> Errors
    {
        get;
    }

    public bool IsValid => Errors.Count == 0;
}
