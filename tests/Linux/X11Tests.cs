// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;

namespace Jam;

internal static class X11Tests
{
    const string Xcb = "libxcb.so.1";
    [DllImport(Xcb)] static extern nint xcb_connect(nint display, out int screen);
    [DllImport(Xcb)] static extern void xcb_disconnect(nint connection);
    [DllImport(Xcb)] static extern int xcb_flush(nint connection);
    [DllImport(Xcb)] static extern uint xcb_generate_id(nint connection);
    [DllImport(Xcb)] static extern uint xcb_create_window(nint connection, byte depth, uint id, uint parent,
        short x, short y, ushort width, ushort height, ushort border, ushort kind, uint visual, uint mask, nint values);
    [DllImport(Xcb)] static extern uint xcb_map_window(nint connection, uint window);
    [DllImport(Xcb)] static extern uint xcb_destroy_window(nint connection, uint window);
    [DllImport(Xcb)] static extern uint xcb_change_property(nint connection, byte mode, uint window,
        uint property, uint type, byte format, uint length, uint[] values);

    sealed class Fixtures : Desktop
    {
        internal override Live[] Scan() => Native.Scan(Environment.ProcessId);
        internal override bool Launch(AppId app) => throw new InvalidOperationException("Unexpected launch");
    }

    static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    internal static void RequirePrivateDisplay()
    {
        string display = Environment.GetEnvironmentVariable("DISPLAY") ?? "";
        if (!display.StartsWith(':') || !int.TryParse(display[1..].Split('.')[0], out int number) || number <= 0 ||
            !int.TryParse(File.ReadAllText($"/tmp/.X{number}-lock"), out int server) ||
            Path.GetFileName(new FileInfo($"/proc/{server}/exe").LinkTarget) != "Xvfb")
            throw new InvalidOperationException("Use a private Xvfb display with Openbox for --x11.");
    }

    internal static void RunOnGtkThread()
    {
        RequirePrivateDisplay();
        if (!Gtk.gtk_init_check(0, 0)) throw new InvalidOperationException("No test display");
        SynchronizationContext.SetSynchronizationContext(new GtkContext());
        Exception? failure = null;
        async void Exercise()
        {
            await Task.Yield();
            try { await Run(); }
            catch (Exception e) { failure = e; }
            finally { if (Gtk.gtk_main_level() != 0) Gtk.gtk_main_quit(); }
        }
        Exercise();
        Gtk.gtk_main();
        if (failure != null) throw failure;
    }

    // Filter by both PID and fixture IDs. The GTK test window itself
    // belongs to this process and must never become a restore target.
    sealed class SelectedWindows(uint first, uint second) : Desktop
    {
        internal override Live[] Scan() => Native.Scan(Environment.ProcessId)
            .Where(w => w.Handle == first || w.Handle == second).ToArray();
        internal override bool Launch(AppId app) => throw new InvalidOperationException("Unexpected launch");
    }

    static async Task EditorRoundTrip(uint first, uint second)
    {
        var folder = Directory.CreateTempSubdirectory("jam-ws-integration-");
        var desktop = new SelectedWindows(first, second);
        var store = new Store(folder.FullName);
        var ui = new MainWindow(store, desktop);
        try
        {
            await ui.Edit(null, true);
            var editor = ui.Editor!;
            Check(editor.Result.Length == 2, "GTK capture failed");
            var original = editor.Result[0];
            Check(editor.Nudge(-32, -24, true), "GTK resize failed");
            var draft = editor.Result[0];
            SetName(ui.NameEntry, "Fixture");
            ui.SaveDraft!();
            Check(store.Load().Single().Windows[0].Bounds == draft.Bounds, "GTK save failed");
            Live ReadWindow() => desktop.Scan().Single(w => w.Handle == original.Handle);
            await ui.Run(ui.Layouts.Single());
            Check(ReadWindow().Bounds == draft.Bounds && ui.HomeVisible, "GTK apply failed");
            await ui.Run(ui.Layouts.Single());
            Check(ReadWindow() == original && ui.HomeVisible, "GTK undo failed");
            Console.WriteLine("GTK capture, edit, save, apply and undo passed on owned X11 windows.");
        }
        finally
        {
            Gtk.gtk_widget_destroy(ui.Window);
            folder.Delete(true);
        }
    }

    [DllImport(Gtk.LIB, EntryPoint = "gtk_entry_set_text")] static extern void SetName(nint entry, string name);

