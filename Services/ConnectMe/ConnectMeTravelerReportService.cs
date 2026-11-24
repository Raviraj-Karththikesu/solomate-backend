using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe;

public sealed class ConnectMeTravelerReportService
{
    private readonly ConnectMeTravelerReportRepository _repository;

    public ConnectMeTravelerReportService(
        ConnectMeTravelerReportRepository repository)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));
    }

    public Task<ReportTravelerResponseDto> ReportTravelerAsync(
        Guid currentUserId,
        ReportTravelerRequestDto request,
        CancellationToken cancellationToken = default)
    {
        TravelerReportValidator.ValidateReport(
            currentUserId, request);

        return _repository.CreateAsync(
            currentUserId, request, cancellationToken);
    }
}