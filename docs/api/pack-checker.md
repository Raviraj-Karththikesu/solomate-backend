# Pack Checker API

The signed-in traveler owns one checklist. The mobile app can keep its offline list and sync a complete snapshot after a single edit or a batch. The server stores the list in SQL Server and derives checkout warnings and return reminders at read time. Device location comes from the phone when it records an update.

## Development setup

The feature defaults to disabled. Use the existing Development JWT settings and the same SoloMate SQL database as authentication. Apply the shared migrations through the existing database setup first. With `ConnectionStrings__SoloMate` set to the intended database, run this command from the backend root:

```powershell
dotnet ef database update --project Persistence/PackChecker --startup-project . --context PackCheckerDbContext
```

Then start the API with `PackChecker__Enabled=true`. The module owns `TravelerPackLists` and `__PackCheckerMigrationsHistory`. It references the existing `Users.UserId` and leaves the shared EF history intact. The host never applies schema changes on startup. Enabling the feature before its table exists returns HTTP 503 from the packing endpoint.

## Read

`GET /api/v1/me/pack-checker` takes a Traveler bearer token. A new traveler gets HTTP 200, revision 0, a null trip, and an empty summary. An existing traveler receives the last saved trip plus the current summary. The response is private and marked no-store. Each warning ID or reminder item ID refers to an entry in the trip.

## Save or sync

`PUT /api/v1/me/pack-checker` accepts a JSON object. Use the revision returned by the last read. A successful save returns the same response shape as GET. Keep stable item IDs across devices and requests. Omitting an item from a newer snapshot deletes it from the list.

```json
{
  "expectedRevision": 0,
  "trip": {
    "version": 1,
    "mode": "out",
    "stay": "Ella Mountain Stay",
    "stayPoint": { "lat": 6.8667, "lng": 81.0466 },
    "start": "2026-12-08T08:00:00+05:30",
    "checkout": "2026-12-10T11:00:00+05:30",
    "manualPlace": "",
    "items": [
      {
        "id": "passport-1", "name": "Passport", "status": "handover",
        "updated": "2026-12-08T09:30:00+05:30", "category": "Documents",
        "important": true, "location": "Front desk", "holder": "Reception"
      }
    ]
  }
}
```

- Travel modes are `stay`, `out`, and `checkout`. Item statuses are `packed`, `withMe`, `atStay`, `handover`, `inUse`, and `left`.
- Send timestamps in ISO 8601 with an explicit UTC offset or `Z`. When uploading existing Flutter local timestamps, convert the parsed device time to UTC before serialization.
- The trip and item fields follow the mobile version-1 format. An item can include quantity, category, priority (`important`), location label, phone point, departure flag, and an optional base64 photo. Limits are 250 items, 200,000 decoded bytes per photo and a 6 MiB HTTP body.
- A handover requires a recipient (`holder`). Its optional `due` defaults to checkout. Clear holder and due when the item is received. Never upload identity document scans.
- Supply a fresh, consented `currentPhonePoint` on the request to flag in-use belongings more than 150 m from their recorded phone point. Alternatively send `confirmDeparture: true` after manual departure confirmation. Neither action switches travel mode. The app can also sync a departure already confirmed offline.
- On transition to `left`, include the item ID in `confirmedLeftItemIds` after user confirmation. Packing or carrying an item clears its warning. The empty list never reports All Set.
- Ready means packed or with the traveler. Confirmed also counts items intentionally left. Checkout warns for every unresolved item. During an outing, items at the stay are safe, and handover reminders remain visible. Deadline checks use the server clock.
- An identical retry of the most recent write returns its existing revision. HTTP 409 means another write won. Fetch the latest list, reconcile it with the pending offline edits, and submit with the new revision. Invalid input returns 400. An anonymous caller gets 401 and other roles get 403.

## Verify locally

`dotnet run --project tests/SoloMate.PackChecker.Tests` starts temporary loopback API processes and creates a uniquely named SQL Server LocalDB fixture with synthetic travelers and sessions. It checks the switch, shared readiness, migration isolation, authorization, list isolation, departure, handover, checkout, and concurrent writes.

On Windows with Flutter on PATH, append `-- --flutter "<path to solomate-flutter>"` to run the mobile checkout journey against that fixture as well. Use a Flutter checkout containing `test/live/pack_checker_live.dart` and run `flutter pub get` there first. The runner creates a temporary loopback TLS certificate, starts the real API, and passes a short-lived fixture session to the Flutter test.
