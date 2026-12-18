# Demo Accounts & Seed Data
Semua data synthetic dan tidak ditujukan untuk komunikasi nyata. Nomor menggunakan pola fiktif +1 202 555 01xx untuk latihan, bukan nomor HP Indonesia aktual; aplikasi tidak pernah mengirim SMS. Jika instruktur menetapkan format nomor lain, ganti seed dan validator bersama, tetap fiktif. OTP selalu dihasilkan dinamis; tidak ada password atau OTP tetap.

| User | Phone canonical | Role | Dealer |
|---|---|---|---|
| Dealer Demo A | +12025550101 | DEALER | DLR-A / Dealer Aurora Simulasi |
| Dealer Demo B | +12025550102 | DEALER | DLR-B / Dealer Bintang Simulasi |
| Sales Demo A | +12025550103 | SALES_ADMIN | NULL |
| Sales Demo B | +12025550104 | SALES_ADMIN | NULL |
| Gudang Demo A | +12025550105 | WAREHOUSE | NULL |
| Gudang Demo B | +12025550106 | WAREHOUSE | NULL |

Alamat fiktif: `Blok Simulasi A-01, Kota Latihan` dan `Blok Simulasi B-02, Kota Latihan`. Seed products:
| Code | Name | Unit | Active |
|---|---|---|---|
| SIM-P01 | Produk Simulasi Alpha | BOX | yes |
| SIM-P02 | Produk Simulasi Beta | PCS | yes |
| SIM-P03 | Produk Simulasi Gamma | PACK | yes |
| SIM-P04 | Produk Simulasi Delta | BOX | yes |
| SIM-P05 | Produk Simulasi Epsilon | PCS | yes |
| SIM-P06 | Produk Simulasi Nonaktif | PCS | no |

Seed base only; create test orders via UI/test fixture for both dealers. Use distinct browser profiles for roles, never share actual OTP. Example shipment identifiers SIM-DEMO001 and SIM-DEMO002; create them via authorized workflow. Demo walkthrough: A create 2 items; B verify cannot see A; Sales A process; Sales B handoff; Warehouse A pack/ship; Warehouse B deliver; A verify history and tracking. Test each demo account separately including logout. Untuk demo lokal Development, jalankan `dotnet run --project src\DealerTrack.Web` lalu buka `https://localhost:7243/auth/login` (DB LocalDB + simulasi OTP Development disiapkan otomatis; lihat `README.md`/`docs/08-DEPLOYMENT-GIT.md`).
