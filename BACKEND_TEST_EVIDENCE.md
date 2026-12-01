# Backend Test Evidence

All commands were run in `C:\Users\RAVI\Documents\SoloMate-Backend-Completion` on 2026-11-29.

## Baseline (`908a7c2`, before any change)

| Command | Result |
|---|---|
| `dotnet restore Solo_Mate-backend.slnx` | exit 0 |
| `dotnet build Solo_Mate-backend.slnx --no-restore` | Build succeeded, 0 warnings, 0 errors |
| `dotnet ef migrations has-pending-model-changes` | "No changes have been made to the model since the last migration." |
| `dotnet run --project tests/SoloMate.Jwt.ComponentTests` | exit 0, 61 checks passed |
| `dotnet run --project tests/SoloMate.TripPlanning.ControllerTests` | exit 0, 28/28 |
| `dotnet run --project tests/SoloMate.TripPlanning.ComponentTests` | exit 0, Failed: 0 |
| `dotnet run --project tests/SoloMate.TripPlanning.HomeAdapterTests` | exit 0, 5/5 |
| `dotnet run --project tests/SoloMate.Administration.Tests -- --account-components` | exit 0, 67 checks |
| `dotnet run --project tests/SoloMate.Administration.Tests` (default mode) | **FAIL (pre-existing):** `model-created SQL schema inventory (55, 95, 222, 134)` vs. expected `(54, 92, 215, 130)`. The assertion predates the 8th migration (`AccountRestrictionFoundation`). Created isolated DB `SoloMate_Admin_Test_ed908cdc376c4ef2b66087ba70744d29`. Assertion **not modified**. |
| `dotnet run --project tests/SoloMate.Administration.Tests -- --release08-check` | **BLOCKED:** "Verified LocalDB server identity must be supplied." (`SOLOMATE_ADMIN_APPROVED_SERVER`) |

## After Work Package 1 (Authentication API)

| Command | Result |
|---|---|
| `dotnet build Solo_Mate-backend.slnx` | Build succeeded, 0 warnings, 0 errors |
| `dotnet run --project tests/SoloMate.Authentication.ControllerTests` | exit 0, **36/36**. Database touched: NO. Tokens printed: NO |
| Jwt component / TripPlanning ×3 / Admin components | all exit 0, same counts as baseline |

The new 36-check harness covers:

- **Contract:** `[NonController]` retained; the exact 10 routes; only `logout` requires `[Authorize]`; every action takes a `CancellationToken`.
- **Feature provider:** disabled removes the controller; enabled adds it exactly once.
- **Success mapping:** 200 for challenges and tokens, 204 for verify-email, reset-password and logout; `Cache-Control: no-store`; the cancellation token is forwarded.
- **Negative paths:** anonymous, duplicate-sub, malformed-sub and empty-sub logout get 403 without reaching the service; all 11 `AuthErrorCode`s map to the correct status with `application/problem+json`; 429 sets `Retry-After`; Google stays at 503; foreign exceptions and cancellation are not swallowed.
- **Fail-closed configuration:** registration is rejected for a missing, short or malformed OTP secret, a missing blocklist, missing rate limits, an invalid rule, an incomplete mandatory set, or an unknown operation. An approved email provider is not overwritten. Unconfigured email and Google providers raise `OperationUnavailable`.
- **In-process HTTP** (loopback Kestrel, random per-run signing key):
  - A disabled host returns 404.
  - Anonymous login returns 200.
  - A malformed or empty body returns 400 before the service runs.
  - Anonymous logout returns 401, and an expired token returns 401.
  - A valid bearer token returns 204 with the correct subject.
  - Error bodies are `problem+json` and do not echo the email or password.
  - Swagger lists all 10 operations.

**Defect found and fixed by these tests:** a class-level
`[Produces("application/json")]` was overwriting the mapper's
`application/problem+json` on error responses. It was removed.

## Not executed (environment)

| Suite | Reason |
|---|---|
| `SoloMate.Jwt.SqlServerTests` | Its fixed catalogue `SoloMate_Raviraj_JwtIntegration_HelpMe_20261122` already exists, and the harness stops rather than reuse it (by design) |
| `SoloMate.TripPlanning.SqlServerTests` / `SqlWriteTests` / `ConcurrentSqlTests` | Catalogue `SoloMate_TripPlanning_Release08_Test` is absent |
| `SoloMate.ConnectMe.RuntimeTests` | Catalogue `SoloMate_Prasanna_ConnectMe_Release08` is absent |
| Administration `--release08-*` | `SOLOMATE_ADMIN_APPROVED_SERVER` not supplied |

## After Work Package 2 (HelpMe)

| Command | Result |
|---|---|
| `dotnet run --project tests/SoloMate.HelpMe.SqlTests` (run 1) | exit 0, **113 checks, 11/11 scenarios**. DB `SoloMate_HelpMe_Test_5d8ec97c0e68473ca2538ac7901fcf8d` |
| `dotnet run --project tests/SoloMate.HelpMe.SqlTests` (run 2, stability) | exit 0, **113 checks, 11/11 scenarios**. DB `SoloMate_HelpMe_Test_583fee9a6e424eab88bbccef855af5e3` |
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| Auth controller / Jwt component / TripPlanning x3 / Admin components | 36/36, 61, 28/28, pass, 5/5, 67: all unchanged from baseline |

