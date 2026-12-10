---
title: "Mode dan rute"
description: "Apa beda Proksi dan VPN di V2pn, dan apa yang dilakukan tiga prasetel “Apa yang melewati VPN”: situs Rusia langsung, hanya situs yang diblokir, semua melalui VPN."
order: 3
---

Di bawah tombol **Hubungkan** ada dua pilihan. Anda bisa memilihnya lebih dulu, tanpa terhubung: Hubungkan menerapkan keduanya.

## Proksi atau VPN

| | Proksi | VPN |
| --- | --- | --- |
| Yang lewat server | Peramban dan program yang memakai proksi sistem | Seluruh lalu lintas komputer, termasuk gim dan program tanpa dukungan proksi |
| Hak administrator | Tidak perlu | Perlu di Windows, kata sandi di Mac |

Apa persisnya yang dinyalakan Proksi dipilih di Pengaturan, “Mode proksi”, “Saat terhubung”: proksi sistem, skrip PAC, atau “Jangan ubah pengaturan sistem”. Pada pilihan terakhir, status menulis “Local proxy on port …”: hanya program yang Anda arahkan ke `127.0.0.1` dan port itu yang memakainya.

Jika Anda memilih VPN tanpa hak administrator, V2pn bertanya dulu dan baru kemudian dimulai ulang sebagai administrator. Mode VPN menyala tepat setelah dimulai ulang dan server tetap terpilih.

Dalam mode VPN, IPv6 tetap berada di dalam terowongan. Di jaringan dengan IPv6 (banyak jaringan seluler dan sebagian jaringan rumah), IPv6 tidak lolos dari VPN.

## Apa yang melewati VPN

Tiga prasetel sebagai ganti editor aturan. Ubah kapan saja, sedang terhubung atau tidak: perubahan langsung berlaku.

- **Situs Rusia langsung** (disarankan). Situs .ru, .su, dan .рф, bank, Gosuslugi, dan alamat IP Rusia dibuka langsung. Selebihnya lewat server, termasuk situs .ru yang diblokir: daftarnya diperiksa lebih dulu.
- **Hanya situs yang diblokir.** Situs yang diblokir, YouTube, Discord, Telegram, layanan AI, dan suara Discord lewat server. Selebihnya dibuka langsung dan lebih cepat.
- **Semua melalui VPN.** Hanya jaringan lokal yang tetap langsung. Sebagian bank dan Gosuslugi menolak IP asing.

Situs yang dibuka langsung melihat IP asli Anda.

Sakelar **Blokir iklan dan pelacak** menambahkan pemblokiran iklan ke ketiga prasetel.

Prasetel Rusia memakai daftar situs runetfreedom. Jika V2pn memakai daftar lain, memilih prasetel menyalakan set regional “Russia”, mengunduh berkasnya, dan baru kemudian mengalihkan rute.

## Situs dan program yang menempuh jalannya sendiri

Dua baris di menu yang sama menetapkan pengecualian yang berlaku apa pun kata rute.

- **Sites that always go one way…** mengirim situs langsung atau lewat server, sesuai keinginan Anda. Bank Anda langsung sementara yang lain lewat server, atau satu situs lewat server dalam “Hanya situs yang diblokir”. Dengan subdomain atau tanpa; nama bersandi Sirilik juga berfungsi. Perubahan berlaku langsung, dan situs yang Anda hapus kembali ke bawah rute.
- **Programs that always go directly…** melakukan hal yang sama untuk program dalam mode VPN: aplikasi bank, gim, atau program kerja melewati server apa pun kata rute dan situs. Tambahkan program yang sedang berjalan (daftar dengan ikon, tanpa proses sistem) atau pilih berkasnya (`.exe` di Windows, aplikasi di Mac). Dalam mode Proksi, program menentukan sendiri apakah memakai proksi, jadi daftar itu tidak mengubah apa pun di sana, dan jendela menyebutkannya.

Pengecualian bekerja dengan tiga rute V2pn, bukan dengan set aturan Anda sendiri. Di Mac dengan “Legacy TUN protection” dimatikan, Xray menjalankan terowongan dan mungkin tidak membedakan program; jendela juga menyebutkannya.

## Aturan Anda

Set aturan dari v2rayN dipilih di menu yang sama, di bawah “Aturan Anda”. Editor lengkap dibuka dengan “Pengaturan perutean…”.
