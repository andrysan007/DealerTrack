# User Acceptance Test (UAT)
Status per 2026-12-18T03:03Z: **All scenarios NOT RUN** (no human tester/business reviewer). Commit: none (bukan Git repo). Automated E2E InMemory (`EndToEndFlowTests.FullOrderWorkflow_ThroughHttpForAllRoles`) dan satu local Development runtime smoke (`evidence/runtime/no-git/summary.md`) hanya bukti pendukung teknis, bukan pengganti UAT manusia dan tidak mencakup semua enam akun/browser/mobile. Use seed accounts and local HTTPS after DB setup (Development auto-init atau manual non-Development). Tester and business reviewer must fill actual result, date, evidence and sign-off.

| ID | Actor | Steps | Expected | Status |
|---|---|---|---|---|
| UAT-01 | All six accounts | Login with dynamic OTP and logout individually | Role-specific menu; session revoked | NOT RUN |
| UAT-02 | Dealer A | Search catalog, choose two active products, qty, review and submit | Unique SUBMITTED order, correct total/items/address | NOT RUN |
| UAT-03 | Dealer B | Create own order, view list/detail and dashboard | Own order visible, A's order absent | NOT RUN |
| UAT-04 | Sales A | Open Pesanan Masuk, review A, start processing | PROCESSING, history updated | NOT RUN |
| UAT-05 | Sales B | Handoff A; reject another test order with reason | READY for A, REJECTED for test order; history | NOT RUN |
| UAT-06 | Warehouse A | Find A in fulfillment, pack then ship with SIM-DEMO001 | PACKING then SHIPPED, tracking saved | NOT RUN |
| UAT-07 | Warehouse B | Open shipment and mark delivered | DELIVERED, delivery timestamp/history | NOT RUN |
| UAT-08 | Dealer A | Refresh Pesanan Saya and open tracking | Timeline complete and correct tracking, no edit button | NOT RUN |
| UAT-09 | All roles | Filter, pagination, empty state, mobile 360px and desktop | Menus and pages readable, correct scope and feedback | NOT RUN |
| UAT-10 | Sales/Gudang | Two sessions update same order, refresh after conflict | One success, second clear conflict; no duplicate event | NOT RUN |

| Test ID | Actual result | Evidence | Tester / date | Reviewer / decision |
|---|---|---|---|---|
| UAT-01..10 | NOT RUN | `evidence/uat/uat-status.md` (no execution evidence) | BELUM ADA | PENDING |

Business sign-off: PENDING. UAT does not substitute for security testing. Next step: user/team runs the local Development demo (`dotnet run --project src\DealerTrack.Web`, auto LocalDB/scripts + OTP simulation) or non-Development manual setup, then a human tester executes UAT-01..10 on all six demo accounts, captures sanitized evidence (redact raw OTP, cookies, antiforgery, keys, connection strings), and reviewer records decision.
