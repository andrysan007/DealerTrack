# DealerTrack | MVP Pemesanan Dealer & Pelacakan Pengiriman

Aplikasi demo lokal Kelompok 2 (ASP.NET Core MVC 10, EF Core 10, SQL Server/LocalDB) untuk pemesanan dealer dan pelacakan pengiriman. Seluruh data adalah fiktif; tidak ada SMS nyata, pembayaran, atau integrasi kurir.

## Menjalankan aplikasi lokal (demo Development)

Prasyarat: .NET SDK 10 dan SQL Server LocalDB (`(localdb)\MSSQLLocalDB`) tersedia. Pada mesin ini SDK 10.0.404, runtime 10.0.15, dan LocalDB sudah tersedia.

```powershell
dotnet run --project src\DealerTrack.Web
```

Profil launch `https-local` (`Properties\launchSettings.json`) hanya untuk Development:
- Membuka `https://localhost:7243` (HTTPS loopback, Host allowlist `localhost`/`127.0.0.1`/`[::1]`).
- Mengaktifkan simulasi OTP lokal (`Simulation__Enabled=true`) lewat profil Development; default `appsettings.json` tetap `Simulation:Enabled=false` dan non-Development menolak simulasi.
- `appsettings.Development.json` memakai LocalDB `DealerTrack_Training` dengan `Database:AutoInitialize=true`. Saat startup, aplikasi membuat database jika belum ada lalu menjalankan script `database/001`–`004` yang tertanam di build (idempoten, fail fast). User tidak perlu membuat DB manual untuk demo Development.
- Jika `Security:OtpHmacKey` / `Security:RateLimitHmacKey` belum diatur (misalnya belum ada user-secrets), aplikasi Development membuat dua key acak 32 byte yang berbeda dan menyimpannya di luar repo: `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json`. Nilai key tidak dicetak ke log/evidence dan tidak disimpan di repo. User-secrets/env tetap bisa dipakai dan tidak ditimpa.

Buka `https://localhost:7243/auth/login` (atau ikuti URL pada log), masukkan salah satu nomor HP fiktif dari `docs/06-DEMO-ACCOUNTS.md`, lalu gunakan panel OTP simulasi 6 digit yang hanya tampil di respons browser tersebut (berlaku 120 detik). Matikan server dan jangan aktifkan simulasi di luar latihan lokal.

Catatan keamanan:
- Environment non-Development tetap **wajib** menjalankan `database/001`–`004` manual sebagai DB owner dengan principal runtime least privilege (`database/README.md`, `docs/08-DEPLOYMENT-GIT.md`); `Database:AutoInitialize=true` ditolak saat boot di luar Development.
- Bila ingin mengatur connection string/HMAC key sendiri via `dotnet user-secrets`, lihat `docs/08-DEPLOYMENT-GIT.md`. Jangan commit secret, connection string asli, OTP, cookie, atau key ke repo.
- Database `DealerTrack_Training` bekas smoke test berisi data seed/demo fiktif; aman untuk latihan lokal, bukan untuk data nyata.

## Status aktual (2026-12-18T03:18Z)

Source aplikasi MVP (Domain, Application, Infrastructure, Web MVC), script database, dan automated tests tersedia. Hasil nyata:
- `dotnet build DealerTrack.slnx --nologo -v q`: PASS (0 warning, 0 error).
- Unit tests: 96 PASS.
- Integration tests (`WebApplicationFactory` + InMemory): 31 PASS, 1 SKIPPED, total 32; skip = SQL Server disposable integration test (`DEALERTRACK_TEST_CONNECTION` tidak diset).
- Local Development smoke (`dotnet run`, LocalDB, `Database:AutoInitialize=true`, simulasi OTP aktif): PASS untuk satu alur login OTP -> `/dashboard`; DB `DealerTrack_Training` terbuat dan script `001`–`004` diterapkan; raw OTP tidak ada di log. Bukti: `evidence/runtime/no-git/summary.md`.
- SCA NuGet (`--vulnerable --include-transitive`): 6 project tidak melaporkan paket rentan pada feed saat scan.
- Analyzer build: exit 0, 110 warning style/naming/localization/logging (tidak disuppress), 0 error; targeted grep 0 hit.
- Belum dijalankan/BLOCKED: Semgrep/Gitleaks/CodeQL (tidak terpasang), SQL Server integration/concurrency/rollback/least-privilege tests pada DB disposable, UAT manusia, manual browser/HTTPS header-cookie-XSS checks, backup/restore, Git commit/push dan ZIP final. Status release gate: **HOLD** (lihat `security/07-RELEASE-GATE.md`).

## Peta file
- `AGENTS.md`: aturan implementasi; `PRD.md`: scope dan acceptance; `TASKS.md`: backlog; `PROGRESS.md`: log status nyata.
- `docs/`: arsitektur, database, flow, UI/UX, kontrak HTTP, akun demo, pembagian tim, deployment dan Git.
- `security/`: tier, security requirements, STRIDE/DFD, test plan, UAT, SAST, release gate, traceability.
- `database/`: script SQL idempoten `001`–`004`, `900_rollback.sql`, dan panduan least privilege.
- `evidence/`: bukti tersanitasi (build, unit, integration, runtime smoke, security, UAT, release).
- `mockup.html` dan `reference/`: referensi visual/brief awal.
