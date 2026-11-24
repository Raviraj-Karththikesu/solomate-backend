using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MessageHistoryRequestDto
{
    public string? Cursor { get; init; }

    [Range(1, 50)]
    public int Limit { get; init; } = 20;

    [Range(typeof(long), "0", "9223372036854775807")]
    public long? AfterSequence { get; init; }

    [DisplayFormat(ConvertEmptyStringToNull = false)]
    [StringLength(100)]
    public string? Search { get; init; }

    [DisplayFormat(ConvertEmptyStringToNull = false)]
    [StringLength(16)]
    public string? Kind { get; init; }
}