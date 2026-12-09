# Run SoloMate on your own PC (Windows)

Everything you need is in this folder: the database, demo data and demo accounts are created on
your PC by `setup.ps1`. The only thing you get from the project lead is the **team password**
(privately, never in git). It unlocks the shared keys for real verification emails (Gmail) and Google
Maps — see section 2a. Without it everything still runs (Mailpit inbox, OpenStreetMap).

## 1. Install once

| Tool | Install |
|---|---|
| Git | `winget install Git.Git` |
| .NET 8 SDK | `winget install Microsoft.DotNet.SDK.8` |
| SQL Server Express **LocalDB** | SQL Server Express installer → choose **LocalDB** (or `winget install Microsoft.SQLServer.2022.Express`) |
| sqlcmd | `winget install Microsoft.Sqlcmd` |
| Flutter SDK (stable) | https://docs.flutter.dev/get-started/install/windows |
| Mailpit (local email inbox) | `winget install axllent.mailpit` (setup.ps1 tries this for you) |
| Node.js LTS (only for the Angular admin web) | `winget install OpenJS.NodeJS.LTS` |

Open a **new** PowerShell window after installing so the new commands are found.
Check: `dotnet --list-sdks` shows 8.x, `sqllocaldb info` shows `MSSQLLocalDB`, `flutter doctor` is mostly green.

## 2. Clone (all repos in the same folder)

```powershell
mkdir SoloMate; cd SoloMate
git clone -b develop https://github.com/Raviraj-Karththikesu/solomate-backend.git
git clone -b develop https://github.com/Raviraj-Karththikesu/solomate-flutter.git
git clone -b develop https://github.com/Raviraj-Karththikesu/solomate-angular.git
```

Already cloned? `git checkout develop; git pull` in each repo.

## 2a. Team keys — real emails and Google Maps (team password)

`local-dev\secrets.enc` holds the team's Gmail App Password, Resend key and Google Maps keys,
**encrypted** (AES-256, unreadable without the team password). `setup.ps1` asks for the password
once (press Enter to skip). To do it yourself, or after the lead updates the keys:

```powershell
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\unlock-secrets.ps1
```

