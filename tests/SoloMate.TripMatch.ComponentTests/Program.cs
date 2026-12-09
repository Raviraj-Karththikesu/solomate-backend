using Solo_Mate_backend.Services.ConnectMe;

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
}
var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
Check(TripMatchService.Compare(new[] { a, a, b }, new[] { a, c }, 20) == (7, 1), "Jaccard ignores duplicates and rounds");
Check(TripMatchService.Compare(new[] { a, b }, new[] { a, b }, 10) == (10, 2), "Identical attractions");
Check(TripMatchService.Compare(Array.Empty<Guid>(), Array.Empty<Guid>(), 20) == (0, 0), "Empty sets score zero");
Check(TripMatchService.Compare(new[] { a }, new[] { b }, 10) == (0, 0), "Disjoint sets");
var store = new TripMatchConsentStore();
var grant = new TripMatchConsentStore.Grant(a, b, "trip-v1", "pref-v1", DateTimeOffset.UtcNow.AddHours(2));
Check(store.Get(a) is null, "Default opt-out");
store.Set(grant);
Check(store.IsCurrent(grant) && store.Get(a) == grant, "Explicit consent");
var replacement = grant with { TripId = c };
store.Set(replacement);
Check(!store.IsCurrent(grant) && store.IsCurrent(replacement), "Only one selected trip");
store.Remove(a);
Check(!store.IsCurrent(replacement) && store.Get(a) is null, "Revocation");
store.Set(grant with { ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1) });
Check(store.Get(a) is null, "Expiry");
Check(new TripMatchConsentStore().Get(a) is null, "New host has no consent");
Console.WriteLine("Trip Match component checks passed.");
