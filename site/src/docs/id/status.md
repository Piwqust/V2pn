---
title: "Status dan pemeriksaan"
description: "Kapan V2pn menulis “Proxy connected” atau “VPN connected”, cara kerja pemeriksaan koneksi, bagaimana ia pindah sendiri ke server yang berfungsi, dan apa yang dilakukannya setelah tidur, perubahan jaringan, dan port yang sibuk."
order: 5
---

## “Terhubung” hanya setelah pemeriksaan

Menekan Hubungkan saja tidak cukup. V2pn menguji server yang dipilih lewat inti yang berjalan dan baru mengubah status setelah ia menjawab. Selama belum ada server yang dipilih, statusnya “Tidak terlindungi”, mode apa pun yang tersimpan.

Status menyebutkan persis apa yang berfungsi: “Proxy connected” untuk program yang mendengarkan proksi sistem, “VPN connected” untuk seluruh lalu lintas, “Local proxy on port …” untuk program yang diarahkan ke `127.0.0.1`. Rute ditampilkan terpisah. Jendela utama, jendela mini, dan baki menampilkan hasil yang sama.

V2pn memeriksa ulang koneksi yang berjalan setiap 5 menit, secara diam-diam: tidak ada yang berubah di layar kecuali pemeriksaan gagal. Server yang mati di tengah sesi tidak tetap “terhubung”.

## Server berhenti menjawab

Jika server gagal dalam dua pemeriksaan berturut-turut, V2pn pindah sendiri ke server tercepat yang berfungsi **di negara yang sama** dan menyampaikannya: “Frankfurt stopped answering. V2pn switched to Berlin in the same country.” Ia tidak pernah pindah ke negara lain tanpa bertanya. Dua perpindahan seperti ini berjarak sedikitnya 10 menit, dan sebelum masing-masing V2pn memeriksa koneksi sekali lagi: hanya kegagalan yang terlihat saat itu yang membuat server dilepas, bukan hasil beberapa menit lalu.

Matikan di Pengaturan, Umum, “Switch to a working server by itself”. Setelah itu V2pn hanya menawarkan mencari server lain: dulu di negara yang sama, lalu di negara lain dalam langganan. Ia bertanya sebelum berpindah dan memeriksa koneksi baru sesudahnya.

Saat berpindah sendiri, V2pn tetap berada dalam langganan server itu. Server yang disembunyikan penyedia Anda tidak pernah ditawarkan.

## Bila ada yang tidak beres

- **Inti tidak mulai.** V2pn menyebut alasannya dengan kata-kata inti itu sendiri: kunci REALITY yang rusak, pengaturan server yang tidak terbaca inti, daftar aturan yang hilang, port yang terpakai, hak yang ditolak. Jika masalahnya pada pengaturan server itu sendiri, kartu menawarkan memperbarui langganan, mencoba server lain, atau menyalin diagnostik.
- **Port sibuk.** Jika inti lama milik V2pn sendiri yang menahannya, V2pn menunggu sampai inti itu pergi dan menghentikannya bila perlu. Jika program lain yang menahannya, V2pn menyebut namanya dan tidak menyentuhnya, lalu menawarkan “Change port”. Ia mencoba memulai dua kali lagi dan baru kemudian mematikan diri. Proksi Windows tidak dibiarkan menunjuk ke port yang tertutup.
- **Hak VPN ditolak.** Anda bisa “Ask for rights again” atau “Connect as proxy”.
- **Penyebabnya tidak diketahui.** V2pn menampilkan kata-kata inti dan log, dan tidak menebak.

Jika inti mogok, V2pn memulainya ulang. Jika hanya satu dari dua inti yang berjalan (yang kedua, milik terowongan, tidak mulai atau keluar belakangan), koneksi tidak dianggap berfungsi dan inti dimulai ulang. Setelah lima kegagalan berturut-turut V2pn memutus dan menyebut alasannya. Jika [kill switch](/id/docs/protection/) menyala, internet tetap tertutup.

## Setelah tidur dan perubahan jaringan

Saat komputer bangun atau jaringan berubah, V2pn lebih dulu menunggu jaringan menyala (adaptor dengan alamat dan gateway, hingga 45 detik) dan baru kemudian menilai koneksi. Server yang tadinya berfungsi tidak diganti hanya karena Wi-Fi masih menyambung. Peristiwa jaringan yang datang saat pemeriksaan berlangsung berbagi satu pemeriksaan lanjutan. Server, mode, dan rute tetap. Koneksi yang mati sebelum tidur tetap mati.

## Internet setelah keluar

Proksi sistem hanya menyala selama inti berjalan, dan dicabut saat keluar, saat komputer dimatikan, dan setelah mogok. V2pn tidak menyentuh proksi milik orang lain.

## Diagnostik untuk dukungan

Bantuan, “Copy diagnostics…” menampilkan seluruh laporan sebelum disalin: versi, sistem, mode, rute, status inti, dan pemeriksaan terakhir. Tautan langganan, alamat server, kunci, dan nama tidak ada di dalamnya.

V2pn menulis di lognya bagaimana sebuah proses mulai berlangsung, langkah demi langkah, dan adaptor jaringan mana yang muncul atau hilang saat jaringan berubah (hanya nama, tanpa alamat). Server disebut namanya di log, bukan hanya diberi nomor.
