# UI/UX Specification
Gunakan `mockup.html` sebagai referensi visual. Razor views dengan reusable `_Layout`, `_Sidebar`, `_Topbar`, `_StatusBadge`, `_Pagination`, `_ValidationSummary`, `_Timeline`. Jangan mengandalkan tampilan default Bootstrap. UI Indonesia, desain konsisten, ringan dan responsive. Tidak ada third-party CDN, analytics, font remote atau external tracking.

## Design tokens
| Token | Value |
|---|---|
| canvas | #F4F7FB |
| surface | #FFFFFF |
| sidebar | #10243B |
| primary | #176BCE |
| ink | #172B42 |
| muted | #536579 |
| border | #DCE4ED |
| success | #18734C |
| warning | #915800 |
| danger | #B42318 |
| radius | 12px card; 8px input/button |
| font | system-ui, Segoe UI, Arial |
| spacing | 4/8/12/16/24/32px |

## Halaman
| Page | Role | Komponen utama |
|---|---|---|
| Login | anonymous | nomor HP, request OTP, panel simulasi pada respons, challenge form verify, expiry info, resend cooldown; generic error |
| Dashboard dealer | DEALER | cards total/processing/dikirim/selesai milik sendiri; recent orders; CTA Buat Pesanan |
| Katalog Produk | DEALER | search, grid/table SKU/name/unit, qty selector, cart summary |
| Buat Pesanan | DEALER | review item, qty, alamat seed read-only, request ID, submit confirmation |
| Pesanan Saya | DEALER | search nomor, status/date, page size; table responsive |
| Detail/Tracking | DEALER | order no, address, items, status timeline, resi jika shipped |
| Dashboard admin | SALES_ADMIN | incoming, processing, handoff, rejected metrics |
| Pesanan Masuk | SALES_ADMIN | SUBMITTED list, review CTA |
| Kelola Pesanan | SALES_ADMIN | filter all, detail, state-appropriate command buttons, reason modal reject |
| Dashboard gudang | WAREHOUSE | ready/packing/shipped/delivered counts |
| Antrean Fulfillment | WAREHOUSE | ready/packing list, detail, pack/ship action |
| Status Pengiriman | WAREHOUSE | shipped/delivered list, tracking, mark delivered |
| Error 403/404/409/429 | as applicable | pesan aman, retry/reload/back; correlation ID jika perlu |

## UX behavior
Sidebar role-specific, active navigation; mobile drawer with accessible toggle; no horizontal page overflow, tables scroll within card or responsive list. Sticky cart only when usable; action primary one per screen. Empty/loading/error states, form server validation, inline help; disable submit while pending but server idempotency remains mandatory. Status labels Indonesian: Pesanan Masuk, Diproses, Siap Gudang, Dikemas, Dikirim, Selesai, Ditolak. Use text + color, not color alone. Timeline chronological. Focus visible, labels explicit, semantic HTML, keyboard modal focus/escape, accessible contrast (target WCAG AA), no auto animation. All forms POST with antiforgery; no client-only authorization. Mask phone except input required; never screenshot actual OTP. CSP-compatible scripts external/local, no inline event handlers in implemented app. Mockup static inline CSS is illustrative only.
