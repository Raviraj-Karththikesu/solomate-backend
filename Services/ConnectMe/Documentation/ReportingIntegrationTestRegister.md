# Connect Me - Reporting Database Integration Test Register

Status: Proposed scenarios.
Execution environment: Approved SQL Server test database.
Executed: 0/25.
Passed: 0.
Failed: 0.

## Persistence and Server-Controlled Fields

RI-01: Persist valid report without message evidence.
RI-02: Persist report with authorized message evidence.
RI-03: Verify server-generated ReportId.
RI-04: Verify server-assigned ReporterId and Origin.
RI-05: Verify initial Open status and UTC timestamps.
RI-06: Verify persisted data and generated RowVersion.

## Identity and Account Authorization

RI-07: Reject nonexistent reporter.
RI-08: Reject inactive reporter.
RI-09: Reject reporter without Traveler role.
RI-10: Reject nonexistent or non-traveler target.
RI-11: Reject self-reporting.

## Validation and Field Limits

RI-12: Reject blank category.
RI-13: Accept approved category at valid schema length.
RI-14: Reject category exceeding 80 characters.
RI-15: Accept description of exactly 1000 characters.
RI-16: Reject description exceeding 1000 characters.

## Evidence Authorization and Privacy

RI-17: Reject nonexistent or empty evidence identifier.
RI-18: Reject evidence from unrelated conversation.
RI-19: Reject evidence unrelated to reported traveler.
RI-20: Enforce approved message visibility rules.
RI-21: Verify responses never expose private evidence content.

## Owner-Scoped Queries

RI-22: Owner can retrieve an authorized report.
RI-23: Another traveler cannot retrieve the report.
RI-24: Paginated queries return only actor-owned
       Connect Me reports and reject ineligible actors.

## Transaction Failure

RI-25: Verify rollback and no persisted report when
       creation fails, including concurrent authorization
       changes under the approved transaction strategy.

## Execution Rules

Every scenario is currently NOT EXECUTED.

Each scenario requires actual execution evidence.
Grouped scenarios require evidence for every subcase.

Category-dependent cases require approved catalog values.
Evidence-dependent cases require approved access rules.

Use only an authorized, isolated SQL Server test database.
Do not create or apply migrations.
Do not delete or recreate the database.
Do not activate runtime endpoints.

The original 45 Connect Me database scenarios remain
separate and retain their NOT EXECUTED status.

Lead schema checks and component tests are not
substitutes for these integration scenarios.
