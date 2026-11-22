using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

public interface IVerificationChallengeRepository
{
    Task<VerificationChallenge?> GetByIdAsync(
        Guid challengeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VerificationChallenge>> GetUnconsumedByUserAndPurposeAsync(
        Guid userId,
        string purpose,
        CancellationToken cancellationToken = default);

    Task<VerificationChallenge?> GetLatestByUserAndPurposeAsync(
        Guid userId,
        string purpose,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        VerificationChallenge challenge,
        CancellationToken cancellationToken = default);

    Task<VerificationChallenge?> GetReadOnlyByIdAsync(
        Guid challengeId,
        CancellationToken cancellationToken = default);


    Task<VerificationChallenge?> GetFreshByIdAsync(
        Guid challengeId,
        CancellationToken cancellationToken = default);
}
