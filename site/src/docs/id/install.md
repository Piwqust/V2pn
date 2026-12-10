---
title: "Pemasangan"
description: "Cara memasang V2pn di Windows dan macOS dengan satu perintah atau penginstal, apa yang dilakukan saat muncul peringatan SmartScreen dan Gatekeeper, dan cara menghapusnya."
order: 1
---

V2pn berjalan di Windows 10 dan 11 (x64 dan ARM64) serta macOS 13.6 ke atas (Apple silicon dan Intel). Anda tidak perlu memasang .NET: sudah ada di dalamnya.

## Windows

### Dengan satu perintah

Buka Terminal (<kbd>Win</kbd>+<kbd>X</kbd>, “Terminal”) dan jalankan:

```powershell
irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex
```

Skrip ini mengunduh versi terbaru, mencocokkannya dengan daftar berkas rilis, memasangnya di `%LOCALAPPDATA%\Programs\V2pn`, menambahkan pintasan ke menu Start dan desktop, lalu menjalankan V2pn. Tanpa hak administrator, tanpa jendela SmartScreen. Jika komputer memiliki v2rayN, V2pn langsung mengambil alih server dan pengaturannya.

### Dari berkas

1. Unduh [penginstal untuk Windows](/r/windows-x64) ([untuk ARM64](/r/windows-arm64)).
2. Jalankan. Windows mungkin menampilkan “Windows telah melindungi PC Anda”: V2pn tidak punya tanda tangan pengembang berbayar. Tekan **Info selengkapnya**, lalu **Tetap jalankan**.
3. Penginstal memasang V2pn di `%LOCALAPPDATA%\Programs\V2pn` untuk pengguna Windows Anda, tanpa hak administrator, menambahkannya ke menu Start (dan desktop, kecuali Anda membuang centangnya), dan menawarkan untuk mengambil alih server dari v2rayN.

**Salinan portabel:** [ZIP untuk Windows](/r/windows-x64-zip) ([untuk ARM64](/r/windows-arm64-zip)) adalah aplikasi yang sama. Ekstrak ke folder yang bisa ditulisi (bukan `Program Files`: pengaturan dan server disimpan di samping program) dan jalankan `V2pn.exe`.

## macOS

### Dengan satu perintah

Buka Terminal (Aplikasi, Utilitas, Terminal) dan jalankan:

```bash
curl -fsSL https://github.com/Piwqust/V2pn/releases/latest/download/install.sh | bash
```

Skrip ini memilih versi untuk Mac Anda, mencocokkannya dengan daftar berkas rilis, menaruh V2pn di Aplikasi, dan membukanya, tanpa peringatan pengembang tak dikenal.

### Dari berkas

1. Unduh versinya: [Apple silicon](/r/macos-arm64) (M1 ke atas) atau [Intel](/r/macos-x64). Tidak tahu yang mana? Menu Apple, “Tentang Mac Ini”: “Chip Apple M…” berarti Apple silicon, “Prosesor Intel” berarti Intel.
2. Buka `.dmg` dan seret V2pn ke Aplikasi.
3. Jalankan V2pn. macOS akan berkata tidak dapat memverifikasi pengembangnya. Buka Pengaturan Sistem, Privasi & Keamanan, gulir ke bawah, lalu tekan **Tetap Buka** di samping V2pn. Cukup sekali.

Jika tombol **Tetap Buka** tidak ada, jalankan `xattr -cr /Applications/V2pn.app` di Terminal lalu jalankan V2pn lagi.

### Di Mac

- V2pn punya ikon di bilah menu dan bisa bekerja di sana dengan jendela tertutup: Pengaturan, Umum, “Hide to the tray on close”. <kbd>⌘</kbd>+<kbd>Q</kbd> untuk keluar.
- Mode VPN meminta kata sandi Mac: ia membuat antarmuka jaringan, dan macOS hanya mengizinkan administrator melakukannya.
- Pengaturan dan server disimpan di `~/Library/Application Support/V2pn`.

## Perintah `v2pnctl`

`v2pnctl` hadir bersama V2pn, sehingga Anda bisa mengendalikannya dari terminal dan asisten AI (lihat [Baris perintah dan AI](/id/docs/cli/)). Penginstal untuk Windows menaruh folder V2pn di PATH pengguna Anda tanpa hak administrator, dan penghapusan instalasi mencabutnya. Jika V2pn datang lewat pembaruan, ia menambahkan foldernya ke PATH sekali, saat dijalankan berikutnya; jika Anda mencabutnya, V2pn tidak memasangnya lagi. Salinan portabel tidak disentuh.

## Menghapus

- **Windows, dipasang dengan penginstal:** Pengaturan, Aplikasi, Aplikasi terpasang, V2pn. Ia bertanya apakah server dan pengaturan Anda disimpan untuk pemasangan berikutnya.
- **Windows, dipasang dengan perintah atau diekstrak dari ZIP:** keluar dari V2pn lewat ikon baki, lalu hapus folder V2pn (`%LOCALAPPDATA%\Programs\V2pn` atau folder tempat Anda mengekstrak) dan pintasannya. Pengaturan dan server ada di folder yang sama.
- **macOS:** keluar dari V2pn, pindahkan dari Aplikasi ke Sampah, dan hapus `~/Library/Application Support/V2pn`.
