using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed record TripWritePolicy(
    string InitialTripStatus,
    string InitialStopStatus,
    IReadOnlyCollection<string> AllowedTravelModes,
    IReadOnlyCollection<string> EditableStatuses,
    bool AllowReplaceItineraryChildren,
    bool AllowGpsStorage);
