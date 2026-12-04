using Solo_Mate_backend.Services.TripPlanning;

var cases = new (string From, string To, bool Allowed)[] {
    ("Pending", "Current", true), ("Pending", "Visited", true),
    ("Pending", "Skipped", true), ("Current", "Visited", true),
    ("Current", "Skipped", true), ("Current", "Current", true),
    ("Visited", "Visited", true), ("Skipped", "Skipped", true),
    ("Visited", "Current", false), ("Skipped", "Visited", false),
    ("Pending", "Pending", false), ("Pending", "Completed", false),
    ("Unknown", "Visited", false), ("Pending", "visited", false)
};
foreach (var item in cases)
    if (TripProgressWriter.CanTransition(item.From, item.To) != item.Allowed)
        throw new Exception($"Transition failed: {item.From} -> {item.To}");
Console.WriteLine($"PASS: {cases.Length} trip progress transition checks.");