Each HelpMe run creates a new uniquely named LocalDB catalogue from the
approved EF model (`CreateTablesAsync`, which applies no migrations), seeds
synthetic accounts only, and leaves the catalogue in place.

Coverage maps to the Task 03 acceptance tests:

- **Configuration:** module registration fails closed when categories are missing, a category is lowercase, or the JWT runtime is off.
- **HT-01:** a valid create reaches WAITING_ACCEPTANCE in round 1. Rejected cases: an unapproved category, a description under 10 characters, an unknown account, and a non-traveler role. The response never carries coordinates.
- **HT-02:** out-of-radius, blocked, restricted, stale-location, helping-mode-off, wrong-category and self helpers are excluded. An offer push is queued only for push-consented helpers. Discovery returns the real eligible count as rounded straight-line distances.
- **Idempotency:** an identical retry replays the result with no second row. The same key with a different payload returns 409. A second active request returns 409. A rolled-back operation leaves no idempotency record.
- **HT-03:** two parallel accepts produce exactly one 200 and one 409, one assignment row, the losing offer WITHDRAWN, and one assignment notification.
- **HT-05 and HT-07:**
  - A stale version returns 409, and a non-recipient gets 404.
  - Only the assigned helper can set ON_THE_WAY, then ARRIVED. Skipping a step returns 409, and an early completion returns 409.
  - Only the requester can complete. A retry with the same key replays; a new key returns 409.
  - Feedback rejects 6 stars and 201-character comments, the helper cannot rate, and feedback is accepted only once.
- **HT-06:** only the requester can cancel. Cancelling sets CancelledAt, stops location sharing, withdraws offers, records the reason in history, and queues notifications (queued, not delivered). A terminal request cannot be cancelled again. Request Again gets a new id.
- **Helper withdrawal:** the requester cannot withdraw. A withdrawal cancels both the request and the assignment without automatic reassignment and queues the requester notification.
- **HT-11 and HT-14:**
  - Turning Helping Mode OFF withdraws pending offers; a stale version returns 409.
  - A helper cannot become available while the mode is OFF, and the mode needs initialized preferences.
  - Turning it ON and sending a heartbeat makes the helper usable.
  - Skills are replaced as a set, and an unapproved skill is rejected.
- **HT-04:**
  - Round 1 at 2 km, round 2 at 5 km, then round 3 at 10 km offers the far helper.
  - An unanswered offer becomes EXPIRED and the request UNFULFILLED, and a late accept is rejected.
  - The 5-minute deadline marks a request EXPIRED and stops location sharing.
  - One worker cycle runs.
- **Emergency directory:** returns 503 with no invented numbers; an invalid country returns 400.
- **HTTP** (loopback Kestrel, real module and database, random signing key):
  - Anonymous calls return 401, and the SERVICE_PROVIDER role returns 403.
  - Categories are served from configuration.
  - Invalid input returns 400 problem+json with field codes; create returns 201 with Location; a second active request returns 409.
  - A forged TRAVELER role on a provider account is rejected by the database actor check.
  - The events feed returns 200, cancel returns 200, an unknown status returns 400, and the emergency directory returns 503.
  - Swagger lists all 20 HelpMe route templates.

**Defects found and fixed by these tests:**
1. The assignment read-model query was not translatable by EF: it filtered after projecting into a record.
2. The request transition rejected the approved cancellation path from ACCEPTED, ON_THE_WAY and ARRIVED.
3. History rows written in the same instant had no defined order. A tiebreak on `NewRequestStatus` fixes this, because request statuses only move forward.
4. A notification contract conflict (C-1) blocked every offer. It is bridged in the outbox adapter.

## After Work Package 3 (Notifications)

| Command | Result |
|---|---|
| `dotnet run --project tests/SoloMate.Notifications.SqlTests` (run 1) | exit 0, **74 checks, 9/9 scenarios**. DB `SoloMate_Notifications_Test_041817ceefe142f0bf491e9ebb420ce3` |
| `dotnet run --project tests/SoloMate.Notifications.SqlTests` (run 2) | exit 0, **74 checks, 9/9 scenarios**. DB `SoloMate_Notifications_Test_67965fbd5db346148909e674c612ea2d` |
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| HelpMe SQL (after the Notifications changes) | 113/113, 11/11 scenarios |
| Auth controller / Jwt component / TripPlanning x3 / Admin components | 36/36, 61, 28/28, pass, 5/5, 67: unchanged |

Events come from the **real HelpMe producer**. Push uses a scripted fake transport with no network and synthetic tokens.

