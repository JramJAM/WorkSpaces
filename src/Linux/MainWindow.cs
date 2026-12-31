// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    readonly Store store;
    Desktop desktop;
    bool fallbackSupported;
    bool supported => desktop is GnomeDesktop gnome ? gnome.Connected : fallbackSupported;
    readonly bool nativeWayland;
    readonly nint connection = Gtk.Box(false);
    readonly string limitation;
    readonly nint root = Gtk.Box(true, 0);
    readonly nint pages = Gtk.Box(true, 0);
    nint page = Gtk.Box(true, 14);
    readonly nint status = Label("", "status");
    readonly nint cancel;
    internal AppearanceController Appearance { get; }
    internal nint Window { get; } = gtk_window_new(0);
    internal bool IconLoaded { get; }
    internal bool HomeVisible { get; private set; }
    internal Layout[] Layouts { get; private set; } = [];
    internal bool Busy => operation != null;
    internal bool Closed { get; private set; }
    internal static string Icon => Path.Combine(AppContext.BaseDirectory, "WorkSpaces.png");
    CancellationTokenSource? operation;
    string statusMessage = "";
    (Layout Item, UndoRestore Undo)? pending;
    Action? back;
    Func<bool>? dirty;

    internal MainWindow(Store store, Desktop desktop, bool? supported = null, nint application = 0)
    {
        this.store = store;
        this.desktop = desktop;
        nativeWayland = supported == null && DisplayType == "GdkWaylandDisplay";
        fallbackSupported = supported ?? (!nativeWayland && Native.Supported);
        if (application != 0) gtk_application_add_window(application, Window);
        limitation = supported == null && !nativeWayland ? Native.Notice : "";
        gtk_window_set_title(Window, "JAM WorkSpaces");
        gtk_window_set_default_size(Window, 1280, 800);
        IconLoaded = gtk_window_set_icon_from_file(Window, Icon, 0);
        Add(Window, CornerOverlay());
        Style(Window, "workspaces");
        Style(page, "page");
        Style(connection, "connection");
        Pack(root, pages, true);
        Pack(pages, page, true);
        Pack(root, connection);
        if (limitation.Length > 0) Pack(connection, Label(limitation, "dim-label"), true);
        var bar = Gtk.Box(false);
        Style(bar, "statusbar");
        Pack(bar, status, true);
        cancel = Button("Cancel", () => operation?.Cancel());
        Pack(bar, cancel);
        Pack(root, bar);
        Appearance = new AppearanceController(store.Appearance, Window, Tell);
        Connect(Window, "delete-event", new Event((_, _, _) => { RequestClose(); return 1; }));
        // A held Return must not undo the layout it just applied or cancel the operation.
        bool returnHeld = false;
        Connect(Window, "key-release-event", new Event((_, ev, _) =>
        {
            if (gdk_event_get_keyval(ev, out var key) && key is 0xff0d or 0xff8d) returnHeld = false;
            return 0;
        }));
        Connect(Window, "focus-out-event", new Event((_, _, _) => { returnHeld = false; return 0; }));
        Connect(Window, "key-press-event", new Event((_, ev, _) =>
        {
            if (!gdk_event_get_keyval(ev, out var key)) return 0;
            if (returnHeld && key is 0xff0d or 0xff8d) return 1;
            gdk_event_get_state(ev, out var modifiers);
            if (!Busy && !InDialog)
            {
                if (HomeVisible && HomeKey(key, modifiers))
                {
                    returnHeld = key is 0xff0d or 0xff8d;
                    return 1;
                }
                if (Editor != null && EditorKey(key, modifiers)) return 1;
            }
            if (key != 0xff1b) return 0;
            if (Busy) operation!.Cancel();
            else if (Editor?.CancelGesture() != true) back?.Invoke();
            return 1;
        }));
        On(Window, "destroy", () =>
        {
            Closed = true;
            operation?.Cancel();
            StopShellWatch();
            StopTray();
        });
        On(gdk_screen_get_default(), "monitors-changed", RefreshMonitors);
        On(gdk_screen_get_default(), "size-changed", RefreshMonitors);
        if (nativeWayland && application != 0) WatchShell();
        Show(Window);
        Load();
    }

    void RefreshHome()
    {
        if (!Closed && HomeVisible && !Busy) Home();
    }

    void RequestClose()
    {
        if (Busy) { operation!.Cancel(); Tell("Canceling… Close again when the operation finishes."); return; }
        if (Discard()) gtk_widget_destroy(Window);
    }

    internal bool HasUnsavedChanges => dirty?.Invoke() == true;
    bool Confirm(string message)
    {
        Shade(Window, true);
        try { return Message(Window, message, true); }
        finally { Shade(Window, false); }
    }
    bool Discard() => !HasUnsavedChanges || Confirm("Discard your unsaved changes?");
    void Tell(string message)
    {
        statusMessage = message;
        Text(status, message);
        if (message.Length == 0) gtk_widget_hide(status);
        else Show(status);
        if (HomeVisible) HomeStatus(message);
    }

    void Load()
    {
        try { Layouts = store.Load(); }
        catch (Exception)
        {
            Header("Can't read workspaces");
            Pack(page, Label("Your saved file is untouched. Close JAM WorkSpaces and keep a copy of workspaces.json " +
                "in your jam-workspaces settings folder. Move it aside and, if available, copy workspaces.json.bak " +
                "to workspaces.json before reopening."));
            Pack(page, Button("Retry", Load));
            Show(page);
            return;
        }
        Home();
        Tell(store.Appearance.Warning ?? "");
    }

    void ResetPage(Action? previous = null, bool keepEditor = false)
    {
        HomeVisible = false;
        Clear(page);
        Style(page, "home", false);
        Style(page, "editing", false);
        gtk_box_set_spacing(page, 14);
        Cards.Clear();
        UpdateIndicator();
        if (nativeWayland) Clear(connection);
        if (!keepEditor)
        {
            Editor = null;
            SaveDraft = null;
            RefreshDraft = null;
            dirty = null;
        }
        back = previous;
        Tell("");
        gtk_widget_hide(cancel);
    }

    nint Header(string title, Action? previous = null, bool keepEditor = false)
    {
        ResetPage(previous, keepEditor);
        return PageHeading(title);
    }

    Display[] Connected()
    {
        if (!supported && nativeWayland) return [];
        try { return desktop is GnomeDesktop gnome ? gnome.CachedDisplays.Select(WithMonitorBounds).ToArray() : desktop.Displays(); }
        catch (Exception) { return []; }
    }

    static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    bool Save(Layout? original, Layout? replacement)
    {
        var next = original == null ? [replacement!, .. Layouts] : replacement == null
            ? Layouts.Where(l => l != original).ToArray()
            : Layouts.Select(l => l == original ? replacement : l).ToArray();
        try { store.Save(next); }
        catch (Exception)
        {
            Tell("Couldn't save. Check folder access, disk space and the 250 workspace limit. Your previous save is unchanged.");
            return false;
        }
        if (pending is { } prior && prior.Item == original)
            pending = replacement == null ? null : (replacement, prior.Undo);
        Layouts = next;
        Browser.Selected = replacement;
        if (replacement != null && (Browser.Filter != 0 || Browser.Search.Length > 0) &&
            !Browser.Visible(Layouts, Connected()).Contains(replacement))
        {
            Browser.Filter = 0;
            Browser.Search = "";
            Browser.Selected = replacement;
        }
        Home();
        return true;
    }

    async Task Work(string message, Func<CancellationToken, Task> action)
    {
        if (Busy || Closed) return;
        using var source = operation = new();
        Enable(page, false);
        Enable(connection, false);
        Show(cancel);
        UpdateIndicator();
        Tell(message);
        try { await action(source.Token); }
        catch (OperationCanceledException) { Tell("Canceled. Changes already made remain in place."); }
        catch (Exception) { Tell("Operation interrupted. Check your displays and open apps, then try again."); }
        finally
        {
            operation = null;
            if (!Closed)
            {
                Enable(page, true);
                Enable(connection, true);
                if (desktop is GnomeDesktop { Disconnected: true })
                {
                    AccessEnded();
                    if (HomeVisible)
                    {
                        Home();
                        Tell("GNOME access ended. Reconnect before arranging windows.");
                    }
                }
                gtk_widget_hide(cancel);
                if (HomeVisible)
                {
                    HomeStatus(statusMessage);
                    int selected = Array.IndexOf(rows, Browser.Selected);
                    if (selected >= 0) Focus(SelectButtons[selected]);
                }
                if (!TrayAvailable) PresentIfHidden();
                UpdateIndicator();
            }
        }
    }

    internal Task QuickUpdate(Layout item) => Work("Finding matching windows…", async token =>
    {
        if (!supported || !Compatible(item)) { Tell(BackendHint(item)); return; }
        if (HomeVisible) SelectWorkspace(item);
        var displays = Connected();
        var profile = MonitorProfiles.Select(item, displays);
        var (updated, matched) = await Task.Run(() =>
            Matching.QuickUpdate(item with { Windows = profile.Windows }, desktop.Scan()), token);
        token.ThrowIfCancellationRequested();
        if (!MonitorProfiles.SameSetup(displays, Connected()) || !MonitorProfiles.Identifiable(displays))
        {
            Tell("Displays changed. Try Quick Update again.");
            return;
        }
        if (matched == 0) { Tell("No unique matches. Your workspace is unchanged."); return; }
        if ((!MonitorProfiles.Exact(profile, displays) || !updated.Windows.SequenceEqual(profile.Windows)) &&
            !Save(item, MonitorProfiles.Save(item, updated.Windows, displays))) return;
        Tell($"{item.Name}  ·  {Count(matched, "window")} up to date. " +
            $"{Count(profile.Windows.Length - matched, "saved position")} unchanged.");
    });

    internal Task Run(Layout item, bool force = false) => Work("Preparing workspace…", async token =>
    {
        if (!supported || !Compatible(item)) { Tell(BackendHint(item)); return; }
        Browser.Selected = item;
        var undo = !force && pending?.Item == item ? pending?.Undo : null;
        var apply = undo == null ? new Restore(desktop) : null;
        var source = operation;
        var progress = new Progress<string>(text => { if (operation == source) Tell(text); });
        List<Outcome> results;
        bool success = false;
        try
        {
            results = await Task.Run(() =>
            {
                if (undo != null) return undo.Run(progress, token);
                var displays = desktop.Displays();
                if (!MonitorProfiles.Identifiable(displays)) throw new InvalidOperationException();
                var profile = MonitorProfiles.Select(item, displays);
                return apply!.Run(item with { Windows = profile.Windows }, progress, token);
            }, token);
            if (apply != null) results.AddRange(apply.FocusResults);
            success = results.All(r => r.Placed);
        }
        finally
        {
            if (apply?.Undo.Available == true) pending = (item, apply.Undo);
            else if (success || undo?.Available == false) pending = null;
            Home();
            if (!success) PresentIfHidden();
        }
        if (success)
        {
            Tell($"{item.Name}  ·  " + (undo != null ? "Previous positions restored." :
                "Workspace applied." + (item.FocusMode ? $" Focus mode minimized {apply!.FocusResults.Count}." : "")));
            return;
        }
        var header = Header("Check your windows", Home);
        Pack(header, Button("Done", Home, "suggested-action"));
        var list = Gtk.Box(true);
        foreach (var result in results) Pack(list, Label($"{result.Name}  ·  {result.Message}", "card"));
        Pack(page, Scroll(list), true);
        Show(page);
    });
}
