# Pembagian Tim & Review
Sumber brief halaman 4. Fokus tugas mengikuti tabel asli; RACI di bawah adalah usulan koordinasi, bukan penetapan jabatan baru.

| Anggota | Jabatan | Fokus dari brief / deliverable |
|---|---|---|
| Surya Aprihansah | IT Infrastructure & Support Supervisor | Koordinasi operasional, review environment, deployment demo |
| Andry Santoso | IT Developer | Katalog dan pembuatan order |
| Dicky Afriansyah | IT Developer | Pemrosesan order dan role Admin Penjualan |
| Farrel Adyatma Alimin | IT Developer | Fulfillment, status pengiriman, pengujian fungsi |
| Agung Anugrah Pangestu, S.Kom | IS Application Support Specialist | Dokumentasi kebutuhan, keamanan akun OTP simulasi, review test evidence |
| Nanang Fajar Untoro | System Analyst Engineer Assistant Manager | Fasilitasi kebutuhan user, business flow, DFD, konsistensi dokumen |

R=responsible, A=accountable (usulan), C=consulted, I=informed. A bukan release approval otomatis.
| Workstream | Surya | Andry | Dicky | Farrel | Agung | Nanang |
|---|---|---|---|---|---|---|
| Environment/config | A/R | C | C | C | C | I |
| PRD/DFD/flow | C | C | C | C | R | A/R |
| Shared schema/OTP | C | R | R | C | A/C | C |
| Catalog/dealer | I | A/R | C | C | C | C |
| Sales order | I | C | A/R | C | C | C |
| Warehouse | I | C | C | A/R | C | C |
| Security test/SAST | C | R | R | R | A/R | C |
| UAT/release review | A | C | C | R | R | R |

Setiap perubahan auth/ownership perlu review anggota lain. Gunakan PR dengan branch `feature/<task-id>-<name>`; jangan merge jika test relevan gagal. Schema change satu coordinator untuk menghindari konflik migration. Reviewer keputusan rilis final ditetapkan tim/instruktur.
