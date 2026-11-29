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
