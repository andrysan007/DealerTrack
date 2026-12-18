# Dokumentasi Final DealerTrack

**Aplikasi:** MVP Pemesanan Dealer & Pelacakan Pengiriman  
**Stack:** .NET 10, ASP.NET Core MVC, Razor, EF Core 10, SQL Server  
**Tujuan rilis:** demo lokal untuk latihan  
**Status:** implementasi MVP tersedia; release gate masih **HOLD**  
**Data:** seluruh data yang digunakan adalah data fiktif

Dokumen root ini adalah panduan utama untuk memahami dan menjalankan aplikasi. Dokumen ini merangkum fitur, alur bisnis, struktur teknis, kontrak HTTP, kontrol keamanan, setup lokal/Docker, hasil verifikasi, dan batasan yang belum selesai. Dokumen ini tidak menggantikan acceptance requirement di [PRD](PRD.md), detail desain di folder [`docs/`](docs), atau keputusan reviewer manusia di [release gate](security/07-RELEASE-GATE.md). Status dan bukti terbaru dicatat di [PROGRESS.md](PROGRESS.md).

## Daftar isi

1. [Ringkasan dan ruang lingkup](#1-ringkasan-dan-ruang-lingkup)
2. [Teknologi dan arsitektur](#2-teknologi-dan-arsitektur)
3. [Role, menu, dan akun demo](#3-role-menu-dan-akun-demo)
4. [Alur bisnis dan aturan pesanan](#4-alur-bisnis-dan-aturan-pesanan)
5. [Model data](#5-model-data)
6. [Login OTP dan keamanan](#6-login-otp-dan-keamanan)
7. [UI/UX dan aksesibilitas](#7-uiux-dan-aksesibilitas)
8. [Kontrak HTTP](#8-kontrak-http)
9. [Menjalankan aplikasi lokal](#9-menjalankan-aplikasi-lokal)
10. [Menjalankan demo dengan Docker Compose](#10-menjalankan-demo-dengan-docker-compose)
11. [Validasi dan hasil pengujian](#11-validasi-dan-hasil-pengujian)
12. [Batasan, risiko, dan status release](#12-batasan-risiko-dan-status-release)
13. [Troubleshooting operasional](#13-troubleshooting-operasional)
14. [Peta dokumentasi dan source](#14-peta-dokumentasi-dan-source)

## 1. Ringkasan dan ruang lingkup

DealerTrack adalah aplikasi web latihan yang mensimulasikan proses pemesanan dealer sampai pengiriman. Dealer mengajukan pesanan, Admin Penjualan memproses atau menolak, dan Gudang mengemas serta mencatat pengiriman dan penerimaan.

### Termasuk dalam MVP

- Login dan logout menggunakan simulasi OTP lokal.
- Katalog produk aktif dan pembuatan pesanan multi-item.
- Dashboard, pencarian/filter/paginasi, detail pesanan, riwayat status, dan tracking.
- Proses bisnis untuk Admin Penjualan dan fulfillment Gudang.
- Audit event untuk aktivitas yang ditentukan.
- Akun, dealer, produk, nomor telepon, alamat, dan seluruh data demo bersifat fiktif.

### Tidak termasuk

- SMS nyata, bukti kepemilikan nomor telepon, atau login alternatif.
- Pembayaran, invoice, stok real-time, ERP, atau integrasi kurir.
- Multi-shipment, self-registration, reset password, ekspor data, dan public deployment.
- Operasi CRUD untuk master dealer, user, atau produk melalui UI; data tersebut dikelola melalui seed/script.
- Persetujuan rilis produksi. Produk ini ditujukan untuk latihan lokal, bukan konfigurasi production-ready.

## 2. Teknologi dan arsitektur

### Stack

| Area | Teknologi |
|---|---|
| Runtime | .NET 10 / ASP.NET Core MVC |
| UI | Razor Views, HTML/CSS/JavaScript lokal |
| Data access | EF Core 10 |
| Database | SQL Server; LocalDB untuk demo Development di Windows |
| Pengujian | xUnit, unit tests, `WebApplicationFactory`/InMemory integration tests |
| Container demo | Dockerfile dan Docker Compose dengan SQL Server lokal |

### Struktur solution

| Project | Tanggung jawab |
|---|---|
| `src/DealerTrack.Domain` | Entitas, enum/status, dan aturan transisi domain |
| `src/DealerTrack.Application` | Use case, policy, validasi, DTO, dan interface |
| `src/DealerTrack.Infrastructure` | EF Core, SQL Server, OTP crypto, rate limiter, persistence |
| `src/DealerTrack.Web` | MVC controllers, ViewModels, Razor, middleware, DI, konfigurasi |
| `tests/DealerTrack.UnitTests` | Pengujian aturan domain dan layanan aplikasi |
| `tests/DealerTrack.IntegrationTests` | Pengujian alur HTTP menggunakan test host; SQL test terpisah |
| `database/` | Script schema, constraint/index, seed, verifikasi, dan rollback |

Web layer menerima form melalui ViewModel eksplisit; controller mengorkestrasi request dan memanggil layanan Application. Kebijakan bisnis dan transisi status tidak berasal dari input client. Query baca menggunakan scope otorisasi server dan pagination. Mutasi yang mengubah pesanan, history, shipment, dan audit dilakukan secara transaksional sesuai use case.

### Batas kepercayaan utama

```text
Browser lokal
   | HTTPS loopback + antiforgery
ASP.NET Core MVC
   | policy, validasi, ownership, transaksi
Application / Domain
   |
Infrastructure + EF Core
   | koneksi SQL terenkripsi
SQL Server database latihan
```

Simulasi OTP dan akun demo hanya untuk lingkungan lokal. Jangan menambah forwarded headers, tunnel, binding LAN (`0.0.0.0`), SMS nyata, atau akses ke database perusahaan.

## 3. Role, menu, dan akun demo

Role bersifat tetap dan ditentukan oleh identitas yang diverifikasi server:

| Role | Kemampuan |
|---|---|
| `DEALER` | Melihat dashboard dealer, katalog aktif, membuat pesanan, dan melihat pesanan/tracking milik dealer sendiri |
| `SALES_ADMIN` | Melihat pesanan masuk, memproses, handoff ke Gudang, menolak pesanan dengan alasan, dan melihat detail dalam scope penjualan |
| `WAREHOUSE` | Melihat antrean fulfillment sesuai status, mengemas, mencatat resi simulasi, dan menandai pesanan delivered |

Enam akun demo fiktif (dua per role) tercantum di [docs/06-DEMO-ACCOUNTS.md](docs/06-DEMO-ACCOUNTS.md). Nomor DealerId, role, status, dan data hak akses tidak diterima dari form sebagai sumber otoritatif.

### Menu per role

- **Dealer:** Dashboard, Katalog Produk, Buat Pesanan, Pesanan Saya, detail dan tracking.
- **Admin Penjualan:** Dashboard, Pesanan Masuk, daftar/detail pesanan, proses/handoff/tolak.
- **Gudang:** Dashboard, Antrean Fulfillment, detail pesanan, Status Pengiriman.

Role selain yang ditetapkan tidak dapat memperoleh akses hanya dengan mengubah URL atau mengirim field tambahan. Otorisasi diterapkan pada endpoint dan data, bukan hanya menyembunyikan menu.

## 4. Alur bisnis dan aturan pesanan

### Transisi status

```text
SUBMITTED -> PROCESSING -> READY_FOR_FULFILLMENT -> PACKING -> SHIPPED -> DELIVERED
      \             \
       +-------------+-> REJECTED
```

| Aksi | Status awal | Status akhir | Role |
|---|---|---|---|
| Membuat pesanan | — | `SUBMITTED` | Dealer |
| Mulai proses | `SUBMITTED` | `PROCESSING` | Admin Penjualan |
| Handoff | `PROCESSING` | `READY_FOR_FULFILLMENT` | Admin Penjualan |
| Tolak | `SUBMITTED` atau `PROCESSING` | `REJECTED` | Admin Penjualan |
| Kemas | `READY_FOR_FULFILLMENT` | `PACKING` | Gudang |
| Kirim | `PACKING` | `SHIPPED` | Gudang |
| Tandai diterima | `SHIPPED` | `DELIVERED` | Gudang |

`REJECTED` dan `DELIVERED` adalah terminal. Tidak tersedia generic status update, reopen, atau delete pesanan.

### Aturan pembuatan pesanan

- Satu pesanan memuat 1–20 produk unik.
- Kuantitas per item integer 1–999; total kuantitas dihitung server.
- Produk harus aktif saat pesanan dibuat.
- Kode/nama/satuan produk dan alamat disimpan sebagai snapshot pesanan.
- DealerId dan actor berasal dari sesi server; dealer hanya dapat membuat dan membaca pesanan miliknya sendiri.
- Idempotency key mencegah duplikasi submit; request key sama dengan payload berbeda ditolak.
- Tidak ada harga atau pembayaran pada MVP.
- Penolakan memerlukan alasan 5–300 karakter.
- Resi wajib saat transisi ke `SHIPPED`, mengikuti format simulasi `SIM-[A-Z0-9]{6,20}`, dan unik. Tidak ada tautan ke kurir nyata.
- Mutasi memakai concurrency token; stale state atau transisi invalid ditolak, umumnya dengan HTTP 409.

Alur detail dan matriks authorization ada di [docs/03-BUSINESS-FLOW.md](docs/03-BUSINESS-FLOW.md).

## 5. Model data

Schema SQL Server memisahkan data logis menurut area:

| Schema/table | Fungsi |
|---|---|
| `auth.Dealers` | Dealer fiktif dan alamat |
| `auth.Users` | Akun demo, role, relasi dealer, status aktif |
| `auth.OtpChallenges` | Challenge, binding hash, MAC OTP, expiry, attempt, consume/revoke state |
| `auth.RateLimitEvents` | Event counter request/verify dengan scope key tersamarkan |
| `auth.Sessions` | Hash session key, expiry, dan revocation |
| `catalog.Products` | Katalog produk fiktif |
| `sales.Orders` | Header pesanan, status, idempotency, rowversion |
| `sales.OrderItems` | Item pesanan dan snapshot produk |
| `sales.OrderHistory` | Riwayat transisi status |
| `logistics.Shipments` | Resi simulasi dan waktu shipped/delivered |
| `audit.Events` | Event audit tersanitasi, correlation ID, outcome |

Semua waktu disimpan UTC; UI menampilkan waktu lokal sesuai kebutuhan. Foreign key, unique constraint, index, batas kuantitas, status, dan rowversion diterangkan di [docs/02-DATABASE.md](docs/02-DATABASE.md). History dan audit bersifat append-only melalui aplikasi. Tidak ada raw OTP atau HMAC key dalam tabel.

### Script database

Urutan script:

1. `database/001_schema.sql` — schema dan tabel.
2. `database/002_constraints_indexes.sql` — constraint, foreign key, index.
3. `database/003_seed_demo.sql` — seed data fiktif yang idempoten.
4. `database/004_verify.sql` — verifikasi hasil setup.
5. `database/900_rollback.sql` — rollback destruktif untuk DB latihan saja; perlu persetujuan/manual review.

DB owner menjalankan script secara eksplisit di luar mode Development. Runtime non-Development tidak memakai `db_owner` dan tidak menjalankan DDL. SQL integration testing harus memakai database disposable terpisah.

## 6. Login OTP dan keamanan

### Siklus challenge

1. Browser mengirim `POST /auth/otp/request` dengan nomor HP dan antiforgery token.
2. Server menormalisasi input, memeriksa policy simulasi dan rate limit, membuat binding acak untuk browser, serta challenge dengan OTP 6 digit.
3. Server menyimpan HMAC/MAC OTP, bukan OTP mentah. OTP hanya ditampilkan pada response no-store bagi browser yang meminta.
4. Browser dapat mengirim ulang melalui `POST /auth/otp/resend`. Server mengambil nomor dari challenge aktif; nomor tidak dipercaya dari client.
5. Resend harus memiliki challenge ID valid dan cookie binding browser yang cocok. Rate limiting dilakukan sebelum challenge lama dicabut. Jika request berhasil, challenge lama direvoke dan challenge baru dibuat.
6. `POST /auth/otp/verify` memeriksa binding, expiry, status user, jumlah percobaan, dan penggunaan atomik sekali saja.
7. Jika berhasil, server membuat session dan cookie auth; logout mencabut session di server.

### Parameter security OTP

| Kontrol | Nilai/penerapan |
|---|---|
| Panjang OTP | 6 digit; dibuat dengan CSPRNG |
| Masa berlaku | 120 detik |
| Verify attempt | Maksimum 5 percobaan per challenge |
| Resend cooldown | 60 detik sesuai request limiter |
| Request limits | 5 per phone, 30 per IP, 100 global per 15 menit |
| Verify limits | 10 per phone, 60 per IP, 200 global per 15 menit |
| Penyimpanan OTP | HMAC dengan key eksternal; tidak ada raw OTP dalam DB/log/URL |
| Binding | Challenge terikat pada cookie HttpOnly/Secure browser |
| CSRF | Semua POST, termasuk request/resend/verify/logout, wajib antiforgery |
| Cache | Auth response dan halaman terlindungi memakai `no-store` |
| Throttling | HTTP 429 dan `Retry-After`; store error fail-closed |
| Unknown phone | Tidak dapat login; response dibuat generik agar tidak mengungkap keberadaan akun |

OTP simulasi bukan bukti kepemilikan nomor telepon; orang yang menguasai browser demo bisa melihat kode yang ditampilkan browser itu. Karena itu login simulasi hanya untuk latihan lokal, bukan autentikasi produksi.

### Kontrol aplikasi lainnya

- Default authorization menolak request yang tidak memiliki identitas; tiap route dan query menerapkan role/ownership.
- `DealerId`, role, actor, status pesanan, dan nilai bisnis selalu ditentukan/validasi server.
- EF Core memakai query terparameterisasi; filter/sort/paginasi memiliki allowlist dan batas.
- Razor melakukan HTML encoding default; jangan menaruh data tak tepercaya melalui `Html.Raw`, inline script, atau `innerHTML`.
- Security headers/CSP membatasi sumber script dan frame; tidak ada CDN, analytics, atau remote fonts.
- Audit/log harus tersanitasi. Jangan mencatat OTP, cookie, secret, nomor HP mentah, atau payload sensitif.
- Connection string, OTP HMAC key, rate-limit HMAC key, dan Data Protection key dikelola di luar Git.
- Simulasi mengharuskan Development, opt-in, HTTPS loopback langsung, remote IP loopback, serta Host allowlist. Tidak ada forwarded headers/tunnel/LAN binding.

Detail requirement per-ID, DFD, STRIDE, dan threat residual ada di [security/02-SECURITY-REQUIREMENTS.md](security/02-SECURITY-REQUIREMENTS.md) dan [security/03-THREAT-MODEL.md](security/03-THREAT-MODEL.md).

## 7. UI/UX dan aksesibilitas

Prototype terbaru menjadi **baseline visual**, bukan sumber fitur atau aturan bisnis. Implementasi memakai pola MVC/Razor server-rendered, bukan menyalin state JavaScript prototype. [docs/04-UIUX.md](docs/04-UIUX.md) memuat detail layar dan spesifikasi token.

### Prinsip visual

| Elemen | Baseline |
|---|---|
| Header/navigasi | Header gelap dan navigasi role-specific |
| Canvas/surface | Teal/cyan muda untuk tema terang; navy gelap untuk tema gelap |
| Aksen | Magenta dengan teks tinta gelap agar kontras terbaca |
| Komponen | Kartu rounded, badge status, KPI, form control besar, tabel responsif |
| Login | Panel pengenalan dan panel form |
| OTP | Kode, expiry, pesan aman, serta form kirim ulang |

Warna utama: light canvas `#DFF1F7`, dark canvas `#06222E`, surface putih/navy, accent `#FF2E7E`; gunakan teks gelap di atas magenta. Font eksternal/CDN tidak digunakan. Kontrol memiliki target tinggi minimum 44px.

### Aksesibilitas dan perlindungan UI

- Target viewport 360px, 768px, dan desktop; halaman tidak boleh overflow horizontal.
- Semua input memiliki label, error dapat dipahami, keyboard focus terlihat, dan status tidak diwakili warna saja.
- Target kontras WCAG AA: 4.5:1 untuk teks normal dan 3:1 untuk batas/focus kontrol.
- Output user tetap di-encode oleh Razor. Tidak menyalin inline event handler atau operasi DOM dinamis prototype.
- OTP tidak boleh dimasukkan ke screenshot, browser storage, URL, atau bukti pengujian.

Export prototype pernah memuat parameter autentikasi sementara dan script inline. Jangan membagikan/commit ulang export sebelum dibersihkan dan ditinjau. Nilai parameternya tidak dimuat dalam dokumentasi ini.

## 8. Kontrak HTTP

Semua request mutasi menggunakan POST form same-origin dengan antiforgery. Validasi dilakukan server-side; endpoint tidak menerima status/role/ownership yang dikendalikan client.

### Autentikasi

| Method dan route | Fungsi |
|---|---|
| `GET /auth/login` | Halaman login; tidak tersedia ketika simulasi off |
| `POST /auth/otp/request` | Memulai challenge OTP |
| `POST /auth/otp/resend` | Menerbitkan challenge/OTP baru untuk browser yang sama |
| `POST /auth/otp/verify` | Memverifikasi challenge dan membuat session |
| `POST /auth/logout` | Mencabut session dan membersihkan cookie |

### Dealer

| Method dan route | Fungsi |
|---|---|
| `GET /dashboard` | Dashboard sesuai role dan scope |
| `GET /dealer/catalog` | Katalog produk aktif; query/pagination dibatasi |
| `GET /dealer/orders/new` | Form pesanan dan request ID |
| `POST /dealer/orders` | Buat pesanan: request ID dan daftar product/qty |
| `GET /dealer/orders` | Daftar pesanan dealer sendiri dengan filter/pagination |
| `GET /dealer/orders/{id:long}` | Detail, history, dan tracking milik dealer sendiri |

### Admin Penjualan

| Method dan route | Fungsi |
|---|---|
| `GET /sales/inbox` | Pesanan `SUBMITTED` untuk ditinjau |
| `GET /sales/orders` | Daftar/filter pesanan dalam scope penjualan |
| `GET /sales/orders/{id:long}` | Detail pesanan |
| `POST /sales/orders/{id:long}/process` | `SUBMITTED` menjadi `PROCESSING` |
| `POST /sales/orders/{id:long}/handoff` | `PROCESSING` menjadi `READY_FOR_FULFILLMENT` |
| `POST /sales/orders/{id:long}/reject` | Tolak pesanan dengan alasan |

### Gudang

| Method dan route | Fungsi |
|---|---|
| `GET /warehouse/queue` | Antrean `READY_FOR_FULFILLMENT`/`PACKING` |
| `GET /warehouse/shipments` | Daftar shipment `SHIPPED`/`DELIVERED` |
| `GET /warehouse/orders/{id:long}` | Detail pesanan dalam scope gudang |
| `POST /warehouse/orders/{id:long}/pack` | Mulai packing |
| `POST /warehouse/orders/{id:long}/ship` | Kirim dan simpan tracking simulasi |
| `POST /warehouse/orders/{id:long}/deliver` | Tandai delivered |

Semua mutation membawa antiforgery dan concurrency token bila berlaku. Semantik umum: 400 input/antiforgery invalid, 403 role salah, 404 objek hilang/di luar scope, 409 state atau concurrency conflict, 429 throttle + `Retry-After`, dan 500 generik dengan correlation ID. Rincian field dan batas input ada di [docs/05-HTTP-CONTRACT.md](docs/05-HTTP-CONTRACT.md).

## 9. Menjalankan aplikasi lokal

### Prasyarat

- .NET SDK 10.
- SQL Server LocalDB (`(localdb)\MSSQLLocalDB`) untuk konfigurasi demo Windows.
- Sertifikat HTTPS development yang dipercaya browser.

### Start

Dari root repository:

```powershell
dotnet --info
dotnet dev-certs https --trust
dotnet run --project src\DealerTrack.Web
```

Profil `https-local` menjalankan aplikasi pada `https://localhost:7243`, mengaktifkan simulasi hanya di Development, dan membatasi koneksi ke loopback/Host allowlist. Buka `https://localhost:7243/auth/login`, lalu gunakan nomor fiktif dari [daftar akun demo](docs/06-DEMO-ACCOUNTS.md).

Pada mode Development, `Database:AutoInitialize=true` dapat membuat LocalDB latihan dan menerapkan script `001`–`004`. Jika HMAC key belum dikonfigurasi, Development key store membuat dua key acak berbeda di luar repository. File key tidak dicetak ke log dan tidak boleh dicopy ke repo.

### Mode non-Development

- Simulasi OTP harus off; jika simulasi aktif, startup ditolak.
- `Database:AutoInitialize` harus false; script tidak dijalankan otomatis.
- DB owner menjalankan script secara manual pada database latihan terpisah.
- Connection string dan key disediakan melalui secret manager/user-secrets/environment, bukan source control.
- Runtime principal harus least-privilege dan bukan `sa`/`db_owner`.

Instruksi DB, user-secrets, backup/rollback, dan batas operasional Docker ada di [docs/08-DEPLOYMENT-GIT.md](docs/08-DEPLOYMENT-GIT.md) serta [database/README.md](database/README.md).

## 10. Menjalankan demo dengan Docker Compose

Compose ditujukan **khusus untuk demo lokal** dengan data disposable. Docker Desktop untuk Windows perlu mendukung dan mengaktifkan host networking (panduan menyebut Docker Desktop 4.34+). Web memakai host networking agar HTTPS loopback tetap langsung; SQL port dipublish ke loopback host saja. Simulasi OTP aktif hanya untuk Development. Jangan menghubungkan container ke DB perusahaan atau data nyata.

### Menjalankan seluruh stack

Jalankan dari root repository, termasuk root repository yang diakses melalui mount WSL2:

```bash
docker compose up -d
```

Compose membangun image yang belum tersedia. Restore .NET memakai cache paket BuildKit dan mengulang percobaan unduh NuGet sampai 10 kali untuk gangguan jaringan sementara; bila NuGet tetap timeout, periksa koneksi/DNS/proxy Docker ke `api.nuget.org`, lalu jalankan ulang `docker compose up -d`. Compose lalu membuat password SQL Server dan sertifikat localhost dalam named volume, menunggu SQL Server sehat, menjalankan script schema/constraint/seed/verifikasi pada database container demo, lalu memulai web. Tidak diperlukan file `.env` atau script PowerShell yang dijalankan manual. SQL bootstrap hanya menunjuk service SQL Server internal Compose dan tidak menggunakan server database eksternal.

Jika stack gagal pada `database-init` dengan SQL Server `Msg 1934`/`QUOTED_IDENTIFIER`, pastikan checkout yang digunakan Compose memiliki opsi SET pada awal `database/002_constraints_indexes.sql` dan `database/003_seed_demo.sql`. Setiap file diproses dengan koneksi `sqlcmd` terpisah, jadi pengaturan sesi dari 002 tidak terbawa ke seed 003. Jalankan `docker compose up -d --force-recreate database-init web` dan periksa `docker compose logs --tail=100 database-init`. Script init idempoten; jangan hapus volume database hanya untuk mengulang tahap ini.

Setelah stack siap, buka:

```text
https://localhost:7243/auth/login
```

Sertifikat self-signed dibuat untuk HTTPS lokal. Browser di Windows dapat memperingatkan sertifikat belum dipercaya; jangan matikan HTTPS. Untuk log dan stop:

```powershell
docker compose logs -f web
docker compose down
```

`docker compose down` mempertahankan database dan key volume; `docker compose down -v` menghapus seluruh data/secret demo. Runtime masih perlu diverifikasi pada laptop target, khususnya host networking dan forwarding localhost WSL2. Detail ada di [docs/08-DEPLOYMENT-GIT.md](docs/08-DEPLOYMENT-GIT.md).

## 11. Validasi dan hasil pengujian

Hasil berikut adalah status aktual yang tercatat dalam [PROGRESS.md](PROGRESS.md), bukan klaim bahwa release gate lengkap:

| Pemeriksaan | Hasil |
|---|---|
| Build solution | PASS; `dotnet build DealerTrack.slnx --nologo -v q`, 0 warning/0 error pada validasi build tercatat |
| Unit tests | 99 PASS |
| Integration tests | 32 PASS, 1 SKIP, total 33; dijalankan dengan WebApplicationFactory/InMemory |
| SQL Server disposable integration test | SKIP/NOT RUN karena `DEALERTRACK_TEST_CONNECTION` tidak tersedia |
| OTP resend | Unit + TestServer mencakup tombol, antiforgery, binding browser, challenge lama ditolak, challenge baru berhasil diverifikasi, dan throttle service |
| Local Development runtime | Satu smoke happy path login OTP ke dashboard PASS; raw OTP tidak ditemukan di server log |
| UI | Login diperiksa pada viewport 360px dan tema terang/gelap; pengecekan visual manual seluruh halaman/UAT belum lengkap |
| `git diff --check` | PASS pada validasi terakhir |
| SCA NuGet | Tidak ada paket rentan terdeteksi pada feed saat scan yang tercatat |
| Docker Compose | Config dan build web image PASS; SQL Server target healthy; runtime mencapai seed tetapi `database-init` gagal `Msg 1934` pada INSERT; script 002/003 diperbaiki, target retest/akses web masih pending |

Perintah test solution:

```powershell
dotnet test DealerTrack.slnx --no-restore --nologo -v q
```

Perintah saja bukan bukti SQL integration; test yang dilewati tetap berstatus belum dijalankan. Bukti tersanitasi dan timestamp rinci berada di folder `evidence/` dan [PROGRESS.md](PROGRESS.md).

## 12. Batasan, risiko, dan status release

**Status release tetap HOLD.** Build dan automated tests yang lulus tidak menggantikan gate berikut:

- SQL Server integration pada database disposable, termasuk concurrency, rollback, dan least privilege belum dijalankan.
- Semgrep/CodeQL/Gitleaks atau scanner yang disetujui belum tersedia untuk initial scan, triage, remediasi, dan rescan.
- UAT manusia dan sign-off bisnis belum ada.
- Manual browser/security checks untuk cookie, headers, XSS, serta browser negatif belum lengkap.
- Backup/restore belum diuji.
- Host networking, localhost forwarding WSL2, trust sertifikat self-signed, dan keberhasilan database-init setelah patch pada laptop target belum diuji.
- Git submission/ZIP final dan review manusia belum menjadi bukti release.

Tidak ada klaim temuan SAST karena SAST belum dijalankan. Status gate, residual risk, owner, dan syarat keputusan ada di [security/07-RELEASE-GATE.md](security/07-RELEASE-GATE.md). Keputusan GO hanya boleh dibuat reviewer manusia setelah bukti wajib dipenuhi; dokumen ini tidak memberi otorisasi deploy ke produksi.

## 13. Troubleshooting operasional

| Gejala | Periksa |
|---|---|
| Login simulasi tidak tersedia | Pastikan hanya untuk demo lokal; gunakan profil Development `https-local` dengan opt-in sesuai panduan. Jangan menyalakan simulasi di non-Development. |
| HTTPS/certificate warning | Periksa `dotnet dev-certs https --check --trust`; gunakan URL `https://localhost:7243`, bukan IP LAN/tunnel. |
| OTP request/resend mendapat 429 | Tunggu durasi `Retry-After`. Resend tunduk pada cooldown/rate limit; jangan membuat challenge baru berulang untuk melewati limit. |
| Challenge OTP ditolak | Pastikan kode belum expired, challenge belum direvoke/dipakai, dan request berasal dari browser yang sama yang memiliki binding cookie. |
| Database belum ada pada mode non-Development | Ini perilaku yang disengaja. DB owner harus membuat DB latihan dan menjalankan script `001`–`004` secara manual. |
| Docker web tidak dapat bind/connect | Pastikan Compose dijalankan dari root repository, host networking/localhost forwarding aktif, port 7243 tidak dipakai, dan akses tetap loopback. Browser dapat memperingatkan sertifikat self-signed; HTTPS tetap aktif. |
| SQL integration test dilewati | Siapkan DB disposable yang disetujui, atur `DEALERTRACK_TEST_CONNECTION` secara lokal, lalu jalankan test SQL; jangan arahkan test ke DB pengguna/bersama. |

Jangan menyalin secret, OTP, cookie, dump database, atau data pengguna ke log/chat/evidence saat troubleshooting.

## 14. Peta dokumentasi dan source

### Dokumen proyek

- [PRD dan acceptance](PRD.md)
- [Backlog](TASKS.md)
- [Progress dan hasil aktual](PROGRESS.md)
- [Architecture](docs/01-ARCHITECTURE.md)
- [Database design](docs/02-DATABASE.md)
- [Business flow dan authorization](docs/03-BUSINESS-FLOW.md)
- [UI/UX baseline](docs/04-UIUX.md)
- [HTTP contract](docs/05-HTTP-CONTRACT.md)
- [Demo accounts](docs/06-DEMO-ACCOUNTS.md)
- [Deployment lokal dan Docker](docs/08-DEPLOYMENT-GIT.md)

### Security dan evidence

- [Security requirements](security/02-SECURITY-REQUIREMENTS.md)
- [Threat model](security/03-THREAT-MODEL.md)
- [Security test plan](security/04-SECURITY-TEST-PLAN.md)
- [UAT](security/05-UAT.md)
- [Release gate](security/07-RELEASE-GATE.md)
- [Traceability](security/08-TRACEABILITY.md)
- [`evidence/`](evidence)

### Source dan scripts

- [`src/`](src) — implementasi Domain/Application/Infrastructure/Web
- [`tests/`](tests) — unit dan integration tests
- [`database/`](database) — SQL scripts dan panduan DB
- [`scripts/docker/`](scripts/docker) — entrypoint internal bootstrap, database initialization, dan web container; dipanggil oleh Compose

## Glosarium

| Istilah | Arti |
|---|---|
| Challenge | Record OTP sekali pakai yang terikat pada browser peminta |
| Binding cookie | Cookie acak yang membuktikan request OTP/resend berasal dari browser yang sama |
| Dealer scope | Pembatasan akses data berdasarkan DealerId dari identitas server |
| Idempotency | Mekanisme agar retry request create tidak menggandakan pesanan |
| RowVersion/concurrency token | Token untuk menolak perubahan berdasarkan state data yang sudah kedaluwarsa |
| InMemory integration test | Pengujian HTTP dalam test host tanpa membuktikan perilaku SQL Server |
| Release HOLD | Gate wajib atau sign-off manusia belum lengkap; bukan keputusan rilis |
