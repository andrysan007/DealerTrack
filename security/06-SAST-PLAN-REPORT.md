# SAST Plan, Triage & Remediation Report
Status per 2026-12-18T03:03Z: **NOT RUN / BLOCKED for mandatory SAST and dedicated secret scan**; partial local checks (NuGet SCA, .NET analyzer build, targeted grep) were actually executed. This is an honest status report, not a full scan result. No fictitious vulnerabilities were added. Commit: none — directory is not a Git repository, so no commit SHA/fingerprint history exists.

## Tool plan
Primary SAST: Semgrep CLI with reviewed C# security rules (pinned tool/rule versions and rule provenance recorded before execution); .NET compiler analyzers with security rules enabled. Optional CodeQL only when installed/approved. SCA (`dotnet list package --vulnerable --include-transitive`) and secret scanning (e.g. Gitleaks) complement but do not replace SAST. No upload/source sharing to external service without approval; prefer reviewed local rules/offline scan; record rule provenance. Do not assume default compiler analyzers cover all security rules.

## Execution sequence
1. Freeze baseline source (no git here: use folder as baseline; commit SHA unavailable — record this gap). Verify tool/rule availability/versions and scope (production source, optional tests scan, exclusions `bin`/`obj`/generated; manual review for Razor if rules cannot parse it).
2. Run initial SAST; archive sanitized raw output, exit code and summary. A command failure/missing tool is BLOCKED, not zero findings.
3. Triage all findings: valid, false positive with evidence, duplicate, or accepted open risk (reviewer). Assign owner/severity/SEC/ST IDs. Fix root cause, not scanner suppression; document code changes and regression tests.
4. Rescan with same rule set/scope and record new commit/reference. Compare fingerprints/rule/location and explain differences. Confirm fixes by tests; triage newly detected findings. Record residual risk and reviewer decision.

```powershell
# Actual checks executed in this session (sanitized outputs in evidence/security/):
dotnet list DealerTrack.slnx package --vulnerable --include-transitive
dotnet build DealerTrack.slnx --nologo -v q --no-incremental -p:RunAnalyzers=true -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest-recommended
# Targeted grep over src/tests/database/security/docs/evidence (excluding bin/obj and generated artifacts)
# Tools attempted but NOT FOUND on PATH:
semgrep --version
gitleaks version
codeql --version
```

Planned commands for when tools/rules are installed/approved (illustrative; rule path placeholder not supplied in starter kit and not created):
```powershell
semgrep scan --config <APPROVED_LOCAL_CSP_RULES> --metrics=off --json --output evidence/sast-initial.json src
# After remediation, same rules and scope:
semgrep scan --config <APPROVED_LOCAL_CSP_RULES> --metrics=off --json --output evidence/sast-rescan.json src
```

## Actual scan metadata
| Field | Initial | Rescan |
|---|---|---|
| Commit SHA / reference | NOT AVAILABLE (not a Git repo) | NOT AVAILABLE |
| UTC timestamp | Checks executed 2026-12-18 (rerun recorded 03:03Z) | NOT RUN |
| Tool/version/rules hash | Semgrep/CodeQL/Gitleaks NOT FOUND; analyzer = .NET SDK 10.0.404 built-in analyzers; SCA = NuGet via `dotnet list` | NOT RUN |
| Scope/exclusion | `DealerTrack.slnx` 6 projects for SCA/analyzer; targeted grep over `src`, `tests`, `database` extensions `.cs`, `.cshtml`, `.js`, `.json`, `.sql`, `.config`, `.yml`, `.yaml`, excluding `bin`/`obj` | NOT RUN |
| Command/exit code | SCA-01 exit 0; ANALYZER-01 exit 0; GREP-01 0 hits; semgrep/gitleaks/codeql command NOT FOUND | NOT RUN |
| Raw report sanitized path | `evidence/security/sca-nuget-vulnerable.txt`, `evidence/security/analyzer-build.txt`, `evidence/security/sast-and-secret-scan-status.md` | `evidence/sast-rescan.json` NOT CREATED (scan not run) |
| Critical/High/Medium/Low counts | UNKNOWN / NOT ASSESSED (SAST not run). SCA reported 0 vulnerable packages; analyzer build 110 style/naming/localization/logging warnings, 0 errors (not classified security findings) | UNKNOWN |
| SCA / secret scan evidence | SCA PASS no vulnerable packages; targeted grep 0 secret-like hits; dedicated Gitleaks NOT RUN (tool absent; no git history) | NOT RUN |

