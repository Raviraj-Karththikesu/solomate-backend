
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminUserListQuery
{
    public string? Search { get; set; }

    [EnumDataType(typeof(UserRole))]
    public UserRole? Role { get; set; }

    public bool? IsActive { get; set; }

    [Required]
    [RegularExpression("^(newest|oldest)$")]
    public string Sort { get; set; } = "newest";

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}
