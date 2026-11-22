namespace Solo_Mate_backend.Services.HelpMe.Transactions;

public sealed class HelpTransactionResult<TResult>
{
    private HelpTransactionResult(
        bool shouldCommit,
        TResult? value,
        string? failureCode)
    {
        ShouldCommit = shouldCommit;
        Value = value;
        FailureCode = failureCode;
    }

    public bool ShouldCommit { get; }

    public TResult? Value { get; }

    public string? FailureCode { get; }

    public static HelpTransactionResult<TResult> Commit(
        TResult value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return new HelpTransactionResult<TResult>(
            true,
            value,
            null);
    }

    public static HelpTransactionResult<TResult> Rollback(
        string failureCode)
    {
        if (string.IsNullOrWhiteSpace(failureCode))
        {
            throw new ArgumentException(
                "A failure code is required.",
                nameof(failureCode));
        }

        return new HelpTransactionResult<TResult>(
            false,
            default,
            failureCode);
    }
}
