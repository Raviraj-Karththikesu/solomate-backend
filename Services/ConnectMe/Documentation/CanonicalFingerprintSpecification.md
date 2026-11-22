# Connect Me - Canonical Request Fingerprint Specification

## 1. Scope

Decision: CM-02
Specification version: 1
Branch: feat/prasanna-connectme-integration
Status: Proposed for compatibility review.

Production hashing implementation is not authorized
until the specification and test vectors are reviewed.

## 2. Hash Algorithm

Algorithm: SHA-256.
Input: Deterministic canonical UTF-8 bytes.
Encoding: UTF-8 without BOM.
Stored representation: Exactly 32 binary bytes.
Internal hexadecimal representation: 64 lowercase characters.

The server generates every fingerprint.
Client-provided hashes must never be trusted.
Raw incoming JSON must not be hashed directly.

## 3. Canonical Encoding

Use a compact JSON array with a fixed field order.

The first three array elements are:

1. Domain identifier: SoloMate.ConnectMe
2. Specification version: integer 1
3. Exact operation identifier.

The fourth element is the authenticated actor GUID.

Remaining elements follow the operation-specific
field order defined in this specification.

No indentation, insignificant whitespace, BOM,
or trailing newline is permitted.

Use deterministic JSON string escaping:
- Escape quotation marks and backslashes.
- Encode U+0000 through U+001F as lowercase
  four-digit JSON Unicode escapes.
- Preserve other valid Unicode scalar values as UTF-8.
- Reject invalid Unicode surrogate sequences.
- Do not escape forward slashes.

## 4. Value Normalization

GUID:
- Lowercase hyphenated D representation.
- Required identifiers must be nonempty.

String:
- Preserve exact validated content.
- No trimming, case conversion or Unicode normalization
  of message text, labels or contact values.

Null:
- Represent absent optional values as JSON null
  only when omission and explicit null are equivalent
  under the approved request contract.

Presence-sensitive values:
- Use ["omitted"], ["null"] or ["value", value]
  when these states have different approved meanings.
- Existing DTOs must not be assumed to preserve
  presence information that they currently discard.

Boolean:
- JSON true or false.

Version:
- Canonical standard Base64 with padding.
- Decoded length must be exactly eight bytes.

Attachment identifiers:
- Preserve validated list order.
- Reject duplicate and empty identifiers.
- Represent an empty list as [].
- Reject an explicitly null attachment list.

Coordinates:
- Validate finite IEEE-754 double values and ranges.
- Encode each coordinate as a JSON string containing
  exactly 16 lowercase hexadecimal digits representing
  its IEEE-754 binary64 bit pattern.
- Normalize negative zero to positive zero.
- Do not round coordinates.

## 5. Operation-Specific Field Order

The following fields appear after the four-element
common prefix.

SendMessage:
- ConnectionId
- ClientMessageId
- Kind
- Text
- AttachmentIds
- ReplyToMessageId
- Location
- Contact

Location representation:
[LatitudeBits, LongitudeBits, Label] or null.

Contact representation:
[DisplayName, PhoneNumber] or null.

ForwardMessage:
- SourceMessageId
- TargetConnectionId
- ClientMessageId

DeleteForMe:
- MessageId
- OperationId

DeleteForEveryone:
- MessageId
- OperationId
- ExpectedVersion

ClearChat:
- ConnectionId
- OperationId

DeleteChat:
- ConnectionId
- OperationId

DeleteForEveryone uses the proposed CM-09 contract.
Its production amendment remains pending review.

## 6. Persistence and Idempotency

SendMessage and ForwardMessage:
- Scope: SenderId and ClientMessageId.
- Persist the fingerprint in Message.RequestHash.

DeleteForMe, DeleteForEveryone, ClearChat and DeleteChat:
- Scope: UserId and OperationId.
- Persist the fingerprint in MutationOperation.RequestHash.

Fingerprints must remain immutable after commit.

Equivalent retries must use the same identifier.
Different operations and different effective request
values must produce different canonical inputs.

Server-generated timestamps, sequence values and
fixed cutoffs are committed results, not client inputs.
An exact retry must not recalculate these results.

## 7. Authorization and Replay

A matching fingerprint does not grant authorization.

Required safeguards:
- Recheck current account eligibility.
- Recheck operation-specific resource authorization.
- Scope committed-result lookup to the actor.
- Return only authorized committed results.
- Do not execute an already committed mutation again.
- Reject conflicting reuse of an idempotency identifier.
- Never reveal deleted or inaccessible message content.

Replay of a successful versioned operation must not
require the original version to remain current.

## 8. Forwarding

The fingerprint identifies the forwarding request.
SourceMessageId is a stable reference.

Do not recalculate the original request fingerprint
from mutable source message content during replay.

The source content used for an initial forward and
the committed result must follow approved authorization,
snapshot and transaction policies.

## 9. Other Operations

Accept, Decline, Cancel, EditMessage and
UpdatePreferences use optimistic concurrency contracts.

Their current contracts do not provide the same
durable idempotency keys as the six operations above.

Do not silently claim durable replay support.

Reporting does not currently have an approved
idempotency key or fingerprint persistence contract.

Do not introduce report hashing or schema changes.

## 10. Test Vector Requirements

Provide repeatable canonical input and SHA-256 vectors.

Cover:
- All six fingerprinted operation types.
- Exact equivalent retries.
- Different actor and resource identifiers.
- Different operation types.
- Different message contents.
- Whitespace and Unicode preservation.
- Optional value representation.
- Attachment order.
- Location and contact payloads.
- ExpectedVersion changes.
- Invalid input rejection.
- Binary and hexadecimal output lengths.

Use synthetic fixture data only.
Do not use real traveler messages or personal data.

## 11. Restrictions

No production hashing code in this checkpoint.
No shared entity or AppDbContext modifications.
No configuration or migration modifications.
No new package dependencies.
No REST or SignalR activation.

Original database scenarios: 0/45 executed.
Proposed reporting database scenarios: 0/25 executed.
