using System.Text.RegularExpressions;

namespace Solo_Mate_backend.Services.Administration.Policies;

public sealed class AdminCategoryPolicy
{
    /// <summary>
    /// Listing "*" in Administration:ApprovedCategorySlugs lets administrators
    /// activate any category they create. A safety rule still blocks it.
    /// </summary>
    public const string AnySlug = "*";

    private readonly HashSet<string> approvedSlugs;
    private readonly bool anySlug;

    public AdminCategoryPolicy(IEnumerable<string> slugs)
    {
        var list = slugs.ToArray();
        anySlug = list.Contains(AnySlug, StringComparer.Ordinal);
        approvedSlugs = new HashSet<string>(
            list.Where(IsValidSlug), StringComparer.Ordinal);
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
        IsValidSlug(slug) &&
        (anySlug || approvedSlugs.Contains(slug));
}
