---
title: "Pertanyaan"
description: "Pertanyaan umum tentang V2pn: harga, di mana mendapatkan server, ponsel, peringatan Windows, bahasa, mengendalikan dari terminal, dan apa bedanya V2pn dengan v2rayN."
order: 9
---

## Berapa harga V2pn?

Gratis. Kodenya terbuka di bawah lisensi GPL-3.0 di [GitHub](https://github.com/Piwqust/V2pn). Anda hanya membayar penyedia Anda, untuk langganan.

## Di mana mendapatkan server?

Dari penyedia VPN: V2pn tidak menjual atau membagikan server. Tautan langganan atau tautan server seperti `vless://…` bisa dipakai.

## Apakah ada V2pn untuk ponsel?

Tidak. V2pn berjalan di Windows 10 dan 11 (x64 dan ARM) serta macOS 13.6 ke atas (Apple silicon dan Intel).

## Mengapa Windows memberi peringatan saat dijalankan?

V2pn tidak punya tanda tangan pengembang berbayar. Tekan “Info selengkapnya”, lalu “Tetap jalankan”. [Pemasangan dengan satu perintah](/id/docs/install/) tidak memunculkan jendela itu.

## Jendela V2pn berbahasa apa?

Inggris atau Rusia dipilih pada langkah pertama; tanpa pilihan, jendela berbahasa Inggris. Tujuh bahasa lain (简体中文, 繁體中文, فارسی, Français, Magyar, Bahasa Indonesia, Azərbaycan dili) dipilih di Tampilan: ikon palet di bilah judul jendela.

## Apa beda V2pn dengan v2rayN?

Di dalamnya tetap v2rayN dengan inti Xray, sing-box, dan mihomo, jadi semua server dan langganannya berfungsi. Yang berbeda adalah yang dilihat orang:

- satu jendela: server, Proksi atau VPN, apa yang melewati VPN, dan Hubungkan;
- “Terhubung” hanya setelah pemeriksaan sungguhan;
- jika server berhenti menjawab, V2pn pindah sendiri ke server yang berfungsi di negara yang sama dan memberi tahu Anda;
- proksi sistem dicabut saat keluar dan setelah mogok;
- port yang sibuk disebut namanya, tidak diam-diam direbut;
- pembaruan bertanda tangan dan dikembalikan bila gagal;
- [kill switch dan lewati pemblokiran](/id/docs/protection/), keduanya mati secara bawaan;
- [kendali dari terminal dan asisten AI](/id/docs/cli/);
- tab penyedia, jika Anda datang dari penyedia.

Semua yang bisa dilakukan v2rayN (aturan, DNS, inti, konfigurasi buatan sendiri) tetap ada di balik “More settings”.

## Bisakah V2pn dikendalikan dari terminal?

Bisa: `v2pnctl status`, `v2pnctl use Frankfurt`, `v2pnctl route all`, dan `v2pnctl mcp` menyambungkan V2pn ke Claude Code, Claude Desktop, dan Cursor. Mati sampai Anda menyalakannya di Pengaturan. Selengkapnya: [Baris perintah dan AI](/id/docs/cli/).

## Apakah V2pn melihat situs yang saya buka?

Tidak. V2pn berjalan di komputer Anda dan tidak mengirim ke mana pun situs apa yang Anda buka. Statistik server, jika dinyalakan, tetap pada Anda. Laporan kegagalan pembaruan mati sampai Anda menyalakannya, dan isinya tidak memuat apa pun tentang Anda.

## Saya menemukan bug. Ke mana menulis?

[Di Issues GitHub](https://github.com/Piwqust/V2pn/issues/new/choose). Lampirkan laporan dari Bantuan, “Copy diagnostics…”: isinya tidak memuat tautan, alamat, atau kunci. Kerentanan: ikuti [SECURITY.md](https://github.com/Piwqust/V2pn/blob/v2pn/SECURITY.md).
