# Connect Me - Targeted Transactional Boundaries

Baseline: 146784c
Status: Proposed contracts for centralized integration.
Persistence implementation: Not implemented.

## 1. Connection Request Creation

Within one transaction:

- Resolve authenticated traveler identity.
- Verify both traveler accounts are active.
- Reject self requests and effective blocks.
- Check existing pending requests for the unordered pair.
- Check existing active connections.
- Create the pending request using approved pair rules.
- Enforce database uniqueness during concurrent requests.
- Persist approved synchronization changes atomically.

Notifications must not be published before commit.

## 2. Block Traveler

Within one transaction:

- Verify the authenticated actor is an active traveler.
- Validate the target traveler and reject self-blocking.
- Preserve directional block ownership.
- Prevent duplicate directional block records.
- Apply approved restrictions to pending requests,
  connections, discovery and messaging.
- Persist relevant synchronization changes.

Do not delete conversation history automatically.
Final connection state transitions require approval.

## 3. Unblock Traveler

Within one transaction:

- Verify the authenticated active traveler.
- Verify ownership of the directional block.
- Remove or deactivate only the actor's block.
- Preserve any independent block in the reverse direction.
- Re-evaluate effective restrictions.
- Persist approved synchronization changes.

Unblocking must not automatically recreate a connection,
restore a request or expose previously hidden messages.

## 4. Disconnect

Within one transaction:

- Verify active traveler and participant authorization.
- Resolve the canonical connection.
- Apply the approved connection state transition.
- Disable new messaging under the disconnected connection.
- Preserve actor-specific visibility and preferences.
- Preserve message history according to approved rules.
- Persist synchronization changes.

Repeated disconnect requests must not create duplicate
connection records or duplicate lifecycle changes.

## 5. Attachment Upload Lifecycle

### Upload initialization

- Validate active traveler account.
- Verify authorized active conversation and block rules.
- Validate approved file type and size requirements.
- Generate server-controlled storage identifiers.
- Associate the pending attachment with its uploader
  and authorized conversation.

### Upload completion

- Verify uploader ownership and conversation authorization.
- Validate actual uploaded content and metadata.
- Confirm storage completion and required security checks.
- Transition to Ready only after successful validation.
- Update readiness state atomically.

### Assignment to message

- Verify active actor and conversation participants.
- Reject effective blocks.
- Verify attachment ownership, readiness and scope.
- Prevent duplicate or cross-conversation assignment.
- Persist message and attachment assignment atomically.

### Authorized download

- Validate active traveler account.
- Enforce participant authorization and message visibility.
- Enforce applicable conversation access rules.
- Reject unavailable, revoked or unauthorized attachments.
- Do not expose raw private storage identifiers.

### Failure and cleanup

Database and external file storage cannot be assumed
to share a single atomic transaction.

Use approved compensating cleanup and retry handling
for partial upload failures and orphaned objects.

Retention, physical deletion, scanning requirements
and final storage lifecycle remain centralized decisions.

## 6. Committed Mutation Replay

A matching request hash alone is insufficient.

Successful replay requires:

- An active authenticated traveler.
- Actor-scoped operation lookup.
- Matching server-generated canonical request hash.
- Current authorization for the committed result.
- A successfully committed structured result.
- Matching operation identity and valid UTC completion metadata.

An existing operation without a committed result
must not be interpreted as a new operation.

Authorization must not rely solely on current message
visibility when the original mutation itself hid
or deleted that message.

The repository must enforce authorization and
committed-result lookup consistently.

## 7. Optimistic Concurrency

Versioned mutation requests use ExpectedVersion.

Versioned responses retain Version.

Both are eight-byte SQL Server rowversion tokens,
represented as Base64 in JSON.

Invalid token: validation failure.
Stale token: concurrency conflict.

Actual concurrency enforcement requires centralized
SQL Server persistence implementation.

## 8. Restrictions

No shared entities or configurations are introduced.
No AppDbContext changes.
No migrations.
No shared authentication modifications.
No SignalR activation.

All 45 database integration scenarios: NOT EXECUTED.
