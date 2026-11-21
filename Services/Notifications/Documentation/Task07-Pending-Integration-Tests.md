# Task 07 Pending Integration Verification

All scenarios in this document are NOT EXECUTED.

These are integration verification categories,
not additional passed automated tests.

## Database and Concurrency

- Approved migration and schema compatibility.
- Device registration uniqueness.
- Concurrent installation reassociation.
- Token rotation and encryption.
- Session revocation and account suspension.
- Registration generation isolation.
- Concurrent notification deduplication.
- Atomic business state and outbox creation.
- Atomic notification and delivery record creation.
- Event processing rollback.
- Concurrent outbox claims.
- Concurrent delivery claims.
- Atomic lease renewal.
- Expired lease rejection.
- Stale worker commit rejection.
- Recovery successor uniqueness.
- Terminal attempt immutability.
- Preference optimistic concurrency.
- Idempotent notification read operations.
- Read-all snapshot isolation.
- Deterministic pagination.

## Authentication and API

- Unauthenticated endpoint rejection.
- Revoked session rejection.
- Unauthorized account role rejection.
- Cross-account device access rejection.
- Cross-account notification access rejection.
- Domain target authorization.
- Invalid cursor HTTP response.
- Expired boundary HTTP response.
- Preference concurrency HTTP response.
- Request validation and shared response envelope.
- Swagger contract verification.

## Provider and Worker

- Approved provider configuration.
- Provider acceptance recording.
- Permanent provider failure handling.
- Quota and transient retry handling.
- Retry-After enforcement.
- Maximum attempt enforcement.
- Expired push suppression.
- Preference changes before dispatch.
- Account switch during queued delivery.
- Stale generation token invalidation rejection.
- Worker crash and unknown outcome recovery.
- Protected credential and token handling.
- Duplicate delivery mitigation.

## Cross-Module Integration

- Connect Me event production.
- Chat notification event production.
- HelpMe event production.
- Helping Mode eligibility.
- Current request and assignment authorization.
- Session sign-out notification revocation.

## Android Integration

Outside the current backend-only checkpoint:

- Android runtime notification permission.
- Permission denied behavior.
- Device token refresh.
- Foreground and background notification handling.
- Notification tap navigation.
- Actual device delivery verification.

## Test Reporting Rule

A scenario may be marked PASSED only after
actual execution with recorded evidence.

The 262 database-independent automated tests
do not establish database transaction correctness,
runtime authorization, or actual push delivery.