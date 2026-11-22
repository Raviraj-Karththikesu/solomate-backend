namespace Solo_Mate_backend.Models;

public class HelpFeedback
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid HelpRequestId { get; init; }

    public Guid RaterUserId { get; init; }

    public Guid HelperUserId { get; init; }

    public int Stars { get; init; }

    public string? Comment { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}