- **Configuration:** registration fails closed without the JWT runtime or without an approved worker cadence. The default push transport is unconfigured.
- **Outbox to inbox:**
  - Each event is processed into exactly one inbox row per eligible recipient; internal `help.request.available` creates none. Summaries are generic.
  - A device with an active session gets Pending attempt 1. A recipient with no device gets a Suppressed `NO_ACTIVE_DEVICE` record.
  - A replayed event creates no duplicate row.
- **Quarantine:** an unknown type, an unsupported schema version and a forged relationship are each quarantined with a sanitized code and create no notifications. Processing failures back off and quarantine after 3 retries.
- **Inbox:**
  - Returns the owned items with an unread count and a signed boundary, newest first.
  - Cursor paging is stable (2 + 1), and a cursor only works for the account and filter it was issued for.
  - Mark-read is idempotent and preserves the original ReadAt; a foreign notification returns 404.
  - Read-all marks only notifications at or before its boundary; later arrivals stay unread. Another account's boundary returns 404, and an expired boundary returns 409 BOUNDARY_EXPIRED.
- **Targets and preferences:** an expired offer target resolves as unavailable with no identifiers, and a foreign target returns 404. Unsaved preferences report push off with Version 0. Saving increments the version and a stale version returns 409. The master switch OFF preserves category settings.
- **Devices:**
  - Tokens are stored encrypted with a 32-byte hash.
  - A login on another account rebinds the installation with a new generation, so the new user inherits nothing. Another account cannot deactivate it.
  - Deactivation is idempotent, and a token moved to a new installation supersedes the old one. Non-Android platforms are rejected.
  - Registration needs an active session, and sign-out revokes that session's registrations.
- **Delivery:**
  - With no provider configured, nothing is sent. Provider acceptance is recorded, but not treated as read.
  - Each push carries the decrypted token and a generic payload only.
  - A 503 produces FailedTransient plus a new RetryPending row 30 s later (with up to 20% jitter). Attempts are capped at four sends, ending in RETRY_EXHAUSTED.
  - UNREGISTERED deactivates only that registration. A category opt-out after queueing produces Suppressed while keeping the inbox record.
  - An expired lease becomes UnknownOutcome plus one successor, and a late worker cannot finalize a replaced lease.
- **Worker:** one cycle runs the event, delivery and recovery steps.
- **HTTP:**
  - Anonymous calls return 401. The wrong role, a missing `sid` and a revoked session all return 403.
  - An empty inbox returns 200. An invalid filter, a limit above 50 and a malformed boundary each return 400 problem+json, and an unknown id returns 404 on mark-read.
  - Preferences return 409 on a stale version, 200 on success, and 400 on missing flags.
  - Device registration returns 200, and deactivating twice returns 204 both times.
  - Swagger lists all 6 route templates and there is no public send endpoint.

**Defects found and fixed by these tests:**
1. A correlated session-eligibility subquery was not translatable by EF. The predicate is now inlined in `NotificationSessions.ActiveDevices`.
2. A read-all boundary could be issued before its own snapshot, because per-user CreatedAt can run a few ticks ahead of the clock.
3. A dead query and an unreachable summary lookup in the delivery path. The content catalog now provides `CategoryFor` and `SummaryFor`.

## After Work Package 4 (Google Maps adapters)

| Command | Result |
|---|---|
| `dotnet run --project tests/SoloMate.GoogleMaps.AdapterTests` | exit 0, **28/28**. Network: NONE (scripted handler). Real key: NONE. Billing: NONE. LIVE_EXECUTION: **NOT RUN** (no approved key) |
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| TripPlanning Controller / Component / HomeAdapter | 28/28, pass, 5/5: unchanged |
| Auth controller / Jwt component / Admin components | 36/36, 61, 67: unchanged |
| HelpMe SQL / Notifications SQL | 113/113, 74/74: unchanged |

Coverage:

- **Routes request:** a POST to `computeRoutes` with the key in a header (never the URL) and the exact minimal field mask. It sends `DRIVE`, `TRAFFIC_UNAWARE` and `METRIC`, with no alternatives and no billed waypoint optimization, keeping waypoints in the traveler's manual order.
- **Routes parsing:**
  - Leg values are summed into totals, durations are rounded up, and the polyline is included with the estimate warnings.
  - A zero-length leg that the JSON omits counts as 0 m only when its duration is present.
  - A leg without a duration makes the route Partial, with no totals or polyline.
  - A leg-count mismatch, no routes, or a malformed duration gives Unavailable.
- **Routes failures:**
  - HTTP 400, 403, 429 and 500 give Unavailable with a sanitized warning; the provider body, and therefore the key, is never echoed.
  - A timeout, a transport failure or malformed JSON gives Unavailable.
  - Caller cancellation propagates.
  - App-facing validation matches the existing adapters: WALK, invalid coordinates and more than 48 stops are rejected. 26–48 stops return Unavailable without calling the provider.
- **Places:**
  - Details use a GET with the field mask and language/region, mapping name, address, coordinates and Maps URI.
  - Unsafe place IDs are rejected without a call. A 404 or a missing location gives Unavailable.
  - Text search sends a bias circle and region and drops results without a location. An empty result is Available with a warning, invalid bias parameters are rejected, and a 429 gives Unavailable.
