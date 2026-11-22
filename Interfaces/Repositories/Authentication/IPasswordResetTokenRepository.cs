using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

public interface IPasswordResetTokenRepository
{
    Task<PasswordResetToken?> GetByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PasswordResetToken>> GetUnusedByUserAndPurposeAsync(
        Guid userId,
        string purpose,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        PasswordResetToken resetToken,
        CancellationToken cancellationToken = default);

    Task<PasswordResetToken?> GetFreshByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default);


    Task<PasswordResetToken?> GetReadOnlyByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default);

}
