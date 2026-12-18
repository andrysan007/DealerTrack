# Security Requirements (Testable)
Status: baseline proposed. Priority P0 blocks demo release, P1 required unless reviewer documents exception. Reference: assignment pages 2-4; controls informed by OWASP secure coding principles, not a certification claim. Concrete thresholds are design choices.

| ID | Priority | Requirement | Verification |
|---|---|---|---|
| SEC-01 | P0 | Simulation requires Development, explicit enable, direct loopback and allowed Host + HTTPS; fail startup if enabled non-dev; off otherwise; no real SMS or public OTP route | ST-01,02 |
| SEC-02 | P0 | CSPRNG OTP six digits, HMAC keyed external secret, expires 120s; no plaintext in persistence/log/URL; only same requesting browser sees one response | ST-03,04,05,23 |
| SEC-03 | P0 | One-time consume atomic; challenge bound to browser, user/phone; old challenge revoked on resend within binding+phone; active user required | ST-04,06,07 |
| SEC-04 | P0 | Atomic persisted rate limits as architecture: 60s resend, 5 request/phone, 30/IP, 100/global per 15min; max 5 verify/challenge, 10/phone, 60/IP, 200/global per 15min; 429 Retry-After on rate throttle; fail closed on store error | ST-08,09 |
| SEC-05 | P0 | Generic OTP failures; unknown phone cannot authenticate, dummy challenge/response avoids direct existence disclosure; no raw phone in log | ST-10,23 |
| SEC-06 | P0 | Secure HttpOnly SameSite cookie; rotate session on sign-in, revoke logout, server validates session/role/active state; idle 30m absolute 8h | ST-11,12 |
| SEC-07 | P0 | Server-side deny-by-default role checks on every protected route/command, no self-assigned role | ST-13,14 |
| SEC-08 | P0 | DealerId from verified actor, scoped list/detail/history/dashboard; foreign object 404; warehouse state scope enforced | ST-14,15,16 |
| SEC-09 | P0 | All POST incl OTP/logout antiforgery; no GET mutation; same-origin only, no broad CORS | ST-17 |
| SEC-10 | P0 | Parameterized EF/SQL; input/filter/sort allowlist and bounds; no raw concatenation | ST-18 |
| SEC-11 | P0 | Razor encode untrusted values, no unsafe DOM sinks; CSP default-src 'self', script/style self, object-src none, frame-ancestors none, base-uri self, form-action self; no remote scripts | ST-19,22 |
| SEC-12 | P0 | DTO allowlist, server product/qty/state/ownership, reason/track validation; prevent overposting | ST-16,20 |
| SEC-13 | P0 | Transition policy and rowversion; transaction order/status/shipment/history/audit; idempotency and unique tracking | ST-21,24,25 |
| SEC-14 | P1 | Security headers nosniff, referrer no-referrer, CSP frame protection; HSTS for HTTPS where appropriate (local dev certificate workflow exempt); no-store auth/protected | ST-22 |
| SEC-15 | P0 | Secrets external, sanitized generic errors, safe local redirect, no OTP/token/phone in logs/audit/evidence | ST-23,26 |
| SEC-16 | P0 | DB runtime least privilege, no DDL/no history or audit mutation; scripts reviewed manually, DB isolated | ST-27 |
| SEC-17 | P1 | Audit event for login attempts/outcomes, authorization denial, order create/status changes and session revocation; UTC and correlation ID; no sensitive payload; audit failure on business mutation rolls back | ST-23,25,28 |
| SEC-18 | P1 | Request body/pagination bounds, timeouts, rate limiter cleanup; avoid unbounded resource usage | ST-09,29 |
| SEC-19 | P0 | SAST initial scan, all findings triaged, fixed findings rescanned; no unresolved critical/high or unmitigated P0; package/secret checks tracked separately | ST-30 |
| SEC-20 | P1 | Backups isolated, retention and secure teardown, no actual data or secrets in repo/submission | ST-31 |

## Implementation notes
Use antiforgery filter globally for unsafe methods and verify each anonymous POST. Use safe local return URL validation (or ignore return URL). Rate limit independent of new browser cookie. Rate events must count accepted attempts in all scopes and cap rejected flood through outer middleware; no raw phone/IP in log. Security middleware order: exception handler, HTTPS/host/local guard, security headers, routing, authentication, authorization, endpoints. Preserve no-store even on errors and apply CSP to views. Disable developer exception page for demo to avoid secret leak. Audit failure for denied auth must not turn into allow; use sanitized fallback log if DB unavailable. Do not expose diagnostic endpoint outside local environment.