    static async Task Run()
    {
        RequirePrivateDisplay();
        using var x = new X11Connection();
        Check(x.Root != 0 && x.Managed && x.HasIdentity, "XRes or EWMH unavailable. " + Native.Notice);
        Check(!Native.CanMatchByApp(new("/usr/bin/python3.12", "")) &&
            !Native.CanMatchByApp(new("/usr/lib/dotnet/dotnet", "")) &&
            !Native.Launch(new("/tmp/untrusted", "")) && !Native.Launch(new("/usr/bin/bash", "")),
            "Unsafe fallback allowed");
        var desktop = new Fixtures();
        var screens = desktop.Displays();
        Check(MonitorProfiles.Identifiable(screens) && screens.Any(s => s.Primary && s.Work.Valid && s.Id != "X11-root"),
            "Missing RandR monitor or work area");
        nint connection = xcb_connect(0, out _);
        try
        {
            uint Create(uint parent = 0, string? property = null, uint value = 0)
            {
                uint id = xcb_generate_id(connection);
                xcb_create_window(connection, 0, id, x.Root, 0, 0, 300, 180, 0, 1, 0, 0, 0);
                if (parent != 0) // WM_TRANSIENT_FOR = 68, WINDOW = 33
                    xcb_change_property(connection, 0, id, 68, 33, 32, 1, [parent]);
                if (property != null)
                    xcb_change_property(connection, 0, id, x.Atom(property), 6, 32, 1, [value]);
                xcb_map_window(connection, id);
                xcb_flush(connection);
                return id;
            }

            uint otherDesktop = Create(property: "_NET_WM_DESKTOP", value: 1);
            uint falsePid = Create(property: "_NET_WM_PID", value: (uint)Environment.ProcessId + 1);
            uint first = Create(), second = Create();
            uint transient = Create(first);
            for (int wait = 0; wait < 40 && desktop.Scan().Length != 2; wait++) await Task.Delay(50);
            var captured = desktop.Scan();
            Check(captured.Length == 2 && captured.All(w => w.Started > 0 && w.Handle != transient &&
                w.Handle != otherDesktop && w.Handle != falsePid &&
                w.Pid == Environment.ProcessId && Native.IsValid(w.App)), "Failed to identify just the owned normal windows");
            Check(!Native.Scan().Any(w => w.Pid == Environment.ProcessId), "Self exclusion failed");
            xcb_destroy_window(connection, transient);
            xcb_destroy_window(connection, falsePid);
            xcb_destroy_window(connection, otherDesktop);
            xcb_flush(connection);
            Live Read(uint id) => desktop.Scan().Single(w => w.Handle == id);
            var a = Read(first);
            var b = Read(second);
            Box target = new(57, 79, 390, 255);
            var token = CancellationToken.None;
            Check(!await Native.PlaceAsync(a with { Started = a.Started + 1 }, target, false, token) &&
                !await Native.PlaceAsync(a with { Pid = a.Pid + 1 }, target, false, token) && Read(first) == a,
                "Stale identity accepted");
            try
            {
                await Native.PlaceAsync(a, target, false, new CancellationToken(true));
                throw new InvalidOperationException("Cancellation ignored");
            }
            catch (OperationCanceledException) { }
            Check(Read(first) == a, "Cancelled operation changed a window");

            var status = new Progress<string>();
            var layout = MonitorProfiles.Create("Fixture", [a with { Bounds = target }], true, screens);
            var restore = new Restore(desktop, 0);
            var results = await restore.Run(layout, status, token);
            Check(results is [{ Placed: true }] && Read(first).Bounds == target, "Restore failed");
            Check(restore.FocusResults is [{ Placed: true }] && Read(second).Minimized, "Focus did not minimize");
            var undone = await restore.Undo.Run(status, token);
            Check(undone.Count == 2 && undone.All(o => o.Placed) && Read(first) == a && Read(second) == b,
                "Undo did not recover both original windows");

            Check(await Native.PlaceAsync(a, target, false, token, true) && Read(first).Minimized &&
                Read(first).Bounds == target, "Minimized placement failed");
            Check(await Native.PlaceAsync(a, a.Screen.Work, true, token) && Read(first) is
                { Maximized: true, Minimized: false }, "Maximize after minimize failed");
            var maximized = Read(first);
            Check(await Native.FocusMinimize(maximized, token) && Read(first) is { Maximized: true, Minimized: true },
                "Maximized minimize failed");
            Check(await Native.PlaceAsync(a, a.Screen.Work, true, token), "Show maximized failed");
            var normalLayout = MonitorProfiles.Create("Normal", [a], false, screens);
            Check(await restore.Run(normalLayout, status, token) is [{ Placed: true }] && Read(first) == a,
                "Return to normal failed");
            Check(await restore.Undo.Run(status, token) is [{ Placed: true }] && Read(first).Maximized,
                "Maximized undo failed");
            Check(x.Maximize(first, false), "Could not inspect the normal rectangle");
            for (int wait = 0; wait < 20 && Read(first).Bounds != target; wait++) await Task.Delay(50);
            Check(!Read(first).Maximized && Read(first).Bounds == target,
                "Undo lost the pre-maximize rectangle");
            await EditorRoundTrip(first, second);
            xcb_destroy_window(connection, second);
            xcb_flush(connection);
            for (int wait = 0; wait < 20 && desktop.Scan().Length > 1; wait++) await Task.Delay(50);
            Check(!await Native.PlaceAsync(b, target, false, token), "Destroyed window accepted");
            Console.WriteLine("X11 capture, placement, identity, cancellation, Focus, minimize, maximize and Undo passed.");
        }
        finally { xcb_disconnect(connection); }
    }
}
