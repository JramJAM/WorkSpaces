// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using Jam;
using static Jam.Gtk;

static partial class Program
{
    // The test panel disconnects after reading the exported menu.
    static void IndicatorTest()
    {
        if (Environment.GetEnvironmentVariable("JAM_WS_TEST_PANEL") != "1" ||
            !gtk_init_check(0, 0) || MainWindow.DisplayType != "GdkWaylandDisplay")
            throw new InvalidOperationException("Run the private indicator test on a Wayland display.");
        SynchronizationContext.SetSynchronizationContext(new GtkContext());
        var folder = Directory.CreateTempSubdirectory("jam-ws-indicator-");
        try
        {
            var ui = new MainWindow(new Store(folder.FullName), new Fake(), true);
            Exception? error = null;
            async void Exercise()
            {
                await Task.Yield();
                try
                {
                    ui.StartTray();
                    for (int i = 0; i < 100 && !ui.TrayAvailable; i++) await Task.Delay(100);
                    Check(ui.TrayAvailable, "native Wayland indicator connected");
                    ui.Hide();
                    Check(!gtk_widget_get_mapped(ui.Window), "hidden to the indicator");
                    for (int i = 0; i < 100 && (ui.TrayAvailable || !gtk_widget_get_mapped(ui.Window)); i++)
                        await Task.Delay(100);
                    Check(!ui.TrayAvailable && gtk_widget_get_mapped(ui.Window), "panel exit restores the window");
                }
                catch (Exception e) { error = e; }
                finally { gtk_widget_destroy(ui.Window); gtk_main_quit(); }
            }
            Exercise();
            gtk_main();
            if (error != null) throw error;
        }
        finally { folder.Delete(true); }
    }
}
