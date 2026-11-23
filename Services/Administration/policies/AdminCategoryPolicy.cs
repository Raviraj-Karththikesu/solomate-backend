using System.Text.RegularExpressions;

namespace Solo_Mate_backend.Services.Administration.Policies;

public sealed class AdminCategoryPolicy
{
    private readonly HashSet<string> approvedSlugs;

    public AdminCategoryPolicy(IEnumerable<string> slugs)
    {
        approvedSlugs = new HashSet<string>(
            slugs.Where(IsValidSlug), StringComparer.Ordinal);
    }

    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Length <= 100 &&
        !name.Any(char.IsControl);

    public static bool IsValidSlug(string? slug) =>
        slug is { Length: > 0 and <= 100 } &&
        Regex.IsMatch(slug, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z",
            RegexOptions.CultureInvariant);

    public static bool IsValidVersion(byte[]? version) =>
        version is { Length: 8 };

    public bool CanActivate(string slug, string? safetyRuleCode) =>
        safetyRuleCode is null &&
        approvedSlugs.Contains(slug);
}