It writes the keys to `%USERPROFILE%\.solomate\` (outside git), where every start script reads them:

| With the team password | Without it |
|---|---|
| Verification / reset codes are emailed to the **real inbox** through Gmail | Codes appear in Mailpit, http://localhost:8025 |
| Google Maps in the web app and route estimates in Trip Planning | OpenStreetMap, routes "unavailable" |

Your own key files already in `.solomate` are kept (`-Force` replaces them). Android Google Maps only
works on PCs whose debug SHA-1 is added to the Android key by the lead (section 8).

**Project lead:** after changing a key in `%USERPROFILE%\.solomate`, run
`local-dev\lock-secrets.ps1` and commit `local-dev\secrets.enc`. Share the team password
(`%USERPROFILE%\.solomate\team-password.txt`) only privately, never in git, issues or pull requests.

## 3. Start everything — ONE step

Double-click **`solomate-backend\local-dev\START-SOLOMATE.cmd`**, or run:

```powershell
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\start-all.ps1
```

The first time, it runs the setup below (about 2 minutes, click **Yes** when Windows asks to
trust the certificate). Then it opens three windows: **backend**, **admin web** and **Flutter
app**. It also opens the browser pages when each one is ready (the first Flutter build takes a
few minutes). Close those windows to stop.

| What | URL | Sign in as |
|---|---|---|
| Traveler app (Flutter) | http://localhost:8080 | `traveler@solomate.test` |
| Admin web | http://localhost:4200/admin/login | `admin@solomate.test` |
| Provider web | http://localhost:4200/service-provider/login | `provider@solomate.test`, or click **Create a service provider account** |
| Email codes (Mailpit) | http://localhost:8025 | — |

Password for every demo account: `Demo@12345`.

After `git pull` just start again: new migrations are applied to your database automatically
(the backend window prints "Database ... is up to date" or applies them first). Only want some parts?
`-SkipAdmin` (no Angular) or `-SkipApp` (no Flutter).

Sections 3a–4 below are what `start-all.ps1` does for you, step by step, if you prefer separate windows.

## 3a. One-time setup (about 2 minutes)

```powershell
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\setup.ps1
```

It trusts the HTTPS dev certificate (click **Yes** when Windows asks), installs `dotnet-ef` 8,
creates your own database `SoloMate_Local` from the committed migrations, and loads the demo
catalogue (10 districts, 31 attractions) plus the demo accounts below. Running it again is safe.

## 4. Start (two PowerShell windows, keep both open)

```powershell
# window 1 - backend API  (https://localhost:7120/swagger)
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\start-backend.ps1
```

```powershell
# window 2 - Flutter app in the browser
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\start-flutter-web.ps1
```

When window 2 says it is serving, open **http://localhost:8080**.

## 4b. Backend in Visual Studio (F5, with breakpoints)

Pressing F5 on a fresh clone starts the backend without its local settings (wrong database, most
APIs missing). Save the settings once:

```powershell
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\start-backend.ps1 -SaveForVisualStudio
```

Then **close and reopen Visual Studio** (once), open `Solo_Mate-backend.slnx`, choose the **https**
profile next to ▶ and press **F5**. Swagger shows every module (about 140 APIs).

- Settings are stored as .NET user-secrets (`%APPDATA%\Microsoft\UserSecrets`, outside git) plus the
  Windows user variable `Jwt__SigningKey`.
- `Directory.Build.targets` refreshes the LocalDB identity before each Visual Studio build, because
  LocalDB changes its server name when it restarts.
- Run the command again after a `git pull` with new migrations (it applies them) or after unlocking
  new keys. Use `-Email Mailpit` to send codes to Mailpit instead of Gmail.

## 5. Demo accounts (password for all: `Demo@12345`)

| Email | Role | Use it for |
|---|---|---|
| `admin@solomate.test` | System administrator | Angular admin web |
| `provider@solomate.test` | Service provider | Angular provider portal |
| `traveler@solomate.test` | Traveler | Flutter app |

These accounts exist only in your local database. Connect Me has no invented travelers: it lists only
people who registered and signed in. To test chat, register a second traveler (for example on a phone
and on the emulator) and sign in with both. Re-running `seed-demo.sql` retires the old
`demo.*@example.test` travelers in databases created by earlier versions.

**Registration and password recovery** send separate expiring links. Open the latest email, confirm verification or choose a new password, then return to the app to sign in. For a local inbox, run the backend with `-Email Mailpit` and open http://localhost:8025.

For SendGrid, set `SENDGRID_API_KEY` (Mail Send permission) and `SENDGRID_FROM_EMAIL` (verified sender) in the backend environment. By default every email carries a 6-digit code that the traveler types into the app. To send links instead, set `Authentication__Email__PublicOrigin` to a trusted HTTPS origin reachable from the device opening the email (not `https://localhost:7120`, which a phone cannot open). Run `local-dev/start-backend.ps1 -Email SendGrid`. Keep credentials on the backend. Each server instance handling links must share persistent ASP.NET Core Data Protection keys. Disable SendGrid click tracking for authentication mail.

## 6. Angular admin / provider web (optional)

```powershell
cd solomate-angular
npm install
npm start
```

Open http://localhost:4200 and sign in as `admin@solomate.test` or `provider@solomate.test`.

**New service provider:** on http://localhost:4200/service-provider/login click **Create a
service provider account**, then open the verification link from your inbox and confirm. Sign in with the verified account.
You land on the provider dashboard. Fill in the business profile and submit it, then sign in as
admin to approve it.

## 7. Android phone (optional)

Phone: Developer options → USB debugging on, connect by USB, accept the prompt. Then:

```powershell
cd solomate-backend
powershell -ExecutionPolicy Bypass -File local-dev\start-flutter-android.ps1
```

The script runs `adb reverse` so the phone reaches the backend as `https://localhost:7120`, and makes
the debug build trust your PC's development certificate. Do **not** use `10.0.2.2` or your PC's IP.

## 8. Google Maps (optional)

The team keys (section 2a) turn Google Maps on. Without keys everything works: maps show
OpenStreetMap and route estimates say "unavailable". You can also use **your own** Google Cloud keys:
put each in a text file in `%USERPROFILE%\.solomate\` (outside git — never commit plain keys):

| File | Google API | Restrict to |
|---|---|---|
| `google-maps-key.txt` | Routes API and Places API (New) (backend) | Both APIs and the public IPv4 address of each backend host |
| `google-maps-client-key.txt` | Maps JavaScript API (Flutter web) | HTTP referrer `http://localhost:8080/*` |
| `google-maps-android-key.txt` | Maps SDK for Android + Navigation SDK | Android app `com.solomate.solomate_flutter` + your debug SHA-1 (`cd solomate-flutter\android; .\gradlew signingReport`) |

For live places, allow the public IPv4 address of each teammate running the backend in Google Cloud. If that address changes, update the key restriction. In Trip Planner, choose a public town such as Jaffna and apply the filter to see Google results. For Visual Studio F5, rerun the local backend setup with `-SaveForVisualStudio` to refresh the settings.

