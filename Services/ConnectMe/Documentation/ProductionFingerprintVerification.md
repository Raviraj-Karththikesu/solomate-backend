# Connect Me - Production Fingerprint Verification

## 1. Implementation

Specification version: 1
Algorithm: SHA-256
Encoding: Strict UTF-8 without BOM
Database representation: 32 binary bytes
Hexadecimal representation: 64 lowercase characters

Production implementation:
Services/ConnectMe/Security/ConnectMeFingerprint.cs

## 2. Supported operations

- SendMessage
- ForwardMessage
- DeleteForMe
- DeleteForEveryone
- ClearChat
- DeleteChat

Fingerprint generation does not itself authorize
or execute a database mutation.

## 3. Executed verification

Date: 2026-11-22

- Original reference checks: 41/41 passed.
- Production fingerprint tests: 58/58 passed.
- Fixed production vectors: 26/26 passed.
  Included in the 58 production checks.
- Presence contract tests: 26/26 passed.
- Total across the three suites: 125/125 passed.
- Failed checks: 0.

Reference and production checks are recorded separately.

## 4. Verified input semantics

### Attachment identifiers

- Omitted attachment list defaults to an empty list.
- Omitted and empty lists are equivalent for text.
- Explicitly null attachment lists are rejected.
- Image messages require attachment identifiers.
- Duplicate and empty identifiers are rejected.
- Attachment order is preserved.

### Message text and captions

- Required text cannot be omitted, null or empty.
- Optional omitted captions are equivalent to null
  under the tested DTO behavior.
- Empty captions remain distinct from null.
- Whitespace and Unicode content are preserved.

### Optional reply and payload fields

- Omitted and null reply identifiers are equivalent.
- Explicit reply identifiers change the fingerprint.
- Empty reply identifiers are rejected.
- Omitted unused location and contact payloads
  are equivalent to null.

### Location payload

- Omitted and null labels are equivalent.
- Empty labels remain distinct from null.
- Omitted and null latitude values are rejected.
- Explicit zero coordinates are accepted.
- Negative zero is normalized to positive zero.

### Global deletion contract

- Missing, null and empty versions are rejected.
- Valid versions contain exactly eight bytes.
- Missing and null operation identifiers are rejected.

## 5. Presence-sensitive limitations

The tests verify current DTO deserialization and
fingerprint behavior.

They do not establish ASP.NET Core runtime binding
behavior or approve new business semantics.

If a future contract assigns different meanings to
omitted, null and explicit values, presence must be
retained before canonical encoding.

Such changes must preserve the reviewed fingerprint
specification and version compatibility.

## 6. Remaining integration responsibilities

- Server-side fingerprint generation in business services.
- Immutable fingerprint persistence.
- Actor-scoped committed-result retrieval.
- Current authorization before replay.
- Conflicting identifier reuse rejection.
- Transactional mutation boundaries.
- Optimistic concurrency enforcement.
- Repository-level SQL Server testing.

Global deletion remains inactive pending final policy.

## 7. Execution boundaries

Connect Me database scenarios: 0/45 executed.
Reporting database scenarios: 0/25 executed.

No runtime endpoint activation.
No shared schema modifications.
No new dependencies.

Production fingerprint component verification: PASSED.
Persistence and runtime integration: PENDING.
