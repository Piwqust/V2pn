---
title: "Pindah dari program lain"
description: "Cara memindahkan server dan langganan ke V2pn dari v2rayN, Clash Verge, Hiddify, NekoRay, v2RayTun, dan klien lainnya."
order: 6
---

V2pn mencari klien lain saat dijalankan dan di menu ☰, Alat, “Move from another app”. Jika menemukannya, kartu pertama menawarkan pemindahan: program-program sebagai daftar, masing-masing dengan isinya.

## v2rayN

V2pn menyimpan datanya di berkas yang sama dengan v2rayN, jadi pindah cukup dengan satu tombol: server, langganan, rute, dan pengaturan. Pemasangan dengan satu perintah memindahkannya dengan sendirinya.

- v2rayN ditutup dan tidak lagi berjalan bersama sistem. Berkasnya tidak diubah, jadi Anda bisa kembali.
- Apa yang dimiliki V2pn sebelum pemindahan disimpan di `guiTemps\V2pnImportBackup-<tanggal>`.
- Inti yang tidak dimiliki V2pn diambil dari folder v2rayN.
- V2pn tidak bisa menutup v2rayN yang berjalan sebagai administrator: ia meminta Anda keluar dari v2rayN lewat ikon barinya.

## Program lain

| Program | Yang dipindahkan |
| --- | --- |
| Clash Verge (Rev), Clash Nyanpasu, Clash Party, Clash for Windows | langganan dan server dari profil |
| FlClash, FlClashX | langganan dan server |
| NekoRay, NekoBox, Throne | grup berlangganan, dan server |
| Hiddify | langganan dan server |
| v2RayTun | langganan dan server |
| Karing | langganan |
| GUI.for.Clash, GUI.for.SingBox | langganan |
| Happ | tidak ada: datanya terenkripsi, salin tautannya di dalam Happ |

V2pn hanya membaca berkas program lain dan tidak menyentuh program yang sedang berjalan. Server atau langganan yang sudah ada di V2pn tidak ditambahkan dua kali.
