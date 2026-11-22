using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class PasswordPolicyService
    : IPasswordPolicyService
{
    private const int MinimumLength = 15;
    private const int MaximumLength = 128;

    private readonly ICommonPasswordChecker _commonPasswordChecker;
    private readonly ICompromisedPasswordChecker _compromisedPasswordChecker;

    public PasswordPolicyService(
        ICommonPasswordChecker commonPasswordChecker,
        ICompromisedPasswordChecker compromisedPasswordChecker)
    {
        _commonPasswordChecker = commonPasswordChecker
            ?? throw new ArgumentNullException(
                nameof(commonPasswordChecker));

        _compromisedPasswordChecker = compromisedPasswordChecker
            ?? throw new ArgumentNullException(
                nameof(compromisedPasswordChecker));
    }

    public async Task<PasswordPolicyResult> ValidateAsync(
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(password))
        {
            return Invalid("Password is required.");
        }

        if (password.Length < MinimumLength ||
            password.Length > MaximumLength)
        {
            return Invalid(
                "Password must contain 15 to 128 characters.");
        }

        if (_commonPasswordChecker.IsCommonPassword(password))
        {
            return Invalid(
                "Choose a less commonly used password.");
        }

        var status = await _compromisedPasswordChecker.CheckAsync(
            password,
            cancellationToken);

        return status switch
        {
            CompromisedPasswordStatus.NotFound =>
                new PasswordPolicyResult
                {
                    IsValid = true
                },

            CompromisedPasswordStatus.Compromised =>
                Invalid(
                    "This password is unsafe. Choose another password."),

            _ => Invalid(
                "Password security verification is temporarily unavailable.")
        };
    }

    private static PasswordPolicyResult Invalid(string error)
    {
        return new PasswordPolicyResult
        {
            IsValid = false,
            Errors = new[] { error }
        };
    }
}
