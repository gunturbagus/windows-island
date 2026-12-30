using System.Windows;

namespace PersonalProductivityIsland;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if DEBUG
        if (e.Args is ["--snapshots", var folder])
        {
            Snapshots.Run(folder);
            Shutdown();
            return;
        }
#endif
        _singleInstance = new Mutex(true, @"Local\PersonalProductivityIsland.v3", out var isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }
        new MainWindow().Show();
    }
}
