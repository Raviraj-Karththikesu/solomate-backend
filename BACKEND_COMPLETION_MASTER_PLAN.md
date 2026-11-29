# SoloMate Backend Completion — Master Plan

| Item | Value |
|---|---|
| Workspace | `C:\Users\RAVI\Documents\SoloMate-Backend-Completion` (fresh clone, 2026-11-29) |
| Remote | `https://github.com/Raviraj-Karththikesu/solomate-backend.git` |
| Verified `origin/develop` | `908a7c224bd947b5fcdc94ee0b27d6bda313ed15` (Merge PR #25, 2026-11-27 18:11 +0530) |
| Historical audit SHA | `4a6f181` — **superseded**; two trip-planning commits landed after it (`5893166`, `c93b258`) |
| Local branch | `feat/backend-completion` (from `908a7c2`; not pushed) |
| Toolchain | .NET SDK 10.0.401 targeting net8.0; LocalDB 17.0.4025.3; dotnet-ef 8.0.30 |

The original workspace `Desktop\Solomate app backend\SoloMate-Git` (branch
`feat/raviraj-administration-integration`, uncommitted `Program.cs`) was **not modified**.

## Architectural facts that shape the plan

1. **Every module controller is `[NonController]`** and is registered only by a
   module feature provider behind a Development-only flag (`TripPlanning:Enabled`,
   `ConnectMe:Enabled`, `Administration:Enabled`, `ServiceProviders:Enabled`,
   `HomeProfileSettingsDemo:Enabled`). Only `HealthController` is always on.
   An unmodified host therefore exposes 1 of 97 operations. That is intentional.
2. Activating any module requires `Program.cs` changes plus approved
   database guards. That is Project Lead territory.
3. The EF model matches the 8 migrations (`dotnet ef migrations
   has-pending-model-changes` reports no changes). All HelpMe and Notification
   tables already exist in the shared model. **No new migration is required
   for the work planned below.**

## Work sequence

| # | Work package | Ownership | Status |
|---|---|---|---|
| 0 | Baseline verification, inventory, records | — | DONE |
| 1 | Authentication REST controller wired to the existing `IAuthService`; fail-closed module registration; tests | Auth module | DONE (TEST_VERIFIED); host wiring awaits approval (P-1) |
| 2 | HelpMe repositories → services → REST controllers over the existing contracts and policies | HelpMe module | DONE (TEST_VERIFIED, 113/113 SQL ×2); host wiring awaits approval (P-5) |
| 3 | Notifications: repositories, services, REST API, outbox delivery worker | Notifications module | DONE (TEST_VERIFIED, 74/74 SQL ×2); host wiring awaits approval (P-6); FCM blocked (B-9) |
| 4 | Google Maps provider adapters (Places New, Routes) behind `IRoutingService` and an attraction-place abstraction; fail-closed without credentials | Trip Planning | DONE (TEST_VERIFIED offline, 28/28); live calls BLOCKED on key and billing (B-4); wiring P-7; place-id schema P-8 |
| 5 | Service Provider document and media endpoints over the existing services | Service Provider | DONE (TEST_VERIFIED, 49/49 SQL ×2); uploads fail closed until policy and storage are approved (P-9, B-6); schedule and archive need decisions (P-10) |
| 6 | Health readiness: DB and dependency checks, Swagger JWT security definition for every module | Infrastructure | DONE (19/19; real-host RUNTIME_VERIFIED for health); Swagger security wiring awaits approval (P-11) |
| 7 | Resolve the `ProfileController` duplicate (unregistered; superseded by `/api/v1/me/profile/details`) | Home/Profile | PROJECT_LEAD_APPROVAL_REQUIRED (P-3) |
| 8 | Combined Development host activation and end-to-end runtime/Swagger verification on an approved isolated DB | Project Lead | DONE: merged in PR #26 (`45ebad5`); live check 390/390 on 4 real hosts, 134/135 operations |
| 9 | Final integration pass: security negatives, OpenAPI export, P-12…P-18 proposals, `FINAL_BACKEND_HANDOVER.md` | Project Lead review | DONE (uncommitted, awaiting authorization) |
| 10 | Google Maps live integration (B-4) | Trip Planning | WAITING FOR KEY (handover section 7) |

Each package follows the same loop: reuse existing contracts, implement, add a
targeted test harness, build, re-run the regression set, then update the
records.

## Regression set (run after every package)

```
dotnet restore Solo_Mate-backend.slnx
dotnet build   Solo_Mate-backend.slnx
dotnet run --project tests/SoloMate.Jwt.ComponentTests
dotnet run --project tests/SoloMate.TripPlanning.ControllerTests
dotnet run --project tests/SoloMate.TripPlanning.ComponentTests
dotnet run --project tests/SoloMate.TripPlanning.HomeAdapterTests
dotnet run --project tests/SoloMate.Administration.Tests -- --account-components
dotnet run --project tests/SoloMate.Authentication.ControllerTests
dotnet run --project tests/SoloMate.HelpMe.SqlTests   # creates a new isolated LocalDB catalogue
dotnet run --project tests/SoloMate.Notifications.SqlTests   # creates a new isolated LocalDB catalogue
dotnet run --project tests/SoloMate.GoogleMaps.AdapterTests  # offline; scripted HTTP, no key
dotnet run --project tests/SoloMate.ServiceProvider.AssetTests # creates a new isolated LocalDB catalogue
dotnet run --project tests/SoloMate.Health.Tests              # creates a new isolated LocalDB catalogue
```

Requirements source: the Project Lead's `solomate document.zip` (14 PDFs: the Phase 01/02
definitions and the Task 01–09 module specifications). Each work package is
checked against its module's specification.

SQL suites run only against their dedicated approved catalogues. See
`BACKEND_INTEGRATION_BLOCKERS.md`.
