# Integration Blockers and Approval Proposals

## Proposals awaiting Project Lead approval

### P-1 — Host wiring for the Authentication API (`Program.cs`, shared)

Inside the existing `if (jwtEnabled)` block, after `AddJwtSecurityFoundation`:

```csharp
var authenticationApiEnabled = builder.Configuration.GetValue<bool>("Authentication:ApiEnabled");
if (authenticationApiEnabled)
{
    builder.Services.AddAuthenticationApiModule(builder.Configuration);
}
mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(
    new Solo_Mate_backend.Controllers.Authentication.AuthenticationControllerFeatureProvider(authenticationApiEnabled)));
```

- The flag defaults to off, so an unmodified host does not change behaviour.
- The JWT flag is already restricted to Development.
- `AddAuthenticationApiModule` throws at startup unless the following come
  from untracked configuration (user secrets or `appsettings.Local.json`):
  - `Authentication:Otp:SecretKeyBase64`: at least 32 random bytes.
  - `Authentication:PasswordBlocklistPath`: path to an approved list.
  - `Authentication:RateLimits:n:{Operation,Dimension,PermitLimit,Window}`: the full mandatory set.

**Impact:** the 10 auth endpoints become reachable. Until B-2 is resolved,
register, resend-otp and forgot-password return **503 after committing the
challenge**, because email cannot be delivered. Login, refresh and logout work
for already-verified accounts.

### P-2 — Rate-limit thresholds and password blocklist source (security policy)
No production values are defined anywhere in the repository. The values
must be approved; they cannot be invented.

### P-3 — `ProfileController` (`GET /api/v1/me/profile`)
No feature provider registers this controller, and
`GET /api/v1/me/profile/details` supersedes it. Proposal: remove it, or add it
to `HomeProfileSettingsDemoFeatureProvider`. The module owner (Rasath) needs to
decide.

### P-4 — Stale default Administration test mode
The schema-inventory assertion expects `(54, 92, 215, 130)` and 7 migrations.
The approved model produces `(55, 95, 222, 134)` from 8 migrations. Proposal:
the owner updates the expectation to the Release 08 values already used in
`Release08Target.VerifyBaselineAsync`. **Not changed unilaterally.**

## External / environment blockers

| ID | Blocker | Affects | Needed from Project Lead |
|---|---|---|---|
| B-1 | No approved isolated catalogues on this machine for Trip Planning SQL, Connect Me runtime, or Admin Release 08 (`SOLOMATE_ADMIN_APPROVED_SERVER`) | SQL, runtime and live verification of 4 modules | Approved catalogue names and identities, or a restore |
| B-2 | No email delivery provider (`IEmailDeliveryService`) | Registration OTP, resend, recovery, password-changed notice | Provider choice and credentials (never committed) |
| B-3 | OTP secret, blocklist and rate-limit values | Auth activation | See P-1 and P-2 |
| B-4 | Google Maps Places (New) / Routes API key; billing not activated | Real road distance, duration and place details (WP-4) | API key in user secrets; billing decision |
| B-5 | Google sign-in client ID / validator approval | `POST /api/auth/google` (fail-closed 503 today) | Approval and OAuth client configuration |
| B-6 | Production storage for profile photos, provider documents and media | Upload endpoints | Storage decision and credentials |
