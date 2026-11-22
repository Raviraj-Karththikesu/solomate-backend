namespace Solo_Mate_backend.Services.HelpMe.Validation;

public sealed record HelpValidationError(
    string Field,
    string Code);
