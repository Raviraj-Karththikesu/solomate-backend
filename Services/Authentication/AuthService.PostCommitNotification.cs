namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<PostCommitNotificationOutcome>
        SendPasswordChangedNotificationAfterCommitAsync(
            string email)
    {
        using var deliveryTimeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

        try
        {
            await _emailService
                .SendPasswordChangedNotificationAsync(
                    email,
                    deliveryTimeout.Token);

            return PostCommitNotificationOutcome.Delivered;
        }
        catch (OperationCanceledException)
        {
            return PostCommitNotificationOutcome.NotConfirmed;
        }
        catch (Exception exception)
            when (exception is not OutOfMemoryException)
        {
            // Do not expose provider errors or sensitive
            // notification content to the API consumer.

            return PostCommitNotificationOutcome.NotConfirmed;
        }
    }

    private enum PostCommitNotificationOutcome
    {
        Delivered = 1,
        NotConfirmed = 2
    }
}
