# Connect Me - Global Message Deletion Contract Proposal

## 1. Checkpoint

- Decision: CM-09
- Branch: feat/prasanna-connectme-integration
- Baseline: 727d5c86de200bd02ad234dc7ce7263342b2e78d
- Status: Pending compatibility review

## 2. Proposed Request DTO

DeleteForEveryoneRequestDto:
- OperationId: Required non-empty GUID.
- ExpectedVersion: Required byte array of exactly 8 bytes.
- JSON representation: Base64.
- MessageId: Resource identifier.
- Actor identity: Authenticated server context.
- RequestHash: Generated exclusively on the server.

## 3. Proposed Service Interface

    Task<MutationResultDto> DeleteForEveryoneAsync(
        Guid currentUserId,
        Guid messageId,
        DeleteForEveryoneRequestDto request,
        CancellationToken cancellationToken = default);

## 4. Proposed Transactional Repository Interface

    Task<MutationResultDto> DeleteForEveryoneAsync(
        Guid actorId,
        Guid messageId,
        Guid operationId,
        byte[] expectedVersion,
        string requestHash,
        CancellationToken cancellationToken = default);

Existing interfaces remain unchanged until reviewed.

## 5. Authorization and Validation

- Validate authenticated actor and account eligibility.
- Require current conversation membership.
- Enforce original message sender ownership.
- Reject empty identifiers and invalid version tokens.
- Apply the approved deletion eligibility policy.
- Include ExpectedVersion in the request fingerprint.

## 6. Concurrency

- Use Message.RowVersion.
- Set the supplied token as the EF Core original value.
- Enforce optimistic concurrency during persistence.
- Return the newly persisted RowVersion.
- Map stale versions to HTTP 409 during runtime integration.

## 7. Request Fingerprint

- Versioned deterministic UTF-8 representation.
- Server-generated SHA-256 digest.
- Persist exactly 32 binary bytes.
- Internal string representation: 64 lowercase hex characters.
- Preserve the original committed fingerprint.
- Reject conflicting operation identifier reuse.

## 8. Exact Retry

- Recheck current authorization and sender ownership.
- Compare the original committed fingerprint.
- Return only the permitted committed result.
- Do not reapply the deletion.
- Do not require the original version to remain current.
- Never expose previously deleted message content.

## 9. Atomic Transaction

The following must persist together where applicable:

- Message deletion tombstone.
- Message content redaction.
- Attachment access revocation.
- MutationOperation result.
- Change-feed sequence allocation.
- ChangeFeed records.

All related changes must roll back on failure.
Publish authorized real-time events only after commit.

## 10. Deferred Scope

- Deletion time-window and final eligibility policy.
- Protected attachment storage and retention.
- Production mutation fingerprint implementation.
- REST and SignalR runtime activation.

No shared entity, configuration, AppDbContext,
migration or dependency changes are authorized.

## 11. Verification Status

- Candidate DTO: Created.
- Interface amendments: Proposed only.
- Compatibility review: Pending.
- Production deletion implementation: Not implemented.
- Database integration tests: 0/45 executed.
- Runtime endpoints: Not activated.
