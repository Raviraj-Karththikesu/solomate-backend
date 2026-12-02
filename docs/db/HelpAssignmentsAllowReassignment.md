# Schema change for review: let a withdrawn HelpMe request be taken over

**Status: prepared, NOT applied to any shared database.** Apply only after approval.

## Why
Helper withdrawal now returns the request to Searching so another helper can accept it. The database allowed only one assignment per request for all time (`UX_HelpAssignments_HelpRequestId`, unique on `HelpRequestId`), so a second helper's accept failed.

## The change (one index)
| | Before | After |
|---|---|---|
| `UX_HelpAssignments_HelpRequestId` | unique on `HelpRequestId` | unique on `HelpRequestId` **where `[Status] IN (1, 2, 3, 4)`** (Assigned, OnTheWay, Arrived, Completed) |

Cancelled assignments (status 5) are kept as history and no longer block a new assignment. A request can still never have two live or completed assignments. No table, column or data changes.

Files: `Migrations/20261202022824_HelpAssignmentsAllowReassignment.cs` (EF) and the reviewable, idempotent script `docs/db/20261202_HelpAssignmentsAllowReassignment.sql`. Apply with either `dotnet ef database update` or the script (it records the migration in `__EFMigrationsHistory`, so running both is safe).

## Code changes that go with it
* `HelpAssignmentConfiguration`: the request relationship is one-to-many; the index has the filter above.
* `HelpAssignmentRepository.GetByRequestIdAsync`: returns the assignment currently holding the request (not cancelled), so a request whose helper withdrew can be accepted again.
* `HelpMeLifecycleRepository.FindAssignmentByRequestAsync`: prefers the live assignment, else the most recent cancelled one (previously it would throw once a request had two rows).

## Checked
* Throwaway LocalDB database: migrated to the previous migration, ran the script (index became filtered, history row added), re-ran it (no-op), rolled back with `dotnet ef database update <previous>` (index restored). Database dropped.
* `SoloMate.HelpMe.SqlTests`: 118 checks passed, 0 failed, including the new takeover scenario (withdraw, a helper who became available is offered the request, accepts, one cancelled plus one live assignment on the same request, the requester sees the live one, the withdrawing helper is not offered it again).

## Risks and rollback
* Adding the filter cannot fail on existing data (it only loosens the rule).
* Rolling back (`Down`) re-creates the unconditional unique index and **fails if any request already has a cancelled assignment plus another assignment**. Before rolling back, check:
  `SELECT HelpRequestId FROM HelpAssignments GROUP BY HelpRequestId HAVING COUNT(*) > 1;`
* Helpers whose offers were withdrawn when the first helper accepted are still never re-offered (approved offer-history policy). With a small helper pool the request may therefore still end Unfulfilled.
* The requester gets no notification when their helper withdraws (a new event type is needed).

## Release identity: runtime guards now expect this migration
The Trip Planning, Administration, Provider and Connect Me runtime guards each hard-code the approved migration chain ("SQL Release 08") and refuse to start on any other chain. They now list `20261202022824_HelpAssignmentsAllowReassignment` as well, so **any database a guarded module runs against must have this migration applied before the backend starts** (otherwise the host exits with "Source migration chain differs"). Tests that count migrations were updated (8 to 9).

## Applied locally (2026-12-02)
Applied to `SoloMate_LiveCheck_Core_20261129` on this machine only (the database `run-backend-local.ps1` uses). Not applied to the other LiveCheck catalogues on this machine (`SoloMate_Prasanna_ConnectMe_Release08`, `SoloMate_Vimaltan_ServiceProvider_Release08`, the HomeProfile one): they belong to other team members, and `tests/SoloMate.LiveCheck` will fail its guards for those hosts until the script is run there.
Live results on the migrated database: `helpme-withdraw` 15/15, `helpme-e2e` 37/37, `helpme-failures` 21/21.
