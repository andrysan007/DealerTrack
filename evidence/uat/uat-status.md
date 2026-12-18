# UAT Status — NOT RUN (Sanitized)

| Field | Value |
|---|---|
| UTC timestamp | 2026-12-18T03:03Z |
| Commit | none (not a Git repository) |
| Environment | No human tester/business reviewer. Development LocalDB demo smoke was run by AI agent (`evidence/runtime/no-git/summary.md`) for one OTP happy path only; no exploratory manual browser/mobile/two-session UAT |
| Automated reference only | `EndToEndFlowTests.FullOrderWorkflow_ThroughHttpForAllRoles` and related tests exercise Dealer A -> Sales -> Warehouse flow with InMemory + `WebApplicationFactory`; Development smoke exercised one OTP login over real LocalDB/HTTPS. Neither is a substitute for human UAT on real SQL Server/HTTPS/browser and they do not cover all six accounts/browser/mobile checks. |

| UAT ID | Status | Actual result / evidence |
|---|---|---|
| UAT-01 | NOT RUN | No manual login/logout for all six accounts; pending human tester |
| UAT-02 | NOT RUN | No manual dealer A catalog/order submission |
| UAT-03 | NOT RUN | No manual dealer B list/detail/dashboard check |
| UAT-04 | NOT RUN | No manual sales process check |
| UAT-05 | NOT RUN | No manual handoff/reject with reason check |
| UAT-06 | NOT RUN | No manual warehouse pack/ship/tracking check |
| UAT-07 | NOT RUN | No manual warehouse delivered check |
| UAT-08 | NOT RUN | No manual dealer timeline/tracking check |
| UAT-09 | NOT RUN | No manual filter/pagination/empty-state/mobile 360px/desktop check |
| UAT-10 | NOT RUN | No manual two-session concurrency/conflict check on real SQL Server |

Business sign-off: **PENDING** — no tester/reviewer/date or decision recorded. Do not mark UAT PASS from automated harness results or single AI runtime smoke. Next step: user/team runs the local app, a human tester executes UAT-01..10 on all six demo accounts, captures sanitized evidence (redact OTP/cookies/antiforgery/keys/connection strings), and business reviewer signs off.
