using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.Services.ConnectMe;
static void Check(bool value, string title)
{
    if (!value) throw new Exception("FAIL: " + title);
    Console.WriteLine("PASS: " + title);
}
var store = new NearMeConsentStore();
var now = DateTimeOffset.UtcNow;
var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
Check(store.Get(a, now).Active is null, "Default opt-out");
Check(!NearMeConsentStore.ValidCell(-1, 10) && !NearMeConsentStore.ValidCell(1, 3600), "Invalid grid bounds");
var grant = store.Start(a, 968, 2598, "v1", now);
var other = store.Start(b, 968, 2598, "v2", now);
store.Start(c, 969, 2598, "v3", now);
Check(store.SameArea(grant, now).Select(x => x.UserId).SequenceEqual(new[] { b }), "Only other consenting users in same cell");
store.Revoke(b, now);
Check(store.SameArea(grant, now).Length == 0 && !store.IsCurrent(other, now), "Revoked users disappear");
try { store.Start(b, 969, 2598, "v2", now); throw new Exception("FAIL: cooldown"); }
catch (ValidationException) { Console.WriteLine("PASS: no area switching during window"); }
Check(store.Get(b, now).RetryAt == now.AddMinutes(15), "Cooldown retained");
Check(store.Get(a, now.AddMinutes(15)).Active is null, "Expiry");
Check(store.Start(b, 969, 2598, "v2", now.AddMinutes(15)).LongitudeCell == 2598, "New consent after expiry");
Check(new NearMeConsentStore().Get(a, now).Active is null, "No persistent location");
