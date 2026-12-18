# Database Setup | DealerTrack

## Development demo (otomatis, khusus Development)

Untuk demo lokal di environment `Development`, `appsettings.Development.json` sudah memakai LocalDB `DealerTrack_Training` dan `Database:AutoInitialize=true`. Saat aplikasi start, `DatabaseInitializer` (Infrastructure) akan:
1. Membuat database dari connection string jika belum ada (`CREATE DATABASE` dengan `QUOTENAME` dan parameter nama database).
2. Menjalankan script `database/001_schema.sql`, `002_constraints_indexes.sql`, `003_seed_demo.sql`, `004_verify.sql` yang di-embed ke assembly build (satu sumber kebenaran tetap file `database/*.sql`).
3. Fail fast jika ada error; script bersifat idempoten sehingga aman dijalankan ulang saat restart.

Policy `DatabaseInitializationPolicy` menolak `Database:AutoInitialize=true` di luar Development (fail closed saat startup). Automated tests memaksa `Database:AutoInitialize=false`; integration test SQL tetap memakai DB disposable terpisah.

## Non-Development / DB latihan terpisah (manual oleh DB owner)

Untuk environment selain Development, script di folder ini **tidak dijalankan otomatis** oleh aplikasi. Database owner menjalankannya secara manual pada instance SQL Server latihan (mis. LocalDB) dan database terpisah dari data perusahaan.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -Q "CREATE DATABASE DealerTrack_Training;"
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\001_schema.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\002_constraints_indexes.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\003_seed_demo.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d DealerTrack_Training -f 65001 -b -i database\004_verify.sql
```

- `001` membuat schema (`auth`, `catalog`, `sales`, `logistics`, `audit`), `dbo.SchemaVersions`, tabel, PK, dan default.
- `002` menambah unique index, index sekunder, check constraint, dan foreign key `NO ACTION` (tanpa cascade delete).
- `003` mengisi seed fiktif secara idempoten berdasarkan kode unik (`DLR-A`, `DLR-B`, 6 nomor `+12025550101`-`+12025550106`, `SIM-P01`-`SIM-P06`); tidak menimpa perubahan transaksi yang sudah ada.
- `004` hanya membaca; gagal dengan `THROW` dan daftar mismatch jika tabel/constraint/seed tidak sesuai.
- `900_rollback.sql` adalah cleanup manual **destruktif** khusus database latihan; default `@confirm = 0` dan menolak nama DB tanpa kata `Training`. Jangan jalankan tanpa review owner.

Semua script memakai `SET XACT_ABORT ON`, transaksi, `TRY/CATCH`, dan aman dijalankan ulang (idempoten) tanpa `DROP` diam-diam.

## Prinsip runtime (least privilege)

Buat principal runtime terpisah untuk aplikasi, bukan `db_owner` dan tanpa hak DDL:

```sql
CREATE USER [DealerTrack_App] FOR LOGIN [DealerTrack_App];
GRANT SELECT ON SCHEMA::auth TO [DealerTrack_App];
GRANT SELECT ON auth.Users TO [DealerTrack_App]; -- runtime hanya membaca identitas/role; perubahan user oleh owner
GRANT SELECT, INSERT, UPDATE ON auth.Sessions TO [DealerTrack_App];
GRANT SELECT, INSERT, UPDATE ON auth.OtpChallenges TO [DealerTrack_App];
GRANT SELECT, INSERT ON auth.RateLimitEvents TO [DealerTrack_App];
GRANT SELECT ON auth.Dealers TO [DealerTrack_App];
GRANT SELECT ON catalog.Products TO [DealerTrack_App];
GRANT SELECT, INSERT, UPDATE ON sales.Orders TO [DealerTrack_App];
GRANT SELECT, INSERT ON sales.OrderItems TO [DealerTrack_App];
GRANT SELECT, INSERT ON sales.OrderHistory TO [DealerTrack_App];
GRANT SELECT, INSERT, UPDATE ON logistics.Shipments TO [DealerTrack_App];
GRANT SELECT, INSERT ON audit.Events TO [DealerTrack_App];
```

Catatan least privilege:
- Aplikasi tidak perlu `DELETE` atau `UPDATE` pada `audit.Events` maupun `sales.OrderHistory` (append-only; tidak ada grant update/delete).
- `sp_getapplock` adalah prosedur sistem; pastikan principal runtime dapat mengeksekusinya (biasanya via `public`). Verifikasi manual pada instance latihan; jika belum, owner dapat memberi `GRANT EXECUTE ON master::sys.sp_getapplock` seperlunya.
- Cleanup retensi (OTP/rate event/session kedaluwarsa) **belum diotomatiskan** dan tidak dijalankan runtime aplikasi; DB owner perlu membuat/menjalankan prosedur maintenance terpisah dengan principal maintenance sesuai kebijakan retensi `docs/02-DATABASE.md` (bukan runtime principal; jangan memberi DELETE ke runtime).
- Jangan berikan `db_owner`, `ALTER`, atau `CREATE` ke principal runtime. Jangan memakai connection string ini di test atau DB bersama.

## Koneksi aplikasi

- **Development demo:** `appsettings.Development.json` berisi connection LocalDB tanpa credential (`Server=(localdb)\MSSQLLocalDB;Database=DealerTrack_Training;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=True`) dan `Database:AutoInitialize=true`. Ini hanya untuk latihan lokal dan ditolak di non-Development.
- **Non-Development / override lokal:** connection string dan HMAC key tidak disimpan di repo. Atur lewat `dotnet user-secrets` pada project `src/DealerTrack.Web`:
  - `ConnectionStrings:DealerTrack`
  - `Security:OtpHmacKey` dan `Security:RateLimitHmacKey` (dua key Base64 berbeda minimal 32 byte)
- **Development auto key:** jika simulasi aktif di Development dan kedua HMAC key belum diatur, `DevelopmentKeyStore` membuat dua key acak berbeda di `%LOCALAPPDATA%\DealerTrack\dev-keys\hmac-keys.json` (di luar repo, tidak dibaca/dicetak ke log). User-secrets/env yang sudah ada tidak ditimpa.
- Test integration SQL hanya berjalan bila `DEALERTRACK_TEST_CONNECTION` (DB test disposable terpisah) disediakan eksplisit; tanpa itu test melaporkan skip/NOT RUN.
