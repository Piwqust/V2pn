---
title: "Baris perintah dan AI"
description: "Cara mengendalikan V2pn dari terminal dengan v2pnctl dan dari asisten AI (Claude Code, Claude Desktop, Cursor) lewat MCP: apa yang bisa dilakukan, apa yang menjaganya aman, dan cara menyalakannya."
order: 6.5
---

`v2pnctl` hadir bersama V2pn. Dengannya Anda mengganti server, mode, dan rute dari baris perintah, skrip, atau asisten AI. Jika V2pn tidak berjalan, ia menjalankan V2pn di baki lebih dulu.

## Menyalakan

Mati sampai Anda menyalakannya: Pengaturan, Umum, “Kontrol dari baris perintah dan AI”. Pilih “Hanya baca” (asisten melihat status) atau “Kontrol” (ia juga menghubungkan, memutus, dan mengganti server, mode, dan rute).

Ia hanya berbicara dengan program milik pengguna Windows Anda sendiri, lewat saluran lokal, tidak pernah lewat jaringan. Ia tidak pernah menampilkan tautan langganan, alamat server, atau kunci. V2pn menampilkan setiap perubahan yang dibuatnya dengan catatan singkat di jendela.

## Perintah

```powershell
v2pnctl status
v2pnctl servers
v2pnctl use Frankfurt
v2pnctl use --fastest --country DE
v2pnctl connect
v2pnctl route all
v2pnctl --help
```

`status`, `servers`, `subs`, `use`, `connect`, `disconnect`, `mode`, `route`, `check`, `diag`, `open`: masing-masing punya `--json`. Di sistem berbahasa Rusia, `v2pnctl` menjawab dalam bahasa Rusia; `V2PN_LANG=en` memaksa bahasa Inggris, dan `--json` serta server MCP selalu berbahasa Inggris.

## Perubahan yang membatalkan dirinya sendiri

`--confirm-within 60` mengembalikan perubahan jika `v2pnctl confirm` tidak datang dalam semenit: V2pn memulihkan server, mode, rute, atau koneksi sebelumnya. Asisten yang memutus jaringannya sendiri mendapatkannya kembali dengan cara ini. Untuk asisten, ini selalu menyala. Pembatalan juga terjadi saat inti tidak bisa mulai dengan pilihan baru. Selama perubahan menunggu konfirmasi, V2pn tidak berpindah server sendiri.

Perubahan yang membuat inti tidak mulai dijawab dengan galat `core_failed` (kode keluar 1) beserta alasan bernama di `failureReason`, bukan “Switched”. Mode VPN tidak pernah memulai ulang V2pn sebagai administrator tanpa bertanya di layar.

Selama [kill switch](/id/docs/protection/) menyala, memutus hanya bisa dengan `v2pnctl disconnect --confirm` (`confirm: true` lewat MCP); tanpa itu perintah mengembalikan kode keluar 2 beserta penjelasan.

## Asisten AI: MCP

`v2pnctl mcp` adalah server MCP untuk Claude Code, Claude Desktop, Cursor, dan sejenisnya. Asisten melihat status dan server dan bisa mengganti server, mode, dan rute:

```powershell
claude mcp add v2pn -- v2pnctl mcp
```

Argumen peluncuran inti, kredensial proksi, token, dan ID dibersihkan dari diagnostik dan log.

## Catatan

- `v2pnctl` berfungsi di terminal baru mana pun: penginstal Windows menaruh folder V2pn di PATH (lihat [Pemasangan](/id/docs/install/)).
- Di Mac ia ada, tetapi diuji lebih sedikit daripada di Windows.
