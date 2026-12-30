using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PersonalProductivityIsland.Services;

internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;

    public TrayIcon(Action open, Action<bool> setHidden, Action<MessageSource, bool> setShowsMessages, Action<bool> setShowsSensors,
        Func<bool> isMuted, Action<bool> setMuted, string? muteShortcut,
        Action<string, bool> setStandby, Action playScene, Action exit)
    {
        // Closing keeps the icon, so the island can always be brought back from here.
        var hidden = false;
        var toggle = new ToolStripMenuItem("Tutup island");
        void SetHidden(bool value)
        {
            hidden = value;
            toggle.Text = hidden ? "Tampilkan island" : "Tutup island";
            setHidden(hidden);
        }
        toggle.Click += (_, _) => SetHidden(!hidden);

        var startup = new ToolStripMenuItem("Jalankan saat Windows menyala") { CheckOnClick = true };
        startup.Click += (_, _) => Launcher.RunsAtStartup = startup.Checked;

        var messages = MessageSource.All.Select(source =>
        {
            var item = new ToolStripMenuItem(source.MenuText) { CheckOnClick = true, Tag = source };
            item.Click += (_, _) => setShowsMessages(source, item.Checked);
            return item;
        }).ToArray();

        var sensors = new ToolStripMenuItem("Tampilkan pemakaian mikrofon dan kamera") { CheckOnClick = true };
        sensors.Click += (_, _) => setShowsSensors(sensors.Checked);

        var mute = new ToolStripMenuItem("Bisukan mikrofon") { ShortcutKeyDisplayString = muteShortcut };
        mute.Click += (_, _) => setMuted(!mute.Checked);

        var line = new ToolStripMenuItem("Kecilkan menjadi garis") { CheckOnClick = true };
        line.Click += (_, _) => setStandby(Standby.LineSetting, line.Checked);
        var scenes = new ToolStripMenuItem("Animasi acak tiap beberapa menit") { CheckOnClick = true };
        scenes.Click += (_, _) => setStandby(Standby.SceneSetting, scenes.Checked);
        var standby = new ToolStripMenuItem("Saat siaga");
        standby.DropDownItems.AddRange([line, scenes, new ToolStripMenuItem("Putar satu animasi sekarang", null, (_, _) => playScene())]);

        var menu = new ContextMenuStrip();
        menu.Opening += (_, _) =>
        {
            startup.Checked = Launcher.RunsAtStartup;
            sensors.Checked = SensorWatcher.IsEnabled;
            mute.Checked = isMuted();
            line.Checked = Standby.UsesLine;
            scenes.Checked = Standby.PlaysScenes;
            foreach (var item in messages)
                item.Checked = ((MessageSource)item.Tag!).IsEnabled;
        };
        menu.Items.Add(toggle);
        menu.Items.Add(mute);
        menu.Items.AddRange(messages);
        menu.Items.Add(sensors);
        menu.Items.Add(standby);
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Matikan total (ikon ikut hilang)", null, (_, _) => exit());

        _icon = new NotifyIcon { Icon = Draw(), Text = "Island (Ctrl+Alt+Spasi)", ContextMenuStrip = menu, Visible = true };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            SetHidden(false);
            open();
        };
    }

    private static Icon Draw()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        using (var outline = new Pen(Color.White, 2.5f))
        using (var pill = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            pill.AddArc(2, 8, 15, 15, 90, 180);
            pill.AddArc(14, 8, 15, 15, 270, 180);
            pill.CloseFigure();
            g.FillPath(Brushes.Black, pill);
            g.DrawPath(outline, pill);
            g.FillEllipse(Brushes.White, 19, 12.5f, 6, 6);
        }
        return Icon.FromHandle(bitmap.GetHicon()); // Lives as long as the app.
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
