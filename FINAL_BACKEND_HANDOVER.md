# SoloMate Backend — Final Handover

Prepared 2026-11-29 for the Project Lead (Raviraj). Repository `Raviraj-Karththikesu/solomate-backend`.

**Verdict: the backend is integrated and live-verified for everything it can do without external providers or pending decisions. It is *not* complete under definition-of-complete items 2, 14 and 15** (section 9). The remaining work is blocked on credentials and Project Lead decisions, not on unfinished implementation that could proceed safely.

## 1. Repository state

| Item | Value |
|---|---|
| `develop` | `45ebad5`: merge of PR #26 (`feat/backend-completion`) |
| Merged commits | `f50f8bc` auth API · `60e8376` HelpMe · `f9aed6a` notifications · `4c268ad` Google adapters · `52b636f` provider assets · `a76f6e9` health/Swagger · `b2afd3f` `Program.cs` activation · `85d4ced` live check · `e438692` whitespace fix |
| Uncommitted on `feat/backend-completion` (awaiting authorization) | Live check: security scenario + `--swagger-out` option · `docs/api/*.swagger.json` · inventory DTO/status columns · documentation updates (section 8) |
| Not changed | `AppDbContext`, entities, migrations (still 8), database guards, appsettings, NuGet packages, `SoloMateDb`, any Flutter or Angular source |

## 2. Module status
Status levels: IMPLEMENTED · BUILD_VERIFIED · TEST_VERIFIED · RUNTIME_VERIFIED · LIVE_VERIFIED · DEPENDENCY_BLOCKED · PROJECT_LEAD_APPROVAL_REQUIRED.

| Module | Ops | Status | Live evidence | Not complete because |
|---|---|---|---|---|
| Authentication & authorization | 10 | **LIVE_VERIFIED** for login, refresh rotation, logout, revoked-session, role and account checks. **DEPENDENCY_BLOCKED** for register, OTP, recovery, reset and Google | Login 200, refresh 200, revoked refresh 401, logout 204; forged, expired, over-long, wrong-key and role-escalated tokens 401; revoked session, deactivated and restricted accounts 401 | P-14 (entry points stubbed), B-2 email, P-2 policy, B-5 Google |
| Trip Planning | 14 | **LIVE_VERIFIED** for attraction search/detail, list, detail, start, complete, ownership (404) and stale version (409). **DEPENDENCY_BLOCKED** for create, update, route estimates and stop edits (503 until routing is configured). **PROJECT_LEAD_APPROVAL_REQUIRED** for cancel and delete (409) | Core and HomeProfile hosts | B-4 Google key; P-15 cancel; delete policy BR-12; P-17 district list and stop update |
| Home | 1 | **LIVE_VERIFIED**: dashboard incl. Trip Planning upcoming-trips adapter | HomeProfile host | — |
| Profile & Settings | 16 + 1 | **LIVE_VERIFIED** for profile details, preferences, helping mode, emergency contacts, interests, saved places. `GET /api/v1/me/profile` is not registered | HomeProfile host | P-3 `ProfileController`; P-17 profile photo (+ B-6), Connect Me discovery preferences |
| Connect Me | 25 | **LIVE_VERIFIED** (all 25) + runtime harness **343/343** incl. SignalR | ConnectMe host | — (notification push needs B-9) |
| HelpMe | 23 | **LIVE_VERIFIED** (22 of 23 successful paths): full lifecycle, idempotency, rollback with no outbox/history rows, stale version 409. **DEPENDENCY_BLOCKED**: emergency directory 503 | Core host | B-7 directory; D-HM-01 categories; P-18 / C-1..C-3 confirmations |
| Permissions & Notifications | 8 | **LIVE_VERIFIED** for in-app inbox (worker turned real HelpMe and Connect Me events into inbox rows), read and read-all, target, preferences, devices, session-bound access. **DEPENDENCY_BLOCKED** for push delivery | Core and ConnectMe hosts | B-9 FCM; D-NT-01 defaults; C-5 logout hook; worker cadence |
| System Administration | 17 | **LIVE_VERIFIED** (all 17), incl. live restriction that revokes the user's access | Core host | Admin Release 08 suites need `SOLOMATE_ADMIN_APPROVED_SERVER`; P-4 stale default suite |
| Service Provider | 17 | **LIVE_VERIFIED** for profile, listings, categories, dashboard, document and media reads. **PROJECT_LEAD_APPROVAL_REQUIRED** for profile and listing submission (409 PolicyPending). **DEPENDENCY_BLOCKED** for uploads and media delete (503) | ServiceProvider host | P-16 submission rules; B-6 storage/scanner; P-9 upload policy values; P-10 schedule/archive; P-17 document delete |
| Health & Swagger | 3 | **LIVE_VERIFIED** on all 4 hosts; JWT Bearer scheme documented | all hosts | — |
| Google Maps adapters | — | **TEST_VERIFIED** offline (34/34: request shape, field masks, errors, timeout, cancellation, dual-stack connect fallback). **LIVE_VERIFIED** once (2026-12-01, demo key): route preview 200 `Available`, trip create 201, Places search 200 at provider level | Supervised runs only; the live check still expects 503 for routing because Google is disabled there | Production key, restrictions, billing and quota (B-4); saved-trip distance storage; P-8 for Places |

