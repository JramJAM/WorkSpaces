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
    readonly nint root = Gtk.Box(true, 12);
    readonly nint page = Gtk.Box(true, 12);
    readonly nint status = Label("");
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
        gtk_window_set_default_size(Window, 908, 660);
        IconLoaded = gtk_window_set_icon_from_file(Window, Icon, 0);
        Add(Window, root);
        Margin(root, 18);
        Pack(root, page, true);
        Pack(root, connection);
        if (!offerWayland && limitation.Length > 0) Pack(connection, Label(limitation, "dim-label"), true);
        var bar = Gtk.Box(false);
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

    bool Discard() => dirty?.Invoke() != true || Message(Window, "Discard your unsaved changes?", true);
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

    nint Header(string title, Action? previous = null)
    {
        Clear(page);
        HomeVisible = false;
        if (offerWayland) Clear(connection);
        Editor = null;
        SaveDraft = null;
        RefreshDraft = null;
        back = previous;
        dirty = null;
        Tell("");
        gtk_widget_hide(cancel);
        var row = Gtk.Box(false);
        Pack(row, Label(title, "title"), true);
        Pack(page, row);
        return row;
    }

    Display[] Connected()
    {
        try { return desktop is GnomeDesktop gnome ? gnome.CachedDisplays : desktop.Displays(); }
        catch (Exception) { return []; }
    }

    internal void Home()
    {
        var row = Header("JAM WorkSpaces");
        HomeVisible = true;
        if (offerWayland) ConnectionBar();
        var create = Button("New workspace", () => _ = Edit(null), "suggested-action");
        Enable(create, supported);
        Pack(row, create);
        var current = lastEdited != null && Compatible(lastEdited) ? lastEdited : Layouts.FirstOrDefault(Compatible);
        var open = Button("Open Visual Editor", () => _ = Edit(current));
        Enable(open, current != null);
        Pack(row, open);
        var list = Gtk.Box(true, 10);
        Margin(list, 4);
        Pack(page, Scroll(list), true);
        if (Layouts.Length == 0)
        {
            var intro = Gtk.Box(true, 12);
            Margin(intro, 18);
            Style(intro, "card");
            Pack(intro, Label("Start with your windows in place", "heading"));
            Pack(intro, Label(supported
                ? "Arrange your apps and choose New workspace. Pick the windows to remember and name your layout."
                : offerWayland ? "Enable the companion extension, then connect to GNOME to capture Wayland windows."
                : "Use an X11 desktop with a compatible window manager to capture and apply layouts."));
            Pack(list, intro);
        }
        var displays = Connected();
        foreach (var item in Layouts) Pack(list, WorkspaceRow(item, displays));
        var footer = Gtk.Box(false);
        Pack(footer, Label("Saved on this device  ·  Other apps stay open", "dim-label"), true);
        if (TrayAvailable) Pack(footer, Button("Hide to tray", Hide));
        Pack(footer, Button("Color themes", Themes));
        Pack(footer, Appearance.ToggleButton());
        Pack(page, footer);
        Show(page);
        if (returnToTray && TrayAvailable) Hide();
        returnToTray = false;
    }

    nint WorkspaceRow(Layout item, Display[] displays)
    {
        var row = Gtk.Box(false, 12);
        Style(row, "card");
        var profile = MonitorProfiles.Select(item, displays);
        var windows = MonitorProfiles.Preview(profile, displays);
        var preview = WorkspacePreview.Create(profile.Windows);
        Pack(row, VisualEditor.Preview(preview));
        var info = Gtk.Box(true, 4);
        gtk_widget_set_valign(info, 3);
        Pack(info, Label(item.Name, "heading"));
        Pack(info, Label(string.Join("  ·  ", windows.Select(w => w.Name))));
        var details = Count(windows.Length, "window") + "  ·  " +
            preview.DisplayCount(windows.DistinctBy(w => w.Screen.Id).Count()) + (item.FocusMode ? "  ·  Focus mode" : "");
        if (item.Profiles?.Length > 0 || !MonitorProfiles.Exact(profile, displays))
            details += "  ·  " + (MonitorProfiles.Exact(profile, displays) ? "Current setup" : "Closest layout") +
                " of " + (1 + (item.Profiles?.Length ?? 0));
        if (!Compatible(item)) details += item.Windows[0].Handle < 0 ? "  ·  Connect to GNOME" : "  ·  X11 layout";
        Pack(info, Label(details, "dim-label"));
        Pack(row, info, true);
        void Action(string text, Action click, bool enabled, bool primary = false)
        {
            var button = Button(text, click, primary ? "suggested-action" : null);
            Name(button, text + " " + item.Name);
            Enable(button, enabled);
            Pack(row, button);
        }
        bool compatible = Compatible(item);
        Action("Edit", () => _ = Edit(item), compatible);
        Action("Quick Update", () => _ = QuickUpdate(item), supported && compatible);
        Action(pending?.Item == item ? "Undo" : "Apply", () => _ = Run(item), supported && compatible, true);
        return row;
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
                if (tray == 0 || !TrayAvailable) PresentIfHidden();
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
