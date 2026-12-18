# Prompt awal (salin seluruh isi ke AI Coding Agent)

Bertindak sebagai senior .NET developer dan security engineer. Implementasikan aplikasi DealerTrack untuk Tugas Kelompok 2 Secure SDLC & Secure Coding pada workspace ini.

Baca AGENTS.md, PRD.md, TASKS.md, PROGRESS.md terlebih dahulu. Baca dokumen modul yang sedang dikerjakan dan mockup.html saat mengerjakan UI. Periksa instruksi/skill lokal yang benar-benar tersedia. Jangan membaca data di luar kebutuhan project.

Periksa workspace, git status, dotnet SDK dan tools yang tersedia. Jika workspace kosong, buat solution ASP.NET Core 10 MVC modular sesuai arsitektur. Jika sudah ada source, pertahankan dan lanjutkan. Implementasikan backlog berurutan dan jangan berhenti hanya pada rencana. Kerjakan OTP, RBAC + ownership, katalog, order, admin sales, gudang, tracking, audit, dashboard dan UI responsive.

Gunakan SQL Server dan schema terpisah. Buat script DB versi berurutan, seed 6 akun fiktif dan script verifikasi. Saya akan menjalankan script DB secara manual. Jangan menjalankan migration, seed atau DDL otomatis terhadap database saya. Jangan meminta password atau API key di chat; gunakan user-secrets lokal. Jika DB belum siap, lanjutkan unit test dan bagian yang independen, kemudian laporkan langkah manual yang tepat.

Patuhi security requirement dan baseline local/loopback. OTP simulasi hanya local Development opt-in, jangan menyediakan bypass auth. Pastikan data user lain tidak dapat diakses lewat perubahan ID atau endpoint langsung. Terapkan state machine, transaksi, concurrency, CSRF dan audit. Gunakan mockup.html sebagai referensi gaya, bukan kode autentikasi.

Jalankan build/test, scan SAST awal, triage, perbaiki temuan valid, rescan jika tools tersedia dan diizinkan. Simpan evidence yang telah disanitasi. Jika scan/test tidak bisa dilakukan, tandai BLOCKED/NOT RUN, bukan PASS. Isi UAT, traceability, PROGRESS.md dan release summary berdasarkan hasil nyata. Jangan commit secret atau push remote tanpa persetujuan.

Kerjakan langsung, prioritaskan security dan main flow. Hemat konteks: baca file terkait, gunakan diff minimal, hindari output log panjang. Pada akhir sesi berikan daftar task selesai, hasil build/test aktual, blocker, perintah manual DB, dan next step. Jangan membuat klaim aplikasi selesai jika acceptance belum terpenuhi.
