# Run SoloMate on your own PC (Windows)

Everything you need is in this folder. You do **not** need any password, API key or file from the
project lead: the database, demo data and demo accounts are created on your PC by `setup.ps1`.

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

## 5. Demo accounts (password for all: `Demo@12345`)

| Email | Role | Use it for |
|---|---|---|
| `admin@solomate.test` | System administrator | Angular admin web |
| `provider@solomate.test` | Service provider | Angular provider portal |
| `traveler@solomate.test` | Traveler | Flutter app |
| `demo.aisha@example.test` | Traveler | Connect Me / chat partner |
| `demo.kasun@example.test` | Traveler | Connect Me / chat partner |
| `demo.maria@example.test` | Traveler | Connect Me / chat partner |
| `demo.liam@example.test` | Traveler | Connect Me / chat partner |
| `demo.nimali@example.test` | Traveler | Connect Me / chat partner |

These accounts exist only in your local database. Test two travelers at once (for Connect Me chat)
by using a normal window and a private/incognito window.

**Registering your own account:** the 6-digit verification code is not sent to a real inbox; it
appears in Mailpit at **http://localhost:8025** (start-backend.ps1 starts Mailpit for you).

## 6. Angular admin / provider web (optional)

```powershell
cd solomate-angular
npm install
npm start
```

Open http://localhost:4200 and sign in as `admin@solomate.test` or `provider@solomate.test`.

**New service provider:** on http://localhost:4200/service-provider/login click **Create a
service provider account**, then enter the 6-digit code from Mailpit (http://localhost:8025).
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

Without keys everything works: maps show OpenStreetMap and route estimates say "unavailable".
To turn Google Maps on, use **your own** Google Cloud keys and put each in a text file in
`%USERPROFILE%\.solomate\` (outside git — never commit keys):

| File | Google API | Restrict to |
|---|---|---|
| `google-maps-key.txt` | Routes API (backend) | API: Routes API |
| `google-maps-client-key.txt` | Maps JavaScript API (Flutter web) | HTTP referrer `http://localhost:8080/*` |
| `google-maps-android-key.txt` | Maps SDK for Android + Navigation SDK | Android app `com.solomate.solomate_flutter` + your debug SHA-1 (`cd solomate-flutter\android; .\gradlew signingReport`) |

Restart the matching script after adding a key.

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

Rules (see `AGENTS.md`): only the project lead creates migrations; the scripts only apply the
committed ones to **your own local** database. Never commit keys, passwords or `.solomate` files.
