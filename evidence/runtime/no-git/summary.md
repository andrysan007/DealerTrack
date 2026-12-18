# Local Development Demo Smoke — Auto DB Init / Auto Dev Keys

| Field | Value |
|---|---|
| Record ID | RUNTIME-DEV-01 |
| UTC timestamp | 2026-12-18T03:03Z |
| Commit | none — `D:\Repo_2\ta_security` is not a Git repository |
| Environment | Windows local; .NET SDK 10.0.404; runtime 10.0.15; SQL Server LocalDB `(localdb)\MSSQLLocalDB`; Development launch profile `https-local`; `Simulation__Enabled=true` from profile; no user-secrets configured |
| Command | `dotnet run --project src\DealerTrack.Web --no-build` |
| Result | PASS for this single local Development happy-path smoke only |
| Reviewer | AI agent automated smoke; independent human reviewer/UAT PENDING |

## Behavior exercised

- `Database:AutoInitialize=true` in `appsettings.Development.json` connected to LocalDB, created `DealerTrack_Training` because it did not exist, and applied embedded `database/001`–`004` scripts in order.
- `DevelopmentKeyStore` found no configured HMAC keys (user-secrets empty) and generated two distinct random 32-byte Base64 keys at `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json` (content never read, printed, or saved to evidence). This path is outside the repository.
- `SimulationRuntimeGuard` accepted Development + loopback HTTPS + allowed Host + valid keys.
- HTTPS `https://localhost:7243/auth/login` served the login page; OTP request returned the simulation panel; OTP verify completed with HTTP 200 after following redirect to `/dashboard`.
- Server log captured no raw OTP value (checked in memory; not recorded).
- App process was stopped after the check; port 7243 had no listener afterward; temporary log files were deleted.

## Actual sanitized check output

```text
APP_STARTED=True
DB_LOG_READY=True
LOGIN_GET_STATUS=200
OTP_POST_STATUS=200
OTP_PANEL_PRESENT=True
OTP_CODE_FORMAT_VALID=True
VERIFY_FINAL_STATUS=200
VERIFY_FINAL_PATH=/dashboard
DASHBOARD_PAGE_OK=True
LOG_HAS_RAW_OTP=False
```

## Database state after smoke (read-only counts, no secret values)

```text
Database          = DealerTrack_Training
SchemaVersions    = 3
Dealers           = 2
Users             = 6
Products          = 6
Orders            = 0
Sessions          = 1
OtpChallenges     = 1
RateLimitEvents   = 6
AuditEvents       = 2
SQLCMD_EXIT       = 0
```

No raw OTP, cookie, antiforgery token, HMAC key, connection string credential, or session token was printed or saved in this evidence.

## Re-run check with existing database and dev key file (idempotent startup)

UTC 2026-12-18T03:10Z: `dotnet run --project src\DealerTrack.Web --no-build` again with `DealerTrack_Training` and `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json` already present. App started, embedded scripts re-applied idempotently, and login page loaded; temporary logs removed and app stopped.

```text
RERUN_APP_STARTED=True
RERUN_DB_LOG_READY=True
RERUN_LOGIN_GET_STATUS=200
RERUN_HAS_LOGIN_FORM=True
```

## Limitations (not PASS claims)

- This is one automated local Development happy-path smoke, not a substitute for SQL Server integration/concurrency/rollback/least-privilege tests (ST-06/21/24/25/27), manual browser/HTTPS header/cookie/XSS checks, SAST/secret scanning, or human UAT.
- `DealerTrack_Training` remains created on LocalDB with fictitious seed/demo data from the smoke for local demo use; `DevelopmentKeyStore` key file remains outside the repository.
- Non-Development environments still require manual DB scripts and explicit secrets; `Database:AutoInitialize=true` is rejected at startup outside Development.
- Release gate remains **HOLD**.
