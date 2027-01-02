// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    [DllImport(LIB)] static extern nint gtk_label_get_text(nint label);
    internal VisualEditor? Editor { get; private set; }
    internal nint NameEntry { get; private set; }
    internal nint FocusCheck { get; private set; }
    internal (nint Palette, nint Mode, nint Refresh) EditorControls { get; private set; }
    internal Action? SaveDraft { get; private set; }
    internal Func<Task>? RefreshDraft { get; private set; }
    Action? beginRename, cancelRename;

    internal bool EditorKey(uint key, uint modifiers)
    {
        if (key == 0xff1b && cancelRename != null)
        {
            if (Editor?.CancelGesture() != true) cancelRename();
            return true;
        }
        if ((modifiers & (8 | 0x1c000000)) != 0) return false;
        if ((modifiers & 1) != 0)
        {
            if ((modifiers & 4) == 0 || key is not ('p' or 'P') || Editor == null || Busy) return false;
            Editor.ToggleCanvas();
            return true;
        }
        if ((modifiers & 4) != 0)
        {
            if (key is not ('s' or 'S')) return false;
            SaveDraft?.Invoke();
            return true;
        }
        if (key == 0xffbf && beginRename != null) { beginRename(); return true; }
        return false;
    }

    internal async Task Edit(Layout? original, bool captureAll = false, int windowIndex = -1,
        int preset = -1, bool rename = false)
    {
        if (original != null && !CanEdit(original)) { Tell(BackendHint(original)); return; }
        if (Busy || (original == null && !supported) || !Discard()) return;
        // Without a grant, edit only the geometry already in the saved profile.
        // Preserve its full monitor ID set, including displays with no windows.
        bool offline = nativeWayland && !supported;
        var displays = Connected();
        var profile = original == null ? null : MonitorProfiles.Select(original, displays);
        if (offline) displays = original!.Windows.Select(w => w.Screen).DistinctBy(d => d.Id).ToArray();
        if (!MonitorProfiles.Identifiable(displays))
        {
            Tell("Can't identify the connected displays. Check your connections and try again.");
            return;
        }
        bool SameSetup()
        {
            if (offline || MonitorProfiles.SameSetup(displays, Connected())) return true;
            Tell("Displays changed. Reconnect the original displays or reopen the editor.");
            return false;
        }
        void Cancel() { if (Discard()) Home(); }

        if (original != null) Browser.Selected = original;
        ResetPage(Cancel);
        gtk_box_set_spacing(page, 0);
        Style(page, "editing");
        var (bar, mode, palette) = WorkbenchMenu();
        var workspace = Menu(bar, "_Workspace");
        MenuItem(workspace, "_Save     Ctrl+S", () => SaveDraft?.Invoke());
        MenuItem(workspace, "_Cancel editing     Esc", Cancel);
        MenuItem(workspace, "E_xit", RequestClose);
        var edit = Menu(bar, "_Edit");
        MenuItem(edit, "_Rename     F2", () => beginRename?.Invoke());
        MenuItem(edit, "Reset _window", () => Editor?.ResetWindow());
        var view = Menu(bar, "_View");
        MenuItem(view, "_Pop Out or dock canvas     Ctrl+Shift+P", () => Editor?.ToggleCanvas());
        MenuItem(view, "Color _themes", Themes);
        var help = Menu(bar, "_Help");
        MenuItem(help, "_Keyboard shortcuts", () => Message(Window,
            "Arrows    Move the selected window on the canvas\nShift+Arrows    Resize\n" +
            "Ctrl+Arrows    Adjust by one pixel\nCtrl+Drag    Bypass snapping\nCtrl+Shift+P    Pop Out or dock canvas\n" +
            "F2    Rename workspace\nCtrl+S    Save\nEsc    Cancel a drag, dock the detached canvas or cancel editing", false));
        MenuItem(help, "_License", ShowLicense);
        var actions = EditorHeading(original, Cancel);
        FocusCheck = Check("Focus mode", original?.FocusMode ?? false, _ => { });
        Tip(FocusCheck, "Minimize other windows when applying this layout.");
        Name(FocusCheck, "Focus mode, minimize other windows when applying");
        nint delete = 0;
        if (original != null)
        {
            delete = IconButton("Delete", "user-trash-symbolic", () =>
            {
                if (Confirm($"Delete “{original.Name}” and all its arrangements? Apps will stay open."))
                    Save(original, null);
            }, "flat");
            Style(delete, "editor-delete");
            Name(delete, "Delete workspace");
            Tip(delete, "Delete this workspace and all its display arrangements.");
        }
        var editor = Editor = new VisualEditor(this, displays, FocusCheck, delete);
        Pack(page, editor.Widget, true);
        dirty = () => editor.HasChanges || Read(NameEntry) != (original?.Name ?? "") ||
            Active(FocusCheck) != (original?.FocusMode ?? false);
        var selected = profile?.Windows ?? [];
        editor.SetWindows(selected, [], false);

        SaveDraft = () =>
        {
            // A lost grant must not strand a draft. Its captured display set
            // still describes the original profile and saving moves no windows.
            if (Busy || (desktop is not GnomeDesktop { Disconnected: true } && !SameSetup())) return;
            var title = DraftName(original);
            if (title == null) { beginRename?.Invoke(); return; }
            var windows = editor.Result;
            if (windows.Length is < 1 or > 64) { Tell("Select between 1 and 64 windows."); return; }
            bool focus = Active(FocusCheck);
            var layout = original == null ? MonitorProfiles.Create(title, windows, focus, displays) :
                offline ? original with { Windows = windows } : MonitorProfiles.Save(original, windows, displays);
            Save(original, layout with { Name = title, FocusMode = focus });
        };

        Task Refresh(bool capture) => Work("Finding open windows…", async token =>
        {
            var current = capture ? editor.Result : selected;
            var open = await Task.Run(() => desktop.Scan().OrderBy(w => w.Name,
                StringComparer.CurrentCultureIgnoreCase).ToArray(), token);
            token.ThrowIfCancellationRequested();
            if (!SameSetup()) return;
            if (!capture && captureAll && open.Length <= 64) current = open;
            int matched = editor.SetWindows(current, open, capture);
            Tell(captureAll && open.Length > 64 ? "Choose up to 64 windows." :
                matched < current.Length ? "Some entries only have saved positions. Uncheck them to replace them." :
                open.Length == 0 ? "Open an app and select Refresh." :
                profile != null && !MonitorProfiles.Exact(profile, displays)
                    ? "Save to remember this setup separately. Other arrangements will be kept."
                    : original == null ? "Choose windows to include and name the workspace."
                    : $"Saved on this device    │    {Count(displays.Length, "display")} connected");
        });
        RefreshDraft = supported ? () => Refresh(true) : null;
        var refresh = IconButton("Refresh", "view-refresh-symbolic", () => _ = RefreshDraft?.Invoke());
        Enable(refresh, supported);
        Tip(refresh, "Refresh open windows and replace matching positions and states with their current values.");
        Pack(actions, refresh);
        EditorControls = (palette, mode, refresh);
        var cancelEdit = Button("Cancel", Cancel);
        Tip(cancelEdit, "Cancel editing · Esc");
        Pack(actions, cancelEdit);
        var save = IconButton("Save", "document-save-symbolic", SaveDraft, "suggested-action");
        Tip(save, "Save workspace · Ctrl+S");
        Pack(actions, save);
        Show(page);
        if (supported) await Refresh(false);
        else if (offline) Tell("Editing saved positions only. Connect to the desktop to refresh or apply this layout.");
        if (Closed || Editor != editor) return;
        editor.OpenDraft(windowIndex, preset);
        if (original == null || rename) beginRename?.Invoke();
    }

    string? DraftName(Layout? original)
    {
        var title = Read(NameEntry).Trim();
        if (title.Length is < 1 or > 64 || title.Any(char.IsControl))
            Tell("Enter a workspace name of up to 64 characters.");
        else if (Layouts.Any(l => l != original && title.Equals(l.Name, StringComparison.OrdinalIgnoreCase)))
            Tell("This name is taken. Choose another name.");
        else return title;
        return null;
    }

    nint EditorHeading(Layout? original, Action cancelEdit)
    {
        var row = Gtk.Box(false, 6);
        Style(row, "editor-header");
        var heading = Gtk.Box(false, 6);
        Pack(heading, Symbol("Back to workspaces", "go-previous-symbolic", cancelEdit));
        Pack(heading, Label(original == null ? "New workspace" : "Visual Editor", "heading"));
        var actions = Gtk.Box(false, 6);
        Pack(row, heading, true);
        Pack(row, actions);
        ResponsiveBar(row, heading, actions);

        NameEntry = Entry(original?.Name ?? "", "Workspace name");
        gtk_entry_set_placeholder_text(NameEntry, "Workspace name");
        Tip(NameEntry, "Workspace name, up to 64 characters.");
        void SelectName()
        {
            Focus(NameEntry);
            gtk_editable_select_region(NameEntry, 0, -1);
        }
        On(NameEntry, "destroy", () => beginRename = cancelRename = null);
        if (original == null)
        {
            Pack(heading, NameEntry);
            beginRename = SelectName;
            On(NameEntry, "activate", () => SaveDraft?.Invoke());
            return actions;
        }

        // A stack keeps a single entry alive throughout editing, including theme changes.
        var stack = gtk_stack_new();
        var choose = Gtk.Box(false, 6);
        var edit = Gtk.Box(false, 6);
        gtk_stack_add_named(stack, choose, "choose");
        gtk_stack_add_named(stack, edit, "edit");
        Pack(heading, stack);
        int index = Array.IndexOf(Layouts, original);
        nint picker = 0;
        bool filling = false;
        async void Switch(int next)
        {
            if (filling || next < 0 || next == index) return;
            var previous = Editor;
            await Edit(Layouts[next]);
            if (previous == Editor) gtk_combo_box_set_active(picker, index);
        }
        picker = Combo([], -1, Switch);
        Name(picker, "Switch workspace");
        void Populate(string draft)
        {
            filling = true;
            gtk_combo_box_text_remove_all(picker);
            foreach (var layout in Layouts)
                AppendWorkspace(picker, layout == original ? draft : layout.Name);
            gtk_combo_box_set_active(picker, index);
            Tip(picker, $"Switch workspace · {draft}");
            filling = false;
        }
        Populate(original.Name);
        VisualEditor.LimitCaption(picker, 20);
        OnResize(row, (width, _) => Size(picker, Math.Clamp((int)(width * .18), 135, 270), -1));
        Pack(choose, picker, true);
        var rename = IconButton("Rename", "document-edit-symbolic", () => beginRename?.Invoke(), "flat");
        Tip(rename, "Rename workspace · F2");
        Pack(choose, rename);
        string before = original.Name;
        string? previousMessage = null;
        void Finish(bool accept)
        {
            var name = accept ? DraftName(original) : before;
            if (name == null) { SelectName(); return; }
            if (previousMessage != null) Tell(previousMessage);
            SetDraftName(NameEntry, name);
            Populate(name);
            cancelRename = null;
            gtk_stack_set_visible_child(stack, choose);
            Focus(rename);
        }
        beginRename = () =>
        {
            if (cancelRename == null)
            {
                before = Read(NameEntry);
                previousMessage = Marshal.PtrToStringUTF8(gtk_label_get_text(status));
            }
            cancelRename = () => Finish(false);
            gtk_stack_set_visible_child(stack, edit);
            SelectName();
        };
        Pack(edit, NameEntry, true);
        On(NameEntry, "activate", () => Finish(true));
        void Command(string icon, string title, bool accept)
        {
            var button = Button("", () => Finish(accept));
            ButtonSymbol(button, icon, title);
            Pack(edit, button);
        }
        Command("object-select-symbolic", "Use this name", true);
        Command("window-close-symbolic", "Cancel rename", false);
        return actions;
    }

    [DllImport(LIB)] static extern nint gtk_stack_new();
    [DllImport(LIB)] static extern void gtk_stack_add_named(nint stack, nint child, string name);
    [DllImport(LIB)] static extern void gtk_stack_set_visible_child(nint stack, nint child);
    [DllImport(LIB)] static extern void gtk_combo_box_text_remove_all(nint combo);
    [DllImport(LIB, EntryPoint = "gtk_combo_box_text_append_text")] static extern void AppendWorkspace(nint combo, string title);
    [DllImport(LIB, EntryPoint = "gtk_entry_set_text")] static extern void SetDraftName(nint entry, string text);
}