- **Registration:** when disabled, the Unavailable routing default stays and no Places provider is registered. It fails closed on a missing, too-short or whitespace key, a bad timeout or a bad region. When enabled, it replaces the routing registration exactly once and adds the Places provider.

## After Work Package 5 (Service Provider documents and media)

| Command | Result |
|---|---|
| `dotnet run --project tests/SoloMate.ServiceProvider.AssetTests` (run 1) | exit 0, **49 checks, 6/6 scenarios**. DB `SoloMate_ProviderAssets_Test_b0a5f46dcf0446e1b516f197e1514c83` |
| same (run 2) | exit 0, **49 checks, 6/6 scenarios**. DB `SoloMate_ProviderAssets_Test_666da375721648fda3c24a652b332023` |
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| Google adapters / TripPlanning ×3 / Auth / Jwt / Admin components | 28/28, 28/28, pass, 5/5, 36/36, 61, 67: unchanged |
| HelpMe SQL / Notifications SQL | 113/113, 74/74: unchanged |

The asset suite uses in-memory fake storage and a fake scanner with synthetic byte arrays only. Coverage:

- **Fail-closed configuration:**
  - With no approved policy, uploads are rejected as PolicyPending (409). With no storage, they return Unavailable (503). If scanning is required but no scanner is configured, they are PolicyPending.
  - The policy itself is rejected when it lists an unknown content type or leaves the scan decision unset.
  - Rejected uploads store nothing.
- **Media upload:**
  - A valid PNG is stored and the listing version advances. The storage key is server-generated, private and never returned.
  - A stale version returns 409.
  - An oversize file returns 413, enforced on the actual bytes rather than the declared length.
  - Content that doesn't match its declared type, a disallowed extension, or a PDF uploaded as media returns 415.
  - A malware verdict is rejected, and a scanner outage returns 503; nothing is ever stored unscanned.
  - Another provider's listing returns 404. A non-Draft listing or a non-Approved provider returns 409, and a restricted account returns 403.
  - Sort order is appended, the per-listing limit returns 409, and the owner can read the metadata.
- **Commit failure:** a concurrent change landing after the file is stored returns 409, the orphaned object is deleted, and no metadata is committed.
- **Removal:** another provider gets 404, and a stale version returns 409 with the object kept. A successful removal deletes the row, advances the version and deletes the object after commit; removing again returns 404.
- **Evidence:** an unapproved document type, a past expiry and a non-PDF file are rejected. A valid upload is stored with a private key and the profile version advances. The owner reads metadata only, and an Approved (non-editable) profile returns 409.
- **HTTP:**
  - An anonymous upload returns 401, and the traveler role returns 403.
  - A multipart upload returns 201 without exposing the storage key.
  - An oversize file returns 413 problem+json, and a GIF returns 415.
  - The media list exposes metadata only. Swagger lists all 3 new route templates, and the existing provider routes are still registered.

## After Work Package 6 (Health readiness and Swagger security), final regression

| Command | Result |
|---|---|
| `dotnet run --project tests/SoloMate.Health.Tests` | exit 0, **19 checks, 7/7 scenarios**. DB `SoloMate_Health_Test_c22e011d7e294806a90c20f60bc68df4` |
| **Real host**: `dotnet Solo_Mate-backend.dll` built from this branch with `Program.cs` unmodified, `ASPNETCORE_ENVIRONMENT=Development`, connection overridden to the isolated health DB, loopback port 5199 | `/api/health` **200** (unchanged shape), `/api/health/live` **200**, `/api/health/ready` **200** Ready (schema Current), `/swagger/v1/swagger.json` **200**, `/api/auth/login` **404** and `/api/v1/help-requests/mine` **404** (gated modules not exposed, as designed). The host exited and the port is free |
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| Final regression (one run, all suites) | Admin components 67, Google adapters 28/28, TripPlanning Controller 28/28, Component pass, HomeAdapter 5/5, Auth controller 36/36, Jwt component 61, HelpMe SQL 113/113, Notifications SQL 74/74, Provider assets 49/49, Health 19/19: **all exit 0** |

Health suite coverage:

- **Liveness:** returns 200 and doesn't touch dependencies.
- **Legacy contract:** `/api/health` keeps the same fields and status codes.
- **Readiness and migrations:**
  - Readiness reports `MigrationsPending` (503) for a catalogue with no migration history, and applies nothing.
  - With history matching the model, readiness is 200 Ready.
- **Optional dependency states:**
  - Routing reports NotConfigured on the Unavailable default and Configured with Google enabled. No key or endpoint is disclosed.
  - The optional-dependency detail appears in Development only; outside Development only status and core checks are returned.
- **Unreachable database:** liveness stays 200, readiness returns 503 and legacy returns 503. No connection details or exception text appear in any response.
- **Swagger:**
  - The Bearer JWT scheme is documented.
  - Health and `[AllowAnonymous]` auth endpoints stay open, while logout and role-protected operations document Bearer plus 401 and 403 (with the role).

