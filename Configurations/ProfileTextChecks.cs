namespace Solo_Mate_backend.Configurations;

internal static class ProfileTextChecks
{
    // Unicode White_Space ranges for SQL LIKE. NCHAR keeps control characters out of generated SQL.
    private const string WhitespacePattern =
        "N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + " +
        "NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + " +
        "NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%'";

    internal static string Nonblank(string columnName) =>
        $"[{columnName}] COLLATE Latin1_General_100_BIN2 LIKE ({WhitespacePattern})";

    internal const string CountryCodeFormat =
        "[CountryCode] COLLATE Latin1_General_100_BIN2 LIKE N'[A-Z][A-Z]'";
}
