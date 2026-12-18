# Database Design | SQL Server
Database usulan `DealerTrack_Training`, terpisah dari DB perusahaan. SQL Server 2019+ sebagai baseline usulan, EF Core 10 provider SQL Server. Agent menghasilkan script lengkap sesuai struktur di arsitektur, bukan mengeksekusi DDL otomatis. Semua datetime UTC datetime2(3); ID bigint identity kecuali challenge dan idempotency uniqueidentifier. PK/FK/index diberi nama eksplisit. Gunakan schema untuk pemisahan logis, bukan menganggap schema sendiri sebagai access control.

## Tables dan constraints
| Schema.Table | Kolom utama | Constraint / index |
|---|---|---|
| auth.Dealers | DealerId PK, Code varchar(20), Name nvarchar(100), Address nvarchar(300), IsActive bit | Unique Code; alamat fiktif |
| auth.Users | UserId PK, Phone varchar(16), DisplayName nvarchar(100), RoleCode varchar(20), DealerId nullable FK, IsActive bit, CreatedUtc | Unique Phone; CHECK role DEALER/SALES_ADMIN/WAREHOUSE; DealerId wajib hanya DEALER; unique filtered DealerId untuk model satu akun per dealer |
| auth.OtpChallenges | ChallengeId uniqueidentifier PK, Phone varchar(16), UserId nullable FK, BindingHash binary(32), CodeMac binary(32), CreatedUtc, ExpiresUtc, ConsumedUtc nullable, RevokedUtc nullable, Attempts smallint | CHECK attempts 0..5, expiry > created; IX Phone+CreatedUtc, IX ExpiresUtc; dummy UserId null |
| auth.RateLimitEvents | EventId PK, EventKind varchar(20), ScopeKind varchar(12), ScopeKey binary(32), OccurredUtc | IX EventKind+ScopeKind+ScopeKey+OccurredUtc; event kinds request/verify; use transaction locks per scope; keyed hash for phone/IP |
| auth.Sessions | SessionKeyHash binary(32) PK, UserId FK, CreatedUtc, LastSeenUtc, AbsoluteExpiresUtc, RevokedUtc nullable | IX UserId, IX AbsoluteExpiresUtc; hash random session key, not bearer plaintext |
| catalog.Products | ProductId PK, ProductCode varchar(30), ProductName nvarchar(120), Unit nvarchar(20), Description nvarchar(500), IsActive bit | Unique ProductCode; IX IsActive+ProductName |
| sales.Orders | OrderId PK, OrderNo varchar(40), DealerId FK, CreatedByUserId FK, ClientRequestId uniqueidentifier, Status varchar(32), ShippingAddress nvarchar(300), TotalQty int, CreatedUtc, UpdatedUtc, RowVersion rowversion | Unique OrderNo; unique DealerId+ClientRequestId; CHECK TotalQty 1..19980; status enum; IX DealerId+CreatedUtc, IX Status+UpdatedUtc |
| sales.OrderItems | OrderItemId PK, OrderId FK, ProductId FK, ProductCodeSnapshot varchar(30), ProductNameSnapshot nvarchar(120), UnitSnapshot nvarchar(20), Qty int | Unique OrderId+ProductId; CHECK Qty 1..999; IX ProductId |
| sales.OrderHistory | HistoryId PK, OrderId FK, FromStatus varchar(32) nullable, ToStatus varchar(32), ChangedByUserId FK, Note nvarchar(300) nullable, ChangedUtc | IX OrderId+HistoryId; append-only; CHECK allowed status and transition pairs (initial NULL->SUBMITTED) |
| logistics.Shipments | ShipmentId PK, OrderId FK, TrackingNo varchar(24), ShippedByUserId FK, ShippedUtc, DeliveredByUserId nullable FK, DeliveredUtc nullable | Unique OrderId and TrackingNo (normalize uppercase; use explicit case semantics); delivery fields both null or both set; CHECK DeliveredUtc >= ShippedUtc |
| audit.Events | AuditId PK, ActorUserId nullable FK, EventCode varchar(40), ResourceType varchar(40), ResourceId varchar(64) nullable, Outcome varchar(16), CorrelationId varchar(64), CreatedUtc, Detail nvarchar(500) nullable | IX ResourceType+ResourceId+CreatedUtc; IX CreatedUtc; no OTP, token, raw phone, full payload; append-only |

## Relationship
Dealer 1:1 demo User; Dealer 1:N Orders; Order 1:N Items, 1:N History, 1:0..1 Shipment; Product 1:N Items; User 1:N sessions, order/history/audit actor. User/Dealer/Product tidak hard-delete di MVP; gunakan IsActive. FK NO ACTION; tidak cascade delete history. Data creation/update audit actor harus sesuai current identity. Status order adalah source of truth, shipment facts tidak memiliki duplicate status.

## Rules and transactional boundary
- Create order: authorize dealer, validate 1..20 item unik, product active, snapshot server, qty sum, unique request id, generate order no (mis. `DT-` + GUID N upper, <=40), insert order+items+history+audit dalam satu transaction. Retry request dengan ID sama dan payload identik mengembalikan order lama, payload berbeda 409; bandingkan normalized items dan server snapshot alamat yang relevan tanpa membocorkan data.
- Status change: select scoped record, check role + old status + supplied RowVersion; SQL concurrency failure -> 409 dan reload. Update status, shipment jika perlu, history, audit dalam transaction. Tracking uniqueness DB failure -> field error 409; tidak ada status SHIPPED parsial. History tidak boleh diedit via aplikasi.
- OTP verify dan counters: lock/conditional update atomic; gunakan transaction SQL Server yang memproteksi concurrent verification. Counter scope locks deterministik, fail closed. Cleanup expired challenges/events/session sesuai retention, bukan via GET.
- Rate limit ScopeKey HMAC dengan key terpisah dari OTP key. Simpan hanya metadata minimum. Tidak ada raw OTP. Session key hash SHA256 untuk random >=32 bytes.

## Script delivery & privilege
001 create schemas/tables; 002 FK/check/index; 003 idempotent demo seed by unique business code (tanpa overwrite perubahan transaksi); 004 verify schema/count/constraints. Gunakan SET XACT_ABORT ON, TRY/CATCH dan transaction per script; version table `dbo.SchemaVersions`. Jangan diam-diam drop/recreate. Jika mismatch, abort dan berikan instruksi review. DB owner menjalankan script; runtime principal tidak db_owner, grant SELECT/INSERT/UPDATE sesuai tabel use case; history/audit runtime insert/select seperlunya, no update/delete. Cleanup via maintenance principal; tidak grant DDL. Test principal dan DB test terpisah.

## Retention (usulan)
OTP challenge 24 jam setelah expiry; rate events 24 jam; revoked/expired sessions 7 hari; audit/history selama latihan dan pengumpulan, lalu purge terkontrol oleh owner. Backup lokal terenkripsi/ACL, hapus sesuai kebijakan tim. Jangan upload database dump/keys ke repo atau CyberAcademy.
