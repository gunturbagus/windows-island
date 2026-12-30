# Island

[![CI](https://github.com/gunturbagus/windows-island/actions/workflows/ci.yml/badge.svg)](https://github.com/gunturbagus/windows-island/actions/workflows/ci.yml)
[![Rilis](https://img.shields.io/github/v/release/gunturbagus/windows-island?label=rilis)](https://github.com/gunturbagus/windows-island/releases/latest)
[![Lisensi: MIT](https://img.shields.io/badge/lisensi-MIT-blue)](LICENSE)

Dynamic Island untuk Windows 11: musik, timer, tugas, pesan, dan file dalam satu pil di atas layar.

*A Dynamic Island for Windows 11, built with C# and WPF. The app and this guide are in Indonesian.*

![Halaman musik, tugas, rak file, dan timer](docs/pages.png)

![Garis siaga, pil, mikrofon yang dibisukan, dan pemberitahuan](docs/alerts.png)

Sesekali, saat tidak ada yang ditampilkan:

![Animasi siaga: kucing, robot, sirkuit, roket, dan ular piksel](docs/standby.gif)

## Fitur

- **Musik:** judul, sampul, dan kendali lagu dari Spotify, browser, atau pemutar lain.
- **Tugas:** tulis `rapat besok jam 2` atau `bayar listrik tiap tanggal 12`, dan deadline-nya dikenali. Bisa juga lewat kalender dan jam analog.
- **Timer:** putar dial atau ketik `25`, `1:30`, atau `1 jam 20 menit`, lalu simpan yang sering dipakai dengan nama sendiri.
- **Catatan** cepat.
- **Saat siaga:** pil mengecil menjadi garis tipis, dan sesekali kucing, robot, atau roket lewat.
- **Pesan:** WhatsApp, Telegram, dan email yang baru masuk.
- **Rak file:** seret file ke island, pindah folder, lalu seret keluar lagi.
- **Status perangkat:** volume, kecerahan, headset, dan baterai lemah.
- **Mikrofon dan kamera:** titik oranye saat mikrofon dipakai, hijau saat kamera dipakai, beserta nama aplikasinya. Mikrofon bisa dibisukan untuk semua aplikasi sekaligus.

## Pasang

Perlu Windows 11 64-bit. Windows 10 versi 2004 ke atas mungkin bisa, tetapi belum diuji.

1. Unduh `Island-…-win-x64.zip` dari [rilis terbaru](https://github.com/gunturbagus/windows-island/releases/latest).
2. Ekstrak ke folder tetap, misalnya `C:\Apps\Island`. Jangan jalankan langsung dari dalam ZIP.
3. Jalankan `PersonalProductivityIsland.exe`. .NET tidak perlu dipasang.
4. Kalau muncul **"Windows protected your PC"**, klik **More info > Run anyway**. Peringatan ini muncul karena EXE-nya tidak ditandatangani secara digital.
   Untuk memastikan unduhan Anda utuh, cocokkan hasil `Get-FileHash Island-*.zip` dengan file `.sha256` di halaman rilis.
5. Klik kanan ikon Island di tray (panah ^ di samping Wi-Fi), lalu centang **Jalankan saat Windows menyala** bila mau.

### Menampilkan pesan

Island membaca notifikasi Windows, jadi aplikasinya harus terpasang dan notifikasinya aktif.

1. Buka **Setelan > Privasi & keamanan > Notifikasi**, lalu nyalakan akses notifikasi, termasuk untuk aplikasi desktop.
2. Atur aplikasi yang ingin ditampilkan:

| Aplikasi | Yang perlu diatur |
|---|---|
| WhatsApp desktop | Tidak ada |
| Telegram Desktop | Settings > Notifications and Sounds > **Use Windows notifications** |
| Outlook, Mail Windows, Thunderbird | Nyalakan notifikasi email di aplikasinya. Outlook sebaiknya tetap terbuka. |
| Gmail | Lihat di bawah |

<details>
<summary>Gmail dari Chrome</summary>

Windows tidak memberi tahu situs mana yang mengirim notifikasi browser, jadi Gmail harus dipasang sebagai aplikasi:

1. Buka Gmail di Chrome, lalu menu titik tiga > **Transmisikan, simpan, dan bagikan > Instal halaman sebagai aplikasi**. Biarkan namanya "Gmail".
2. Pastikan pintasannya ada di Start Menu. Kalau Chrome hanya membuatnya di Desktop, salin ke `%APPDATA%\Microsoft\Windows\Start Menu\Programs`.
3. Di Gmail, buka Setelan > **Notifikasi desktop**, nyalakan notifikasi email baru, simpan, lalu izinkan di Chrome. Izin ini berlaku per profil Chrome.
4. Biarkan Gmail terbuka, boleh diminimalkan.

Cara ini belum terbukti dengan email sungguhan; Outlook sudah.
</details>

Setiap sumber bisa dimatikan lewat klik kanan ikon tray.

### Memperbarui dan menghapus

- **Memperbarui:** klik kanan ikon tray > **Matikan total**, ganti EXE dengan yang baru, lalu jalankan. Catatan dan tugas tetap ada.
- **Menghapus:** hilangkan centang **Jalankan saat Windows menyala**, pilih **Matikan total**, lalu hapus foldernya.
  Untuk menghapus catatan dan tugas juga, hapus `%LOCALAPPDATA%\PersonalProductivityIsland`.

## Cara pakai

| Aksi | Hasil |
|---|---|
| Diamkan kursor sebentar di garis siaga | Memunculkan pil |
| Arahkan kursor ke pil | Melebar: judul lagu, nama tugas, atau tanggal |
| Klik pil atau gelembung kecil | Membuka aktivitas yang ditampilkannya |
| Geser pil | Menempel di kiri atas, tengah, atau kanan atas |
| Ctrl+Alt+Spasi | Buka / tutup |
| Ctrl+Alt+K | Bisukan / nyalakan mikrofon |
| Esc, klik di luar, atau jauhkan kursor | Tutup |
| Klik kanan ikon tray | Sembunyikan, atur sumber pesan, atau matikan total |

Pil mendahulukan lagu yang diputar, lalu timer, tugas yang jatuh tempo dalam 60 menit, dan jam.
Island bersembunyi sendiri saat ada aplikasi layar penuh.

### Saat siaga

- Setelah 2 detik tanpa musik, timer, tugas dekat, atau mikrofon dan kamera, pil mengecil menjadi garis di tepi atas. Klik di garis itu diteruskan ke jendela di bawahnya, jadi tab browser tetap mudah dipilih.
- Tiap 3 sampai 6 menit muncul satu animasi acak selama 7 sampai 8 detik. Animasinya langsung menyingkir kalau kursor mendekat, dan tidak diputar saat laptop ditinggal atau ada aplikasi layar penuh.
- Lewat klik kanan ikon tray > **Saat siaga**, garis dan animasinya bisa dimatikan sendiri-sendiri, dan satu animasi bisa diputar saat itu juga.

### Mikrofon dan kamera

- Titiknya ada di ujung kanan pil, dan keduanya tampil kalau dipakai bersamaan. Arahkan kursor ke pil untuk melihat nama aplikasi dan lamanya.
- Situs seperti Google Meet tampil dengan nama browsernya.
- Mute di dalam aplikasi rapat belum tentu mematikan titik, karena mikrofonnya bisa tetap terbuka.
- Titik-titik ini bisa dimatikan lewat klik kanan ikon tray.

**Membisukan mikrofon:** arahkan kursor ke pil saat mikrofon dipakai, lalu klik ikon mikrofonnya. Ctrl+Alt+K dan menu tray bisa dipakai kapan saja.

- Berlaku untuk semua mikrofon dan semua aplikasi, termasuk headset yang baru disambungkan saat bisu.
- Selama bisu dari Island, ikon merah tetap tampil di pil.
- Zoom, Meet, dan Teams bisa tetap menampilkan mikrofon menyala, karena yang dibisukan adalah mikrofonnya di Windows.
- **Matikan total** mengembalikan mikrofon yang dibisukan Island. Kalau Island berhenti paksa, mikrofonnya tetap bisu; nyalakan lagi dengan Ctrl+Alt+K atau di Setelan Windows.

### Tugas

- Deadline: `rapat besok jam 2`, `bayar listrik 12 jan 09.30`, `senin depan presentasi`, `cek oven 30 menit lagi`.
  Jam 1 sampai 6 tanpa keterangan dianggap siang atau sore. Tanpa deadline, tugas jatuh tempo hari ini 23:59.
- Berulang: `olahraga tiap senin dan kamis jam 6 pagi`, `minum obat tiap malam jam 8`, `standup tiap hari kerja 09:00`.
  Saat dicentang, tugas pindah ke jadwal berikutnya.
- Jam analog: tarik jarum putih untuk jam dan jarum oranye untuk menit. Tombol di bawahnya menukar siang dan malam.
- Klik tugas untuk mengubahnya. Saat pengingat muncul, `+10 mnt` menundanya tanpa mengubah deadline.

### Timer

- Putar dial untuk mengatur menit; satu putaran sama dengan satu jam. Roda mouse mengubahnya per menit.
- Klik angka besarnya untuk mengetik. Angka saja berarti menit, `1:30` berarti 1 menit 30 detik.
- **Simpan** menaruh waktu itu di daftar bawah. Klik untuk langsung memulai, arahkan kursor lalu klik x untuk menghapus.
- Saat berjalan, waktunya bisa ditambah 1 atau 5 menit, dijeda, atau diulang dari awal.

### Rak file

- Rak hanya mencatat lokasi file. Mengosongkan rak tidak menghapus apa pun.
- Saat dilepas di folder berlaku aturan Explorer: dipindahkan di drive yang sama, disalin ke drive lain. Tahan Ctrl untuk selalu menyalin.
- Klik dua kali untuk membuka file. File di dalam ZIP dan lampiran email perlu disimpan dulu.

## Privasi

- Semua data tersimpan di laptop Anda, di `%LOCALAPPDATA%\PersonalProductivityIsland\island.db`. Tidak ada akun, server, atau telemetri.
- Teks notifikasi hanya dibaca dari aplikasi yang Anda aktifkan, dan tidak disimpan.
- Equalizer membaca tingkat volume keluaran; suara tidak direkam.
- Untuk titik mikrofon dan kamera, Island hanya menanyakan ke Windows aplikasi mana yang memakainya. Island tidak pernah membuka keduanya, juga saat membisukan.
- Untuk efek kaca, Island membaca area kecil di belakangnya. Gambarnya hanya ada di memori.
  Karena itu pula Island tidak terlihat di tangkapan layar dan berbagi layar.

## Batasan

- Tampilan volume dan kecerahan bawaan Windows tetap muncul. Kecerahan monitor eksternal tidak terbaca.
- Tidak semua headset Bluetooth melaporkan baterainya ke Windows.

## Membangun dari kode

Perlu [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/gunturbagus/windows-island.git
cd windows-island
dotnet run --project PersonalProductivityIsland
```

`.\PersonalProductivityIsland\publish-win-x64.ps1` membuat EXE mandiri.
Uji, data sementara, dan cara merilis dijelaskan di [CONTRIBUTING.md](CONTRIBUTING.md). Riwayat perubahan ada di [CHANGELOG.md](CHANGELOG.md).

| Folder | Isi |
|---|---|
| `Motion/` | Pegas dan transisi konten |
| `Views/` | Halaman Musik, Timer, Tugas, Catatan, Rak file |
| `Controls/` | Jam analog, equalizer, cincin progres, bilah lagu, animasi siaga |
| `Services/` | Media, mikrofon dan kamera, notifikasi, audio, Bluetooth, kaca, database, tray |
| `PersonalProductivityIsland.Tests/` | Uji otomatis |

## Lisensi

[MIT](LICENSE)
