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
| B-4 | Google Maps Places (New) / Routes API key; billing not activated | Real road distance, duration and place details (WP-4) | API key in user secrets; billing decision |
| B-5 | Google sign-in client ID / validator approval | `POST /api/auth/google` (fail-closed 503 today) | Approval and OAuth client configuration |
| B-6 | Production storage for profile photos, provider documents and media | Upload endpoints | Storage decision and credentials |
| B-7 | No `EmergencyContact` entity or verified data owner (spec HM-F13/HM-B12: official numbers must be verified) | `GET /api/v1/emergency-contacts` returns 503 `EMERGENCY_DIRECTORY_UNAVAILABLE`; no numbers are invented | Entity and migration approval plus an official data source and owner |
| B-9 | No FCM (Firebase Cloud Messaging) project, service-account credentials or approved sender | Real push delivery. `IPushNotificationSender` defaults to the unconfigured sender, which sends nothing | Firebase project and credentials in secrets. An FCM HTTP v1 adapter needs Google OAuth signing and possibly a package, which needs your approval |
| B-10 | Rate limits for token registration and read-state writes (Task 07 section 11) | Abuse resistance | Approved thresholds; the existing auth rate limiter could be reused |
| B-8 | Isolated test catalogues created by this work: `SoloMate_HelpMe_Test_5d8ec97c…`, `SoloMate_HelpMe_Test_583fee9a…` (plus earlier `SoloMate_Admin_Test_ed908cdc…`) | LocalDB disk only | Decide whether to drop them; they were **not** dropped automatically |
