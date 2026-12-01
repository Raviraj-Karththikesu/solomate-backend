# Integration Blockers and Approval Proposals

## Proposals awaiting Project Lead approval

### P-1 — Host wiring for the Authentication API (`Program.cs`, shared)

Inside the existing `if (jwtEnabled)` block, after `AddJwtSecurityFoundation`:

```csharp
var authenticationApiEnabled = builder.Configuration.GetValue<bool>("Authentication:ApiEnabled");
if (authenticationApiEnabled)
{
    builder.Services.AddAuthenticationApiModule(builder.Configuration);
}
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(
    new Solo_Mate_backend.Controllers.Authentication.AuthenticationControllerFeatureProvider(authenticationApiEnabled)));
```

- The flag defaults to off, so an unmodified host does not change behaviour.
- The JWT flag is already restricted to Development.
- `AddAuthenticationApiModule` throws at startup unless the following come
  from untracked configuration (user secrets or `appsettings.Local.json`):
  - `Authentication:Otp:SecretKeyBase64`: at least 32 random bytes.
  - `Authentication:PasswordBlocklistPath`: path to an approved list.
  - `Authentication:RateLimits:n:{Operation,Dimension,PermitLimit,Window}`: the full mandatory set.

**Impact:** the 10 auth endpoints become reachable. Until B-2 is resolved,
register, resend-otp and forgot-password return **503 after committing the
challenge**, because email cannot be delivered. Login, refresh and logout work
for already-verified accounts.

### P-2 — Rate-limit thresholds and password blocklist source (security policy)
No production values are defined anywhere in the repository. The values
must be approved; they cannot be invented.

### P-3 — `ProfileController` (`GET /api/v1/me/profile`)
No feature provider registers this controller, and
`GET /api/v1/me/profile/details` supersedes it. Proposal: remove it, or add it
to `HomeProfileSettingsDemoFeatureProvider`. The module owner (Rasath) needs to
decide.

### P-4 — Stale default Administration test mode
The schema-inventory assertion expects `(54, 92, 215, 130)` and 7 migrations.
The approved model produces `(55, 95, 222, 134)` from 8 migrations. Proposal:
the owner updates the expectation to the Release 08 values already used in
`Release08Target.VerifyBaselineAsync`. **Not changed unilaterally.**

### P-5 — Host wiring for HelpMe (`Program.cs`, shared)

```csharp
var helpMeEnabled = builder.Configuration.GetValue<bool>("HelpMe:Enabled");
if (helpMeEnabled)
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
        throw new InvalidOperationException("HelpMe requires Development and centralized JWT.");
    builder.Services.AddHelpMeModule(builder.Configuration, builder.Environment);
}
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(
    new Solo_Mate_backend.Controllers.HelpMe.HelpMeControllerFeatureProvider(helpMeEnabled)));
```

- **Required configuration:** `HelpMe:Categories[]` and `HelpMe:Urgencies[]` (D-HM-01). Startup throws if either is missing.
- **Optional:** `HelpMe:MatchingWorker:Enabled` starts the hosted round/expiry loop, which ticks at the approved 30-second heartbeat interval.
- **Optional:** `Notifications:Enabled` together with `Notifications:HelpMeProducerEnabled` stages outbox rows, using the same gate as Connect Me.
- **Without the worker:** round 1 still runs on create; later rounds and expiry wait until the worker is enabled.
- **Database:** no migration is needed. The module uses only existing Release 08 tables.

### P-6 — Host wiring for Notifications (`Program.cs`, shared)

```csharp
var notificationsApiEnabled = builder.Configuration.GetValue<bool>("Notifications:ApiEnabled");
if (notificationsApiEnabled)
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
        throw new InvalidOperationException("Notifications require Development and centralized JWT.");
    builder.Services.AddNotificationsModule(builder.Configuration, builder.Environment);
}
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(
    new Solo_Mate_backend.Controllers.Notifications.NotificationsControllerFeatureProvider(notificationsApiEnabled)));
```

