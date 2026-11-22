namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Internal event identifiers only.
/// No message bodies, exact locations or contact details.
/// Event-specific relationships require server validation.
/// </summary>
public sealed class NotificationEventDataDto
{
    public Guid? ConnectionRequestId { get; init; }

    public Guid? ConnectionId { get; init; }

    public Guid? ConversationId { get; init; }

    public Guid? MessageId { get; init; }

    public Guid? HelpRequestId { get; init; }

    public Guid? HelpOfferId { get; init; }

    public Guid? AssignmentId { get; init; }
}