# System Administration integration checkpoint

## J25 account management

Source baseline `d27c72a5866f48da17b659d8ca2c52936682e035` includes the approved Release 08 merge. The status endpoint is `PATCH /api/v1/admin/users/{userId}/status`. It accepts the existing UserStatusRequest and returns the updated UserAdminDto in the normal API envelope. The client supplies the version returned by user detail. The authenticated administrator and session family come from the centralized bearer principal.

Only Traveler targets are eligible. The provider lifecycle currently supplies no authorization to change provider account availability safely. Self, administrator and unknown-role targets are forbidden. Suspension creates the restriction and revokes every unrevoked target session. Reactivation closes the open restriction, preserves historical rows and leaves session revocation and email verification intact. The shared Authentication unit of work owns the transaction. The status writer locks the authorizing administrator and family, and takes an update lock on the target user. Centralized login and rotation participate in optimistic concurrency on that user. The audit insert is part of the same commit as the account operation.

### Approved account audit identifiers

The approved actions are `UserSuspended` and `UserReactivated`, both with `TargetType=User` and the target user's ID. Reasons belong to the restriction row. The suspension CorrelationId is 66 characters. It contains the restriction GUID (32 lowercase hex digits) and the generated user and restriction rowversions (16 uppercase hex digits each), separated by colons. The reactivation event uses the 32-character restriction GUID. Both fit the existing `nvarchar(100)` column. Version values are read inside the transaction after the business writes and before commit. A missing or mismatched suspension event, actor, timestamp, version or restriction identity prevents restoration. Legacy restrictions without this proof require separate review.

Suspension uses the approved audit mapping under the guarded Development runtime. Reactivation still requires Authentication to confirm that independent disablements always write the user row even when already inactive, or otherwise invalidate this proof, and that concurrent security holds cannot be lost. Release 08 provides no separate disablement-cause field. Until Authentication confirms those guarantees, keep `Administration:RestorationProvenanceApproved` false (the default). A later benign user update also invalidates the proof and requires manual review.

### Isolated database approval

The lead supplies four values in trusted local configuration under `Administration:ApprovedDatabase`.

| Key | Approved value |
| --- | --- |
| DataSource | SQL client endpoint used by the existing SoloMate connection |
| ServerName | Actual instance identity returned by SERVERPROPERTY('ServerName') |
| DatabaseName | Exact case-preserved isolated catalogue name returned by DB_NAME() |
| DatabaseGuid | Nonempty database_guid from sys.database_recovery_status for that catalogue, in hyphenated GUID format |

With the Development, JWT and administration opt-ins, startup checks the actual EF connection before listening. It rejects attached files, failover partners, the shared default catalogue and system databases. Read-only queries verify the live identity and all eight migration IDs in dbo.__EFMigrationsHistory. A missing permission, history table, identity or inventory prevents startup. Keep the feature disabled until the isolated target has been verified and approved.

The J25 Release solution build succeeded with zero warnings and zero errors. The final `--account-components` run passed all 67 database-independent checks, including audit storage compatibility, protected targets, stale versions, restoration gating, database identity and migration validation, Swagger and anonymous HTTP rejection. The success envelope used a test repository. Run this suite with `dotnet run -c Release --no-build --no-restore --project tests/SoloMate.Administration.Tests -- --account-components`.

Live verification still requires an approved isolated Release 08 database for login/rotation races, stale writes, concurrent status mutations, restriction and session persistence, audit failure rollback, startup identity checks and authenticated HTTP results. The historical SQL test entry point provisions its own catalogue and expects a seven-migration inventory.

## Historical pre-integration checkpoint

Reviewed on 23 November 2026 against `df18d649e39ef9bd5e877eb1b878c4a450d22064` on `feat/raviraj-administration-integration`, plus the working-tree changes for Development registration and request validation.

## Development host

Administration is off by default. Enabling it requires the Development environment, `Administration:Enabled=true`, and the existing `Jwt:Enabled=true` configuration with a valid centralized JWT issuer, audience and environment-provided signing key. The host uses the existing database registration. Only the five explicitly listed administration controllers are added to normal MVC discovery.

`Administration:ApprovedReportOrigins` is an optional configuration array of server-approved producer codes. Its default is empty. The isolated test fixture's origin is for its own test data. The lead and reporting owner still need to identify authorized live producers and their evidence scope.

| Area | Implemented in this checkout | Dependency or limit |
| --- | --- | --- |
| Dashboard and users | Actual total user count, filtered and paginated user list, user detail with version | The accepted dashboard DTO contains only the total user count. |
| Account status | Request accepts Active or Restricted, a required reason up to 1,000 characters and an eight-byte expected version. Unknown JSON fields are rejected. | No mutation route. Release 08, Authentication ownership, protected-target rules and restore eligibility must be settled before implementing the status transaction. |
| Report moderation and history | Scoped metadata reads, Open to Reviewing, then Resolved or Dismissed. A terminal decision and its reason persist once per report. Review transitions and audit writes share a transaction. | The existing audit-events query supports history by report target and ID. Broader evidence access and any distinct decision-history response require a contract. |
| Administrative audit | Read-only filtered and paginated events with server-attributed actors. Existing report and provider mutations append events transactionally. | Additional producer actions need agreed identifiers. |
| Provider reviews | Eligible queue and detail, Rejected and ChangesRequested decisions on PendingReview, rowversion checks and atomic decision/audit writes. | Approval requires verified evidence and an authorized verification source. Document presence alone cannot establish either. |
| Service categories | Shared storage exists. The provider-side contract describes an active catalogue. | Admin write operations, taxonomy and safety-rule authority await lead and provider-owner decisions. |
| Notification outbox | Shared outbox storage and the v1 notification catalogue exist. | Administration needs approved event names, payloads, recipients, target resolution and a same-transaction producer boundary. |

