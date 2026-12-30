# Berkontribusi

Perlu Windows dan [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project PersonalProductivityIsland
dotnet test
```

Hanya satu Island yang bisa berjalan. Matikan yang terpasang lewat menu tray sebelum menjalankan dari kode.

## Memakai data sementara

`ISLAND_DATA_DIR` membuat Island memakai folder lain, sehingga catatan dan tugas Anda tidak tersentuh:

```powershell
$env:ISLAND_DATA_DIR = "$env:TEMP\island-dev"
dotnet run --project PersonalProductivityIsland
```

Dengan variabel yang sama, build Debug bisa merender semua tampilan ke PNG tanpa membuka jendela:

```powershell
dotnet run --project PersonalProductivityIsland -- --snapshots "$env:TEMP\island-snapshots"
```

## Merilis versi baru

1. Naikkan `<Version>` di `PersonalProductivityIsland/PersonalProductivityIsland.csproj`.
2. Tambahkan bagian `## x.y.z: Judul` di `CHANGELOG.md`. Isinya menjadi catatan rilis.
3. Commit dan push, lalu buat tag dengan nomor yang sama:

   ```powershell
   git tag v3.9.2
   git push origin v3.9.2
   ```

GitHub Actions menjalankan uji, membuat EXE, dan menerbitkannya di halaman Releases.
Rilis dibatalkan bila tag tidak cocok dengan versi proyek atau catatan perubahannya belum ada.
