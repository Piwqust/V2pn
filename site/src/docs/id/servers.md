---
title: "Server dan langganan"
description: "Cara V2pn menampilkan server: Beranda, negara, langganan, favorit, server tercepat, latensi, lalu lintas dan masa paket, langganan berisi konfigurasi lengkap dan batas perangkat, serta panel baki."
order: 4
---

Di sisi kiri jendela ada tiga tab: **Beranda**, **Negara**, dan **Langganan**. <kbd>Ctrl</kbd>+<kbd>1</kbd>…<kbd>3</kbd> berpindah di antaranya, <kbd>Ctrl</kbd>+<kbd>F</kbd> mencari di semua server.

## Beranda

- **Quick connect:** server tercepat menurut uji latensi terakhir. Jika ujinya lebih tua dari 30 menit, V2pn menguji ulang server tercepat, favorit, dan terbaru sebelum terhubung.
- **Favorit:** lima yang pertama; sisanya di “Show all favorites”. Bintang di samping server, atau <kbd>Ctrl</kbd>+<kbd>B</kbd>, menambahkannya. Favorit bertahan setelah langganan diperbarui.
- **Terbaru:** tiga server terakhir yang Anda pakai untuk terhubung.
- **Fastest now:** lima server dengan latensi terbaik. Daftar ini dan statistik mati secara bawaan: nyalakan di Tampilan atau dengan klik kanan pada daftar.

Setiap bagian hanya muncul bila ada isinya, dan satu server hanya muncul sekali.

## Negara

Server dikelompokkan menurut negara, masing-masing dengan latensi terbaiknya. Seri seperti “AUTO 1/34” digabung menjadi satu baris. Peta memperbesar ke negara server yang dipilih dan menancapkan pin di kotanya. Header daftar mengurutkan negara menurut nama, latensi, atau pemakaian.

## Langganan

Langganan menunjukkan sisa lalu lintas dan sampai kapan dibayar, jika penyedia melaporkannya. Menu langganan (⋮ atau klik kanan): perbarui, uji latensi, hapus server yang tidak menjawab, ubah, hapus.

Baris langganan menyebutkan bagaimana pembaruan terakhir berakhir: “site unreachable”, “no servers sent”, atau “not a subscription”. Server yang tersimpan tetap berfungsi. Jika situs penyedia diblokir, ada “Update through the VPN”. Pembaruan otomatis yang gagal dicoba lagi setelah 15 menit, lalu setelah satu jam, lalu pada selang biasa.

### Langganan berisi konfigurasi lengkap

Sebagian panel (misalnya Remnawave) mengirim konfigurasi Xray lengkap alih-alih tautan server. V2pn membongkarnya: konfigurasi dengan satu server menjadi server itu (VLESS, Hysteria2, dan seterusnya) dengan latensi, bendera di peta, dan perutean V2pn, dan ia terhubung dengan pengaturan milik penyedia, sehingga tidak ada yang hilang dari apa yang akan ditinggalkan tautan. Konfigurasi “AUTO” menjadi grup berisi server yang sama; jika tidak satu pun menjawab, lalu lintas diblokir alih-alih lolos dari VPN. Konfigurasi yang tidak bisa dibongkar (rantai, buatan sendiri) diukur latensinya pada inti uji tersendiri.

Jika konfigurasi penyedia membawa aturan sendiri, langganan mendapat sakelar **Provider's rules**: bila dinyalakan, servernya berjalan sesuai yang ditetapkan penyedia (misalnya situs dan bank Rusia langsung), sementara situs dan program yang Anda sematkan tetap seperti semula. Baris yang dikirim panel sebagai server palsu (“Check the ping”, “Update for fresh servers”) tidak ditambahkan sebagai server: teksnya tampil di bawah pengumuman langganan.

### Batas perangkat

Panel seperti Remnawave menghitung perangkat, dan V2pn mengirimkan header yang mereka butuhkan (`x-hwid`, sistem, dan model), seperti Happ dan INCY. ID dibuat dari ID komputer dengan garam yang hanya dipakai V2pn, jadi pemasangan ulang tidak memakai slot lain. Saat batas paket tercapai, langganan menyebutkannya dan di mana melepas satu slot.

## Statistik

Mati secara bawaan. Jika dinyalakan, V2pn mengingat server mana yang Anda pakai dan mana yang menjawab. Semuanya tetap di komputer ini; Anda bisa menghapus dan mematikannya di tempat yang sama.

## Baki dan bilah menu

Klik kanan pada ikon V2pn di baki Windows membuka sebuah panel: di atas ada server dengan benderanya, status, dan latensi, serta tombol bulat untuk menghubungkan dan memutus; di bawahnya server tercepat, favorit, dan server terbaru sebagai kartu satu klik, dua sakelar (Proksi atau VPN, apa yang melewati VPN), dan deretan ikon: tempel tautan, perbarui langganan (juga lewat VPN), salin perintah proksi untuk terminal, buka jendela, Pengaturan, Keluar. Panel tetap terbuka selama Anda mengganti server, mode, dan rute. Di Mac, hal yang sama ada di menu bilah menu: server dengan bendera dan latensi, mode, dan rute.
