# SAST, Secret Scan, SCA and Partial Static Analysis Status

| Field | Value |
|---|---|
| UTC timestamp | 2026-12-18 (rerun 03:03Z) |
| Commit | none — directory is not a Git repository (no commit SHA) |
| Environment / toolchain | Windows local; .NET SDK 10.0.404; runtime 10.0.15; `semgrep`, `gitleaks`, `codeql` commands NOT FOUND on PATH; `sqlcmd` found but not used against SQL Server |
| Reviewer | AI agent self-check; independent human reviewer PENDING |

## 1. Executed checks (actual)

| Check ID | Command | Exit code | Actual result | Status / evidence |
|---|---|---|---|---|
| SCA-01 | `dotnet list DealerTrack.slnx package --vulnerable --include-transitive` | 0 | All six projects: `has no vulnerable packages given the current sources` (sources: nuget.org and local SDK packages) | PASS (SCA only); `evidence/security/sca-nuget-vulnerable.txt` |
| ANALYZER-01 | `dotnet build DealerTrack.slnx --nologo -v q --no-incremental -p:RunAnalyzers=true -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest-recommended` | 0 | Build succeeded; `110 Warning(s), 0 Error(s)`; warning rules observed: CA1707 (test method underscores), CA1862, CA1311/CA1304/CA1305 (culture/localization), CA1848 (logging delegate), CA1000, CA1861, CA1826, CA1310 | PASS build / informational warnings only; no warning suppressed; not a substitute for SAST baseline; `evidence/security/analyzer-build.txt` |
| GREP-01 | PowerShell `Select-String` over production/test/database source (`src`, `tests`, `database`; extensions `.cs`, `.cshtml`, `.js`, `.json`, `.sql`, `.config`, `.yml`, `.yaml`; excluding `bin`/`obj`; rerun 03:03Z after auto-init/key-store edits) for patterns: `FromSqlRaw`, `ExecuteSqlRaw`, `ExecuteSqlInterpolated`, `Html.Raw`, `MarkupString`, `innerHTML`, `eval(`, connection string with password (`Server=.*Password=`, `User Id=.*Password=`), private key header, non-empty literal values for `"OtpHmacKey"` / `"RateLimitHmacKey"` in config | 0 | `CODE_SCAN_TOTAL_HITS=0`; no raw SQL API matches in these patterns, no unsafe HTML DOM sink, no literal secret/private key pattern found in scanned code. Static review exceptions: `SqlRateLimiter.cs` uses `SqlQueryRaw<int>` with constant SQL text and parameterized constant lock resource `{0}` (`sys.sp_getapplock`); `DatabaseInitializer.cs` executes embedded static `database/001`–`004` scripts with `DB_ID(@databaseName)` / `QUOTENAME` for `CREATE DATABASE` and is gated Development-only. `DevelopmentKeyStore.cs` contains no literal key, generates random keys at runtime outside repo | PASS (targeted static check only); rerun summary in this file |
| GREP-02 | Inspect Razor/JS for `<script`, `style=`, `onclick=`, `onerror=`, `onload=`, `javascript:` in `src/DealerTrack.Web/Views` and `wwwroot` | 0 | Only external local script include: `_Layout.cshtml` line 39 `<script src="~/js/site.js" asp-append-version="true"></script>`; no inline handlers or script blocks; `site.js` contains sidebar DOM toggle only | PASS (static check); runtime XSS payload test ST-19 NOT RUN |
| REVIEW-01 | Code review `sql`/`order` transaction & retention | N/A | EF LINQ parameterized queries in Application services; `SqlRateLimiter` uses Serializable transaction + `sp_getapplock`; retention cleanup has **no automation/script** yet and runtime has no DELETE grant (manual maintenance procedure documented in `database/README.md`) | Static review only; retention cleanup ST-29 NOT RUN |

## 2. Not run / blocked (do not treat as PASS)

| Tool / scan | Command availability | Status | Impact |
|---|---|---|---|
| Semgrep CLI C# security SAST (baseline initial, triage, remediation, rescan) | `semgrep NOT FOUND` (Get-Command returned nothing) | NOT RUN / BLOCKED | `security/06` SAST gate G06 not satisfied; no `evidence/sast-initial.json` or `evidence/sast-rescan.json` created (not fabricated) |
| CodeQL | `codeql NOT FOUND` | NOT RUN / BLOCKED | optional supplementary SAST not executed |
| Gitleaks / dedicated secret scanner | `gitleaks NOT FOUND` | NOT RUN / BLOCKED | no dedicated secret-scan artifact; targeted grep is only a partial check; repo has no Git history to scan (not a git repo) |
| SQL Server integration test | `DEALERTRACK_TEST_CONNECTION` not set | SKIPPED / NOT RUN / BLOCKED | see `evidence/security/sql-integration-status.md` |
| UAT / manual browser / HTTPS Kestrel / backup-restore / ZIP secret scan | human tester and demo environment not available | NOT RUN | see `evidence/uat/uat-status.md`, `evidence/release/no-git/summary.md` |

## 3. Findings register (actual only — no fictitious findings)

| Finding ID | Source | Status | Note |
|---|---|---|---|
| SCA-01 | NuGet SCA | No vulnerable packages reported by the feed at scan time | Does not prove absence of all supply-chain risk; packages pinned in csproj, feed provenance should be reviewed by team |
| ANALYZER-01 | .NET compiler analyzers | 110 warnings (style/naming/localization/logging); 0 errors | Warnings preserved, not suppressed; not confirmed security vulnerabilities; human review can decide cleanup |
| SAST-UNASSESSED | Semgrep/CodeQL | NOT ASSESSED — scan not executed | No severity/count/fingerprint can be reported; release gate G06 remains open |
| SECRET-UNSCANNED | Gitleaks/CodeQL/history | NOT ASSESSED — tool absent, no git history | Targeted grep found 0 secret patterns; final repo/ZIP scan still required |

Release rule status: NOT SATISFIED — mandatory SAST baseline/rescan and secret scan have not been executed. No claim of zero findings.
