using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.PackChecker;

public sealed record PackPoint([property: JsonRequired] double Lat, [property: JsonRequired] double Lng);

public sealed record PackItem
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Status { get; init; }
    [JsonConverter(typeof(PackInstantConverter))]
    public required DateTimeOffset Updated { get; init; }
    public string Category { get; init; } = "Essentials";
    public int Quantity { get; init; } = 1;
    public bool Important { get; init; }
    public string Location { get; init; } = "Location not recorded";
    public PackPoint? Point { get; init; }
    public string? Holder { get; init; }
    [JsonConverter(typeof(OptionalPackInstantConverter))]
    public DateTimeOffset? Due { get; init; }
    public bool Departed { get; init; }
    public string? Photo { get; init; }
}

public sealed record PackTrip
{
    public required int Version { get; init; }
    public required string Mode { get; init; }
    public required string Stay { get; init; }
    public PackPoint? StayPoint { get; init; }
    public string ManualPlace { get; init; } = "";
    [JsonConverter(typeof(PackInstantConverter))]
    public required DateTimeOffset Start { get; init; }
    [JsonConverter(typeof(PackInstantConverter))]
    public required DateTimeOffset Checkout { get; init; }
    public required PackItem[] Items { get; init; }
}

public sealed record SavePackRequest
{
    public required long ExpectedRevision { get; init; }
    public required PackTrip Trip { get; init; }
    public string[] ConfirmedLeftItemIds { get; init; } = [];
    public PackPoint? CurrentPhonePoint { get; init; }
    public bool ConfirmDeparture { get; init; }
}

public sealed record PackReturnReminder(string ItemId, string Holder, DateTimeOffset CollectBy, bool IsDue);
public sealed record PackingSummary(int Total, int Ready, int Confirmed, bool AllSet,
    string[] WarningItemIds, PackReturnReminder[] ReturnReminders);
public sealed record PackListResponse(long Revision, PackTrip? Trip, PackingSummary Summary);
