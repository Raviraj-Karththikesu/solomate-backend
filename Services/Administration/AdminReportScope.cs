using System.Collections.Frozen;

namespace Solo_Mate_backend.Services.Administration;

/// <summary>Approved report producers supplied by the composition root, never by an API caller.</summary>
public sealed class AdminReportScope(IEnumerable<string> approvedOrigins)
{
    internal readonly FrozenSet<string> Origins = approvedOrigins.ToFrozenSet(StringComparer.Ordinal);
}
