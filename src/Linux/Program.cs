// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed class GtkContext : SynchronizationContext
{
    delegate int Idle(nint data);
    static readonly Idle dispatch = data =>
    {
        var handle = GCHandle.FromIntPtr(data);
        var work = (Action)handle.Target!;
        handle.Free();
        work();
        return 0;
    };
    [DllImport(Glib)] static extern uint g_idle_add(Idle callback, nint data);
    public override void Post(SendOrPostCallback d, object? state) =>
        g_idle_add(dispatch, GCHandle.ToIntPtr(GCHandle.Alloc((Action)(() => d(state)))));
}

internal static partial class Gtk
{
    [DllImport(LIB)] internal static extern bool gtk_init_check(nint argc, nint argv);
    [DllImport(LIB)] internal static extern void gtk_main();
    [DllImport(LIB)] internal static extern void gtk_main_quit();
    [DllImport(LIB)] internal static extern nint gtk_window_new(int type);
    [DllImport(LIB)] internal static extern void gtk_window_set_title(nint w, string text);
    [DllImport(LIB)] internal static extern void gtk_window_set_default_size(nint w, int width, int height);
    [DllImport(LIB)] internal static extern bool gtk_window_set_icon_from_file(nint w, string path, nint error);
    [DllImport(LIB)] internal static extern void gtk_window_present(nint w);
    [DllImport(LIB)] internal static extern bool gtk_widget_get_mapped(nint widget);
    [DllImport(LIB)] internal static extern uint gtk_main_level();
    [DllImport(LIB)] internal static extern int gtk_dialog_run(nint dialog);
    [DllImport(LIB)] static extern nint gtk_message_dialog_new(nint parent, int flags, int type, int buttons,
        string format, string value);
    [DllImport(LIB)] static extern void gtk_dialog_set_default_response(nint dialog, int response);
    [DllImport("libgdk-3.so.0")] internal static extern bool gdk_event_get_keyval(nint ev, out uint key);
    [DllImport("libgdk-3.so.0")] internal static extern nint gdk_screen_get_default();

    internal static bool Message(nint owner, string text, bool question = false)
    {
        var dialog = gtk_message_dialog_new(owner, 3, question ? 2 : 0, question ? 4 : 1, "%s", text);
        gtk_window_set_title(dialog, "JAM WorkSpaces");
        if (question) gtk_dialog_set_default_response(dialog, -9);
        var result = gtk_dialog_run(dialog);
        gtk_widget_destroy(dialog);
        return result == -8;
    }
}

internal static class Program
{
    const string ApplicationId = "io.github.JramJAM.WorkSpaces";
    [DllImport(Glib)] static extern void g_set_prgname(string text);
    [DllImport(Glib)] static extern void g_set_application_name(string text);

    internal static int Main(string[] args)
    {
        if (!OperatingSystem.IsLinux()) return 1;
        if (args.Length != 0 && args is not ["--smoke-test"]) return 2;
        // GTK 3 uses the program name for xdg_toplevel.set_app_id. Otherwise
        // every framework-dependent .NET app appears to the compositor as dotnet.
        g_set_prgname(ApplicationId);
        g_set_application_name("JAM WorkSpaces");
        if (!NativeLibrary.TryLoad(LIB, out var handle))
        {
            Console.Error.WriteLine("GTK 3 is required. Install the prerequisites listed in app/README.md.");
            return 1;
        }
        NativeLibrary.Free(handle);
        if (!gtk_init_check(0, 0))
        {
            Console.Error.WriteLine("Open JAM WorkSpaces from a Linux graphical desktop.");
            return 1;
        }
        SynchronizationContext.SetSynchronizationContext(new GtkContext());
        if (args.Length != 0) return SmokeTest();

        // GTK forwards repeat launches on the session bus. The profile lock
        // also protects sessions without a bus and concurrent desktops.
        nint app = gtk_application_new(ApplicationId, 0);
        MainWindow? ui = null;
        FileStream? instance = null;
        int result = 0;
        On(app, "activate", () =>
        {
            if (ui != null) { ui.Present(); return; }
            try
            {
                var folder = Store.DefaultFolder;
                if (!Store.IsLocalProfile(folder)) throw new IOException();
                if (!OperatingSystem.IsLinux()) return;
                Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                instance = Acquire(folder);
                if (instance == null) { result = 1; return; }
                ui = new MainWindow(new Store(folder), new Desktop(), application: app);
                ui.StartTray();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Message(0, "Can't open the jam-workspaces settings folder. Check your configuration directory and permissions.");
                result = 1;
            }
        });
        try
        {
            int code = g_application_run(app, 0, 0);
            return code == 0 ? result : code;
        }
        finally
        {
            instance?.Dispose();
            g_object_unref(app);
        }
    }

    [DllImport(LIB)] static extern nint gtk_application_new(string id, int flags);
    [DllImport("libgio-2.0.so.0")] static extern int g_application_run(nint app, int argc, nint argv);

    static int SmokeTest()
    {
        var temporary = Directory.CreateTempSubdirectory("jam-workspaces-");
        try
        {
            var store = new Store(temporary.FullName);
            var ui = new MainWindow(store, new Desktop());
            On(ui.Window, "destroy", gtk_main_quit);
            Enable(ui.Window, false);
            int result = 1;
            async void Verify()
            {
                for (int i = 0; i < 50 && !gtk_widget_get_mapped(ui.Window); i++) await Task.Delay(100);
                await Task.Delay(250);
                if (gtk_widget_get_mapped(ui.Window) && ui.IconLoaded && ui.HomeVisible && AppLicense.Text.Length > 0 &&
                    store.Appearance.CheckFreshProfile()) result = 0;
                if (result == 0) Console.WriteLine($"GTK display: {MainWindow.DisplayType}");
                gtk_widget_destroy(ui.Window);
            }
            Verify();
            gtk_main();
            return result;
        }
        finally { temporary.Delete(true); }
    }

    static FileStream? Acquire(string folder)
    {
        try { return File.Open(Path.Combine(folder, ".instance"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException)
        {
            Message(0, "Can't lock the settings folder. If JAM WorkSpaces is open, use its window or tray icon. Otherwise check folder access.");
            return null;
        }
    }
}
