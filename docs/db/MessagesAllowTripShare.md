# Schema change for review: allow a "TripShare" chat message

**Status: prepared, NOT applied to any shared database.** Apply only after approval.

## Why
"Share Trip Plan" in the Connect Me chat sends a snapshot of a saved trip (name, dates, place count, places) as one message. The `Messages` table only allows five message kinds (`Text`, `Image`, `Pdf`, `Location`, `Contact`) through two check constraints, so a `TripShare` message cannot be stored.

## The change (two check constraints, no tables, columns or data)
| Constraint | Before | After |
|---|---|---|
| `CK_Messages_Kind` | `Kind IN ('Text','Image','Pdf','Location','Contact')` | adds `'TripShare'` |
| `CK_Messages_Content` | `Location`/`Contact` need a `PayloadJson` | `TripShare` needs a `PayloadJson` too (the snapshot) |

Files: `Migrations/20261202163511_MessagesAllowTripShare.cs` (EF) and the reviewable, idempotent script `docs/db/20261202_MessagesAllowTripShare.sql` (records the migration in `__EFMigrationsHistory`; running both is safe).

## Checked
Throwaway LocalDB database (dropped afterwards): migrated to the previous migration; both constraints lacked `TripShare`. Ran the script: both contain it. Re-ran it: no-op. Rolled back with `dotnet ef database update 20261202022824_HelpAssignmentsAllowReassignment`: both constraints back to the old definitions.

## What this does NOT include yet
Only the schema. The send path is not built: request payload, server-side snapshot of a trip the sender owns (no private notes, no unrelated trips), read-only "View Plan" endpoint limited to the two participants, the history/inbox/forward/idempotency handling of the new kind, and the Flutter menu item. Those follow once the schema is approved.

## Release identity: runtime guards now expect this migration
The Trip Planning, Administration, Provider and Connect Me guards list the approved migration chain and refuse to start on any other. They now include `20261202163511_MessagesAllowTripShare`, so **every database a guarded module runs against needs this migration before the backend starts**. Tests that count migrations were updated (9 to 10).

## Risks and rollback
* Loosening a check cannot fail on existing data.
* Rolling back fails if any `TripShare` message exists; delete or convert those rows first:
  `SELECT COUNT(*) FROM Messages WHERE Kind = 'TripShare';`
* Not applied to `SoloMate_LiveCheck_Core_20261129` yet; `run-backend-local.ps1` will refuse to start against it until it is (apply with the script or `dotnet ef database update`).
