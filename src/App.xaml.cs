// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;

namespace Jam;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Verify the packaged launcher without opening a profile or competing for the live mutex.
        if (e.Args is ["--smoke-test"])
        {
            var temporary = System.IO.Directory.CreateTempSubdirectory("WorkSpacesSmoke-");
            Exit += (_, _) => temporary.Delete(true);
            var store = new Store(temporary.FullName);
            var sample = new MainWindow(store, new Desktop())
                { IsEnabled = false, ShowActivated = false };
            sample.ContentRendered += (_, _) => Shutdown(sample.OpenThemes.IsVisible &&
                sample.SwitchAppearance.IsVisible && store.Appearance.Themes.Count == 26 &&
                store.Appearance.CreatePreviews(false).Count(p => p.Alternate != null) == 13 && AppLicense.Text.Length > 0 ? 0 : 1);
            sample.Show();
            return;
        }
        // Share the original mutex so both versions cannot write the same layouts concurrently.
        var single = new Mutex(true, @"Local\JAM.Workspace.Desktop", out bool first);
        const string showEvent = @"Local\JAM.Workspace.Show";
        if (!first)
        {
            if (EventWaitHandle.TryOpenExisting(showEvent, out var existing))
            {
                using (existing) existing.Set();
            }
            else MessageBox.Show("JAM WorkSpaces is already open. Switch to it using the taskbar.", "JAM WorkSpaces");
            single.Dispose();
            Shutdown();
            return;
        }
        var folder = Store.DefaultFolder;
        if (!Store.IsLocalProfile(folder))
        {
            MessageBox.Show("Windows local app data is unavailable. Check your profile and try again.", "JAM WorkSpaces");
            single.Dispose();
            Shutdown();
            return;
        }
        var window = new MainWindow(new Store(folder), new Desktop());
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, showEvent);
        var waiter = ThreadPool.RegisterWaitForSingleObject(show, (_, _) =>
            Dispatcher.BeginInvoke(window.ShowFromTray), null, Timeout.Infinite, false);
        Exit += (_, _) =>
        {
            waiter.Unregister(null);
            show.Dispose();
            single.Dispose();
        };

        window.Show();
        window.StartTray();
    }
}
