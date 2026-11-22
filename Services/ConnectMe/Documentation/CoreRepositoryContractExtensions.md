# Connect Me - Core Repository Contract Extensions

## Baseline

- Approved decision: CM-05
- Integration branch: feat/prasanna-connectme-integration
- Baseline commit: 727d5c86de200bd02ad234dc7ce7263342b2e78d
- Status: Interface contracts only
- Concrete EF Core implementations: Pending

## 1. IConnectionLifecycleRepository

| Method | Purpose |
| --- | --- |
| CreateConnectionRequestAsync | Atomic pending request creation |
| DisconnectAsync | Authorized connection disconnection |
| BlockTravelerAsync | Atomic directional block creation |
| UnblockTravelerAsync | Removal of the actor-owned block |

All operations must preserve the approved transaction,
authorization and lifecycle requirements.

## 2. IConnectMeQueryRepository

| Method | Purpose |
| --- | --- |
| GetConnectionRequestsAsync | Actor-scoped connection requests |
| GetConnectionsAsync | Authorized connection list |
| GetMessageHistoryAsync | Authorized paginated message history |
| GetChatInboxAsync | Actor-specific paginated conversation inbox |
| GetBlockedTravelersAsync | Actor-owned directional block list |

Existing public DTOs are reused.

## 3. Mandatory transaction safeguards

- Authenticated server-side actor identity.
- Current account eligibility and resource authorization.
- Canonical lowercase GUID text ordering.
- Database-controlled computed PairKey.
- Consistent transaction and lock ordering.
- Recheck relevant authorization within write transactions.
- Preserve database uniqueness constraints.
- Atomic sequence allocation and change-feed persistence
  where required by approved operations.
- No premature real-time event publication.
- No duplicate lifecycle changes on repeated operations.

The final SQL Server transaction strategy requires
verification before production mutation workflows.

## 4. Query and privacy safeguards

- Enforce actor-scoped data access.
- Never return centralized persistence entities directly.
- Use Profile.DisplayName for public traveler names.
- Use Profile.CountryCode as the country identifier.
- Use User.IsEmailVerified for email verification status.
- Never expose private account information.
- Return no image reference when approved protected
  media access is unavailable.
- Apply message visibility and cleared-sequence restrictions.
- Preserve deletion redaction.
- Validate pagination and cursor authorization.

## 5. Existing contracts

Existing repository and service interfaces remain unchanged.

Acceptance, decline, cancellation, message mutations,
receipts and committed-result replay retain their existing
contracts pending separately approved amendments.

The new contracts supplement the existing module foundation.
They do not provide runtime implementations.

## 6. Deferred scope

- Reconnection and automatic relationship reactivation.
- Final matching and proximity-discovery policies.
- Report and ReportDecision persistence.
- Administrative auditing and account restrictions.
- TravelerReview persistence.
- Notification outbox and delivery.
- Protected attachment storage and retention.
- Global deletion contract amendment and eligibility policy.
- Final unresolved block and historical access behavior.
- Centralized authentication and SignalR runtime activation.

No replacement entities or temporary production
implementations are authorized.

## 7. Verification

- Shared entities: Unchanged.
- Entity configurations: Unchanged.
- AppDbContext: Unchanged.
- Migrations: Unchanged.
- Runtime endpoints: Not activated.
- Database integration scenarios: 0/45 executed.

Build and automated contract test results are recorded
separately after actual execution.
