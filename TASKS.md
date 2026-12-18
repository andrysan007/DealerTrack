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
| T14 | Docker local demo packaging | T01,T02 | .NET 10 image + SQL Server Compose; web HTTPS loopback; database isolated to Compose demo container; Docker runtime validation |
| T15 | Menetapkan baseline UI prototype | T05 | Dokumen UI/UX mengacu prototype terbaru; layout Razor selaras secara visual; perilaku tetap mengikuti PRD; responsive light/dark diperiksa |
| T16 | Menambahkan pengiriman ulang OTP | T03 | POST antiforgery resend; terikat challenge dan browser peminta; tunduk cooldown/rate limit; test berhasil, binding salah, replay, dan throttling |
| T17 | Mengotomatisasi setup Compose lokal | T14 | Satu `docker compose up -d` membangun dan memulai stack demo; secrets/certificate dari bootstrap container; DB disposable diinisialisasi; web HTTPS loopback |

Parallel: T01/T02 after scaffold; UI shell can begin early on mockup. Coordinate shared contracts and migrations before merging. Developer owns changes, support reviews evidence independently.

Status aktual 2026-12-18 (detail di `PROGRESS.md`): T00–T09 source/script sudah diimplementasikan dan automated build/unit/integration(InMemory) lulus (unit 99/99; integration 32 PASS + 1 SKIP SQL/33); T10 SQL integration gate & UAT manusia NOT RUN; T11 BLOCKED (Semgrep/Gitleaks/CodeQL tidak terpasang); T12 HOLD; T13 NOT STARTED; T14 PARTIAL; T15 PASS; T16 PASS; T17 PARTIAL (Compose bootstrap dan konfigurasi disiapkan; runtime laptop target belum diverifikasi).