## Manual static review notes (not SAST)
- `DevelopmentKeyStore.cs` generates two distinct random 32-byte Base64 keys using `RandomNumberGenerator` when Development + simulation enabled and config keys absent; stores at `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json` outside repo; never logs or writes key values to evidence; existing configured keys preserved; invalid/duplicate key file rejected; no literal Base64 key in source (grep verified).
- `DatabaseInitializer.cs` only runs embedded static `database/001`–`004` scripts under Development policy guard; `CREATE DATABASE` uses parameterized database name and `QUOTENAME`; `Database:AutoInitialize=true` rejected outside Development; tests force it off. This is a user-requested demo convenience and still requires human review (RR-06).
- `DevelopmentKeyStore`/`DatabaseInitializer` code review is not a substitute for Semgrep/CodeQL/Gitleaks scans, which remain NOT RUN.

## Finding and remediation register
| Finding ID / rule | File:line / commit | Severity | Issue / root cause | Impact | Triage / owner | Mitigation / code diff | Verification ST / evidence | Rescan disposition | Residual risk / reviewer |
|---|---|---|---|---|---|---|---|---|---|
| SCA-01 / NuGet SCA | `DealerTrack.slnx` / no-git | None reported | No vulnerable packages given current sources at scan time | Feed/time-dependent; no proof of absence | No finding; team review feed provenance | None required from this scan | `evidence/security/sca-nuget-vulnerable.txt` | NOT APPLICABLE (no finding; re-run before release) | PENDING human review |
| ANALYZER-01 / CA1707, CA1862, CA1311, CA1304, CA1305, CA1848, CA1000, CA1861, CA1826, CA1310 | build analyzer output / no-git | Style/naming/localization/logging warnings (not confirmed security vulnerabilities) | 110 warnings, 0 errors; warnings preserved, not suppressed | Low code quality/culture behavior; no security blocker indicated by these rules | Team may clean up; no suppression | None applied | `evidence/security/analyzer-build.txt` | NOT APPLICABLE to security SAST rescan | PENDING human review |
| SAST-UNASSESSED / Semgrep + CodeQL | N/A | UNKNOWN | Mandatory SAST tools NOT FOUND/not run | No baseline findings, no triage or rescan; release blocker GATE-01 | Team / security reviewer | Install/approve tools+rules, execute baseline/triage/fix/rescan, archive artifacts | ST-30 NOT RUN; `evidence/security/sast-and-secret-scan-status.md` | NOT RUN | OPEN / BLOCKED |
| SECRET-UNASSESSED / Gitleaks | N/A | UNKNOWN | Dedicated secret scanner NOT FOUND; no git history | Final repo/ZIP secret scan not performed; targeted grep 0 hits only partial | Team | Run approved secret scan on final repo/ZIP, review all hits | ST-31/ST-30 NOT RUN; `evidence/security/sast-and-secret-scan-status.md` | NOT RUN | OPEN / BLOCKED |

No actual SAST findings exist to triage because the baseline did not execute; this absence is NOT a zero-finding result. Release rule: NOT SATISFIED — all findings triaged requirement unmet, SAST baseline/rescan missing, secret scan missing. Do not hide open counts. SAST does not prove absence of IDOR/logic flaws; use integration/security tests plus human review.
