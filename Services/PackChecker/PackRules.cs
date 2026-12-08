using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.PackChecker;

namespace Solo_Mate_backend.Services.PackChecker;

internal static class PackRules
{
    internal const int MaxBodyBytes = 6 * 1024 * 1024;
    private const int MaxPhotoBytes = 200_000;
    private const double DepartureRadiusMeters = 150;

    public static void Validate(SavePackRequest request)
    {
        var trip = request.Trip;
        Require(request.ExpectedRevision is >= 0 and < long.MaxValue, "Invalid revision.");
        Require(trip is { Version: 1 }, "Unsupported packing list version.");
        Require(trip.Mode is "stay" or "out" or "checkout", "Invalid travel mode.");
        Require(Text(trip.Stay, 100) && trip.ManualPlace is { Length: <= 100 }, "Invalid location label.");
        Require(trip.Start != default && trip.Checkout >= trip.Start, "Invalid trip dates.");
        Require(trip.Items is { Length: <= 250 }, "A list supports up to 250 items.");
        Require(request.ConfirmedLeftItemIds is { Length: <= 250 }, "Invalid confirmation list.");
        ValidatePoint(trip.StayPoint);
        ValidatePoint(request.CurrentPhonePoint);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var leftIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in trip.Items)
        {
            Require(item != null && Text(item.Id, 100) && ids.Add(item.Id), "Item identifiers must be present and unique.");
            Require(Text(item.Name, 80) && Text(item.Location, 100) && item.Quantity >= 1, "Invalid item details.");
            Require(item.Category is "Essentials" or "Documents" or "Electronics" or "Clothing" or "Valuables" or "Health", "Unknown item category.");
            Require(item.Status is "packed" or "withMe" or "atStay" or "handover" or "inUse" or "left", "Unknown item status.");
            Require(item.Updated != default, "Item update time is required.");
            Require(item.Status == "handover" ? Text(item.Holder, 80) : item.Holder == null && item.Due == null,
                "Collection details belong to a handover with a recipient.");
            Require(!item.Departed || item.Status == "inUse", "Only an in-use item may be flagged as left at a location.");
            ValidatePoint(item.Point);
            if (item.Status == "left") leftIds.Add(item.Id);
            if (item.Photo is { } photo)
            {
                Require(photo.Length is > 0 and <= ((MaxPhotoBytes + 2) / 3 * 4), "Invalid item photo size.");
                try { Require(Convert.FromBase64String(photo).Length is > 0 and <= MaxPhotoBytes, "Invalid item photo size."); }
                catch (FormatException) { throw new ValidationException("Invalid item photo encoding."); }
            }
        }
        Require(request.ConfirmedLeftItemIds.All(leftIds.Contains), "Confirmation must refer to an intentionally left item.");
    }

    public static PackItem RecordDeparture(PackItem item, SavePackRequest request)
    {
        if (item.Status != "inUse" || item.Departed) return item;
        var away = request.ConfirmDeparture || item.Point is { } origin &&
            request.CurrentPhonePoint is { } phone && DistanceMeters(origin, phone) > DepartureRadiusMeters;
        return away ? item with { Departed = true } : item;
    }

    private static double DistanceMeters(PackPoint a, PackPoint b)
    {
        const double rad = Math.PI / 180;
        var h = Math.Pow(Math.Sin((b.Lat - a.Lat) * rad / 2), 2) + Math.Cos(a.Lat * rad) *
            Math.Cos(b.Lat * rad) * Math.Pow(Math.Sin((b.Lng - a.Lng) * rad / 2), 2);
        return 12_742_000 * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1)));
    }

    private static bool Text(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit;

    private static void ValidatePoint(PackPoint? p) =>
        Require(p == null || p.Lat is >= -90 and <= 90 && p.Lng is >= -180 and <= 180, "Invalid coordinates.");

    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition) throw new ValidationException(message);
    }
}
