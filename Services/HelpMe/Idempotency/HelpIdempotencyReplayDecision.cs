namespace Solo_Mate_backend.Services.HelpMe.Idempotency;

public enum HelpIdempotencyReplayDecision
{
    Denied = 0,

    NewOperation = 1,

    ReplayCommittedResult = 2,

    PayloadConflict = 3,

    UncommittedOperation = 4,

    InvalidRecord = 5
}
