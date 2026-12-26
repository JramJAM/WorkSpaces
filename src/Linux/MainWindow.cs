// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    readonly Store store;
    Desktop desktop;
    readonly bool fallbackSupported;
    bool supported => desktop is GnomeDesktop gnome ? gnome.Connected : fallbackSupported;
    readonly bool offerWayland;
    readonly nint connection = Gtk.Box(false);
    readonly string limitation;
    readonly nint root = Gtk.Box(true, 5);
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
    Layout? lastEdited;
    (Layout Item, UndoRestore Undo)? pending;
    Action? back;
    Func<bool>? dirty;

    internal MainWindow(Store store, Desktop desktop, bool? supported = null, nint application = 0)
    {
        this.store = store;
        this.desktop = desktop;
        fallbackSupported = supported ?? Native.Supported;
        offerWayland = application != 0 && IsGnomeSession();
        if (application != 0) gtk_application_add_window(application, Window);
        limitation = supported == null ? Native.Notice : "";
        gtk_window_set_title(Window, "JAM WorkSpaces");
        gtk_window_set_default_size(Window, 1040, 774);
        IconLoaded = gtk_window_set_icon_from_file(Window, Icon, 0);
        Add(Window, CornerOverlay());
        Style(Window, "workspaces");
        Style(page, "page");
        Style(connection, "connection");
        Pack(root, pages, true);
        Pack(pages, page, true);
        Pack(root, connection);
        if (!offerWayland && limitation.Length > 0) Pack(connection, Label(limitation, "dim-label"), true);
        var bar = Gtk.Box(false);
        Style(bar, "statusbar");
        Pack(bar, status, true);
        cancel = Button("Cancel", () => operation?.Cancel());
        Pack(bar, cancel);
        Pack(root, bar);
        Appearance = new AppearanceController(store.Appearance, Window, Tell);
        Connect(Window, "delete-event", new Event((_, _, _) => { RequestClose(); return 1; }));
        Connect(Window, "key-press-event", new Event((_, ev, _) =>
        {
            if (!gdk_event_get_keyval(ev, out var key) || key != 0xff1b) return 0;
            if (Busy) operation!.Cancel();
            else if (Editor?.CancelGesture() != true) back?.Invoke();
            return 1;
        }));
        On(Window, "destroy", () =>
        {
            Closed = true;
            operation?.Cancel();
            StopTray();
        });
        On(gdk_screen_get_default(), "monitors-changed", RefreshMonitors);
        On(gdk_screen_get_default(), "size-changed", RefreshMonitors);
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
    bool Discard() => !HasUnsavedChanges || Message(Window, "Discard your unsaved changes?", true);
    void Tell(string message) => Text(status, message);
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
        Tell(store.Appearance.Warning ?? store.Appearance.Library.Warning ?? "");
    }

    nint Header(string title, Action? previous = null, bool branded = false, bool keepEditor = false)
    {
        Clear(page);
        Cards.Clear();
        HomeVisible = false;
        UpdateIndicator();
        if (offerWayland) Clear(connection);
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
        return PageHeading(title, branded ? "chrome" : "page-title");
    }

    Display[] Connected()
    {
        try { return desktop is GnomeDesktop gnome ? gnome.CachedDisplays : desktop.Displays(); }
        catch (Exception) { return []; }
    }

    internal void Home()
    {
        var chrome = Header("JAM WorkSpaces", branded: true);
        Pack(chrome, IconButton("Appearance", "applications-graphics-symbolic", Themes));
        Pack(chrome, Appearance.ToggleButton());
        HomeVisible = true;
        if (offerWayland) ConnectionBar();
        var row = PageHeading("Workspaces");
        var current = lastEdited != null && Compatible(lastEdited) ? lastEdited : Layouts.FirstOrDefault(Compatible);
        var open = Button("Open Visual Editor", () => _ = Edit(current));
        Enable(open, current != null);
        Pack(row, open);
        var create = IconButton("New workspace", "list-add-symbolic", () => _ = Edit(null), "suggested-action");
        Enable(create, supported);
        Pack(row, create);
        if (Layouts.Length == 0)
        {
            var intro = Gtk.Box(true, 12);
            Style(intro, "card");
            Style(intro, "intro");
            gtk_widget_set_valign(intro, 3);
            Pack(intro, Label("Start with your windows in place", "heading"));
            Pack(intro, Label(supported
                ? "Arrange your apps and choose New workspace. Pick the windows to remember and name your layout."
                : offerWayland ? "Enable the companion extension, then connect to GNOME to capture Wayland windows."
                : "Use an X11 desktop with a compatible window manager to capture and apply layouts."));
            Pack(page, Scroll(intro), true);
        }
        else Pack(page, Gallery(Connected()), true);
        var footer = Gtk.Box(false);
        Pack(footer, Label("Saved on this device  ·  Other apps stay open", "dim-label"), true);
        if (TrayAvailable) Pack(footer, Button("Hide to tray", Hide));
        Pack(page, footer);
        Show(page);
        if (returnToTray && TrayAvailable) Hide();
        returnToTray = false;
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
        lastEdited = replacement;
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
                    if (HomeVisible) Home();
                    Tell("GNOME access ended. Return to the list and reconnect before arranging windows.");
                }
                gtk_widget_hide(cancel);
                if (!TrayAvailable) PresentIfHidden();
                UpdateIndicator();
            }
        }
    }

    internal Task QuickUpdate(Layout item) => Work("Finding matching windows…", async token =>
    {
        if (!Compatible(item)) { Tell(BackendHint); return; }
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
        if (!Compatible(item)) { Tell(BackendHint); return; }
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