- **Worker:** `Notifications:Worker:Enabled` starts the outbox, delivery and recovery worker. It also requires `Notifications:Worker:PollSeconds` (1–60) and `Notifications:Worker:BatchSize` (1–500). These operational values are not defaulted.
- **Without FCM:** inbox history, read state, preferences and device registration all work. Push attempts stay Pending until their expiry.
- **Data Protection keys:** device-token encryption and the signed cursors use `AddDataProtection()`. Development uses the default per-user key ring. Production needs a persisted, protected key ring (a deployment decision).

### P-7 — Enabling Google Maps routing and places (`Program.cs`, shared; credentials)
Inside the existing `if (tripPlanningEnabled)` block, after `AddTripPlanningModule(...)`:
```csharp
builder.Services.AddGoogleMapsIntegration(builder.Configuration);
```
- **Flags:** with `GoogleMaps:Routes:Enabled` and `GoogleMaps:Places:Enabled` both false, nothing changes and routing stays Unavailable.
- **Key:** enabling either flag requires `GoogleMaps:ApiKey`, from user secrets or the `GoogleMaps__ApiKey` environment variable. Never commit it. Startup fails without it.
- **Optional:** `GoogleMaps:TimeoutSeconds` (default 20, matching the existing routing adapter), `GoogleMaps:LanguageCode` (default `en`), `GoogleMaps:RegionCode` (default `LK`).
- **Google Cloud (you):** create the key, restrict it to the Routes API and Places API (New), and restrict it to the server's IP. Enable billing and set quotas and budget alerts. Nothing here activates billing.
- **Cost control:** requests use `TRAFFIC_UNAWARE` (no live traffic) and no waypoint optimization, which is billed separately per spec G1–G4. Field masks are minimal, Essentials-tier only.
- **Waypoint limit:** Google allows at most 25 intermediate stops. Trips with 26–48 stops return Unavailable with a clear warning. The app-facing limit of 48 comes from the existing OpenRouteService adapter.

### P-8 — Linking attractions to Google places (shared schema)
`Attraction` has no provider place-id column, so `IPlaceDetailsProvider` is implemented and tested but not exposed through any endpoint. Proposal:
- Add a nullable `Attractions.GooglePlaceId` (`varchar(512)`) through a lead-owned migration.
- Add an admin-only curation endpoint that runs a text search and links the chosen place.

Google's terms allow place IDs to be stored. Other Places content (address, coordinates beyond the catalogue's own) should be fetched when needed rather than persisted.

### P-9 — Service Provider upload policy and storage (Task 08 section 11 "targets to approve")
The new endpoints are live under the existing `ServiceProviders:Enabled` gate:
- `GET /provider/documents`
- `POST /provider/documents`
- `GET`, `POST` and `DELETE /provider/listings/{id}/media[/{mediaId}]`

The two reads work now. The uploads fail closed until three things are approved:
1. **Policy:** `ServiceProviders:Uploads:*`, applied by calling `services.AddProviderAssetUploads(configuration)` inside the existing provider block in `Program.cs`. No values are defaulted:
   - `MaxMediaBytes` and `MaxDocumentBytes` (at most 50 MB)
   - `MediaContentTypes` (any of image/jpeg, image/png, image/webp)
   - `DocumentContentTypes` (application/pdf and/or images)
   - `DocumentTypes` (business evidence codes)
   - `MaxMediaPerListing` (1–100)
   - `RequireMalwareScan` (must be set explicitly)
2. **Storage:** an `IProviderFileStorage` implementation for private object storage, chosen by you with credentials. Until then uploads return 503.
3. **Scanning:** an `IProviderFileScanner` if scanning is required. Until then uploads return 409 PolicyPending.

