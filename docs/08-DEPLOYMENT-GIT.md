# Local Deployment, Git & Submission

## Prasyarat
.NET SDK 10, SQL Server/LocalDB, VS Code/Visual Studio, HTTPS dev certificate. Git dan tool SAST (Semgrep/Gitleaks/CodeQL) belum terpasang/diinisialisasi pada mesin ini; statusnya NOT RUN/BLOCKED. Toolchain terverifikasi: .NET SDK 10.0.404, runtime 10.0.15, `sqlcmd`, LocalDB, `dotnet dev-certs https --check --trust` (trusted dev cert found).

```powershell
dotnet --info
dotnet dev-certs https --trust
dotnet restore DealerTrack.slnx
dotnet build DealerTrack.slnx --no-restore
dotnet test DealerTrack.slnx --no-build
```

## Menjalankan demo Development (auto DB + simulasi OTP)

Cukup jalankan:

```powershell
dotnet run --project src\DealerTrack.Web
```

Perilaku profil `https-local` (`src\DealerTrack.Web\Properties\launchSettings.json`):
- `ASPNETCORE_ENVIRONMENT=Development`, URL `https://localhost:7243` (HTTPS loopback), `Simulation__Enabled=true` (opt-in khusus profil demo; default `appsettings.json` tetap `false` dan non-Development menolak simulasi).
- Connection default di `appsettings.Development.json`: `Server=(localdb)\MSSQLLocalDB;Database=DealerTrack_Training;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=True` (LocalDB tanpa credential, khusus Development).
- `Database:AutoInitialize=true`: saat startup Infrastructure membuat `DealerTrack_Training` jika belum ada dan menerapkan script `database/001`–`004` yang di-embed ke build (idempoten, fail fast). Policy menolak `AutoInitialize=true` di non-Development.
- Bila `Security:OtpHmacKey` dan `Security:RateLimitHmacKey` belum diatur, `DevelopmentKeyStore` membuat dua key acak 32 byte berbeda di `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json` (di luar repo, tidak dicetak ke log). Nilai dari user-secrets/env tidak ditimpa. User-secrets/environment tetap bisa dipakai untuk override.
- Data Protection key disimpan di luar repo (`%LOCALAPPDATA%\DealerTrack\DataProtection-Keys` atau `DataProtection:KeysPath`); jangan commit key tersebut.

Buka `https://localhost:7243/auth/login`, gunakan nomor fiktif `docs/06-DEMO-ACCOUNTS.md`, dan panel OTP hanya tampil di respons browser peminta (berlaku 120 detik). Stop server setelah demo. Untuk menjalankan tanpa profil demo (simulasi off), gunakan `dotnet run --project src\DealerTrack.Web --no-launch-profile` dan set konfigurasi manual.

Batasan lokal: app hanya melayani loopback HTTPS dengan Host allowlist (`localhost`, `127.0.0.1`, `[::1]`). Jangan gunakan tunnel, reverse proxy, atau binding LAN.

## Database manual (non-Development / DB latihan terpisah)

Untuk environment selain Development, aplikasi tidak menjalankan DDL/seed otomatis (`Database:AutoInitialize` harus `false`; nilai `true` ditolak saat boot). Database owner menjalankan script manual pada database latihan terpisah, lalu membuat principal runtime least privilege sesuai `database/README.md`:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -Q "CREATE DATABASE DealerTrack_Training;"
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\001_schema.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\002_constraints_indexes.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\003_seed_demo.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\004_verify.sql
```

`900_rollback.sql` bersifat destruktif dan hanya untuk DB latihan dengan konfirmasi manual. Integration test SQL memakai DB disposable terpisah (`DEALERTRACK_TEST_CONNECTION`) dan belum dijalankan pada sesi ini.

## Konfigurasi rahasia lokal (user-secrets / env)

Untuk konfigurasi eksplisit atau non-Development, connection string dan dua HMAC key tidak disimpan di repo. Buat dua key acak Base64 minimal 32 byte yang berbeda, lalu simpan langsung lewat `user-secrets` tanpa menempelkannya ke chat/README/evidence:

```powershell
dotnet user-secrets set "ConnectionStrings:DealerTrack" "<LOCAL_CONNECTION_STRING_DENGAN_RUNTIME_PRINCIPAL>" --project src\DealerTrack.Web
dotnet user-secrets set "Security:OtpHmacKey" "<BASE64_RANDOM_MIN_32_BYTE_1>" --project src\DealerTrack.Web
dotnet user-secrets set "Security:RateLimitHmacKey" "<BASE64_RANDOM_MIN_32_BYTE_2>" --project src\DealerTrack.Web
dotnet user-secrets set "Simulation:Enabled" "true" --project src\DealerTrack.Web
dotnet user-secrets list --project src\DealerTrack.Web
```

Contoh membuat key acak di PowerShell tanpa menulis secret ke repo:

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
[Convert]::ToBase64String($bytes)
```

Catatan:
- Connection string gunakan enkripsi (`Encrypt=True`). `TrustServerCertificate=True` hanya pengecualian lokal yang disetujui bila sertifikat DB dev belum dipercaya; catat risikonya. Jangan memakai akun `sa` atau `db_owner` untuk runtime non-Development.
- `Simulation:Enabled=false` adalah default di `appsettings.json`. Profil launch `https-local` menyalakan simulasi hanya pada Development untuk demo lokal. Startup guard menolak boot bila simulasi aktif di non-Development atau HMAC key kosong/tidak valid (Base64 < 32 byte).
- Jangan menyalin `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json` atau Data Protection key ke repo/evidence; hapus file dev key secara manual bila ingin regenerasi.

## Git
Folder ini belum menjadi Git repository (`git rev-parse` gagal); belum ada commit, remote, push, atau ZIP. `.gitignore` sudah mencakup bin/obj/.vs, appsettings lokal, file secrets/key, database dump/backup, log, temp, TRX, dan dev-keys. Sebelum commit nanti: review `git diff --check`, `git status`, dan scan secret; inisialisasi Git hanya oleh tim, verifikasi remote target, jangan mengarang repo URL, dan push hanya oleh anggota berizin setelah review. Simpan commit SHA dan link repo di release summary.

## Backup/rollback
Backup DB latihan sebelum perubahan schema dengan ACL terbatas; verifikasi restore di DB test terpisah. Stop aplikasi, rollback binary/config ke commit terakhir yang kompatibel dan restore database hanya oleh DB owner dengan persetujuan. Jangan drop DB otomatis. Revocation/OTP state tidak dipulihkan menjadi valid: revoke sesi/challenge sebelum reopen; jangan reuse secrets jika terjadi compromise. Catat hasil rollback. Backup/restore test belum dijalankan pada sesi ini.

## Paket pengumpulan
ZIP final berisi dokumentasi, source/link repo, hasil scan tersanitasi, test evidence, UAT, release summary, dan materi presentasi bila siap. Tidak boleh berisi OTP, cookie, token, HMAC key, Data Protection key, connection string asli, data riil, `.git` history, atau DB dump. Cek isi ZIP dan scan secret sebelum upload ke CyberAcademy oleh tim. Starter kit ini bukan submission final.