**Totals:** 135 source operations. **134 live-called on the real host** with their expected status; 1 is not registered (P-3).

## 3. Evidence (all commands run in `C:\Users\RAVI\Documents\SoloMate-Backend-Completion`)

| Evidence | Result |
|---|---|
| `tests/SoloMate.LiveCheck`, run `11291259451450` (Release, 4 real hosts, 4 isolated catalogues) | **390/390**, inventory coverage complete, 4/4 hosts stopped with ports released |
| Earlier live run `1129121719e055` (before the security scenario) | 348/348 |
| Connect Me runtime harness (Release, real host, SignalR) | 343/343 |
| Regression: Jwt component 61, TripPlanning controller 28/28 + component + home adapter 5/5, Admin components 67, Auth controller 36/36, HelpMe SQL 113/113, Notifications SQL 74/74, Google adapters 34/34, Provider assets 49/49, Health 19 | all exit 0 |
| `dotnet build Solo_Mate-backend.slnx` + all 17 test projects | 0 warnings, 0 errors |
| Not runnable here | Jwt SQL (catalogue exists, the harness refuses reuse), TripPlanning SQL ×3 (catalogue absent), Admin Release 08 (`SOLOMATE_ADMIN_APPROVED_SERVER`) |

Security scenario (Core host, all passing):
- **Tokens:** a forged token signed with the real key is accepted (control). Malformed, wrong-key, expired and 24-hour-lifetime tokens, and an administrator role claim on a traveler, all return 401.
- **Sessions and accounts:** a revoked session's unexpired token returns 401 on Trip Planning and HelpMe. A deactivated account gets 401 on both its token and a new login. An administrator restriction applied live gives the user 401 on both.
- **Ownership:** another traveler's read and start return 404.
- **Concurrency:** a stale trip version returns 409 and the trip stays Saved; a stale HelpMe version returns 409.
- **Validation:** problem+json with field codes (400), and an out-of-range page size returns 400.
- **Rollback:** a rejected second help request returns 409 `ACTIVE_REQUEST_EXISTS` with no request, outbox or history rows written.

## 4. Frontend integration contracts (no frontend source changed)

**Live OpenAPI documents:** `docs/api/Core.swagger.json`, `ConnectMe.swagger.json`, `ServiceProvider.swagger.json` and `HomeProfile.swagger.json`, exported from the real hosts. Each operation's request DTO, response DTO and observed live status codes are in `BACKEND_API_INVENTORY.csv` (columns `RequestDto`, `ResponseDto`, `LiveStatuses`).

| Client | Modules | Base routes |
|---|---|---|
| Flutter (traveler) | Auth, Home, Profile & Settings, Trip Planning, Connect Me (+ SignalR `/hubs/chat`), HelpMe, Notifications | `/api/auth/*`, `/api/v1/me/*`, `/api/v1/attractions`, `/api/v1/trips`, `/api/v1/connect-me/*`, `/api/v1/help-*`, `/api/v1/helpers/*`, `/api/v1/assignments/*`, `/api/v1/me/notifications*`, `/api/v1/me/devices/*` |
| Angular (system administrator) | Administration | `/api/v1/admin/*` |
| Angular (service provider) | Service Provider | `/api/v1/provider/*`, `/api/v1/service-categories` |

