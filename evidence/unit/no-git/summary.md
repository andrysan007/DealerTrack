# Evidence Summary — Unit Tests (UT-01)

| Field | Value |
|---|---|
| Record ID | UT-01 |
| UTC timestamp | 2026-12-18T03:18Z |
| Commit | none — directory is not a Git repository (no commit SHA available) |
| Environment | Windows local; ASP.NET Core 10.0.15; EF Core InMemory provider per test; fake clock (`FixedTimeProvider`), fake rate limiter (`FakeRateLimiter`), test-only HMAC keys generated in test code |
| Tool / version | .NET SDK 10.0.404; xUnit 2.9.3; `dotnet test` |
| Command | `dotnet test tests/DealerTrack.UnitTests/DealerTrack.UnitTests.csproj --no-build --nologo -v q --logger "trx;LogFileName=results.trx" --results-directory evidence/unit/no-git` |
| Expected | All unit tests pass; no network, real SMS or SQL Server access |
| Actual | `Passed! - Failed: 0, Passed: 96, Skipped: 0, Total: 96`; exit code 0; TRX outcome `Completed` |
| Result | PASS (unit tests with fakes/InMemory only) |
| Evidence files | `evidence/unit/no-git/test-output.txt`, `evidence/unit/no-git/results.trx` |
| Reviewer | Automated self-check by AI agent; independent human reviewer PENDING |

Coverage summary:
- `tests/DealerTrack.UnitTests/DomainAndSecurityTests.cs`: phone normalization, CSPRNG tokens/OTP format, tracking number, workflow role/transition matrix, status labels, order number, rate-limit policy thresholds, keyed OTP HMAC and key validation.
- `tests/DealerTrack.UnitTests/AuthServiceTests.cs`: OTP request/verify, dummy challenge for unknown phone, HMAC-only storage, expiry, binding, attempt lockout, resend revocation, throttling 429/Retry-After, limiter fail-closed, InMemory concurrent verify case.
- `tests/DealerTrack.UnitTests/SessionServiceTests.cs`: session validation, role refresh from DB, idle/absolute expiry, revocation/logout audit without token/phone.
- `tests/DealerTrack.UnitTests/OrderServiceTests.cs`: create validation/idempotency, dealer scope, list filters, full workflow, reject reason, rowversion conflict, duplicate tracking, warehouse scope, dashboard scope, catalog, InMemory concurrency token.

Limitations (not PASS claims):
- EF InMemory is used; no SQL Server constraint/transaction/permission test is covered here.
- `ConcurrentVerification_AllowsOnlyOneSession` and `Order_RowVersionConcurrencyToken_RejectsStaleWrite` exercise the InMemory provider and do **not** substitute for SQL Server integration tests ST-06/ST-21/ST-25/ST-27.
- Data in test names/TRX are fictitious seed/test values only; test-only keys are not stored in the repository.
