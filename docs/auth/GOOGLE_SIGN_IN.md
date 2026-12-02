# Google sign-in

`POST /api/auth/google` with `{ "idToken": "<Google ID token>" }` returns the normal session response.

## Turning it on
Google sign-in is **off until OAuth client IDs are configured**; until then the endpoint answers 503 (unchanged behaviour).

1. In Google Cloud Console create OAuth client IDs: a **Web** client (also used by the Flutter web build and as the server audience) and, for phones, **Android** and **iOS** clients.
2. Give the backend every client ID whose tokens it should accept (the token's `aud` must match one):
   `Authentication__Google__ClientIds__0=<web client id>`, `...__1=<android client id>`, and so on.
   Client IDs are not secrets, but keep them in configuration, not in source.
3. Give the Flutter app the Web client ID: `--dart-define=GOOGLE_CLIENT_ID=<web client id>` (and, on iOS, the iOS client ID in `Info.plist`; on Android the SHA-1 of the signing key must be registered on the Android client).

## What the backend checks
* Signature against Google's published keys (discovery document, cached), issuer `accounts.google.com`, audience in the configured list, expiry (2 minute skew), RS256 only.
* Google must report `email_verified = true`.
* If Google's keys cannot be fetched the answer is 503, never "accepted".

## Account policy
* A Google account already linked (`ExternalIdentities`, provider `GOOGLE`) signs in to its linked account.
* Otherwise an existing active **Traveler** account with the same email is linked, or a new Traveler account is created (verified, with an unusable password).
* **Provider, administrator and inactive accounts never sign in through Google** (403).
* Linking to an account whose email was never verified also invalidates its password, so a password set by someone who pre-registered that email cannot be used afterwards.
* Sign-in shares the login rate limit (per email and per IP) and writes the normal LOGIN audit event.

## Tests
`tests/SoloMate.GoogleSignIn.SqlTests` (assembly `SoloMate.Jwt.SqlServerTests`): validator checks with locally signed tokens plus real-AuthService scenarios on a fresh LocalDB catalogue that is dropped afterwards. Not covered: a real Google login (needs real client IDs).
