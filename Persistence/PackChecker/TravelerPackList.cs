namespace Solo_Mate_backend.Models;

// One offline packing list per traveler, matching the mobile storage boundary.
public sealed class TravelerPackList
{
    public Guid TravelerId { get; set; }
    public long Revision { get; set; }
    public required string TripJson { get; set; }
}
