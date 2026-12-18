# Architecture & Technical Design

## Struktur solution yang harus dihasilkan agent
```text
DealerTrack.sln (atau .slnx jika SDK menghasilkan itu)
src/
  DealerTrack.Domain/         # entity, enum, state transition rules
  DealerTrack.Application/    # use case, DTO, policy, interface
  DealerTrack.Infrastructure/ # EF Core, SQL Server, OTP crypto, sessions
  DealerTrack.Web/            # MVC controllers, views, middleware, DI, static assets
tests/
  DealerTrack.UnitTests/
  DealerTrack.IntegrationTests/
database/
  001_schema.sql
  002_constraints_indexes.sql
  003_seed_demo.sql
  004_verify.sql
  rollback/                   # review manual, destructive ops explicit
```
Domain tanpa dependency ke layer lain. Application -> Domain. Infrastructure -> Application + Domain. Web -> Application dan Infrastructure untuk composition root. Gunakan EF Core Fluent API dengan mapping schema/constraint eksplisit; SQL scripts sebagai deployment source of truth. Tidak auto-migrate. Jangan membuat dua definisi schema yang berbeda.

## Modul
Identity (OTP, session, current actor); Catalog (read); Ordering (submit, dealer read); Sales (review, process, reject, handoff); Fulfillment (pack, ship, deliver); Audit (append); Dashboard (query projection). Gunakan scoped services, DbContext per request, TimeProvider untuk expiry/testing. Domain transition pure; Application menangani authorization, validasi command, transaction. Web controller binding view model; jangan bind entity langsung. Query read AsNoTracking, projection dan pagination; gunakan transaction untuk mutation + history + audit.

## Security architecture
Browser -> HTTPS Kestrel loopback -> middleware -> MVC -> application policy -> EF Core -> SQL Server. Local only untuk demo. Default authorization fallback require authenticated, [AllowAnonymous] hanya login/OTP dan error minimal. Auth cookie HttpOnly Secure SameSite=Lax; antiforgery semua POST termasuk login/logout. Session ID acak disimpan hash di DB, diperiksa setiap request termasuk user aktif/role terkini, revoke on logout; rotasi setelah login. Idle 30 menit, absolute 8 jam, expiry server-side; no sliding melebihi absolute. Gunakan data protection key directory lokal berizin terbatas, di luar repo, tidak share ke aplikasi lain.

## OTP lifecycle
1. Normalize nomor HP ke format E.164 untuk nomor seed (trim dan canonicalize secara konsisten). Validasi format; invalid input generic. Browser mendapat challenge binding random 256 bit pada cookie HttpOnly Secure SameSite=Strict, short-lived dan terproteksi. Request OTP POST + antiforgery. Rate limiter IP/phone/global dengan counter DB atomik; IP loopback tetap rate limited.
2. Gunakan random 6 digit uniform via RandomNumberGenerator.GetInt32(0,1000000), pad 6 digit. Challenge ID random UUID; simpan HMAC-SHA256 atas challenge ID + canonical phone + OTP dengan key random >=32 byte dari user-secrets; fixed-time compare. Jangan simpan raw OTP. Binding hash server disimpan; challenge terbaru untuk browser+phone menggantikan challenge lama; throttle per phone tetap lintas browser. Unknown phone dapat memperoleh dummy challenge dan dummy OTP dengan respons serupa, tidak pernah login.
3. POST request mengembalikan view NoStore dengan OTP hanya pada response browser peminta; form verify berada pada view sama. Jangan gunakan redirect yang membawa OTP, TempData, session storage, localStorage, query string, global inbox, public GET atau raw log. Refresh request baru tunduk throttle; raw code tidak tersedia ulang. Panel di luar local simulation tidak dirender.
4. POST verify memeriksa binding, TTL, user aktif, attempt counter dan unused dalam transaksi dengan locking/conditional update. Increment percobaan atomik termasuk kegagalan; consume sebelum issue session dalam transaksi yang sama. Exactly one successful consume, session baru, no login pada kegagalan. Setelah commit, sign-in cookie dan redirect lokal terverifikasi. Jika response gagal, user minta challenge baru. Clear challenge binding ketika sukses/logout.
5. Limit rancangan: OTP valid 120 detik, max 5 verify/challenge; 60 detik antar-request per phone, max 5 request/phone/15 menit, 30 request/IP/15 menit, max 10 verify/phone/15 menit dan 60 verify/IP/15 menit, global max 100 request dan 200 verify/15 menit. Return 429 saat throttle, Retry-After; tidak reset counter saat resend. Gunakan bucket/counter persisten + rolling window atau sliding event counts atomic dengan cleanup. Batasi panjang input dan jumlah record dummy; fail closed saat store gagal.

## Environment
Development + Simulation:Enabled=true + binding eksplisit `https://localhost:7243` + remote IP loopback dan host `localhost`/`127.0.0.1`/`[::1]` (port sesuai konfigurasi). Jangan mengaktifkan forwarded headers/reverse proxy; jika dibutuhkan desain ulang security. Guard runtime di endpoint dan startup validasi konfigurasi; HTTPS, host allowlist, no CORS needed. Non-Development dengan simulasi aktif: fail startup. Non-Development dengan simulasi off: tidak ada login demo, panel atau seed runtime; tidak boleh dipromosikan sebagai production-ready. Jika Development off, login juga unavailable. Rate limiting tetap aktif meski lokal.
