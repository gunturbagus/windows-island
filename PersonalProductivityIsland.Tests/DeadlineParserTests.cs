using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland.Tests;

public class DeadlineParserTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 16, 0, 0); // A Wednesday

    /// <param name="due">Day and time, with "-" for a part that was not mentioned.</param>
    [Theory]
    [InlineData("rapat besok jam 2", "rapat", "2026-12-31 14:00")]
    [InlineData("rapat jam 9 pagi", "rapat", "2026-12-31 09:00")]
    [InlineData("Telpon ibu jam 7 malam", "Telpon ibu", "2026-12-30 19:00")]
    [InlineData("bayar listrik 5 januari", "bayar listrik", "2027-01-05 -")]
    [InlineData("lapor 12 jan 09.30", "lapor", "2027-01-12 09:30")]
    [InlineData("kumpul jumat 14:30", "kumpul", "2027-01-01 14:30")]
    [InlineData("kumpul hari jum'at", "kumpul", "2027-01-01 -")]
    [InlineData("senin depan presentasi", "presentasi", "2027-01-04 -")]
    [InlineData("rabu olahraga", "olahraga", "2027-01-06 -")]
    [InlineData("angkat jemuran 30 menit lagi", "angkat jemuran", "2026-12-30 16:30")]
    [InlineData("cek 2 jam lagi", "cek", "2026-12-30 18:00")]
    [InlineData("servis 3 hari lagi", "servis", "2027-01-02 -")]
    [InlineData("laporan minggu ini", "laporan minggu ini", "- -")]
    [InlineData("laporan mingguan", "laporan mingguan", "- -")]
    [InlineData("minggu depan ujian", "ujian", "2027-01-06 -")]
    [InlineData("beli 3 jam tangan", "beli 3 jam tangan", "- -")]
    [InlineData("Bayar 10.000", "Bayar 10.000", "- -")]
    [InlineData("transfer 15.50.000", "transfer 15.50.000", "- -")]
    [InlineData("update versi 3.10", "update versi 3.10", "- -")]
    [InlineData("ganti jam 25", "ganti jam 25", "- -")]
    [InlineData("besok", "besok", "2026-12-31 -")]
    [InlineData("tidur 23:15", "tidur", "2026-12-30 23:15")]
    [InlineData("alarm 02:00", "alarm", "2026-12-31 02:00")]
    [InlineData("makan jam 12 siang besok", "makan", "2026-12-31 12:00")]
    [InlineData("tahun baru 31 des", "tahun baru", "2026-12-31 -")]
    [InlineData("cuti 31 feb", "cuti 31 feb", "- -")]
    [InlineData("bahas marketing 3 markas", "bahas marketing 3 markas", "- -")]
    [InlineData("beli 2 mesin", "beli 2 mesin", "- -")]
    [InlineData("rapat pukul 08.00 lusa", "rapat", "2027-01-01 08:00")]
    [InlineData("cek tiap tanggal 40", "cek tiap tanggal 40", "- -")]
    [InlineData("cek setiap detail", "cek setiap detail", "- -")]
    [InlineData("rapat tiap 2 minggu", "rapat tiap 2 minggu", "- -")]
    public void Finds_day_and_time(string text, string title, string due)
    {
        var parsed = DeadlineParser.Parse(text, Now);
        Assert.Equal(title, parsed.Title);
        Assert.Equal(due, Describe(parsed));
    }

    [Theory]
    [InlineData("bayar listrik tiap tanggal 12", "bayar listrik", "2027-01-12 -", "Tiap tgl 12")]
    [InlineData("olahraga tiap senin jam 6 pagi", "olahraga", "2027-01-04 06:00", "Tiap Sen")]
    [InlineData("minum obat tiap malam jam 8", "minum obat", "2026-12-30 20:00", "Tiap hari")]
    [InlineData("Minum obat jam 8 setiap malam", "Minum obat", "2026-12-30 20:00", "Tiap hari")]
    [InlineData("jurnal tiap malam", "jurnal", "2026-12-30 20:00", "Tiap hari")]
    [InlineData("standup tiap hari kerja 09:00", "standup", "2026-12-31 09:00", "Hari kerja")]
    [InlineData("standup tiap hari jam 9 pagi", "standup", "2026-12-31 09:00", "Tiap hari")]
    [InlineData("lari tiap senin dan kamis jam 5 sore", "lari", "2026-12-31 17:00", "Tiap Sen, Kam")]
    [InlineData("lari tiap sabtu, minggu", "lari", "2027-01-02 -", "Tiap Sab, Min")]
    [InlineData("ibadah setiap hari minggu jam 7 pagi", "ibadah", "2027-01-03 07:00", "Tiap Min")]
    [InlineData("lapor tiap minggu", "lapor", "2026-12-30 -", "Tiap Rab")]
    [InlineData("lapor tiap minggu jam 9 pagi", "lapor", "2027-01-06 09:00", "Tiap Rab")]
    [InlineData("gaji tiap akhir bulan", "gaji", "2026-12-31 -", "Tiap tgl 31")]
    [InlineData("kos tiap bulan tgl 5", "kos", "2027-01-05 -", "Tiap tgl 5")]
    [InlineData("kos tiap bulan 5 jan", "kos", "2027-01-05 -", "Tiap tgl 5")]
    [InlineData("sholat tiap jum'at 12:00", "sholat", "2027-01-01 12:00", "Tiap Jum")]
    public void Finds_repetition(string text, string title, string due, string repeat)
    {
        var parsed = DeadlineParser.Parse(text, Now);
        Assert.Equal(title, parsed.Title);
        Assert.Equal(due, Describe(parsed));
        Assert.Equal(repeat, parsed.Repeat.Label);
    }

    [Theory]
    [InlineData("17", "17:00")]
    [InlineData("1730", "17:30")]
    [InlineData("17.30", "17:30")]
    [InlineData("9:05", "09:05")]
    [InlineData("930", "09:30")]
    [InlineData("24", null)]
    [InlineData("1299", null)]
    [InlineData("", null)]
    [InlineData("ab", null)]
    public void Reads_typed_time(string text, string? expected) =>
        Assert.Equal(expected, DeadlineParser.ParseTime(text)?.ToString(@"hh\:mm"));

    private static string Describe(ParsedDeadline parsed) =>
        $"{parsed.Day?.ToString("yyyy-MM-dd") ?? "-"} {parsed.Time?.ToString(@"hh\:mm") ?? "-"}";
}
