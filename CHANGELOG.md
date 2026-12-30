# Changelog

## 3.11.0: Siaga yang tidak mengganggu

- Saat tidak ada yang ditampilkan, pil mengecil menjadi garis tipis di tepi atas dan meneruskan klik ke jendela di bawahnya.
- Tiap 3 sampai 6 menit muncul satu animasi acak: kucing jalan, kucing tidur, robot, sirkuit, roket, atau ular piksel.
- Keduanya bisa dimatikan dari menu tray, di **Saat siaga**.

## 3.10.0: Mikrofon, kamera, dan timer baru

- Timer bisa diatur bebas dengan memutar dial atau mengetik, dan bisa disimpan dengan nama sendiri.
- Timer yang berjalan bisa ditambah 1 atau 5 menit, atau diulang dari awal.
- Titik oranye di pil saat ada aplikasi yang memakai mikrofon, hijau saat memakai kamera, dan keduanya bila bersamaan.
- Nama aplikasinya tampil saat mulai dipakai. Arahkan kursor ke pil untuk melihat nama dan lamanya.
- Bisa dimatikan dari menu tray.
- Mikrofon bisa dibisukan untuk semua aplikasi dengan mengeklik ikonnya di pil, Ctrl+Alt+K, atau menu tray.

## 3.9.2: Rilis publik pertama

- Memperbarui pustaka SQLite untuk menutup celah keamanan GHSA-2m69-gcr7-jv3q.
- Uji otomatis untuk pembaca deadline, tugas berulang, peringatan baterai, sumber pesan, dan database.

## 3.9.1: Headset kabel

- Headset yang dicolokkan ke jack audio atau USB juga tampil di island.

## 3.9.0: Status perangkat

- Headset atau speaker Bluetooth yang tersambung tampil di island, beserta baterainya bila dilaporkan ke Windows.
- Peringatan saat baterai laptop atau headset tersisa 20% dan 10%.

## 3.8.0: Rak file

- Seret file atau folder ke island untuk menaruhnya sementara, lalu seret keluar ke folder atau aplikasi lain.
- "Seret semua" membawa seluruh isi rak sekaligus. Isi rak tetap ada setelah island dimulai ulang.

## 3.7.1: Gmail

- Email baru dari Gmail tampil di island bila Gmail dipasang sebagai aplikasi dari Chrome.

## 3.7.0: Telegram dan email

- Pesan Telegram dan email baru tampil di island, seperti WhatsApp.
- Menu tray: WhatsApp, Telegram, dan email bisa dinyalakan atau dimatikan sendiri-sendiri.

## 3.6.0: Kecerahan layar

- Perubahan kecerahan layar laptop tampil di island, seperti volume.

## 3.5.0: Tugas berulang dan volume

- Klik tugas untuk mengubah judul, tanggal, jam, atau pengulangannya.
- Tugas berulang: tulis `tiap senin`, `tiap hari kerja`, atau `tiap tanggal 12`, atau pilih di bawah kalender.
  Saat dicentang, tugas pindah ke jadwal berikutnya.
- Pengingat deadline bisa ditunda 10 menit.
- Perubahan volume tampil di island.

## 3.4.0: Kalender dan jam analog

- Tanggal dipilih dari kalender bulanan; titik oranye menandai hari yang sudah punya tugas.
- Jam diatur dengan menarik jarum jam dan menit. Jarum menit yang melewati angka 12 ikut memajukan jam.
- Jam yang sudah lewat hari ini otomatis menjadi siang/malamnya, atau besok.
- Pilihan jam cepat dan baris 7 hari dihapus.

## 3.3.0: Tugas lebih cepat

- Deadline bisa ditulis langsung di judul tugas dan dikenali otomatis.
- Pilihan 7 hari dan jam cepat sekali klik; jam bisa diubah dengan roda mouse.

## 3.2.0: Pesan WhatsApp

- Pesan baru dari aplikasi WhatsApp muncul di island; klik untuk membukanya.
- Menu tray: "Tampilkan pesan WhatsApp".

## 3.1.0: Kaca

- Latar kaca buram dengan border tipis, menggantikan hitam polos.
- Saat kursor diarahkan, tanggal dan judul muncul perlahan sementara jam bergeser ke samping.
- Island menempel di kiri atas, tengah, atau kanan atas setelah digeser.
- Gelembung kedua kini terpisah dari island secara menyatu.
- Menu tray: "Tutup island" menyisakan ikonnya; "Matikan total" mengakhiri aplikasi.

## 3.0.0: Fluid

- Jendela tetap diam; bentuk island digerakkan pegas, sehingga animasi bisa disela tanpa lompatan.
- Desain baru: hitam polos, sudut kontinu, warna hanya dari aktivitas (misalnya sampul lagu).
- Musik: judul, sampul, posisi, dan geser posisi dari sesi media Windows; equalizer mengikuti suara asli.
- Baru: timer, gelembung untuk aktivitas kedua, serta pemberitahuan deadline, timer, dan pengisian daya.
- Baru: ikon tray, opsi jalan saat startup, satu instans saja, sembunyi saat layar penuh.
- Ctrl+Alt+Spasi kini membuka/menutup island; menyembunyikannya lewat tray.
- Island menempel di atas layar dan hanya bisa digeser mendatar.
- Pemilih tanggal diganti tombol maju/mundur per hari.

## 2.0.0 — Frosted Liquid Glass & Classic Capsule Island

- **Frosted Liquid Glass Overhaul**:
  - Translucent multi-stop glass gradient background with specular glass top highlight.
  - Smooth corner radiuses (`18px` idle pill, `21px` peek preview, `28px` expanded dashboard).
  - High-precision glass borders with top specular reflection rim.
  - Soft ambient drop shadows for rich visual depth.
- **Classic Capsule Pill Idle State**:
  - Live clock indicator (`HH:mm`), dynamic pulsing status dot, and mini equalizer bars.
- **Two-Stage Fluid Interaction**:
  - Stage 1 (Idle): Discreet capsule pill (160×36px) centered at the top of the screen.
  - Stage 2 (Hover / Peek): Expands horizontally to 270×42px revealing date, quick status, and expand indicator.
  - Stage 3 (Click): Morphs into full 460×580px Glassmorphic Dashboard.
- **Segmented Pill Navigation**:
  - Modern floating pill tabs for Home, Spotify, WhatsApp, Notes, and Tasks.
- **Hero Hub Card & Redesigned Pages**:
  - Dynamic time-of-day greeting (Good Morning, Afternoon, Evening, Night).
  - Modern glass cards for Spotify, WhatsApp, Quick Notes, and To-Do list with pill badges.
  - Retained all SQLite database, hotkey, and auto-collapse capabilities.

## 1.1.0 — Stealth Mode

- Replaced the large idle bar with a tiny, low-opacity glass indicator.
- Hovering reveals a small `ISLAND` label; clicking opens the dashboard.
- Added global `Ctrl+Alt+Space` hide/show shortcut.
- Reduced auto-collapse delay to 8 seconds after the pointer leaves the expanded panel.
- The expanded panel stays open while the pointer remains over it.
- Saves the floating island position locally and restores it on next launch.
- Added generic local settings access to SQLite.
- Explicitly imports `System.IO` for database path and directory operations.