Rules implemented now:
- Media changes follow the module's existing listing-edit rule: an approved provider and an owned Draft listing.
- Evidence uploads follow the profile-edit rule: Draft or ChangesRequested.
- Every change requires `ExpectedVersion`, and the version advances on each change.
- Uploads are checked for magic bytes, extension and actual size, not the size the client declares.
- If the metadata commit fails, the stored object is deleted.
- Storage keys are never returned.

### P-10 — Listing schedule and archive (Task 08 routes `PUT .../schedule`, `POST .../archive`)
**Schedule** needs a `ListingSchedule` entity, which is shared schema and doesn't exist yet. **Archive** is "if permitted" in the spec, and the module owner has deliberately left the listing lifecycle (submission) as `PolicyPending`. Neither is implemented. The lifecycle rules and schema need a decision first.

### P-11 — Swagger JWT security for all modules (`Program.cs`, shared)
After `builder.Services.AddSwaggerGen(...)` add `builder.Services.AddSoloMateSwaggerSecurity();`. This documents a single `Bearer` JWT scheme, adds a security requirement plus 401 and 403 (with the required role) to every `[Authorize]` operation, and leaves `[AllowAnonymous]` and health endpoints open. Connect Me's existing `ConnectMeBearer` requirement is left in place. This is documentation only; authorization behaviour does not change.

### Consolidated Program.cs activation (every proposal above, for one review)
Every block stays Development-only and off by default, and each module throws at startup if its required configuration is missing.
```csharp
// inside if (jwtEnabled) { ... } after AddJwtSecurityFoundation:
var authApi = builder.Configuration.GetValue<bool>("Authentication:ApiEnabled");
if (authApi) builder.Services.AddAuthenticationApiModule(builder.Configuration);                          // P-1
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(new AuthenticationControllerFeatureProvider(authApi)));

// inside if (tripPlanningEnabled) { ... } after AddTripPlanningModule:
builder.Services.AddGoogleMapsIntegration(builder.Configuration);                                         // P-7

// inside if (serviceProvidersEnabled) { ... } after AddServiceProviderModule:
builder.Services.AddProviderAssetUploads(builder.Configuration);                                          // P-9

var helpMe = builder.Configuration.GetValue<bool>("HelpMe:Enabled");                                      // P-5
if (helpMe) builder.Services.AddHelpMeModule(builder.Configuration, builder.Environment);
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(new HelpMeControllerFeatureProvider(helpMe)));

var notifications = builder.Configuration.GetValue<bool>("Notifications:ApiEnabled");                     // P-6
if (notifications) builder.Services.AddNotificationsModule(builder.Configuration, builder.Environment);
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(new NotificationsControllerFeatureProvider(notifications)));

builder.Services.AddSoloMateSwaggerSecurity();                                                            // P-11
```
HelpMe and Notifications must be guarded by `IsDevelopment() && jwtEnabled`, as the existing modules are; the registrations enforce this themselves too.

### D-NT-01 — Notification preference defaults (Task 07 sections 08A/12: "proposed defaults are ON")
No `NotificationPreference` row is created at registration today. The module reports a missing row as its effective state (push off, `Version` 0) and never sends push without a saved row, so the displayed state always matches behaviour. Adopting default ON means creating the row at account creation (Authentication/Profile) and needs your decision.

### C-5 — Logout should revoke device registrations (FR08)
`IDeviceRegistrationService.RevokeSessionAsync` exists and is tested. Calling it from `AuthService.LogoutAsync` would be a cross-module change to the central authentication contract, so it is not wired. Until then, the send-time session check already suppresses pushes to revoked sessions.

### D-HM-01 — HelpMe categories and urgencies (product decision, from the Task 03 spec)
No approved list exists in source or in the Task 03 / v1.2 documents. The spec
mentions NORMAL/URGENT only as an example. The tests use synthetic codes
(DIRECTIONS, TRANSPORT, LANGUAGE / NORMAL, URGENT). They are configuration,
not defaults.

### Contract conflicts found by the HelpMe tests (need owner review)

