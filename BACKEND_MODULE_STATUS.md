# Backend Module Status

Evidence date: 2026-11-29. Baseline `908a7c2` plus local branch `feat/backend-completion`.
Levels: BUILD_VERIFIED · TEST_VERIFIED · RUNTIME_VERIFIED · LIVE_EXECUTION_CONFIRMED · PENDING · BLOCKED.

| Module | Owner | APIs | Controller registration | Service / repository | DB dependencies | Tests executed this session | Live | Remaining | Acceptance |
|---|---|---|---|---|---|---|---|---|---|
| Authentication | Raviraj (JWT foundation) | 10 | **New:** `AuthenticationControllerFeatureProvider`; host wiring not added (P-1) | `AuthService` (10 use cases) exists; **new** `AddAuthenticationApiModule` (fail-closed) | User, VerificationChallenge, RefreshSession, PasswordResetToken, ExternalIdentity, AuthAuditEvent (existing) | Auth controller 36/36; Jwt component 61/61 | No | P-1 wiring; email provider (B-2); approved OTP key, blocklist, rate limits (B-3); Google (B-5) | TEST_VERIFIED |
| Trip Planning | Gowsikan | 14 | `TripPlanning:Enabled` | Implemented; routing = OpenRouteService / Unavailable | District, Location, Attraction, Trip, ItineraryDay, TripStop, … | Controller 28/28, Component pass, HomeAdapter 5/5 | No | Google adapters (WP-4); SQL suites need their DB | TEST_VERIFIED (component level) |
| Home & Profile | Rasath | 17 + 1 unregistered | `HomeProfileSettingsDemo:Enabled` (pinned to one LocalDB catalogue) | Implemented | Profile, UserPreference, UserInterest, PersonalEmergencyContact, SavedPlace | Build only | No | Profile photo endpoint absent; `ProfileController` duplicate (P-3) | BUILD_VERIFIED |
| Connect Me | Prasanna | 25 | `ConnectMe:Enabled` | Implemented, plus notification producer | ConnectionRequest … ChangeFeed | Build only (runtime DB absent) | Historical 343/343 (README) | Runtime re-run needs `SoloMate_Prasanna_ConnectMe_Release08` | BUILD_VERIFIED |
| HelpMe | Raviraj (Task 03 owner: Rathushayini) | **23** (new `HelpMeController`, spec §09 routes) | **New:** `HelpMeControllerFeatureProvider`; host wiring not added (P-5) | **New:** all 9 contract repositories + lifecycle and idempotency repositories + serializable unit of work; all 9 contract services + skills, timeline, reference, matching coordinator, matching worker, outbox stager. Existing policies reused unchanged | Existing tables only: HelpRequests, HelpOffers, HelpAssignments, HelpStatusHistories, HelpFeedbacks, HelperAvailabilities, HelperSkills, IdempotencyOperations, OutboxEvents, UserPreferences (helping-mode flag), Blocks, AccountRestrictions. **No migration** | HelpMe SQL 113/113, twice, on a fresh isolated LocalDB (incl. in-process HTTP + JWT + Swagger) | No (shared host not wired) | P-5 wiring; categories/urgencies D-HM-01; emergency directory entity B-7 (503 until approved); contract conflicts C-1 and C-2 | TEST_VERIFIED (persistence-backed) |
| Notifications | — | **0** | None | Policies/validators only: **0 of 6 services and 0 of 7 repositories**; `NotificationWorker` is an empty class | DeviceToken, NotificationPreference, OutboxEvent, Notification, DeliveryLog (existing) | — | No | WP-3; worker hosting approval | PENDING |
| Administration | Raviraj | 17 | `Administration:Enabled` | Implemented | Report, ReportDecision, AdminAuditEvent, AccountRestriction, provider tables | account-components 67/67 | No | Release08 suites BLOCKED (B-1); default suite stale (expects 7 migrations / 54 tables, model has 8 / 55) | TEST_VERIFIED (components) |
| Service Provider | Vimaltan | 12 | `ServiceProviders:Enabled` | Implemented incl. document/media services | ProviderProfile, ProviderListing, ListingMedia, ProviderDocument, ServiceCategory | Build only | No | Document and media endpoints not exposed (WP-5); submission rules now explicit (Draft/ChangesRequested[/Unpublished]), so confirm the business rule | BUILD_VERIFIED |
| Health | Raviraj | 1 | Always | Uses `AppDbContext` directly (approved exception) | — | Build only | No | Readiness/dependency checks (WP-6) | BUILD_VERIFIED |

**Totals (regenerated with `tools/Generate-BackendApiInventory.ps1`):** 120
source-defined operations in 19 controllers:
- 97 from the baseline audit.
- 10 of those 97 are Authentication operations that moved this session from 503 placeholders to implemented and feature-gated.
- 23 are new HelpMe operations.
- 1 is unregistered (`ProfileController`).

The Notifications REST API and delivery worker do not exist yet (WP-3).