## Release 08

The approved baseline is `911a4e6a88cd3810cad9d193c97cf2981b08f3a4`. The common ancestor with this branch is `2c5488550fdd2f2723b58418c5666ddec9ae9c9a`. A read-only three-way preview found four added files and two clean updates. The changes cover AccountRestriction, its configuration and migration, the EF snapshot and AppDbContext. The branch has seven migrations. The release script's SHA-256 matches the manifest (`D5E01F6C7F68C5D5F3F66244C278529E0366243B90181FF57FF9A7BB6C123673`).

Separate lead approval is required to integrate this commit. After integration, suspension and reactivation need to preserve restriction history and commit authorized account status, applicable session revocation, restriction and audit changes atomically. The approved model supports one open restriction per user, distinct target and acting administrator, ending actor and reason, and rowversion concurrency.

## Verification

- The initial parallel restore exited 1 without diagnostics. `dotnet restore Solo_Mate-backend.slnx -m:1 -v:minimal` succeeded.
- `dotnet build Solo_Mate-backend.slnx -c Release --no-restore -m:1` built all four projects with zero warnings and zero errors.
- `dotnet test Solo_Mate-backend.slnx -c Release --no-build --no-restore -m:1` passed 80 JWT component checks and 61 authentication orchestration checks.
- Loopback probes launched the Release host with a process-local signing key and an unused SQL endpoint. With administration off, Swagger omitted its operations and the users route returned 404 with JWT both on and off. With both opt-ins in Development, Swagger exposed the 11 expected operations, ordinary health-route discovery was preserved, all 11 returned 401 anonymously, and a malformed bearer returned 401. Development without JWT and Staging with either JWT setting rejected administration startup. The first negative probe timed out waiting for process exit. The rerun observed the expected startup exception and verified that no listener opened.
- A separate database-free .NET 8 probe against the Release assembly passed ten account-status DTO checks covering valid inputs, invalid reason/status/version, and server-controlled fields.
- Jeni's accepted commit `1c968e9` is in branch history. The historical 115-check runner is absent from this checkout and that commit. The previous integration handover at `2666e07` records 51 separate SQL-backed administration checks on its candidate. Neither result is a fresh SQL regression on this checkout.

Before DB-writing regression, verify and approve an isolated Release 08 database. The present administration SQL runner creates a fresh catalogue with model-generated tables and asserts seven migrations and the pre-08 inventory. The JWT SQL runner also has an explicit seven-migration target. Preserve those original checkpoint assumptions and use a Release 08-compatible fixture for the new regression. Verify authenticated role denials and reads, rejection and dismissal, stale and simultaneous decisions, rollback and audit history. Once account mutations are implemented, cover protected targets, session revocation, preservation of closed restrictions and competing status changes. Obtain the original 115-check runner to reproduce that suite independently.


## J36 - Release 08 administration verification

Verified on 23 November 2026.

This section supersedes earlier pending verification notes.

### Completed verification

- J25: 67/67 database-independent administration checks.
- J28: Release 08 account suspension SQL integration passed.
- J28: Transaction rollback and concurrent authentication tests passed.
- J32C: Actual backend startup and 12 Swagger operations verified.
- J33C: 20/20 authenticated HTTP and database checks passed.
- J34: Account management checkpoint committed as 489c1de.
- J35C: 50/50 report and provider checks passed.
- J35C: Actual HTTP report resolution and dismissal passed.
- J35C: Report origin filtering and evidence privacy passed.
- J35C: Provider rejection and changes-requested workflows passed.
- J35C: Repository-level audit fault rollback verification passed.
- J35C: Backend shutdown and fixture cleanup completed.

### Isolated database

Database: SoloMate_J26_Administration_Release08

Database GUID: F6AEC01E-12D3-470E-8D49-4D2B3D38B333

All eight approved migrations verified.
Original empty application-data baseline preserved.

The test harness requires the verified current LocalDB
server identity through SOLOMATE_ADMIN_APPROVED_SERVER.

No independent migrations or schema changes were performed.

### Remaining dependencies

- Live report producer codes and evidence authorization.
- Provider approval evidence and verification authority.
- Service category management ownership and write contract.
- Administration notification events and recipient contracts.
- Authentication restoration provenance guarantee.
- Final combined regression and integration review.

Keep account reactivation gated.

Keep unapproved provider approval unavailable.

Keep live report origins unapproved until owner confirmation.

Administration remains disabled by default.
Production activation has not been performed.
