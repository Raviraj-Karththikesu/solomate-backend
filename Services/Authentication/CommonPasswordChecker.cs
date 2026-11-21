using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class CommonPasswordChecker
    : ICommonPasswordChecker
{
    private readonly HashSet<string> _blockedPasswords;

    public CommonPasswordChecker(
        IEnumerable<string> blockedPasswords)
    {
        ArgumentNullException.ThrowIfNull(blockedPasswords);

        _blockedPasswords = new HashSet<string>(
            blockedPasswords.Where(
                password => !string.IsNullOrWhiteSpace(password)),
            StringComparer.OrdinalIgnoreCase);

        if (_blockedPasswords.Count == 0)
        {
            throw new InvalidOperationException(
                "An approved password blocklist is required.");
        }
    }

    public bool IsCommonPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        return _blockedPasswords.Contains(password);
    }
}