| ID | Conflict | Interim handling (no shared contract changed) |
|---|---|---|
| C-1 | `HelpNotificationEventValidator` requires `help.offer.created` to have **no actor**; the shared `NotificationEventValidator` requires an actor for every non-system event | The HelpMe event is kept as its contract defines it. The outbox adapter attributes the shared row to the requester whose request produced the offer (`HelpMeNotificationOutbox`) |
| C-2 | Spec HM-B06 asks for a manual-location fallback when GPS is denied; the approved `LocationValidationPolicy` requires consented, timestamped coordinates on **every** request | The policy is enforced as written: requests without consented coordinates return 400 `Location: ConsentRequired`. Supporting a manual fallback needs a policy change |
| C-3 | The response contract `HelpLocationResponseDto` has no precise-coordinate factory | Even assigned helpers receive only the coarse label. Live precise sharing needs a separately approved channel (spec: GPS route tracking is a separate integration) |
| C-4 | Approved description limits (10–500 chars) vs `CK_HelpRequests_Details` (`DATALENGTH` 20–1000 bytes) | Consistent: nvarchar stores 2 bytes per character, so both mean 10–500 characters. No action |

## External / environment blockers

| ID | Blocker | Affects | Needed from Project Lead |
|---|---|---|---|
| B-1 | No approved isolated catalogues on this machine for Trip Planning SQL, Connect Me runtime, or Admin Release 08 (`SOLOMATE_ADMIN_APPROVED_SERVER`) | SQL, runtime and live verification of 4 modules | Approved catalogue names and identities, or a restore |
| B-2 | No email delivery provider (`IEmailDeliveryService`) | Registration OTP, resend, recovery, password-changed notice | Provider choice and credentials (never committed) |
| B-3 | OTP secret, blocklist and rate-limit values | Auth activation | See P-1 and P-2 |
| B-4 | Google Maps Places (New) / Routes API key; billing not activated | Live road distance, duration, polyline and place details. The adapters are built and verified offline only (LIVE_EXECUTION: NOT RUN) | API key in user secrets plus a billing and quota decision; then one supervised live smoke call |
| B-5 | Google sign-in client ID / validator approval | `POST /api/auth/google` (fail-closed 503 today) | Approval and OAuth client configuration |
| B-6 | Production storage for profile photos, provider documents and media | Upload endpoints | Storage decision and credentials |
| B-7 | No `EmergencyContact` entity or verified data owner (spec HM-F13/HM-B12: official numbers must be verified) | `GET /api/v1/emergency-contacts` returns 503 `EMERGENCY_DIRECTORY_UNAVAILABLE`; no numbers are invented | Entity and migration approval plus an official data source and owner |
| B-9 | No FCM (Firebase Cloud Messaging) project, service-account credentials or approved sender | Real push delivery. `IPushNotificationSender` defaults to the unconfigured sender, which sends nothing | Firebase project and credentials in secrets. An FCM HTTP v1 adapter needs Google OAuth signing and possibly a package, which needs your approval |
| B-10 | Rate limits for token registration and read-state writes (Task 07 section 11) | Abuse resistance | Approved thresholds; the existing auth rate limiter could be reused |
| B-8 | Isolated test catalogues created by this work: `SoloMate_HelpMe_Test_5d8ec97c…`, `SoloMate_HelpMe_Test_583fee9a…` (plus earlier `SoloMate_Admin_Test_ed908cdc…`) | LocalDB disk only | Decide whether to drop them; they were **not** dropped automatically |

---

## Status after PR #26 (merged into `develop` as `45ebad5`, 2026-11-29)

**Applied and merged:** P-1, P-5, P-6, P-7, P-9 and P-11, through the consolidated `Program.cs` activation in `b2afd3f`. Every block stays off unless its flag is set. HelpMe and Notifications also throw outside Development + JWT.

