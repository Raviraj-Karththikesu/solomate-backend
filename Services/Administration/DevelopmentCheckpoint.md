# System Administration integration checkpoint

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
