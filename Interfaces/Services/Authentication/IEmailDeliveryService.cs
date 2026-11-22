namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IEmailDeliveryService
{
    Task SendAsync(
        EmailDeliveryMessage message,
        CancellationToken cancellationToken = default);
}

public sealed class EmailDeliveryMessage
{
    public required string RecipientEmail { get; init; }

    public required string Subject { get; init; }

    public required string Body { get; init; }
}