**Partly resolved:** B-1. The 4 isolated catalogues now exist (`SoloMate_LiveCheck_Core_20261129`, `SoloMate_Prasanna_ConnectMe_Release08`, `SoloMate_Vimaltan_ServiceProvider_Release08`, `SoloMateDb_ProfileIntegration_e31526b_Recovery`). Connect Me runtime and live verification ran against them. Still open: the Trip Planning SQL catalogue `SoloMate_TripPlanning_Release08_Test`, the Admin Release 08 identity `SOLOMATE_ADMIN_APPROVED_SERVER`, and the Jwt SQL catalogue (exists, so the harness refuses to reuse it).

## New proposals from the final integration review (not applied)

### P-12 — Configurable CORS allowlist (`Program.cs`, shared)
**Today:** `Program.cs` allows only `http://localhost:4200` (the Angular dev server) in every environment. Hosted Angular admin/provider sites therefore cannot call the API. The Flutter mobile app doesn't need CORS; Flutter web would.

**Proposal:** read exact origins from `Cors:AllowedOrigins`. Development defaults to the current value. Other environments default to *no* origins and must list them explicitly. Wildcards, paths and relative values fail at startup. Credentials stay disallowed, as now.

Compile-verified on a scratch export of `e438692` (0 warnings, 0 errors). It is **not applied**.
```diff
--- a/Program.cs
+++ b/Program.cs
@@ -29,13 +29,22 @@
         new TripPlanningControllerFeatureProvider(tripPlanningEnabled)));
 builder.Services.AddSignalR();

-// CORS
+// CORS: explicit allowlist only. Development keeps the Angular dev server by default;
+// every other environment must list exact origins in Cors:AllowedOrigins (no wildcard).
+var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
+    ?? (builder.Environment.IsDevelopment() ? ["http://localhost:4200"] : []);
+if (corsOrigins.Any(origin => origin.Contains('*') ||
+        !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.PathAndQuery != "/"))
+{
+    throw new InvalidOperationException("Cors:AllowedOrigins must list exact absolute origins.");
+}
+
 builder.Services.AddCors(options =>
 {
     options.AddPolicy("SoloMateCors", policy =>
     {
         policy
-            .WithOrigins("http://localhost:4200")
+            .WithOrigins(corsOrigins)
             .AllowAnyHeader()
             .AllowAnyMethod();
     });
```
**Needed from you:** approval, plus the exact staging and production Angular origins (for example `Cors__AllowedOrigins__0=https://admin.example`).

### P-13 — Non-Development activation (architecture decision)
Every module is Development-only today:
- `Program.cs` throws for JWT, Connect Me, Administration, Service Providers, HelpMe, Notifications and Home/Profile outside Development.
- The database guards pin each module to one named LocalDB catalogue:
  - Trip Planning requires `(localdb)\MSSQLLocalDB`.
  - Connect Me, Service Provider and Home/Profile hard-code their catalogue names.
  - Administration and Service Provider also pin the server and GUID through configuration.

A staging or production deployment therefore needs these decisions first:
1. The target SQL Server and catalogue, and how the guards should validate it. Options: a configurable approved identity like the Administration guard, or retiring the per-module catalogue pins in favour of one shared guard.
2. Removing the `IsDevelopment()` throws per module, once each module's external dependencies (below) are approved.
3. A persisted, protected Data Protection key ring. Notifications device-token encryption and the signed cursors depend on it.
4. Production values for every secret listed in `FINAL_BACKEND_HANDOVER.md` section 6.

No code is proposed until you have decided items 1 and 3. Rewriting the guards without that would weaken a deliberate fail-closed control.

### P-14 — Authentication OTP and recovery entry points
In the existing `AuthService`, these public methods are stubbed to `throw AuthServiceException.OperationUnavailable()`:
- `RegisterAsync`, `VerifyEmailAsync`, `ResendOtpAsync`
- `ForgotPasswordAsync`, `VerifyPasswordRecoveryOtpAsync`, `ResetPasswordAsync`
- `GoogleSignInAsync`

