namespace Solo_Mate_backend.Services.TripPlanning;

/// <summary>
/// The public town starting points the app offers (TripAnchor in the app).
/// They are valid even when the Locations catalogue has no row for a town,
/// so planning a trip works in every district. Never add private locations.
/// </summary>
public static class PublicTownPoints
{
    private static readonly HashSet<(decimal Latitude, decimal Longitude)> Points =
    [
        (6.9344m, 79.8503m), // Colombo Fort
        (7.2906m, 80.6337m), // Kandy city
        (6.0268m, 80.217m), // Galle Fort
        (6.9497m, 80.7891m), // Nuwara Eliya
        (6.8667m, 81.0466m), // Ella
        (8.3114m, 80.4037m), // Anuradhapura
        (7.957m, 80.7603m), // Sigiriya
        (8.5874m, 81.2152m), // Trincomalee
        (9.6615m, 80.0255m), // Jaffna
        (5.948m, 80.459m), // Mirissa
        (7.287608m, 81.664803m), // Ampara
        (6.984758m, 81.056478m), // Badulla
        (7.717226m, 81.702046m), // Batticaloa
        (7.089961m, 79.99943m), // Gampaha
        (6.123372m, 81.120508m), // Hambantota
        (6.57932m, 79.964755m), // Kalutara
        (7.251508m, 80.346358m), // Kegalle
        (9.38338m, 80.400167m), // Kilinochchi
        (7.483636m, 80.366614m), // Kurunegala
        (8.977802m, 79.909308m), // Mannar
        (7.467594m, 80.623205m), // Matale
        (5.949419m, 80.535314m), // Matara
        (6.86952m, 81.345384m), // Monaragala
        (9.269853m, 80.814535m), // Mullaitivu
        (7.932938m, 81.008198m), // Polonnaruwa
        (8.034214m, 79.835236m), // Puttalam
        (6.693136m, 80.386484m), // Ratnapura
        (8.759352m, 80.500078m), // Vavuniya
    ];

    public static bool Contains(decimal latitude, decimal longitude) =>
        Points.Contains((latitude, longitude));
}
