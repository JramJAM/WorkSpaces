using System.Windows;

namespace Jam;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var single = new Mutex(true, @"Local\JAM.Workspace.Desktop", out bool first);
        if (!first)
        {
            MessageBox.Show("JAM Workspace is already open. Switch to it using the taskbar.", "JAM Workspace");
            single.Dispose();
            Shutdown();
            return;
        }
        var folder = Store.DefaultFolder;
        if (!Store.IsLocalProfile(folder))
        {
            MessageBox.Show("Windows local app data is unavailable. Check your profile and try again.", "JAM Workspace");
            single.Dispose();
            Shutdown();
            return;
        }
        var window = new MainWindow(new Store(folder), new Desktop());
        Exit += (_, _) => single.Dispose();

        window.Show();
    }
}