Their internal implementations (`*InternalAsync`) already exist.

The live check confirmed the effect: all 7 endpoints return 503 and write nothing.

Enabling them needs all of the following:
- **B-2:** an approved email provider. Without one, they would commit a challenge and then return 503.
- **P-2:** approved rate-limit, blocklist and compromised-password policy. `CompromisedPasswordChecker` returns `Unavailable`, which registration and reset treat as fail-closed.
- **Your decision** to route the public methods to the internal flows. `AuthService` is the central JWT foundation, so this is not changed unilaterally.

Google sign-in additionally needs B-5. It must never be enabled with a fake validator.

### P-15 — Trip cancellation
`TripLifecycleService.IsAllowed` returns `Cancel => false`, so every cancel returns 409 live.

The Task 01 spec (FR-15, BR-10, section 08) lists Draft and Saved as cancellable and InProgress as needing approval (`AllowCancelInProgress`). However, the lifecycle figure is marked "proposed", and the owner's code comment says cancellation waits for "dependencies and safety requirements".

**Proposal:** `Cancel => currentStatus is "Draft" or "Saved" || (AllowCancelInProgress && currentStatus == "InProgress")`, with `AllowCancelInProgress` staying false. This is a one-line module change (owner: Gowsikan) plus a live-check expectation update.

Trip delete stays 409 until `DeletableStatuses` and the retention policy (BR-12) are approved.

### P-16 — Provider profile and listing submission
`ProviderProfileMutationPolicy.RequireSubmissionAllowed` and the listing equivalent end in `PolicyPending`, so both return 409 live. Task 08 requires document and moderation eligibility rules, which are not defined. These need the owner's (Vimaltan) eligibility rules and the B-6 storage decision, because evidence documents must exist. Not bypassed.

### P-17 — Proposed routes with no approved contract (not implemented)
The specifications list these as proposals needing Task 09 / Project Lead approval, so no route was invented:

| Feature | Spec proposal | Blocker |
|---|---|---|
| District list for Trip Planning | not listed in Task 01 section 9 (attractions take `districtId`) | Route and DTO approval |
| Profile photo upload | `POST /api/v1/me/profile-photo` (Home/Profile architecture section 9) | Route approval + B-6 storage |
| Connect Me discovery preferences | `GET/PATCH /api/v1/profile/me/connect-me-preferences` (Task 02 section 9, "proposed for the respective owners") | Owner (Profile) approval |
| Trip stop update (visit minutes/notes) | none; Task 01 has add, remove and order only | Contract approval |
| Provider document delete | none in Task 08 section 9 | Contract approval |
| `GET /api/v1/me/profile` (`ProfileController`) | superseded by `/api/v1/me/profile/details` | P-3 owner decision |

### P-18 — Contract conflict C-1 confirmation
`HelpMeNotificationOutbox` attributes `help.offer.created` outbox rows to the requester, because the shared validator requires an actor. This was verified live (worker delivery works). It needs owner confirmation that the attribution is acceptable.

## External adapters still to build after provider choice
No real implementation exists for `IEmailDeliveryService`, `IGoogleTokenValidator`, `IPushNotificationSender` (FCM), `IProviderFileStorage` or `IProviderFileScanner`. Only the fail-closed defaults and test fakes exist.

Each adapter needs three things first:
1. A provider choice.
2. Credentials in secrets.
3. Possibly a NuGet package, which needs approval under the AGENTS.md rules.

These are the B-2, B-5, B-9 and B-6 items.

### B-4 update (2026-12-01)
A demo key was exercised in a supervised run: Routes, Places (New) and Maps JavaScript are enabled and Routes returned real data through the host. The IPv6 connect defect it exposed is fixed (`DualStackConnector`). Still needed: a restricted production key (API, IP and site restrictions), billing and quota alerts, saved-trip distance storage, and the P-8 migration to expose Places. The demo key was exposed in chat and should be restricted or rotated.
