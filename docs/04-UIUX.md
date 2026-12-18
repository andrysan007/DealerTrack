# UI/UX Specification

## Baseline visual
Baseline visual terbaru adalah prototype DealerTrack yang dibagikan pada 18 Desember 2026: bagian aplikasi di dalam `docs/Prototipe DealerTrack.html` (konten prototype tersimpan di `docs/Prototipe DealerTrack_files/d4e9ceeb-28a2-489c-9cf8-cd822a0a4184.html`). Gunakan area aplikasi prototype, bukan chrome SharePoint/export di luarnya. `mockup.html` adalah referensi lama dan bukan lagi baseline.

Terapkan bahasa visual prototype pada Razor: header gelap penuh dengan identitas aplikasi, navigasi role-specific, area kerja teal muda, kartu bersudut membulat, KPI ringkas, aksen magenta, form kontrol besar, dan tabel dengan hover halus. Layout login memakai panel pengenalan dan panel form. Implementasi boleh menyesuaikan komponen agar sesuai pola server-rendered MVC; jangan menyalin markup, script, state, atau logika bisnis dari prototype.

Prototype hanya sumber visual, bukan sumber acceptance fitur. PRD dan kontrak aplikasi tetap menentukan role, status, alur, aturan OTP, kepemilikan data, serta fitur. Fitur dan state lokal prototype (misalnya harga/stok, `CONFIRMED`, `CANCELLED`, kurir, atau simulasi transaksi JavaScript) tidak menjadi fitur aplikasi kecuali PRD disetujui dan diperbarui terpisah.

Export SharePoint `docs/Prototipe DealerTrack.html` pernah memuat parameter autentikasi sementara pada URL. Jangan bagikan atau commit export sebelum dibersihkan dan ditinjau. Prototype dan asetnya mengandung script inline serta operasi DOM dinamis; jangan menyalin kode tersebut ke aplikasi. Semua output server tetap memakai Razor encoding, form mutation tetap POST dengan antiforgery, dan authorization selalu server-side.

## Design tokens
Warna pasangan mengikuti light/dark scheme prototype. Teks di atas aksen magenta menggunakan tinta gelap agar kontras teks normal memenuhi WCAG AA; teks putih di atas magenta prototype tidak memenuhi target 4.5:1.

| Token | Light | Dark |
|---|---|---|
| canvas | `#DFF1F7` | `#06222E` |
| surface | `#FFFFFF` | `#0B3142` |
| sidebar / header | `#06222E` | `#041821` |
| ink | `#06222E` | `#E4F4F9` |
| muted | `#3B5C69` | `#9FC4D2` |
| border | `#B9D9E5` | `#1B4C60` |
| soft | `#EEF8FB` | `#0F3A4D` |
| accent | `#FF2E7E` | `#FF2E7E` |
| text on accent | `#06222E` | `#06222E` |
| success | `#146341` | `#74D6A5` |
| warning | `#805000` | `#FFC36E` |
| danger | `#A11D1D` | `#FF9791` |
| font | `Space Grotesk`, `Inter`, system fallback | `Space Grotesk`, `Inter`, system fallback |
| shape | card 14px; controls 10px; pill 999px | same |
| control target | min-height 44px | min-height 44px |
| spacing | 4/8/12/16/24/32px | same |

Gunakan system/local fonts saja. Jangan mengambil font dari Google Fonts atau CDN; `Space Grotesk` dan `Inter` menjadi preferensi bila kelak dibundel secara sah, dengan `system-ui` sebagai fallback. Tidak ada analytics, third-party CDN, atau external tracking. Hormati preferensi warna OS dan tetap dukung override `data-theme="light"` / `data-theme="dark"` bila selector diterapkan.

## Halaman dan komponen
| Halaman | Role | Komponen utama |
|---|---|---|
| Login | anonymous | panel pengenalan, nomor HP, request OTP, panel simulasi hanya pada respons peminta, generic error, daftar akun demo fiktif |
| Verifikasi OTP | anonymous | kode 6 digit, expiry, resend cooldown, generic error |
| Dashboard dealer | DEALER | KPI milik dealer sendiri; recent orders; CTA Buat Pesanan |
| Katalog Produk | DEALER | search, daftar produk aktif, identitas/kode/satuan, pagination |
| Buat Pesanan | DEALER | produk dan qty, alamat seed read-only, request ID, submit |
| Pesanan Saya | DEALER | search/filter/date/pagination; list, detail, history dan tracking milik sendiri |
| Dashboard admin | SALES_ADMIN | KPI scope sales, order terbaru, CTA pesanan masuk |
| Pesanan Masuk | SALES_ADMIN | list SUBMITTED, search, review |
| Kelola Pesanan | SALES_ADMIN | filter, detail, aksi sesuai state; alasan penolakan |
| Dashboard gudang | WAREHOUSE | KPI scope gudang, antrean terbaru |
| Antrean Fulfillment | WAREHOUSE | READY_FOR_FULFILLMENT/PACKING, detail, aksi pack/ship |
| Status Pengiriman | WAREHOUSE | SHIPPED/DELIVERED, tracking simulasi, aksi deliver |
| Error 403/404/409/429 | sesuai kondisi | pesan aman, retry/reload/back, correlation ID jika perlu |

## UX dan accessibility
- Header aplikasi gelap dan navigasi role-specific seperti prototype; status item aktif memakai aksen magenta dengan teks gelap yang kontras.
- Layout responsif untuk 360px, 768px, dan desktop. Jangan ada horizontal overflow halaman; tabel boleh scroll di dalam container. Menu mobile harus dapat dibuka/ditutup dengan keyboard, tombol berlabel, fokus terkelola, dan Escape menutup drawer.
- Gunakan KPI cards, cards, badges/pills, form controls minimal 44px, table headers semantik, empty/loading/error states, validation summary, dan focus ring yang jelas.
- Status memakai teks dan warna, bukan warna saja. Timeline kronologis. Satu aksi primary yang dominan per area.
- Semua input memiliki label; error terkait field dibacakan; fokus terlihat; modal/drawer tidak menjebak fokus tanpa mekanisme keluar.
- Jaga target WCAG AA untuk teks normal (4.5:1) dan non-text control/focus boundary (3:1). Aksen magenta prototype dipakai dengan tinta gelap, bukan teks putih.
- Semua mutation POST dengan antiforgery. Tidak ada client-only authorization. Razor default escaping; tidak memakai `Html.Raw`, inline event handler, atau `innerHTML` untuk data.
- Mask phone di luar field input; jangan screenshot OTP aktual. Jangan simpan OTP di URL, browser storage, atau log.
- Script yang diperlukan aplikasi harus file lokal yang kompatibel CSP. Tidak ada remote font, analytics, tracking, atau auto-animation.
