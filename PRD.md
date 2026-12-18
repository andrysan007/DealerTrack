# PRD | DealerTrack
Versi 1.0 | Baseline scope dan acceptance; status implementasi aktual ada di [PROGRESS.md](./PROGRESS.md) | 18 Desember 2026

## 1. Tujuan dan sumber
Brief `reference/Brief_Kelompok_2.pdf`, halaman 2-4: dealer membuat order produk simulasi, admin memproses, gudang memenuhi dan mengirim, dealer melihat history. Login nomor HP + OTP simulasi, minimum dua akun per role. Dokumen ini menambahkan keputusan desain untuk implementasi; bukan ketentuan tambahan dari instruktur.

## 2. Scope
In scope: login/logout OTP, katalog aktif, order multi-item, dashboard role, daftar/detail/filter/pagination, status processing dan fulfillment, tracking timeline, audit internal, seed fiktif, secure SDLC deliverables. Tidak ada payment, invoice, integrasi ERP/kurir/SMS, inventory stock real-time, self-registration, password/reset, master CRUD, ekspor data, public deployment, multi shipment, partial fulfillment. Katalog dan akun dipelihara via seed/script.

## 3. Role dan user story
| ID | Role | Story | Acceptance |
|---|---|---|---|
| FR-01 | Semua | Login OTP tanpa password dan logout | 6 akun dapat login; OTP valid satu kali; logout revoke session |
| FR-02 | Dealer | Dashboard dan katalog | Ringkasan hanya milik dealer; pencarian katalog aktif; pagination |
| FR-03 | Dealer | Buat order | Pilih >=1 produk, qty integer 1-999, alamat fiktif seed; server hitung total qty; nomor order unik; SUBMITTED dan history atomik |
| FR-04 | Dealer | Pesanan Saya dan tracking | List/detail/history hanya milik DealerId sendiri; tidak bisa update status |
| FR-05 | Admin Penjualan | Pesanan Masuk | Semua order SUBMITTED; filter/search; review detail |
| FR-06 | Admin Penjualan | Kelola Pesanan | SUBMITTED->PROCESSING->READY_FOR_FULFILLMENT; rejection dengan alasan sesuai flow |
| FR-07 | Gudang | Antrean Fulfillment | Hanya order pada tahap gudang; READY_FOR_FULFILLMENT->PACKING |
| FR-08 | Gudang | Status Pengiriman | PACKING->SHIPPED dengan resi simulasi unik; SHIPPED->DELIVERED |
| FR-09 | Semua | Dashboard sesuai role | Angka hanya berasal dari scope otorisasi, link sesuai role |
| FR-10 | Sistem | Audit dan history | Actor, event, waktu UTC, status lama/baru; tidak ada OTP atau secret |
| FR-11 | Sistem | Isolasi simulasi | Panel langsung tampil pada browser peminta di local Development opt-in; di luar latihan login simulasi off |

## 4. Aturan bisnis
- Akun memiliki satu role; dua akun Dealer masing-masing terhubung ke dealer fiktif berbeda. DealerId diambil dari identitas server, bukan request.
- Satu order berisi 1-20 produk unik. Qty per item 1-999; total qty hasil agregasi server. Tidak ada price/payment dalam MVP. Produk harus aktif saat order dibuat. Snapshot kode/nama produk dan alamat saat submit.
- Dealer hanya create dan read milik sendiri; tidak mengedit atau membatalkan order yang sudah submit. Admin mengelola pemrosesan. Gudang hanya melihat order setelah handoff dan melakukan fulfillment.
- Rejection adalah opsi rancangan tambahan: admin dapat menolak SUBMITTED atau PROCESSING dengan alasan 5-300 karakter. REJECTED dan DELIVERED terminal.
- Status transition hanya via command spesifik, tidak via generic edit. Gunakan rowversion dan transaksi; duplicate submit dicegah oleh client request ID unik per dealer.
- Resi simulasi format `SIM-[A-Z0-9]{6,20}`, unik global; wajib saat SHIPPED, immutable setelah itu. Tidak ada link kurir eksternal. Waktu UTC di DB, tampilan WIB.

## 5. Nonfunctional dan acceptance
| ID | Kriteria rancangan |
|---|---|
| NFR-01 | Semua halaman usable pada 360px, 768px, 1440px; keyboard navigation, focus jelas, label form, error dapat dipahami |
| NFR-02 | Pagination 20 default, max 100; filter/sort allowlist; tidak query tanpa batas |
| NFR-03 | Target demo p95 < 2 detik untuk 5 user bersamaan, data 1.000 order fiktif; ukur jika environment siap, bukan klaim SLA |
| NFR-04 | Tidak ada secret dalam source/log; HTTPS lokal; error generik dan correlation ID |
| NFR-05 | Build reproducible, testable, migration manual, rollback demo terdokumentasi |

## 6. Deliverables
Aplikasi MVP, application tier, security requirements, DFD/STRIDE, security test plan + evidence, UAT, initial SAST/triage/fix/rescan, ringkasan rilis/residual risk, presentasi, repo Git, ZIP untuk CyberAcademy. Traceability ada di `security/08-TRACEABILITY.md`. Hasil implementasi dan validasi dicatat di `PROGRESS.md` serta evidence; keputusan kesiapan rilis tetap mengikuti `security/07-RELEASE-GATE.md`.
