// Bahasa Indonesia. Kunci sama dengan ru.ts (scripts/check-i18n.mjs). Nama tombol diambil dari aplikasi berbahasa
// Indonesia; tombol yang belum ada terjemahannya di aplikasi tetap berbahasa Inggris, seperti yang tampak di layar.
import type { Dict } from './ru';

export const id: Dict = {
  site: {
    tagline: 'Selalu ada dua jalan',
    description: 'Klien VPN gratis untuk Windows dan macOS: langganan dari penyedia Anda, situs Rusia langsung, selebihnya lewat server.',
    shortDescription: 'V2pn: klien VPN gratis untuk Windows dan macOS',
  },

  a11y: {
    skip: 'Lompat ke konten',
    sections: 'Bagian',
    menu: 'Menu',
    home: 'V2pn, beranda',
    language: 'Bahasa situs',
    external: 'dibuka di tab baru',
  },

  nav: {
    docs: 'Dokumentasi',
    providers: 'Untuk penyedia',
    github: 'GitHub',
    partner: 'Mitra saya',
    download: 'Unduh',
    home: 'Beranda',
    signOut: 'Keluar',
    menuOpen: 'Menu',
    menuClose: 'Tutup',
    downloadFull: 'Unduh V2pn',
    menuNote: 'Windows 10 dan 11, macOS 13.6 ke atas. Gratis, GPL-3.0.',
  },

  footer: {
    app: 'Aplikasi',
    download: 'Unduh',
    docs: 'Dokumentasi',
    faq: 'Pertanyaan',
    changelog: 'Yang baru',
    providers: 'Untuk penyedia',
    ownTab: 'Tab sendiri di V2pn',
    providerLogin: 'Masuk untuk penyedia',
    guide: 'Panduan',
    configra: 'Configra',
    project: 'Proyek',
    code: 'Kode di GitHub',
    releases: 'Semua versi',
    issues: 'Laporkan masalah',
    upstream: 'v2rayN, dasar pembuatan V2pn',
    version: 'versi',
    legal: 'V2pn tidak menjual server. Nama dan logo produk adalah milik pemiliknya masing-masing.',
    language: 'Bahasa',
  },

  client: {
    copied: 'Tersalin',
    selected: 'Terpilih: Ctrl+C',
    dlLabel: {
      'windows-x64': 'Unduh untuk Windows',
      'windows-arm64': 'Unduh untuk Windows ARM',
      'macos-arm64': 'Unduh untuk macOS',
      'macos-x64': 'Unduh untuk Mac Intel',
      other: 'Unduh V2pn',
    },
    dlDetail: {
      'windows-x64': 'Windows 10 dan 11, x64 · penginstal',
      'windows-arm64': 'Windows ARM64 · penginstal',
      'macos-arm64': 'Apple silicon, macOS 13.6+ · DMG',
      'macos-x64': 'Intel, macOS 13.6+ · DMG',
    },
  },

  downloads: {
    'windows-x64': { title: 'Windows', detail: 'Windows 10 dan 11, x64' },
    'windows-arm64': { title: 'Windows ARM', detail: 'Windows 11 ARM64' },
    'macos-arm64': { title: 'macOS', detail: 'Apple silicon, M1 dan yang lebih baru, macOS 13.6+' },
    'macos-x64': { title: 'Mac dengan Intel', detail: 'macOS 13.6 ke atas' },
    yours: 'untuk komputer ini',
  },

  presets: {
    ru: {
      name: 'Situs Rusia langsung',
      hint: 'Bank, Gosuslugi, dan situs .ru dibuka langsung. Selebihnya, termasuk situs .ru yang diblokir, lewat VPN.',
    },
    blocked: {
      name: 'Hanya situs yang diblokir',
      hint: 'Hanya situs yang diblokir, YouTube, Discord, Telegram, dan AI yang lewat VPN. Selebihnya dibuka langsung.',
    },
    all: {
      name: 'Semua melalui VPN',
      hint: 'Semua lalu lintas lewat server; hanya jaringan lokal yang tetap langsung. Sebagian bank dan Gosuslugi menolak IP asing.',
    },
    recommended: 'Disarankan',
  },

  home: {
    title: 'V2pn: klien VPN gratis untuk Windows dan macOS',
    description: 'V2pn menghubungkan langganan penyedia VPN Anda (VLESS, Hysteria2, Trojan, Shadowsocks, dan lainnya): situs Rusia langsung, selebihnya lewat server. Windows 10 dan 11, macOS. Gratis dan sumber terbuka.',
    kicker: 'V2pn, klien VPN untuk Windows dan macOS.',
    h1: 'Selalu ada dua jalan',
    lead: 'Tempel tautan langganan dari penyedia Anda dan tekan Hubungkan. Situs Rusia lewat jalur langsung, selebihnya lewat server yang Anda pilih.',
    cta: 'Unduh V2pn',
    ctaCommand: 'Pasang dengan satu perintah',
    metaDetail: 'Windows 10 dan 11, macOS 13.6 ke atas',
    metaTail: 'gratis · sumber terbuka',
    routeLabel: 'Apa yang melewati VPN: pilih seperti di aplikasi',
    forkDirect: 'Langsung',
    forkServer: 'Lewat server',

    appTitle: 'Satu jendela, tiga keputusan',
    appLead: 'Di dalamnya berjalan v2rayN dengan inti Xray, sing-box, dan mihomo, jadi langganan apa pun yang berjalan di sana berjalan di sini. Dari luar, hanya satu jendela.',
    decisions: [
      { title: 'Server', text: 'Negara beserta latensinya di daftar sebelah kiri dan di peta. Di atas ada koneksi cepat, favorit, dan server terbaru. Seri seperti “AUTO 1/34” digabung menjadi satu baris.' },
      { title: 'Proksi atau VPN', text: 'Proksi menyalakan proksi sistem: peramban dan program yang memakainya lewat server. VPN mengalirkan seluruh lalu lintas komputer lewat server, termasuk gim.' },
      { title: 'Apa yang melewati VPN', text: 'Tiga prasetel sebagai ganti editor aturan. Ubah kapan saja, sedang terhubung atau tidak: aturan baru langsung berlaku.' },
    ],
    appCaption: 'V2pn dengan langganan demo: server di Frankfurt, Proksi di port lokal, semuanya lewat VPN.',

    checkTitle: '“Terhubung” baru muncul setelah pemeriksaan',
    checkText: 'Menekan Hubungkan saja tidak cukup. V2pn menguji koneksi lewat server yang dipilih dan baru setelah itu mengubah status. Jika server berhenti menjawab, V2pn pindah sendiri ke server yang berfungsi di negara yang sama dan memberi tahu Anda. Setelah komputer tidur, V2pn menunggu jaringan lalu memeriksa lagi.',
    checkLog: [
      { text: 'Inti Xray berjalan', value: '' },
      { text: 'Pemeriksaan koneksi, HTTP 204', value: '38 md' },
      { text: 'Proksi sistem menyala', value: '' },
    ],
    checkUnit: 'md',
    checkNote: '38 md: latensi langganan demo pada tangkapan layar di atas. Penyedia Anda akan punya angkanya sendiri.',

    promiseLabel: 'Server dan langganan',
    promiseText: 'V2pn tidak menjual server. Langganan tetap ada pada penyedia Anda. V2pn menghubungkan servernya, memperbarui diri dari rilis bertanda tangan, dan tidak mengirim apa pun tentang Anda.',

    tabTitle: 'Tab penyedia Anda',
    tabText: 'Jika penyedia Anda bekerja sama dengan V2pn, tombol “Connect in V2pn” miliknya menambahkan langganan beserta sebuah tab di bilah judul jendela: warna miliknya, paket Anda, dan hanya server miliknya.',
    tabTicks: [
      'Tab V2pn tetap V2pn biasa.',
      '<kbd>Ctrl</kbd>+<kbd>Tab</kbd> berpindah tab; koneksi tidak terputus.',
      'Datang bukan dari penyedia: tidak ada tab.',
    ],
    tabCaption: 'Tab Configra, penyedia pertama di V2pn.',
    tabCta: 'Untuk penyedia',

    installTitle: 'Unduh',
    installVersion: 'Versi {v}. Memperbarui diri setiap enam jam, dari rilis bertanda tangan.',
    commandTitle: 'Atau dengan satu perintah',
    commandText: 'Perintah ini mengunduh versi terbaru, mencocokkannya dengan daftar berkas rilis, dan memasang V2pn tanpa hak administrator. Jika komputer memiliki v2rayN, V2pn mengambil alih servernya.',
    commandWin: 'Windows, di Terminal (<kbd>Win</kbd>+<kbd>X</kbd> → Terminal)',
    commandMac: 'macOS, di Terminal',
    copy: 'Salin',
    afterDownload: 'Apa yang dilakukan setelah mengunduh',

    faqTitle: 'Pertanyaan',
    faqMore: 'Seluruh dokumentasi',
    faq: [
      { q: 'Berapa harga V2pn?', a: 'Gratis. Kodenya terbuka di bawah GPL-3.0 di GitHub. Anda hanya membayar penyedia Anda, untuk langganan.' },
      { q: 'Di mana mendapatkan server?', a: 'Dari penyedia VPN: V2pn tidak menjual server. Tautan langganan atau tautan server seperti vless://… bisa dipakai.' },
      { q: 'Apakah ada V2pn untuk ponsel?', a: 'Tidak. V2pn berjalan di Windows 10 dan 11 (x64 dan ARM) serta macOS 13.6 ke atas (Apple silicon dan Intel).' },
      { q: 'Mengapa Windows memberi peringatan saat dijalankan?', a: 'V2pn tidak punya tanda tangan pengembang berbayar. Tekan “Info selengkapnya”, lalu “Tetap jalankan”. Pemasangan dengan perintah tidak memunculkan jendela ini.' },
      { q: 'Bagaimana pindah dari v2rayN?', a: 'Saat pertama dijalankan, V2pn menawarkan untuk mengambil alih server, langganan, dan pengaturan v2rayN. Berkas v2rayN tetap di tempatnya, jadi Anda bisa kembali.' },
      { q: 'Apa yang terjadi jika koneksi terputus?', a: 'Jika server berhenti menjawab, V2pn pindah sendiri ke server yang berfungsi di negara yang sama dan memberi tahu Anda. Jika koneksi tidak bisa dipulihkan, secara bawaan V2pn memutus dan internet berjalan langsung. Nyalakan kill switch di Pengaturan, maka internet tetap tertutup sampai V2pn tersambung kembali atau Anda menekan Putuskan.' },
      { q: 'Jaringan saya memblokir koneksi. Apa yang harus dilakukan?', a: 'Nyalakan “Lewati pemblokiran” di Pengaturan. V2pn memberi tahu apa persisnya yang diblokir jaringan Anda dan mencari cara untuk terhubung.' },
      { q: 'Bisakah V2pn dikendalikan dari terminal atau asisten AI?', a: 'Bisa. v2pnctl hadir bersama V2pn: status, server, koneksi, mode, dan rute dari baris perintah, dan v2pnctl mcp menyambungkan V2pn ke Claude Code, Claude Desktop, dan Cursor. Fitur ini mati sampai Anda menyalakannya di Pengaturan.' },
      { q: 'Jendela V2pn berbahasa apa?', a: 'Inggris atau Rusia dipilih pada langkah pertama. Tujuh bahasa lain, di antaranya 简体中文, Français, dan Bahasa Indonesia, ada di Tampilan: ikon palet di bilah judul jendela.' },
    ],

    altConnected: 'Jendela V2pn: di kiri Beranda dengan koneksi cepat dan server terbaru, Jerman menyala di peta Eropa dengan label “Frankfurt 38 ms”, di atas Putuskan, mode Proksi, dan rute “Semua melalui VPN”, di bawah latensi, lalu lintas sesi, dan grafik kecepatan',
    altRouting: 'Jendela yang sama dengan menu “Apa yang melewati VPN” terbuka: tiga prasetel, sakelar pemblokir iklan, dan aturan Anda sendiri',
    altPartner: 'Tab Configra di V2pn: sakelar, peta, dan kecepatan digambar dengan karakter, di kanan daftar server dan tombol pencari yang tercepat',
  },

  download: {
    title: 'Unduh V2pn untuk Windows dan macOS',
    description: 'Unduh V2pn untuk Windows 10 dan 11 (x64, ARM64) dan macOS 13.6+ (Apple silicon dan Intel), gratis. Penginstal, ZIP, dan pemasangan dengan satu perintah. Anda perlu langganan sendiri atau tautan server.',
    h1: 'Unduh V2pn',
    lead: 'Klien untuk Windows dan macOS. Untuk terhubung, Anda memerlukan langganan atau tautan server dari penyedia: V2pn tidak menjual server.',
    pick: 'Pilih berkas',
    detail: 'Windows 10 dan 11, macOS 13.6 ke atas',
    version: 'versi {v}',
    phone: 'Anda memakai ponsel. V2pn berjalan di komputer Windows dan macOS: buka halaman ini di sana.',
    altWindow: 'Jendela V2pn sebelum terhubung: Tidak terlindungi, Jerman, Frankfurt, tombol Hubungkan, mode dan rute, peta Eropa, dan daftar server terbaru',
    filesLabel: 'Semua berkas',
    commandsTitle: 'Satu perintah, tanpa jendela SmartScreen',
    commandsText: 'Mengunduh versi terbaru, mencocokkannya dengan daftar berkas rilis, memasang V2pn tanpa hak administrator, lalu membukanya. Jika komputer memiliki v2rayN, V2pn mengambil alih server dan pengaturannya.',
    commandWin: 'Windows: Terminal (<kbd>Win</kbd>+<kbd>X</kbd>, “Terminal”)',
    commandMac: 'macOS: Aplikasi, Utilitas, Terminal',
    portable: 'Ingin folder tanpa penginstal? ZIP portabel untuk Windows: <a href="/r/windows-x64-zip">x64</a> · <a href="/r/windows-arm64-zip">ARM64</a>. Ekstrak di luar Program Files dan jalankan V2pn.exe.',
    stepsTitle: 'Setelah mengunduh',
    steps: [
      {
        title: 'Buka V2pn',
        text: [
          'Windows: jalankan penginstal yang diunduh dan tekan Instal. Jika Windows berkata telah melindungi komputer Anda, tekan “Info selengkapnya”, lalu “Tetap jalankan”. Hak administrator tidak diperlukan.',
          'Mac: buka DMG dan seret V2pn ke Aplikasi. Pertama kali, izinkan menjalankannya: Pengaturan Sistem, Privasi & Keamanan, Tetap Buka.',
          'Di layar pertama, pilih bahasa.',
        ],
        alt: 'Peluncuran pertama V2pn: pilihan bahasa dan tombol Mulai',
      },
      {
        title: 'Tambahkan tautan',
        text: [
          'Salin tautan langganan dari penyedia, atau tautan server seperti vless://… Pada langkah “Server Anda”, tekan “Tempel tautan” atau tambahkan langganan.',
          'Apakah bot penyedia Anda punya tombol “Connect in V2pn”? Tekan tombol itu: V2pn menambahkan langganannya sendiri. Dan jika komputer tadinya memakai v2rayN, Hiddify, atau Clash, V2pn menawarkan memindahkan server dari sana.',
        ],
        alt: 'Langkah “Server Anda”: tempel tautan, tambah langganan, atau pindah dari program lain',
      },
      {
        title: 'Tekan Hubungkan',
        text: ['Pada langkah yang sama, V2pn menampilkan server, mode, dan rute yang dipilih. Tekan Hubungkan: “Proxy connected” atau “VPN connected” muncul setelah pemeriksaan koneksi.'],
        alt: 'Jendela V2pn sebelum terhubung: Tidak terlindungi, Jerman, Frankfurt, tombol oranye Hubungkan, di bawahnya mode Proksi dan rute “Semua melalui VPN”',
      },
    ],
    stepsMore: 'Selengkapnya: <a class="link" href="/docs/install/">pemasangan</a>, <a class="link" href="/docs/start/">koneksi pertama</a>, <a class="link" href="/docs/move/">pindah dari program lain</a>.',
    stepsNote: '',
    trustTitle: 'Dari mana berkas berasal',
    trustText: 'Berkas berasal dari rilis di GitHub. Setiap rilis ditandatangani dengan kunci yang bagian publiknya tertanam di V2pn: ia tidak akan memasang paket yang diubah atau terunduh setengah, dari mana pun asalnya.',
    allVersions: 'Semua versi di GitHub',
    changelog: 'Yang baru',
  },

  docs: {
    title: 'Dokumentasi V2pn',
    description: 'Cara memasang V2pn, terhubung, memilih mode dan rute, memindahkan server dari program lain, mengendalikan V2pn dari terminal, dan apa yang dilakukan bila ada yang tidak beres.',
    kicker: 'Dokumentasi',
    forPeople: 'Untuk pengguna',
    forProviders: 'Untuk penyedia',
    overview: 'Ikhtisar',
    guideRu: 'Руководство (bahasa Rusia)',
    guideEn: 'Guide in English (bahasa Inggris)',
    schema: 'partner.schema.json',
    onThisPage: 'Di halaman ini',
    pager: 'Halaman sekitar',
    prev: 'Kembali',
    next: 'Berikutnya',
    guideRow: 'Panduan penyedia',
    guideRowText: 'Header langganan, tab sendiri, tombol untuk bot Anda, masuk dengan kode, dan hak khusus. Tersedia dalam bahasa Rusia dan Inggris.',
    breadcrumbDocs: 'Dokumentasi',
  },

  notFound: {
    title: 'Tidak ada jalan ke sini',
    description: 'Halaman itu tidak ada di situs V2pn.',
    text: 'Situs ini tidak punya halaman itu. Kedua jalan di atas menuju ke tempat yang ada halamannya.',
    direct: 'Langsung',
    server: 'Lewat server',
    toHome: 'Ke beranda',
    toDocs: 'Ke dokumentasi',
  },
};
