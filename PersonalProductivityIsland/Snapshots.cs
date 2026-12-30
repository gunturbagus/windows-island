#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PersonalProductivityIsland.Services;

namespace PersonalProductivityIsland;

/// <summary>Renders every island state to PNG files, without showing a window or capturing the screen.</summary>
internal static class Snapshots
{
    public static void Run(string folder)
    {
        if (Environment.GetEnvironmentVariable("ISLAND_DATA_DIR") is null)
            throw new InvalidOperationException("Set ISLAND_DATA_DIR to a temporary folder first.");
        folder = Path.GetFullPath(folder);
        Directory.CreateDirectory(folder);

        var window = new MainWindow();
        var root = (FrameworkElement)window.Content;
        window.Content = null;
        // Detached from the window, so inherited text settings are supplied here.
        var stage = new System.Windows.Controls.Border
        {
            Child = root, UseLayoutRounding = true,
            Background = new LinearGradientBrush(Color.FromRgb(0x5B, 0x7C, 0xA8), Color.FromRgb(0xD9, 0xB3, 0x9A), 60)
        };
        System.Windows.Documents.TextElement.SetFontFamily(stage, (FontFamily)Application.Current.FindResource("TextFont"));

        var art = MakeArt();
        var song = new NowPlaying("Contoh judul lagu yang cukup panjang", "Nama artis", "demo", true, true,
            TimeSpan.FromSeconds(83), TimeSpan.FromSeconds(214), DateTimeOffset.Now, art, MediaService.AccentOf(art));

        void Shot(string name)
        {
            window.SnapMotion();
            Save(stage, Path.Combine(folder, name + ".png"));
        }

        window.SetPreview(null); Shot("01-idle");
        window.PreviewLine(); Shot("21-line");
        for (var scene = 0; scene < Controls.StandbyScene.Count; scene++)
            for (var part = 0; part < 8; part++) { window.PreviewScene(scene, (part + 0.5) / 8); Shot($"22-scene-{scene}-{part}"); }
        window.EndPreviewScene();
        window.SetPreview(null, true); Shot("02-idle-hover");
        SensorUse Use(string name, bool microphone, bool camera) => new(name, name, microphone, camera, DateTime.Now.AddSeconds(-760));
        window.PreviewSensors(); window.PreviewSensors(Use("Zoom", true, false)); window.EndPreviewAlert(); Shot("02c-sensor-idle-hover");
        window.SetPreview(null); Shot("02b-sensor-idle"); window.PreviewSensors(Use("Zoom", true, true)); window.EndPreviewAlert(); Shot("02d-both-idle"); window.SetPreview(null, true); Shot("02e-both-hover"); window.SetPreview(null); window.PreviewSensors();
        window.SetPreview(song); Shot("03-music");
        window.SetPreview(song, true); Shot("04-music-hover");
        window.StartPreviewTimer(TimeSpan.FromMinutes(25));
        window.SetPreview(song); Shot("05-music-and-timer");
        window.SetPreview(null); Shot("06-timer");
        window.Open(IslandPage.Timer); Shot("07-timer-open");
        window.StopPreviewTimer(); Shot("08-timer-setup");
        window.PreviewTimerSetup("3 menit", "Mi instan", true); window.PreviewTimerSetup("50", "Belajar kalkulus", true);
        window.PreviewTimerSetup("1 jam 20", "Cuci baju", false); Shot("08b-timer-typed");
        window.PreviewTimerSetup("1:7", "", false); Shot("08c-timer-invalid"); window.PreviewTimerSetup("25", "", false);
        window.PreviewNamedTimer(); Shot("08d-timer-named"); window.StopPreviewTimer();
        window.Open(IslandPage.Media); Shot("09-music-empty");
        window.SetPreview(song); Shot("10-music-open");
        window.Open(IslandPage.Tasks); Shot("11-tasks-empty");
        LocalDatabase.AddTask("Kirim laporan mingguan", DateTime.Now.AddMinutes(40));
        LocalDatabase.AddTask("Bayar tagihan internet", DateTime.Now.AddHours(-3));
        LocalDatabase.AddTask("Rapikan folder proyek", DateTime.Now.AddDays(2));
        LocalDatabase.AddTask("Minum vitamin", DateTime.Today.AddDays(1).AddHours(7), Models.Repeat.Daily);
        window.ReloadTasks(); Shot("12-tasks");
        window.PreviewTaskText("Rapat tim besok jam 2"); Shot("12b-typed");
        window.PreviewTaskText("Bayar listrik 12 jan 09.30"); Shot("12c-date");
        window.PreviewTaskText("Bayar listrik tiap tanggal 12 jam 9 pagi"); Shot("12d-repeat");
        window.PreviewTaskText("");
        window.Open(IslandPage.Notes); Shot("13-notes");
        window.Open(IslandPage.Shelf); Shot("13b-shelf-empty");
        window.PreviewShelf([Path.Combine(folder, "01-idle.png"), Environment.ProcessPath!, folder, Path.Combine(AppContext.BaseDirectory, "PersonalProductivityIsland.deps.json")]);
        Thread.Sleep(2500); // Thumbnails load in the background.
        Shot("13c-shelf");
        window.Collapse();
        window.SetPreview(null); Shot("14-deadline");
        window.PreviewAlert(); Shot("15-alert"); window.EndPreviewAlert();
        window.PreviewMessage(0, "Contoh kontak", "Halo, jadi ketemu jam berapa?"); Shot("15b-whatsapp"); window.EndPreviewAlert();
        window.PreviewMessage(1, "Contoh grup", "Budi: rapatnya pindah ke jam 3 ya"); Shot("15c-telegram"); window.EndPreviewAlert();
        window.PreviewMessage(2, "Contoh pengirim", "Tagihan bulan Januari \u00B7 Terlampir tagihan untuk"); Shot("15d-email"); window.EndPreviewAlert();
        window.PreviewHeadset("Contoh headset", null); window.PreviewHeadset("Contoh headset", 80); Shot("15e-headset"); window.EndPreviewAlert();
        window.PreviewLowBattery("Laptop", 20, 47 * 60); Shot("15f-battery"); window.EndPreviewAlert();
        window.PreviewLowBattery("Contoh headset", 10, -1); Shot("15g-headset-battery"); window.EndPreviewAlert();
        window.PreviewDeadline(); Shot("16b-deadline-alert"); window.EndPreviewAlert();
        window.PreviewVolume(0.62, false); Shot("16c-volume"); window.PreviewVolume(0.2, true); Shot("16d-muted"); window.PreviewBrightness(0.4); Shot("16e-brightness"); window.EndPreviewVolume();
        window.SetPreview(null); window.PreviewSensors();
        window.PreviewSensors(Use("Zoom", true, true)); Shot("19-sensor-alert"); window.EndPreviewAlert(); Shot("19b-camera");
        window.PreviewSensors(Use("Zoom", true, false)); Shot("19c-microphone");
        window.PreviewSensors(Use("Zoom", false, true)); window.EndPreviewAlert(); Shot("19g-camera-only");
        window.StopPreviewTimer(); window.SetPreview(null, true); Shot("19d-hover");
        window.SetPreview(song); Shot("19e-music"); window.SetPreview(song, true); Shot("19f-music-hover");
        window.SetPreview(null); window.PreviewSensors();
        window.PreviewMute(false, false);
        window.PreviewSensors(Use("Zoom", true, true)); window.EndPreviewAlert();
        window.SetPreview(null, true); window.PreviewOverMicrophone(true); Shot("20a-over"); window.PreviewOverMicrophone(false);
        window.PreviewMute(true, true); Shot("20b-muted-hover"); window.SetPreview(null); Shot("20c-muted-both");
        window.SetPreview(song); Shot("20d-muted-music"); window.SetPreview(null);
        window.PreviewSensors(); Shot("20e-muted-nobody"); window.SetPreview(null, true); Shot("20f-muted-nobody-hover"); window.SetPreview(null);
        window.PreviewSensors(Use("Telegram", true, false)); Shot("20g-starts-muted"); window.EndPreviewAlert();
        window.PreviewMuteAlert(true); Shot("20h-alert-muted"); window.EndPreviewAlert();
        window.PreviewMuteAlert(false); Shot("20i-alert-on"); window.EndPreviewAlert(); window.PreviewSensors();
        window.PreviewActionAlert(); Shot("16-alert-action"); window.EndPreviewAlert();

        window.SetPreviewAlign(0); window.Open(IslandPage.Media); Shot("17-left"); window.Collapse();
        window.SetPreviewAlign(1); window.Open(IslandPage.Media); Shot("18-right"); window.Collapse();
        window.SetPreviewAlign(0.5);

        window.SetPreview(null); window.SnapMotion();
        window.SetPreview(null, true);
        for (var i = 0; i < 8; i++)
        {
            for (var f = 0; f < 3; f++) window.AdvanceMotion(1.0 / 60);
            Save(stage, Path.Combine(folder, $"hover-{i}.png"));
        }

        // The opening motion, frame by frame.
        window.SetPreview(song); window.SnapMotion();
        window.Open(IslandPage.Media);
        for (var i = 0; i < 8; i++)
        {
            for (var f = 0; f < 3; f++) window.AdvanceMotion(1.0 / 60);
            Save(stage, Path.Combine(folder, $"motion-{i}.png"));
        }
    }

    private static void Save(FrameworkElement stage, string path)
    {
        var size = new Size(860, 480);
        for (var pass = 0; pass < 2; pass++)
        {
            stage.Measure(size);
            stage.Arrange(new Rect(size));
            stage.UpdateLayout();
            stage.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        }
        var bitmap = new RenderTargetBitmap(1290, 720, 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(stage);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static BitmapSource MakeArt()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x1B, 0x2A, 0x6B), Color.FromRgb(0xE8, 0x4A, 0x7F), 45), null, new Rect(0, 0, 192, 192));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0xC8, 0x6B)), null, new Point(120, 78), 40, 40);
        }
        var bitmap = new RenderTargetBitmap(192, 192, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
#endif