Rules for client developers:
- **Authentication:**
  - `POST /api/auth/login {email,password}` returns `accessToken` (15 min), `refreshToken` (7 days), `role` and `tokenType: "Bearer"`.
  - Refresh with `POST /api/auth/refresh {refreshToken}`. Rotation is mandatory: always store the new pair, because a reused or revoked refresh token returns 401.
  - `POST /api/auth/logout` (Bearer + `{refreshToken}`) revokes the session, so its access tokens stop working immediately.
  - Send `Authorization: Bearer <accessToken>` on every protected call.
- **Roles:**
  - `TRAVELER` for the Flutter routes.
  - `SYSTEM_ADMINISTRATOR` for `/admin`.
  - `SERVICE_PROVIDER` for `/provider`.
  - The wrong role returns 403. Anonymous requests and invalid, expired or revoked tokens return 401.
- **Errors:** RFC 7807 `application/problem+json`. HelpMe and Notifications add a `code` field (e.g. `ACTIVE_REQUEST_EXISTS`, `VERSION_CONFLICT`, `VALIDATION_FAILED`) and field errors. Show the `title`, and never parse `detail`.
- **Success envelope:** Administration and some Home/Profile responses use `ApiResponse<T>` `{success, message, data}`. Other modules return the DTO directly. Check the OpenAPI schema per operation.
- **Optimistic concurrency:** every mutation needs the version from the latest read, and a stale value returns 409 (reload and retry). Each module has its own version format:

  | Module | Version field and format |
  |---|---|
  | Trips | `rowVersion`, 8-byte base64 |
  | Administration | `version`, 8-byte base64, sent as `expectedVersion` |
  | HelpMe | `version`, 12-character string, sent as `expectedVersion`; plus a client-generated `idempotencyKey` per mutation |
  | Provider | `version` string, sent as `expectedVersion` |
  | Profile details | `rowVersion` string |
  | Notification preferences | integer `version` |
  | Connect Me | `version` base64, sent as `expectedVersion`; chat mutations also send a client `operationId` |

- **Pagination:**
  - Trips and attractions: `page` / `pageSize` (max 100) → `{items,page,pageSize,totalCount,...}`.
  - Administration: `page` / `pageSize` / `sort=newest|oldest`.
  - Notifications: cursor-based `filter=all|unread`, `cursor`, `limit` (max 50), with `readAllBoundary` for read-all.
  - Connect Me: cursor/limit per DTO.
- **Unavailable features:** fail-closed features return **503**. Show "temporarily unavailable" and don't retry in a loop.
- **CORS:** only `http://localhost:4200` today. Hosted Angular origins need P-12.

## 5. Running the integrated host (Development)
Every module is off unless its flag is set, and every module is Development-only (P-13). Secrets come from the environment or user secrets, never from committed files. `Jwt:SigningKey` is accepted **only** from the environment.

To reproduce the full live verification, run these two commands from the repository root (the profiles are defined in `tests/SoloMate.LiveCheck/Program.cs`):
```
dotnet build tests/SoloMate.LiveCheck -c Release
dotnet run --project tests/SoloMate.LiveCheck -c Release --no-build -- [--profile Core|ConnectMe|ServiceProvider|HomeProfile] [--results out.csv] [--swagger-out docs/api]
```

## 6. Configuration reference (exact names; double underscore = environment variable)

