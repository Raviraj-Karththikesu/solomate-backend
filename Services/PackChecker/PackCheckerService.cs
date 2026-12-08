using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Solo_Mate_backend.DTOs.PackChecker;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.PackChecker;

public sealed class PackRevisionConflictException() : Exception("The packing list changed. Refresh before saving.");

public sealed class PackCheckerService(IPackCheckerRepository repository, TimeProvider clock) : IPackCheckerService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<PackListResponse> ReadAsync(Guid travelerId, CancellationToken ct)
    {
        var saved = await repository.ReadAsync(travelerId, ct);
        return Response(saved?.Revision ?? 0, Decode(saved));
    }

    public async Task<PackListResponse> SaveAsync(Guid travelerId, SavePackRequest request, CancellationToken ct)
    {
        PackRules.Validate(request);
        var trip = request.Trip with
        {
            Items = request.Trip.Items.Select(i => PackRules.RecordDeparture(i, request)).ToArray()
        };
        var json = JsonSerializer.Serialize(trip, Json);
        var current = await repository.ReadAsync(travelerId, ct);
        var next = request.ExpectedRevision + 1;
        // A lost response or simultaneous retry may already have committed this exact revision.
        if (current?.Revision == next && current.TripJson == json) return Response(next, trip);
        if ((current?.Revision ?? 0) != request.ExpectedRevision) throw new PackRevisionConflictException();

        var alreadyLeft = Decode(current)?.Items.Where(i => i.Status == "left").Select(i => i.Id).ToHashSet() ?? [];
        alreadyLeft.UnionWith(request.ConfirmedLeftItemIds);
        if (trip.Items.Any(i => i.Status == "left" && !alreadyLeft.Contains(i.Id)))
            throw new ValidationException("Confirm each item intentionally left behind.");

        if (!await repository.TrySaveAsync(travelerId, request.ExpectedRevision, json, ct))
        {
            var winner = await repository.ReadAsync(travelerId, ct);
            if (winner?.Revision != next || winner.TripJson != json) throw new PackRevisionConflictException();
        }
        return Response(next, trip);
    }

    private static PackTrip? Decode(TravelerPackList? row) =>
        row == null ? null : JsonSerializer.Deserialize<PackTrip>(row.TripJson, Json)
            ?? throw new InvalidOperationException("Unreadable packing list.");

    private PackListResponse Response(long revision, PackTrip? trip)
    {
        var items = trip?.Items ?? [];
        var ready = items.Count(i => i.Status is "packed" or "withMe");
        var confirmed = ready + items.Count(i => i.Status == "left");
        var warnings = items.Where(i => i.Status is "inUse" or "atStay" or "handover")
            .Where(i => trip!.Mode == "checkout" || i.Status == "inUse" && i.Departed).Select(i => i.Id).ToArray();
        var now = clock.GetUtcNow();
        var reminders = items.Where(i => i.Status == "handover").Select(i =>
        {
            var due = i.Due ?? trip!.Checkout;
            return new PackReturnReminder(i.Id, i.Holder!, due, due <= now);
        }).ToArray();
        return new(revision, trip, new(items.Length, ready, confirmed,
            items.Length > 0 && confirmed == items.Length, warnings, reminders));
    }
}
