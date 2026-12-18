# SQL Server Integration Status — NOT RUN (BLOCKED)

| Field | Value |
|---|---|
| Test | `DealerTrack.IntegrationTests.SqlServerIntegrationTests.DisposableTestDatabase_HasExpectedSchemaScriptsApplied` |
| UTC timestamp | 2026-12-18T03:03Z |
| Commit | none (not a Git repository) |
| Environment | Disposable SQL Server test DB not provided; `DEALERTRACK_TEST_CONNECTION` not set; Development demo smoke used LocalDB `DealerTrack_Training` separately (not disposable test DB) |
| Expected | Test connects only to an explicitly supplied disposable database with `database/001`–`004` applied and verifies schema/seed; all SQL integration security tests (ST-06/ST-21/ST-24/ST-25/ST-27 as applicable) would use the same mechanism after manual review |
| Actual | Integration test runner reported `Skipped: 1`; skip message: `NOT RUN: set DEALERTRACK_TEST_CONNECTION to an explicitly disposable test database that already has scripts 001-004 applied.` No test connected to the SQL test DB |
| Result | SQL Server integration tests: NOT RUN / BLOCKED. Separate Development smoke result below; not counted as SQL integration tests |
| Evidence | `evidence/integration/no-git/test-output.txt`, `evidence/integration/no-git/results.trx` (skipped test with message), `evidence/runtime/no-git/summary.md` (Development smoke counts only) |
| Reviewer | AI agent recorded skip; user/DB owner must provide disposable DB and run |

## Separate Development runtime smoke (not SQL integration suite)

- User-directed Development convenience auto-created LocalDB `DealerTrack_Training` and applied embedded `001`–`004` on startup; read-only counts after one OTP login smoke: SchemaVersions=3, Dealers=2, Users=6, Products=6, Sessions=1, OtpChallenges=1, RateLimitEvents=6, AuditEvents=2.
- This single happy-path smoke used the Development LocalDB connection (not a least-privilege runtime principal, not a disposable test DB) and did not exercise race conditions, rollback/fault injection, unique constraint conflicts under concurrency, or negative permission/DDL tests.
- Therefore ST-06, ST-21 (SQL), ST-24 (SQL), ST-25 and ST-27 remain NOT RUN/BLOCKED. No SQL integration PASS is claimed.

Manual next steps (user / DB owner, not performed):
1. Create an isolated disposable SQL Server database separate from the Development demo DB; review and apply `database/001_schema.sql`–`004_verify.sql` manually.
2. Create a least-privilege runtime principal per `database/README.md`; verify runtime cannot DDL/alter history/audit (ST-27) with negative tests.
3. Set `DEALERTRACK_TEST_CONNECTION` only for that disposable database in the shell, run the integration test project, and store sanitized results.
4. Perform SQL transaction/rollback fault-injection checks for ST-25 and SQL Server concurrency checks for ST-06/ST-21/ST-24 with disposable data. Do not save the connection string in evidence.