**RUNTIME_VERIFIED** applies only to the health endpoints and Swagger on the real host. Module APIs remain TEST_VERIFIED in-process until the `Program.cs` activation proposals are approved.

**Not executed (environment), unchanged:** Jwt SQL suite (its fixed catalogue already exists), TripPlanning SQL suites and the Connect Me runtime harness (their catalogues are absent), Admin Release 08 suites (`SOLOMATE_ADMIN_APPROVED_SERVER`), live Google, FCM and email (no credentials).

## Live API check — real host, 4 isolated catalogues (LIVE_EXECUTION)

**Runner:** `tests/SoloMate.LiveCheck` (new console project).
- Target: net8.0, using the `Microsoft.AspNetCore.App` framework reference.
- References: `../../Solo_Mate-backend.csproj`. No NuGet packages.
- Not added to the shared `.slnx`, following the `tests/*` convention.

It starts the build output `bin/Release/net8.0/Solo_Mate-backend.dll` as a child process with `ASPNETCORE_ENVIRONMENT=Development` on a free loopback port, once for each profile.

**Guard identities:** read at run time with `SERVERPROPERTY('ServerName')` and `sys.database_recovery_status.database_guid`. No guard was modified.

**Secrets:** generated per run, passed only in the child process's environment, never printed. Output was scanned for JWTs and none were found. They are:
- `Jwt__SigningKey` (64 random bytes)
- `Jwt__Issuer` and `Jwt__Audience`
- `Authentication__Otp__SecretKeyBase64`
- a temp blocklist file, deleted afterwards
- 40 rate-limit rules (every operation × dimension, generous limits)

**Seed data:** synthetic rows written with `AppDbContext`:
- users hashed with `PasswordHasherService`
- preferences, Connect Me profiles and discovery rows
- HelpMe skills and availability
- a Trip Planning district, locations, attractions, interests and seeded trips
- reports and provider profiles/listings/media

**Tokens:** issued by real `POST /api/auth/login` calls.

Each host's `/swagger/v1/swagger.json` was fetched, and every listed operation had to be called with its expected status.

| Command | Result |
|---|---|
| `dotnet build tests/SoloMate.LiveCheck -c Release` | 0 warnings, 0 errors |
| `SOLOMATE_TEST_DOTNET="C:/Program Files/dotnet/dotnet.exe" dotnet run --project tests/SoloMate.LiveCheck -c Release --no-build` (run `1129121719e055`) | exit 0, **LIVE CHECK PASSED, 348/348 checks** |

| Profile | Catalogue (8 migrations, 56 tables, verified) | Modules enabled | Host PID / port | Swagger ops | Live-called | Port released |
|---|---|---|---|---|---|---|
| Core | `SoloMate_LiveCheck_Core_20261129` | Jwt, Auth API, Trip Planning, Administration (approved slug + report origin), HelpMe (synthetic categories/urgencies), Notifications API + worker + HelpMe producer | 72548 / 49780 | 75 | 75 | yes |
| ConnectMe | `SoloMate_Prasanna_ConnectMe_Release08` | Jwt, Auth API, Connect Me (cursor key), Notifications API + worker + Connect Me producer | 62552 / 49783 | 46 | 46 | yes |
| ServiceProvider | `SoloMate_Vimaltan_ServiceProvider_Release08` | Jwt, Auth API, Service Providers (approved DB identity, synthetic upload policy, no storage) | 13012 / 49785 | 30 | 30 | yes |
| HomeProfile | `SoloMateDb_ProfileIntegration_e31526b_Recovery` | Jwt, Auth API, Home/Profile demo, Trip Planning (Home upcoming-trips adapter) | 9320 / 49787 | 44 | 44 | yes |

**Coverage against `BACKEND_API_INVENTORY.csv`:**
- 135 inventory operations; 134 distinct Swagger operations across the 4 hosts. All 134 were live-called with their expected status, and no Swagger operation is missing from the inventory.
- **Not live-callable (1):** `GET /api/v1/me/profile`. `ProfileController` is not registered by any feature provider (P-3) and is superseded by `/api/v1/me/profile/details`.

**Also verified:**
- Anonymous requests get 401 and the wrong role gets 403 on a sample endpoint of every protected module.
- A refresh token is rejected after logout.
- The Swagger Bearer scheme is present on every host.
- Readiness exposes no connection details.

**Documented fail-closed outcomes (asserted, not failures):**
- **Auth:** `register`, `resend-otp`, `verify-email`, `forgot-password`, `verify-recovery-otp`, `reset-password` and `google` return **503 `OperationUnavailable`**. The public entry points of the existing (unchanged) `AuthService` are stubbed. **Correction to the earlier handover note:** register and forgot-password do *not* commit a challenge. The run verified that no account and no `VerificationChallenge` row was created. A malformed OTP code returns 400 at model validation.
- **Trip Planning:**
  - `POST /trips`, `PUT /trips/{id}`, `POST /trips/route-estimates` and the three stop edits return **503**: routing is Unavailable because there is no Google key.
  - `POST /trips/{id}/cancel` returns **409**, because `TripLifecycleService` has `Cancel => false` pending approval.
  - `DELETE /trips/{id}` returns **409**, because `DeletableStatuses` is empty.
  - Start (Saved → InProgress) and complete returned 200 on seeded trips.
