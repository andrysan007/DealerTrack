# Evidence Summary — Build (BUILD-01)

| Field | Value |
|---|---|
| Record ID | BUILD-01 |
| UTC timestamp | 2026-12-18T03:18Z |
| Commit | none — `D:\Repo_2\ta_security` is not a Git repository (no commit/push) |
| Environment | Windows local development machine; .NET SDK 10.0.404; runtime `Microsoft.AspNetCore.App 10.0.15`; PowerShell 5.1 |
| Command | `dotnet build DealerTrack.slnx --nologo -v q` |
| Expected | Exit code 0, 0 errors |
| Actual | `Build succeeded. 0 Warning(s), 0 Error(s)`; exit code 0 |
| Result | PASS |
| Raw sanitized output | `evidence/build/no-git/build.txt` |
| Reviewer | Automated self-check by AI agent; independent human reviewer PENDING |

Notes:
- Build includes Development auto DB initializer (`DatabaseInitializer`, `DatabaseInitializationPolicy`) and Development key provisioning (`DevelopmentKeyStore`) added for local demo; tests disable auto-init.
- A separate analyzer-enabled build result is in `evidence/security/analyzer-build.txt` (exit 0, 110 warnings, 0 errors; see `evidence/security/sast-and-secret-scan-status.md`).
- No connection string credential, HMAC key, cookie or OTP value appears in the build output.