| Area | Keys | Notes |
|---|---|---|
| Database | `ConnectionStrings__SoloMate` | Must match the module guards (P-13) |
| JWT | `Jwt__Enabled`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey` | Signing key: base64, ≥32 random bytes, **environment only** |
| Auth API | `Authentication__ApiEnabled`, `Authentication__Otp__SecretKeyBase64` (≥32 bytes), `Authentication__PasswordBlocklistPath`, `Authentication__RateLimits__{n}__Operation`, `__Dimension`, `__PermitLimit`, `__Window` | Rate limits: the mandatory operation × dimension set is validated at startup (P-2 values pending) |
| Email (B-2) | not defined yet | No `IEmailDeliveryService` adapter exists; names are fixed when the provider is chosen |
| Google sign-in (B-5) | not defined yet | No `IGoogleTokenValidator` adapter |
| Google Maps (B-4) | `GoogleMaps__ApiKey`, `GoogleMaps__Routes__Enabled`, `GoogleMaps__Places__Enabled`, optional `GoogleMaps__TimeoutSeconds` (1–60, default 20), `GoogleMaps__LanguageCode` (default `en`), `GoogleMaps__RegionCode` (default `LK`) | Requires `TripPlanning__Enabled`. Restrict the key to the Routes and Places (New) APIs and the server IP; set quotas and budget alerts |
| Trip Planning | `TripPlanning__Enabled`, `TripPlanning__ApprovedDatabaseName`, `TripPlanning__ApprovedDatabaseServer`, `TripPlanning__ApprovedDatabaseGuid` | Guard reads `database_guid` |
| Home/Profile | `HomeProfileSettingsDemo__Enabled` | Catalogue pinned in `Program.cs` |
| Connect Me | `ConnectMe__Enabled`, `ConnectMe__CursorSigningKey`, `ConnectMe__SignalR__Enabled` | Catalogue pinned by its guard |
| HelpMe | `HelpMe__Enabled`, `HelpMe__Categories__{n}`, `HelpMe__Urgencies__{n}`, optional `HelpMe__MatchingWorker__Enabled` | Category/urgency values pending (D-HM-01) |
| Notifications | `Notifications__ApiEnabled`, `Notifications__Enabled`, `Notifications__HelpMeProducerEnabled`, `Notifications__ConnectMeProducerEnabled`, `Notifications__Worker__Enabled`, `Notifications__Worker__PollSeconds` (1–60), `Notifications__Worker__BatchSize` (1–500) | FCM (B-9): no adapter exists; push stays Pending |
| Administration | `Administration__Enabled`, `Administration__ApprovedDatabase__DataSource`, `__ServerName`, `__DatabaseName`, `__DatabaseGuid`, `Administration__ApprovedCategorySlugs__{n}`, `Administration__ApprovedReportOrigins__{n}`, `Administration__RestorationProvenanceApproved` | Administrators are never auto-created; provision through an approved fixture only |
| Service Provider | `ServiceProviders__Enabled`, `ServiceProviders__ApprovedDatabase__DataSource`, `__ServerName`, `__DatabaseGuid`, `ServiceProviders__Uploads__MaxMediaBytes`, `__MaxDocumentBytes`, `__MediaContentTypes__{n}`, `__DocumentContentTypes__{n}`, `__DocumentTypes__{n}`, `__MaxMediaPerListing`, `__RequireMalwareScan` | Storage and scanner adapters (B-6) do not exist yet; uploads return 503 |
| CORS (P-12, proposed) | `Cors__AllowedOrigins__{n}` | Exact origins only |

Safe setup: use `dotnet user-secrets` (Development) or the hosting platform's secret store. Never put values in `appsettings*.json` or the repository. Rotate any key that is ever printed or committed.

## 7. Google Maps live integration
**Status:** a supervised live run was done on 2026-12-01 with a demo key (details in `BACKEND_TEST_EVIDENCE.md`):
- Route preview and trip create returned real Google data through the real host.
- The Maps JavaScript map rendered the returned route.
- The run found a connection defect, since fixed: `DualStackConnector` is now wired into the Google HTTP client.
- After the fix, one live route call returned 200 `Available` in 3.8 s with no workaround.

Still open before production: a restricted production key with billing and quota alerts, saved-trip distance storage (schema decision), and exposing Places (P-8). The steps below remain the procedure for any new key.

1. Store the key only as `GoogleMaps__ApiKey` (user secrets or environment), restricted to the Routes and Places (New) APIs.
2. Run the offline suite first: `dotnet run --project tests/SoloMate.GoogleMaps.AdapterTests` (34/34).
3. Start the Core live-check host profile with `GoogleMaps__Routes__Enabled=true`. Then make **one** supervised `POST /api/v1/trips/route-estimates` with a 2-stop Colombo route, followed by one trip create.
4. Record the returned distance, duration and status in `BACKEND_TEST_EVIDENCE.md`, and update the live-check expectations for the routing-dependent operations from 503 to 200/201.
5. Places stays unexposed until P-8 (the `GooglePlaceId` column) is approved.

## 8. Changes in this final pass (uncommitted, awaiting authorization)

| File | Change |
|---|---|
| `tests/SoloMate.LiveCheck/Scenarios.cs` | New `SecurityAsync` scenario (42 checks) |
| `tests/SoloMate.LiveCheck/Program.cs` | Security scenario wired into the Core profile; in-memory signing material passed to the scenario; `--swagger-out` export |
| `docs/api/*.swagger.json` (new) | Live OpenAPI documents from the 4 hosts (scanned: no hosts, catalogue names or secrets) |
| `BACKEND_API_INVENTORY.csv` | New `RequestDto`, `ResponseDto`, `LiveStatuses` columns; run `11291259451450` |
| `BACKEND_INTEGRATION_BLOCKERS.md` | Post-merge status; P-12 … P-18; external adapter list |
| `BACKEND_TEST_EVIDENCE.md`, `BACKEND_PROGRESS.md`, `BACKEND_MODULE_STATUS.md`, `BACKEND_COMPLETION_MASTER_PLAN.md` | Updated with this pass |
| `FINAL_BACKEND_HANDOVER.md` (new) | This document |

No backend source file, `Program.cs`, schema or configuration was changed.

## 9. Definition of complete — honest status

| # | Criterion | Status |
|---|---|---|
| 1 | All approved business functions implemented | Met for every approved contract. Proposed-only routes (P-17) await approval |
| 2 | All supported authentication APIs work | **Not met**: 7 endpoints are fail-closed (P-14, B-2, B-5) |
| 3 | All required controllers registered | Met, except `ProfileController` (P-3) |
| 4 | Services and repositories resolve | Met (4 real hosts start; every Swagger operation served) |
| 5 | Database contracts compatible | Met (8 migrations; no pending model changes; no schema change) |
| 6 | Authorization and ownership enforced | Met: live negative tests (section 3) |
| 7 | Transactions and concurrency | Met: live rollback and stale-version tests; HelpMe single serializable owner transaction |
| 8 | Notification outbox integrated | Met for the in-app path; push is DEPENDENCY_BLOCKED (B-9) |
| 9 | Swagger exposes approved endpoints | Met (134/134 registered operations, JWT scheme documented) |
| 10 | Positive and negative tests pass | Met (390/390 live, 343/343 Connect Me, regression green) |
| 11 | Live API tests on isolated databases | Met |
| 12 | Health readiness accurate | Met (database + pending migrations; optional dependencies listed in Development) |
| 13 | Google adapters pass offline tests | Met (34/34) |
| 14 | Google live integration verified | **Partly met**: one supervised live run with a demo key succeeded (section 7). Production key, restrictions, billing and quota are still open |
| 15 | No unexplained blockers | Met: every remaining blocker is listed with an owner in `BACKEND_INTEGRATION_BLOCKERS.md` |
| 16 | Source and test evidence prepared | Met |

## 10. Decisions and inputs needed from the Project Lead (in priority order)
1. **Authorize committing** the section 8 changes on `feat/backend-completion`.
2. **B-4:** Google Maps key (expected tomorrow), then the section 7 run.
3. **P-14 + B-2 + P-2:** email provider, password and rate-limit policy, and routing the `AuthService` entry points. This unblocks registration, OTP and recovery.
4. **P-12:** CORS origins for the hosted Angular apps.
5. **P-13:** the staging/production database identity and guard strategy, plus the Data Protection key ring.
6. **B-9:** FCM project and credentials; FCM adapter approach and package.
7. **B-6 + P-9 + P-16:** storage, scanner, upload limits and provider submission eligibility.
8. **P-15:** trip cancellation for Draft/Saved (owner Gowsikan). Trip delete retention (BR-12).
9. **P-3, P-17:** `ProfileController`, the profile photo, district list, Connect Me discovery preferences, stop update and document delete contracts.
10. **D-HM-01, D-NT-01, C-1/P-18, C-2, C-5, B-7, B-10, P-4, P-8, P-10:** module-level decisions listed in `BACKEND_INTEGRATION_BLOCKERS.md`.
