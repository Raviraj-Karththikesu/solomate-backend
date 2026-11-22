using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Contracts;

namespace Solo_Mate_backend.Services.HelpMe.Cancellation;

public sealed record HelpCancellationContext
{
    public required HelpActorContext Actor { get; init; }

    public required HelpRequestSnapshot Request { get; init; }

    public HelpAssignmentSnapshot? Assignment { get; init; }

    public required HelpCancellationAction Action { get; init; }
}
