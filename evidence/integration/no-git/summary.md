# Evidence Summary — Integration Tests (IT-01)

| Field | Value |
|---|---|
| Record ID | IT-01 |
| UTC timestamp | 2026-12-18T03:18Z |
| Commit | none — directory is not a Git repository (no commit SHA available) |
| Environment | Windows local; `WebApplicationFactory<Program>` (ASP.NET Core 10.0.15) with `DealerTrackTestFactory`: Development environment, InMemory database, `FakeRateLimiter`, test-only HMAC keys, temp Data Protection key directory, loopback startup filter, `Database:AutoInitialize=false`; no real SQL Server, no real network/SMS |
| Tool / version | .NET SDK 10.0.404; xUnit 2.9.3; `dotnet test` |
| Command | `dotnet test tests/DealerTrack.IntegrationTests/DealerTrack.IntegrationTests.csproj --no-build --nologo -v q --logger "trx;LogFileName=results.trx" --results-directory evidence/integration/no-git` |
| Expected | HTTP/runtime guard tests pass; SQL Server test is skipped unless `DEALERTRACK_TEST_CONNECTION` is explicitly set |
| Actual | `Passed! - Failed: 0, Passed: 31, Skipped: 1, Total: 32`; exit code 0; TRX outcome `Completed` |
| Result | PASS for automated InMemory/TestServer integration tests; 1 SKIPPED = SQL Server integration **NOT RUN** |
| Evidence files | `evidence/integration/no-git/test-output.txt`, `evidence/integration/no-git/results.trx` |
| Reviewer | Automated self-check by AI agent; independent human reviewer PENDING |

What the 31 passing tests cover:
- `EndToEndFlowTests`: headers/CSP/no inline script/correlation, anonymous redirect/401, wrong role 403 + `ACCESS_DENIED` audit, OTP no-store/generic invalid 400/valid verify/session/dashboard, antiforgery missing token 400, logout revocation, overposting ignored, inactive product 400, full Dealer A -> Sales -> Warehouse HTTP workflow including bad tracking 400/stale rowVersion conflict/dealer warehouse access 403, simulation off 404.
- `RuntimeGuardTests`: Simulation enabled fails startup in Production/Staging; disabled Production starts without keys; Development simulation requires valid Base64 keys >= 32 bytes; host allowlist loopback-only; HTTPS+loopback remote required; `Database:AutoInitialize` allowed only in Development (3 new tests for Development allowed / Production rejected / disabled allowed in Production).
- `DevelopmentKeyStoreTests` (5 new tests): creates two distinct random Base64 keys >= 32 bytes and reloads same file; Development+simulation loads generated keys from specified external path; existing configured key is preserved; Production does not create/configure keys; invalid or duplicate key file rejected.
- `SqlServerIntegrationTests`: `DisposableTestDatabase_HasExpectedSchemaScriptsApplied` skipped (explicit NOT RUN).

Skipped test (explicitly NOT RUN/BLOCKED):
- `DealerTrack.IntegrationTests.SqlServerIntegrationTests.DisposableTestDatabase_HasExpectedSchemaScriptsApplied`
- Skip message: `NOT RUN: set DEALERTRACK_TEST_CONNECTION to an explicitly disposable test database that already has scripts 001-004 applied.`
- `DEALERTRACK_TEST_CONNECTION` was not set; this test did not touch SQL Server.

Limitations:
- Test host simulates HTTPS/loopback with InMemory; real SQL Server constraints/concurrency/rollback/permissions remain NOT RUN/BLOCKED (see `evidence/security/sql-integration-status.md`).
- A separate manual/AI-driven Development runtime smoke (`evidence/runtime/no-git/summary.md`) exercised LocalDB auto-init and one OTP login flow over real Kestrel HTTPS; that single happy-path smoke does not replace SQL integration tests or human UAT.
- No raw OTP, session cookie, antiforgery value, key, or connection string is stored in the output/TRX; only fictional seed test data and test names appear.
