# Task 07 Centralized Integration Requirements

## 1. Shared Database Ownership

The project lead owns shared entity relationships,
AppDbContext configuration and migrations.

Proposed notification storage components:

- DeviceToken
- Notification
- NotificationPreference
- DeliveryLog
- OutboxEvent

Final entity names, data types, foreign keys,
concurrency fields and indexes require approval.

The existing RefreshSession entity must be reviewed
for compatibility with the proposed session contract.

Do not introduce an independent session table.

## 2. Device Registration

The approved persistence implementation must:

- Derive UserId and SessionId from trusted authentication.
- Validate the active account and session.
- Enforce installation ownership and trusted rebind authority.
- Protect raw push tokens using approved encryption.
- Enforce token hash uniqueness.
- Rotate registration generation on reassociation.
- Prevent stale queued work from targeting new registrations.
- Revoke appropriate registrations at sign-out.
- Prevent stale provider responses from deactivating
  a replacement registration.

These operations require atomic persistence enforcement.

## 3. Event Production

Connect Me and HelpMe producers must commit
business state and the corresponding OutboxEvent
in the same database transaction.

Only trusted backend producers may create events.

Public clients must not submit arbitrary notification events.

The schema-version-1 event codec must be used
at the approved serialization boundary.

Producer event names, aggregate types, field names,
recipient rules and target mappings require final
cross-module contract confirmation.

## 4. Outbox Processing

The worker must:

- Claim due events atomically.
- Use a unique lease nonce.
- Validate event schema and relationships.
- Resolve eligible recipients.
- Prevent duplicate EventId and RecipientUserId pairs.
- Persist notifications and initial delivery records
  or suppression results atomically.
- Mark the outbox event processed in the same transaction.
- Apply bounded retries and quarantine invalid events.
- Prevent stale workers from committing results.

## 5. Push Delivery

Before provider dispatch, recheck:

- Account status.
- Session validity.
- Device ownership.
- Registration generation.
- Master and category notification preferences.
- Current domain target authorization.
- Event expiry.
- Current worker lease.

A maximum of four provider send attempts is allowed.

Retries create new attempt records.

Terminal attempts must never reopen.

Unknown provider outcomes must be recorded honestly.

Provider acceptance is not proof of device delivery.

## 6. Worker Recovery

Delivery and outbox lease renewal contracts exist.

Atomic renewal and lease recovery must be implemented
and verified in the approved database repositories.

Expired Sending leases require UnknownOutcome handling.

Retry successors must be created atomically and
must respect eligibility, generation and expiry.

## 7. Notification Inbox

The repository must enforce recipient ownership.

Notification ordering must be deterministic.

ReadAt must be idempotent and use server UTC.

Signed read-all boundaries must remain separate
from paging cursors.

Concurrent insertion must not cause notifications
outside the captured snapshot to be marked as read.

Notification read status is independent of chat read receipts.

## 8. API Integration

Implement approved authenticated endpoints for:

- Device registration and deactivation.
- Notification listing.
- Mark individual notification read.
- Mark snapshot notifications read.
- Get and update notification preferences.
- Resolve authorized notification targets.

Confirm exact route prefixes, HTTP status mappings,
response envelopes and concurrency contracts.

Register approved services through shared DI.

Verify Swagger and authorization.

## 9. Cryptographic Configuration

The current boundary service uses ASP.NET Core
Data Protection.

Production key persistence, access restrictions,
rotation and multi-instance behavior require
approved deployment configuration.

Ephemeral test keys are not production configuration.

## 10. Helping Mode

Helping Mode requires explicit user opt-in.

The HelpMe integration must validate current
helper eligibility and relevant offer status.

Notification push preferences must not substitute
for Helping Mode authorization.

## 11. Integration Gate

Proceed with EF repositories, runtime services,
controllers, background workers and actual provider
delivery only after the appropriate schema and
project-lead approval.

Do not create or modify migrations independently.