- **Service Provider:**
  - `POST /provider/me/submit` and `POST /provider/listings/{id}/submit` return **409** PolicyPending (owner policy).
  - Document upload, media upload and media delete return **503** (no storage registered).
- **HelpMe:** `GET /api/v1/emergency-contacts` returns **503** (no verified directory, B-7). A helper withdrawal (204) closes the request as CANCELLED, so a second cancel correctly returns 409.

**Live module behaviour observed:**
- **HelpMe:** round-1 matching offered both seeded helpers. The worker turned the HelpMe outbox events into inbox notifications within seconds. The full offer → assignment → arrival → completion → feedback lifecycle ran.
- **Connect Me:** a connection request produced the buddy's inbox notification.
- **Home:** the Home dashboard returned the Trip Planning upcoming trip through `HomeUpcomingTripsSourceAdapter`.
- **Administration:** the audit history recorded the administrator actions.

**Real backend defects found:** none, so no module source was changed for the live check.

## Connect Me runtime harness (re-run, Release)

| Command | Result |
|---|---|
| `dotnet build Solo_Mate-backend.csproj -c Release` | 0 warnings, 0 errors |
| `dotnet build tests/SoloMate.ConnectMe.RuntimeTests -c Release` | succeeded |
| `SOLOMATE_TEST_BACKEND_ROOT=<repo> SOLOMATE_TEST_DOTNET="C:/Program Files/dotnet/dotnet.exe" dotnet run --project tests/SoloMate.ConnectMe.RuntimeTests -c Release --no-build` | exit 0, **343/343** (HTTP and SignalR against the original backend process on port 5093, `SoloMate_Prasanna_ConnectMe_Release08`). "Original backend test host: STOPPED", "Synthetic fixture cleanup: VERIFIED" |

## Final regression after the live check

| Command | Result |
|---|---|
| `dotnet restore Solo_Mate-backend.slnx` | exit 0 |
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| Jwt component | exit 0, 61 |
| TripPlanning Controller / Component / HomeAdapter | exit 0; 28/28, Failed 0, 5/5 |
| Administration `--account-components` | exit 0, 67 |
| Authentication controller | exit 0, 36/36 |
| HelpMe SQL | exit 0, 113/113 (new DB `SoloMate_HelpMe_Test_475bc97e68fb4639b2b0d5befea2193a`) |
| Notifications SQL | exit 0, 74/74 (`SoloMate_Notifications_Test_5b0441e9b8c24c6289bd9bf272d0fb66`) |
| Google Maps adapters | exit 0, 28/28 (offline) |
| Service Provider assets | exit 0, 49/49 (`SoloMate_ProviderAssets_Test_407d18606c4f4119944966d2993ae3c2`) |
| Health | exit 0, 19 checks, 7/7 (`SoloMate_Health_Test_c64f5a8470a0446b95fa9a271da80de3`) |

**Still not executed (environment, unchanged):**
- the Jwt SQL suite (its fixed catalogue already exists)
- the TripPlanning SQL suites (their catalogue is absent)
- the Admin Release 08 suites (`SOLOMATE_ADMIN_APPROVED_SERVER`)
- live Google, FCM, email and object storage (no credentials or approved providers)

`SoloMateDb` was not touched, and no migration file was created or changed.

## Final integration pass (after PR #26 merged as `45ebad5`)

**Baseline verified:**
- `HEAD` = `origin/feat/backend-completion` = `e438692`.
- All 9 branch commits are ancestors of `origin/develop` `45ebad5`, and the content is identical.
- The working tree was clean.

| Command | Result |
|---|---|
| `dotnet build tests/SoloMate.LiveCheck -c Release` (with the new security scenario) | 0 warnings, 0 errors |
| `dotnet run --project tests/SoloMate.LiveCheck -c Release --no-build -- --profile Core` | exit 0, 180/180 (security scenario passed on the first run; no expectation was tuned) |
| `dotnet run --project tests/SoloMate.LiveCheck -c Release --no-build -- --results <csv> --swagger-out docs/api` (run `11291259451450`) | exit 0, **LIVE CHECK PASSED, 390/390**. Core 75/75, ConnectMe 46/46, ServiceProvider 30/30, HomeProfile 44/44 Swagger operations; 134/135 inventory operations (P-3 not registered); 4/4 ports released; no JWT in the output |
| Scratch export of `e438692` with the P-12 CORS diff, `dotnet build Solo_Mate-backend.csproj` | 0 warnings, 0 errors (compile check only; the working `Program.cs` was not changed) |

