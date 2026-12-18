# AGENTS.md | DealerTrack

## Mandat
Bangun aplikasi MVP Kelompok 2: Pemesanan Dealer & Pelacakan Pengiriman. Jangan berhenti di planning, scaffold, mockup atau contoh kode. Implementasikan fitur, jalankan build/test yang tersedia, perbaiki masalah, dan isi evidence berdasarkan hasil nyata. Seluruh data fiktif. Bahasa UI dan dokumentasi Indonesia; nama kode Inggris.

## Urutan baca (hemat konteks)
1. `PRD.md`, `PROGRESS.md`, `TASKS.md` untuk scope, status, dan pekerjaan aktif.
2. `docs/01-ARCHITECTURE.md`, `docs/02-DATABASE.md`, `docs/03-BUSINESS-FLOW.md`, `docs/04-UIUX.md`, `docs/05-HTTP-CONTRACT.md` sesuai modul aktif.
3. `security/02-SECURITY-REQUIREMENTS.md` dan `security/03-THREAT-MODEL.md` sebelum perubahan security-sensitive; gunakan test plan dan traceability terkait.
4. Baca `mockup.html` jika bekerja pada UI. Baca instruksi skill lokal yang memang tersedia dan relevan; jangan menganggap skill tertentu sudah terpasang. Hormati AGENTS.md yang lebih spesifik dalam subfolder.

## Aturan implementasi
- .NET 10 MVC, Razor, SQL Server, EF Core 10, xUnit. Pisahkan Web, Application, Domain, Infrastructure; tidak perlu microservices, SPA, atau message broker.
- Periksa workspace dan toolchain (`dotnet --info`, `git status --short`) terlebih dahulu. Jangan menimpa source existing, perubahan anggota lain, atau konfigurasi lokal. Jika versi/SDK tidak tersedia, catat blocker dan lanjutkan pekerjaan independen.
- Gunakan DTO/ViewModel eksplisit; controller tipis; business policy dan state machine di Application/Domain. Gunakan parameterisasi, cancellation token, async I/O, transaksi dan concurrency token. Dilarang SQL concatenation dengan input user.
- Role tetap DEALER, SALES_ADMIN, WAREHOUSE. Otorisasi server-side dan ownership pada setiap akses data, bukan hanya sidebar. Dealer scope adalah DealerId dari identitas server. Tidak ada role superadmin, register, reset password, maupun login alternatif.
- Semua mutation POST dengan antiforgery. Tidak ada perubahan state lewat GET. Validate input, encode output, gunakan Razor default escaping, hindari Html.Raw dan innerHTML untuk data user.
- Cookie authentication, HTTPS lokal, session revocation server-side, secure cookies, CSRF, security headers, dan data protection key yang terisolasi. Jangan percaya role, dealer ID, status, maupun harga dari client.
- OTP 6 digit CSPRNG, TTL 120 detik, sekali pakai secara atomik, HMAC ber-key di luar repo, throttling persisten, panel hanya challenge milik browser yang meminta. Tidak ada raw OTP dalam DB, log, audit, URL, source, screenshot atau storage browser. Detail di SEC-01 s.d. SEC-06.
- Simulasi wajib Development + opt-in + loopback langsung + Host allowlist; default off. Jangan aktifkan forwarded headers, tunnel, binding 0.0.0.0, SMS nyata, atau akses LAN. Di luar environment latihan, aplikasi menolak boot jika simulasi aktif dan semua login simulasi tidak tersedia. Jangan membuat bypass login untuk mengatasi ini.
- Jangan menjalankan CREATE/ALTER/DROP/seed/migration ke SQL Server user otomatis. Siapkan script idempoten/reviewable; user menjalankan sendiri. Test hanya pada DB test disposable yang diizinkan eksplisit, atau fakes/unit tests; jangan klaim integration pass jika DB belum tersedia.
- Dilarang menambah secret, connection string asli, data pelanggan asli atau file hasil scan yang berisi secret ke git. Jangan membaca credential store atau mengekspor data di luar scope. Tidak ada serangan terhadap sistem eksternal; pengujian security hanya instance latihan milik tim.
- Jangan mengubah public contract atau dependency tanpa alasan. Pin versi paket kompatibel setelah restore. Jangan suppress warning atau mematikan security control demi build.

## Siklus tiap task
1. Pilih ID task dari TASKS, cek dependensi dan acceptance.
2. Implementasi slice end-to-end sekecil mungkin; tulis test positif dan negatif.
3. Jalankan build/test terkait. Simpan perintah, exit code, commit SHA jika ada, waktu UTC, dan evidence yang telah disanitasi.
4. Update PROGRESS dengan file yang berubah, task selesai/belum, hasil test dan next step. Jangan menandai PASS jika belum dijalankan. Jangan mengarang finding atau hasil SAST.
5. Bila blocked, jelaskan penyebab, langkah manual yang diperlukan, dan lanjutkan task yang tidak bergantung padanya.

## Definition of done
Semua role/menu, 6 akun, main flow, OTP security, ownership, invalid state/concurrency, audit dan test plan terpenuhi; build dan tests nyata; initial SAST, triage, remediasi, rescan, UAT dan release gate lengkap. Release hanya disetujui reviewer manusia. Repo push dan upload CyberAcademy oleh tim kecuali ada instruksi dan akses eksplisit. Baca `security/07-RELEASE-GATE.md`.

## Efisiensi AI
Baca file yang diperlukan, gunakan pencarian simbol, hindari mencetak seluruh repo/log, output ringkas. Jangan mengulang rencana pada setiap giliran. Utamakan diff minimal dan test terarah; simpan keputusan permanen di docs, bukan hanya chat. Jangan menghapus test atau security requirement demi menghemat token.
