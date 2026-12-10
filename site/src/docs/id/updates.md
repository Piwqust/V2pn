---
title: "Pembaruan"
description: "Cara V2pn memperbarui diri: rilis bertanda tangan, pemeriksaan setiap enam jam, pemulihan saat gagal, jendela Pembaruan, versi beta, dan pembaruan inti serta daftar situs."
order: 7
---

Setiap enam jam V2pn memeriksa apakah versi baru sudah keluar, mengunduhnya di latar belakang, dan memasangnya pada peluncuran berikutnya atau dengan tombol **Restart and update**. Koneksi yang sedang berjalan tidak terputus oleh pembaruan. Pemasangan otomatis bisa dimatikan di jendela Pembaruan.

## Jendela Pembaruan

Jendela ini terbuka sebagai jendela tersendiri. Di atas ada V2pn: versinya, satu tombol, dan sakelar pembaruan otomatis. Di bawahnya ada inti (Xray, sing-box, mihomo) dan daftar situs: masing-masing menyebutkan keadaannya dan punya tombol Periksa dan Perbarui sendiri. Di bawah “More settings” ada sisanya: versi beta (satu sakelar untuk V2pn dan Xray), pengunduhan lewat VPN, laporan kegagalan, dan mode pengembang.

## Mengapa bisa dipercaya

- Setiap rilis ditandatangani dengan kunci yang bagian publiknya tertanam di aplikasi. Ada juga kunci cadangan kedua yang disimpan luring: kunci yang hilang atau dicuri tidak bisa memutus salinan terpasang dari pembaruan. V2pn tidak akan memasang paket yang tidak bertanda tangan, diubah, atau terunduh setengah, dari mana pun asalnya.
- Pembaruan berasal dari rilis bertanda tangan terbaru dari sumber mana pun, bukan dari yang pertama menjawab, sehingga sumber yang tertinggal di rilis lama tidak bisa menahan V2pn. Versi yang lebih lama tidak pernah dipasang di atas yang lebih baru, begitu juga paket untuk arsitektur lain.
- Tepat sebelum memasang, pemutakhir mencocokkan paket dengan manifes bertanda tangan sekali lagi dan menahan berkasnya agar tidak bisa ditukar di antaranya.
- Jika versi baru tidak berjalan, penginstal mengembalikan versi sebelumnya.
- Pembaruan tidak menyentuh pengaturan, server, dan inti Anda.

## Inti dan daftar situs

Inti dan daftar situs diperbarui terpisah, di jendela yang sama. Inti baru menggantikan yang dipakai hanya jika cocok dengan SHA-256 yang disimpan GitHub untuk berkas itu; unduhan yang terputus atau berubah di jalan dibuang. Jika API GitHub tidak menjawab, inti diambil seperti sebelumnya dan log menyebutkannya.

V2pn mencocokkan daftar situs untuk rute Rusia (runetfreedom) dengan SHA-256 dari penerbitnya. Jika rilis tidak datang, atau datang berubah, dan GitHub diblokir, daftar diambil dari cabang rilis di raw.githubusercontent.com, dari salinan V2pn di servernya, atau dari jsDelivr, langsung atau lewat koneksi, dan hanya dengan hash dari penerbit.

## Versi beta dan laporan kegagalan

Kedua sakelar mati sampai Anda menyalakannya.

- **Get beta versions.** V2pn juga mengambil beta versi berikutnya beberapa hari sebelum yang lain, bertanda tangan dan diperiksa seperti rilis mana pun. Rilis yang menyusul menggantikan beta dengan sendirinya. Jika dimatikan, V2pn mempertahankan beta yang ada dan tidak pernah memasang yang sudah diunduh.
- **Tell V2pn when an update fails.** Yang dikirim hanya versi mana yang gagal menggantikan versi mana, sistem, dan langkahnya, sekali per versi dan langkah. Tidak ada apa pun tentang Anda, server, atau pengaturan Anda.

## Yang baru

Daftar perubahan setiap versi ada di [CHANGELOG di GitHub](https://github.com/Piwqust/V2pn/blob/v2pn/CHANGELOG.md); berkas semua versi ada di [rilis](https://github.com/Piwqust/V2pn/releases).
