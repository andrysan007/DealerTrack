# Implementation Backlog
Semua task awal TODO. Urutan adalah dependensi, bukan estimasi waktu. Setiap task memerlukan test dan update PROGRESS.

| ID | Task | Dependensi | Acceptance utama |
|---|---|---|---|
| T00 | Inspect workspace/SDK/Git, scaffold solution | - | Restore/build awal atau blocker tercatat |
| T01 | Domain entities, state machine, DTO, DB scripts | T00 | Constraints, rowversion, seed dan SQL review; unit transition tests |
| T02 | Config validation, security middleware, secrets | T00 | Fail closed non-dev, HTTPS local, no global OTP |
| T03 | OTP request/verify, throttles, session, logout | T01,T02 | SEC-01..06; atomic replay test |
| T04 | Authorization policies, dealer query scope | T03 | SEC-07..08; role/ownership tests |
| T05 | Shared layout, dashboard shell, catalog | T04 | FR-02,09; responsive layout |
| T06 | Dealer create/list/detail/history | T04,T05 | FR-03,04; idempotency, validate qty and product |
| T07 | Sales inbox/detail/process/reject/handoff | T06 | FR-05,06; invalid transition/concurrency |
| T08 | Warehouse queue/pack/ship/deliver | T07 | FR-07,08; unique tracking |
| T09 | Audit and role dashboard aggregates | T06,T07,T08 | FR-09,10; scope and sanitized logs |
| T10 | Integration/security tests and UAT demo | T03..T09 | Evidence for security test plan, 6 accounts |
| T11 | SAST baseline, triage, remediation, rescan | T00..T09 | Actual scan artifacts, all findings disposition |
| T12 | Deployment local, backup/rollback, release gate | T10,T11 | Docs complete, reviewer decision, no open blocker |
| T13 | Presentasi, repository, ZIP final | T12 | Repo link/commit, presentation evidence, sanitized ZIP |

Parallel: T01/T02 after scaffold; UI shell can begin early on mockup. Coordinate shared contracts and migrations before merging. Developer owns changes, support reviews evidence independently.

Status aktual 2026-12-18T03:03Z (detail di `PROGRESS.md`): T00–T09 source/script sudah diimplementasikan dan automated build/unit/integration(InMemory) lulus (unit 96/96; integration 31 PASS + 1 SKIP SQL/32); auto-init DB + dev key store khusus Development sudah ditambahkan dan satu local Development runtime smoke PASS; T10 automated harness + smoke baru (SQL integration gate & UAT manusia NOT RUN); T11 BLOCKED (Semgrep/Gitleaks/CodeQL tidak terpasang, hanya SCA/analyzer/grep parsial); T12 HOLD (SQL gate tests, UAT, backup/restore, release gate belum lengkap); T13 NOT STARTED (bukan Git repo, belum ada commit/push/ZIP).
