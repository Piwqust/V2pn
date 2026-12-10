---
title: "Kill switch dan lewati pemblokiran"
description: "Cara V2pn menjaga internet tetap tertutup saat koneksi putus, cara membiarkan program keluar hanya lewat V2pn, dan cara melewati pemblokiran jaringan. Keduanya mati secara bawaan."
order: 5.5
---

Kedua fitur ini hadir pada versi 1.4 dan mati secara bawaan: selama mati, V2pn terhubung seperti biasa.

## Kill switch

Pengaturan, “Kill switch”. Jika koneksi putus, internet tetap tertutup sampai V2pn tersambung kembali atau Anda menekan Putuskan. Status menulis “Internet blocked”, dan petunjuknya menjelaskan cara membuka internet lagi.

- **Mode VPN.** Sejak terhubung, Windows hanya membiarkan V2pn, intinya, dan terowongan keluar: tidak ada yang lolos saat terowongan naik atau inti dimulai ulang. DNS di luar terowongan ditutup. Jaringan lokal (printer, halaman router) bisa dibiarkan terbuka. Mode VPN memerlukan hak administrator, dan kill switch memakai hak yang sama.
- **Mode Proksi.** Proksi sistem tetap menunjuk ke V2pn: program yang memakainya tidak mendapat koneksi, bukan koneksi langsung. Program yang tidak mendengarkan proksi sistem hanya bisa ditutup oleh mode VPN.

Blokir dicabut begitu V2pn keluar, bahkan secara tidak wajar, sehingga ia tidak akan meninggalkan komputer tanpa internet.

Selama kill switch mati, koneksi yang tidak bisa dipulihkan membuat V2pn mematikan diri, dan internet berjalan langsung.

Dari baris perintah, saat kill switch menyala, memutus hanya bisa dengan konfirmasi: `v2pnctl disconnect --confirm` ([selengkapnya](/id/docs/cli/)).

## Program hanya lewat V2pn

Hanya Windows. Di halaman yang sama, daftarkan program, satu per baris (`claude.exe`), atau tekan “Add Claude”. Mereka keluar ke internet hanya lewat proksi atau terowongan V2pn dan terputus selebihnya: saat V2pn terputus, tertutup, atau belum dijalankan. Mereka tidak akan melihat alamat asli Anda.

- Program dikenali dari nama berkasnya, sehingga salinan dan versi apa pun dihitung.
- Menyimpan meminta hak administrator ke Windows sekali. Menghapus V2pn mencabut blokirnya.
- Claude Code tidak mendengarkan proksi sistem: dalam mode Proksi ia memerlukan variabel `HTTPS_PROXY` dengan port V2pn. Dalam mode VPN tidak ada yang perlu diatur.

## Lewati pemblokiran

Untuk koneksi yang diputus oleh penyaringan di Rusia. Nyalakan di Pengaturan, “Lewati pemblokiran”.

- **Periksa jaringan** (☰, “Lewati pemblokiran”, atau tombol di bawah “Server tidak merespons”) menyebutkan dalam satu kalimat apa yang diblokir jaringan Anda: seluruh internet, daftar putih (hanya situs Rusia yang terbuka), alamat server, unduhan yang macet setelah ~16 KB pertama, atau koneksinya sendiri. Ia juga memberi tahu bila QUIC (UDP) diputus: server Hysteria2, TUIC, dan WireGuard tidak akan berfungsi di jaringan itu. Dalam mode VPN hanya koneksi yang diperiksa.
- **Cari cara.** V2pn mencoba, satu demi satu dan dengan jeda, membagi jabat tangan TLS dengan server dan menyimpan cara yang berhasil. Cara itu diingat untuk jaringan tempat ia ditemukan: Wi-Fi rumah dan hotspot ponsel masing-masing punya sendiri. Dengan pencarian otomatis, ini terjadi sendiri saat server berhenti menjawab atau unduhan besar macet, tetapi hanya bila pemeriksaan jaringan menunjuk pada koneksi, bukan daftar putih atau jaringan mati.
- **Daftar putih.** “Hubungkan melalui server di Rusia” memilih yang tercepat dari server Anda yang punya pintu masuk di Rusia. “Rangkai melalui server saya di Rusia” menyambungkan server Rusia Anda dengan server yang dipilih menjadi rantai dan menyimpannya sebagai server tersendiri.
- **Pengaturan server ini** menyebutkan apa yang membuat server terpilih mudah dikenali: REALITY di atas TCP polos, nama situs asing besar, port selain 443, tanpa TLS, WireGuard atau Shadowsocks biasa, UDP, ECH.
- **Koneksi hati-hati** (menyala bersama fitur ini): latensi diuji pada selusin server sekaligus dengan jeda lebih panjang, dan inti menambahkan sidik jari TLS peramban jika tautan tidak menetapkannya.
- **Bagi jabat tangan situs yang diakses langsung** (mati): untuk situs yang terbuka tanpa VPN tetapi diperlambat oleh filter.