Restart the matching script after adding a key. The Android key is restricted to known debug SHA-1
fingerprints: send yours (`cd solomate-flutter\android; .\gradlew signingReport`, "SHA1" of the debug
variant) to the lead so it can be added in Google Cloud; until then Android maps fall back to OpenStreetMap.

## 9. Free Azure demo deployment (optional)

The backend can run on the free Azure App Service plan against a free Azure SQL Database.
JWT and the modules are still approved only for Development, so the hosted app runs in
Development mode; `HostedDeployment__SqlServer` (see `Configurations/HostedDatabase.cs`)
lets the module guards accept that **one** Azure SQL server, with SQL login over verified
TLS. The database name, database identity GUID and migration-history checks are unchanged,
and without the setting nothing changes locally.

`azure-hosted-settings.ps1` builds every setting. Emails carry the 6-digit code by default; pass
`-EmailLinkOrigin` only if you want sign-up and recovery links instead. It reads the SQL login from
`%USERPROFILE%\.solomate\azure-sql.txt` (`server=`, `user=`, `password=`) and generates the
signing keys once into `%USERPROFILE%\.solomate\azure-app-keys.txt`; neither file is committed.

```powershell
$s = & local-dev\azure-hosted-settings.ps1 -FilesRoot 'D:\home\data\solomate' `
    -CorsOrigins @('https://<admin-site>')
```

Demo only: the demo accounts use the public password above, so change or disable them
before sharing a hosted link.

## Troubleshooting

| Problem | Fix |
|---|---|
| App says **"No internet connection"** | The backend is not running or not reachable. Check window 1 shows `Now listening on: https://localhost:7120`, and open https://localhost:7120/swagger in the browser — it must load without a certificate warning (if not: `dotnet dev-certs https --trust`, then restart the browser). |
| **Login says verify your email** | Codes are in Mailpit: http://localhost:8025. Or use a demo account (already verified). |
| **Registering again sends no email** | By design an existing email gets no new mail. Use "Forgot password" or a new email. |
| **"Could not reach database"** / LocalDB won't start | `sqllocaldb stop MSSQLLocalDB -k` then `sqllocaldb start MSSQLLocalDB`, then start the backend again. |
| `dotnet run` build error *file is locked* | Another backend is still running — close that window (or `Stop-Process -Name Solo_Mate-backend`). |
| Signed out after restarting the backend | Normal: keys are regenerated on every start. Sign in again. |
| Flutter change not visible | The web build is a release build: Ctrl+C in window 2 and run it again. |
| A teammate pushed a new migration | `git pull`, then run `local-dev\setup.ps1` again (it applies new migrations and keeps your data). |
| Want a clean start | `sqlcmd -S "(localdb)\MSSQLLocalDB" -E -Q "DROP DATABASE SoloMate_Local"` then run setup.ps1 again. Local database only. |

## Files

| File | What it does |
|---|---|
| `START-SOLOMATE.cmd` | Double-click launcher for `start-all.ps1` |
| `start-all.ps1` | Setup if needed, then backend + admin web + Flutter app in their own windows |
| `setup.ps1` | One-time: tools check, HTTPS cert, dotnet-ef, database + migrations, seed |
| `seed-demo.sql` | Demo catalogue + demo accounts (local only, idempotent) |
| `start-backend.ps1` | Applies any new migrations, then starts the API with every module on; `-Database <name>` and `-Email Gmail` options |
| `update-database.ps1` | Applies committed migrations your database does not have yet (run by start-backend; no-op when up to date) |
| `start-flutter-web.ps1` | Flutter in the browser on :8080 |
| `start-flutter-android.ps1` | Flutter on an Android phone/emulator |
| `secrets.enc` | Team keys (Gmail, Resend, Google Maps), encrypted with the team password |
| `unlock-secrets.ps1` | Decrypts `secrets.enc` into `%USERPROFILE%\.solomate` (asks for the team password) |
| `lock-secrets.ps1` | Project lead: re-encrypts the keys into `secrets.enc` after a change |
| `secrets-crypto.ps1` | Encryption helpers used by the two scripts above |
| `refresh-vs-db-identity.ps1` | Keeps Visual Studio's saved LocalDB identity current (run by `Directory.Build.targets`) |

Rules (see `AGENTS.md`): only the project lead creates migrations; the scripts only apply the
committed ones to **your own local** database. Never commit plain keys, passwords or `.solomate`
files — only the encrypted `secrets.enc`.