**Security scenario (42 checks, Core host):**
- **Control:** a forged token with the real key and correct claims is accepted (200).
- **Rejected tokens (401):**
  - a malformed token
  - a token signed with another key
  - an expired token (issued 20 minutes ago, 10-minute lifetime)
  - a 24-hour lifetime, above the 15-minute policy
  - a `SYSTEM_ADMINISTRATOR` role claim on a traveler, against `/admin/users`
  - a revoked session's unexpired access token (Trip Planning and HelpMe)
  - a deactivated account's token and its new login
  - a live administrator restriction: the user's token and new login
- **Ownership:** another traveler's trip read and start return 404.
- **Concurrency:** a stale trip `rowVersion` returns 409 and the trip stays `Saved`; a stale HelpMe version returns 409.
- **Validation:** a HelpMe invalid category returns 400 `application/problem+json` with `INVALID_CATEGORY`; `pageSize=500` returns 400.
- **Rollback:** a second active help request returns 409 `ACTIVE_REQUEST_EXISTS`, and the request, outbox and history row counts are unchanged.

**Code inspection (no change):**
- HelpMe outbox rows are staged on the owner's `DbContext` (`StageOutboxEvent`).
- `HelpMeUnitOfWork` is the single Serializable transaction owner. It refuses nested transactions and retries, and clears tracked changes on rollback.

**Exports:** `docs/api/{Core,ConnectMe,ServiceProvider,HomeProfile}.swagger.json` were scanned and contain no loopback addresses, catalogue names or credentials.

**Inventory:** the `RequestDto` and `ResponseDto` columns come from the live OpenAPI documents (85 operations with a request body or query; 80 with a typed 200/201 response; the rest are untyped `IActionResult` or 204). `LiveStatuses` comes from run `11291259451450`.

## Google Maps live demo (demo key; 2026-12-01)

**Scope:** a supervised demo of the approved plan: the existing adapters, run through the real host. **No source change.** The key was supplied by the Project Lead in chat. It is not recorded in any repository file, and a text scan of the repository, the scratch area and the plans found none. It reached only the demo host's process environment as `GoogleMaps__ApiKey`. **The key was exposed in the chat transcript, so restrict or rotate it.**

**Setup:** the real host (`dotnet bin/Release/net8.0/Solo_Mate-backend.dll`, Development, loopback) on the isolated Core catalogue `SoloMate_LiveCheck_Core_20261129`. Auth API, Trip Planning, `GoogleMaps__Routes__Enabled=true`. Synthetic Colombo catalogue seeded: one district, 2 vetted `Location` rows, 3 attractions, and one synthetic traveler logged in through `POST /api/auth/login`.

| # | Call | Result |
|---|---|---|
| 1 | Places API (New) `places:searchText` "Galle Face Green Colombo", sent directly to Google | **HTTP 200**: the place was found with its id and coordinates (6.92379, 79.84493). Places is enabled on the key |
| 2 | Run 1: `POST /trips/route-estimates` and `POST /trips` with arbitrary start and end coordinates | 400 "Select an approved public catalogue location": validation, **before any Google call** (see finding 2) |
| 3 | Run 2 (start and end seeded as catalogue Locations): both calls | 503 `Unavailable`, warning "Routing request timed out." (see finding 1). The calls timed out and returned no data |
| 4 | Direct Routes API `computeRoutes` (curl, Fort to Mount Lavinia) | **HTTP 200 in 0.45 s**: 14,519 m, 2,267 s, polyline. Routes API is enabled with billing |
| 5 | Free TCP connectivity test, per address | Every IPv6 address of `routes.googleapis.com` and `places.googleapis.com`: **connect failed after 6 s**. Every IPv4 address: **connect OK in about 50 ms** |
| 6 | Run 3 (`DOTNET_SYSTEM_NET_DISABLEIPV6=1` for the demo process only): `POST /trips/route-estimates` | **200, `routeStatus: "Available"`, `itineraryStatus: "Complete"`, source `GoogleRoutes`**: 21,336 m, 3,532 s, 4 legs (3,021 m / 523 s, 2,097 m / 428 s, 2,982 m / 461 s, 13,236 m / 2,120 s), polyline, a proposed day-1 schedule (08:00 local start), "no live traffic" and "durations are estimates" warnings |
| 7 | `POST /trips` | **201**. `GET /trips/{id}` returned 200 with the 3 stops and planned arrival and departure times (see finding 3) |
| 8 | `GET /api/health/ready` | 200 Ready; `optionalDependencies`: routing **Configured** (places: NotRegistered, as it is not wired to any endpoint) |
| 9 | Local page with the Maps JavaScript API and the backend's polyline | The Google map rendered, with the 284-point route drawn along roads and markers A to E. Maps JavaScript is enabled on the key (no auth failure); 2 map loads |

**Billable request count:** 1 Places + 4 Routes (2 timed out) + 2 map loads = **7 of the 8** budgeted. The timed-out Routes calls may or may not have been billed by Google.

**Findings**

