namespace Solo_Mate_backend.Configurations;

internal static class ConnectMeSql
{
    internal const string BinaryCollation = "Latin1_General_100_BIN2";

    // Compare the lowercase GUID "D" representation ordinally, including for Connection ordering.
    internal static string GuidText(string column) =>
        $"LOWER(CONVERT(char(36), [{column}]) COLLATE {BinaryCollation})";

    internal static string RequestPairKey()
    {
        var sender = GuidText("SenderId");
        var recipient = GuidText("RecipientId");
        return $"CONVERT(char(73), CASE WHEN {sender} < {recipient} " +
               $"THEN {sender} + '|' + {recipient} ELSE {recipient} + '|' + {sender} END) " +
               $"COLLATE {BinaryCollation}";
    }

    internal static string Utc(string column) => $"DATEPART(TZOFFSET, [{column}]) = 0";

    // SQL equality pads strings. Reject trailing spaces even on binary-collated varchar columns.
    internal static string ExactCode(string column, string allowedSql) =>
        $"[{column}] IN ({allowedSql}) AND DATALENGTH([{column}]) = LEN([{column}])";
}