1. **Dual-stack connection fallback (defect; FIXED, see the next section).** On a network where IPv6 is unreachable, the .NET HTTP client tries the dead IPv6 addresses first and exhausts the adapter's 20 s limit, so routing returns Unavailable even though Google is healthy. It is fail-closed and honest, but not robust. The demo worked around it with a process-scoped runtime switch (`DOTNET_SYSTEM_NET_DISABLEIPV6=1`). **Proposed fix (needs approval):** give the named HTTP client in `GoogleMapsRegistration` a short per-address connect timeout, or a `ConnectCallback` that falls back from IPv6 to IPv4 (no new package), plus an offline test.
2. **Start and end must be catalogue Locations.** `PublicRouteLocationRepository.FindPublicWaypointAsync` requires an exact match to an active `Location` row, so only vetted points are ever sent to Google. This is by design. Trips on free-form GPS coordinates are rejected (400), so the client must send catalogue locations.
3. **Saved trips carry no distance.** `TripRepository` returns `summary.totalDistanceMeters`, `totalTravelDurationSeconds` and `lastCalculatedAtUtc` as `null`. There are no columns for them. Distances and durations exist only in the `route-estimates` preview. Showing them for saved trips needs a schema change or a recompute on read (Project Lead decision).
4. **Opening hours.** The schedule warned "Opening hours are unverified" for the seeded attractions. Real opening hours need a data source (Places could supply them once `GooglePlaceId` exists, P-8).
5. **Home dashboard shows no distances.** Its upcoming-trip DTOs have no distance fields, so there is nothing to display there.
6. **Places is not exposed.** The adapter is wired for DI but no endpoint uses it, and the `GooglePlaceId` column is missing (P-8). The probe above proves the key can serve it.
7. **Demo-key limits observed:** Routes, Places (New) and Maps JavaScript are all enabled, with no referrer or IP block seen from `127.0.0.1`. Quota and billing figures cannot be seen from the API. **Not yet verified:** that the key is restricted for production, and what its quota is.

**Status:** Google Routes through the backend is **LIVE_VERIFIED** for route preview and trip creation (one supervised run, on a network where IPv6 was disabled for the process). Places is verified at the provider level only. Nothing was committed, and the live-check expectations (503 for routing operations) are unchanged.

## Fix: dual-stack connection fallback for the Google HTTP client (finding 1 above; Project Lead approved)

**Cause (proved):** on a network where IPv6 is unreachable, the default connector tried the dead IPv6 addresses first and used up the adapter's 20 s budget, so routing returned Unavailable although Google answered a direct call in 0.45 s.

**Change (module-owned, no new package, no `Program.cs` change):**
- New `Services/TripPlanning/GoogleMaps/DualStackConnector.cs`. It tries the resolved addresses with alternating families, each within a 3 s attempt window. Caller cancellation propagates unchanged; if every address fails, an `IOException` carrying the last failure is thrown, which the adapter already reports as "Routing provider is unavailable". Socket-creation failures (no IPv6 stack) fall through to the next address.
- `GoogleMapsRegistration`: the named HTTP client now uses `SocketsHttpHandler { ConnectCallback = DualStackConnector.ConnectAsync, PooledConnectionLifetime = 5 min }`. TLS, certificate validation, headers and the key are still handled by the HTTP stack, so the security properties are unchanged.
- 6 new offline checks in `tests/SoloMate.GoogleMaps.AdapterTests` (real loopback sockets, no internet): fallback past an unreachable address within the window; family alternation (no wait on a second dead IPv6 address); all-fail returns `IOException` with the inner failure; empty list; caller cancellation propagates; the registration wires the callback.

| Command | Result |
|---|---|
| `dotnet build Solo_Mate-backend.slnx` | 0 warnings, 0 errors |
| `dotnet run --project tests/SoloMate.GoogleMaps.AdapterTests` | exit 0, **34/34** (28 existing + 6 new) |
| Live: real host, key in the process environment only, `DOTNET_SYSTEM_NET_DISABLEIPV6` **not set**, one `POST /api/v1/trips/route-estimates` | **200 in 3.8 s**: `routeStatus: "Available"`, `itineraryStatus: "Complete"`, source `GoogleRoutes`, 17,090 m, 2,819 s, 3 legs, polyline. Before the fix the same call timed out at 20 s. The first connection spends about 3 s on the dead IPv6 address, then falls back and the connection is pooled |
| TripPlanning Controller / Component / HomeAdapter, Health, Authentication controller | exit 0: 28/28, Failed 0, 5/5, 19 checks, 36/36 |
| `tests/SoloMate.LiveCheck` (Google disabled, as before) | exit 0, **389/389**, 134/135 operations, 4/4 ports released. The count is 1 below the earlier 390 because the notification-inbox poll loop records each poll and one fewer poll was needed; the per-check results are otherwise identical |

**Call accounting:** the earlier demo used 7 of the 8 budgeted billable requests. This verification made 1 more Routes request, so 8 in total (the 2 timed-out calls may not have been billed).

**Still not done (separate decisions):** saved trips carry no distance or duration (finding 3); Places is not exposed (P-8); a restricted production key, billing and quota are not set up; the live check keeps expecting 503 for routing because Google stays disabled in it.
