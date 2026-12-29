// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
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
        if ((modifiers & (1 | 8 | 0x1c000000)) != 0) return false;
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
        if (original != null && !Compatible(original)) { Tell(BackendHint); return; }
        if (Busy || !Discard()) return;
        var displays = Connected();
        if (!MonitorProfiles.Identifiable(displays))
        {
            Tell("Can't identify the connected displays. Check your connections and try again.");
            return;
        }
        bool SameSetup()
        {
            if (MonitorProfiles.SameSetup(displays, Connected())) return true;
            Tell("Displays changed. Reconnect the original displays or reopen the editor.");
            return false;
        }
        void Cancel() { if (Discard()) Home(); }

        var profile = original == null ? null : MonitorProfiles.Select(original, displays);
        if (original != null) Browser.Selected = original;
        ResetPage(Cancel);
        gtk_box_set_spacing(page, 12);
        Style(page, "editing");
        var actions = EditorHeading(original, Cancel);
        FocusCheck = Check("Focus mode", original?.FocusMode ?? false, _ => { });
        Tip(FocusCheck, "Minimize other windows when applying this layout.");
        Name(FocusCheck, "Focus mode, minimize other windows when applying");
        var editor = Editor = new VisualEditor(displays, FocusCheck);
        Pack(page, editor.Widget, true);
        dirty = () => editor.HasChanges || Read(NameEntry) != (original?.Name ?? "") ||
            Active(FocusCheck) != (original?.FocusMode ?? false);
        var selected = profile?.Windows ?? [];
        editor.SetWindows(selected, [], false);

        SaveDraft = () =>
        {
            if (Busy || !SameSetup()) return;
            var title = DraftName(original);
            if (title == null) { beginRename?.Invoke(); return; }
            var windows = editor.Result;
            if (windows.Length is < 1 or > 64) { Tell("Select between 1 and 64 windows."); return; }
            bool focus = Active(FocusCheck);
            Save(original, original == null ? MonitorProfiles.Create(title, windows, focus, displays) :
                MonitorProfiles.Save(original, windows, displays) with { Name = title, FocusMode = focus });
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
        RefreshDraft = () => Refresh(true);
        var refresh = IconButton("Refresh", "view-refresh-symbolic", () => _ = Refresh(true));
        Enable(refresh, supported);
        Tip(refresh, "Refresh open windows and replace matching positions and states with their current values.");
        Pack(actions, refresh);
        var palette = Symbol("Appearance", "applications-graphics-symbolic", EditorThemes);
        var mode = Appearance.ToggleButton(compact: true);
        Style(mode, "flat");
        Pack(actions, palette);
        Pack(actions, mode);
        EditorControls = (palette, mode, refresh);
        var cancelEdit = Button("Cancel", Cancel, "flat");
        Tip(cancelEdit, "Cancel editing · Esc");
        Pack(actions, cancelEdit);
        var save = IconButton("Save", "document-save-symbolic", SaveDraft, "suggested-action");
        Tip(save, "Save workspace · Ctrl+S");
        Pack(actions, save);
        var footer = Gtk.Box(false);
        Style(footer, "editor-footer");
        if (original != null)
        {
            var delete = IconButton("Delete", "user-trash-symbolic", () =>
            {
                if (Message(Window, $"Delete “{original.Name}” and all its arrangements? Apps will stay open.", true))
                    Save(original, null);
            }, "flat");
            Style(delete, "editor-delete");
            Tip(delete, "Delete this workspace and all its display arrangements.");
            Pack(footer, delete);
        }
        Pack(footer, Label(""), true);
        if (gtk_icon_theme_has_icon(gtk_icon_theme_get_default(), "input-keyboard-symbolic"))
            Pack(footer, gtk_image_new_from_icon_name("input-keyboard-symbolic", 1));
        Pack(footer, Label("Arrows move · Shift resizes · Ctrl uses 1 px · Esc cancels", "dim-label"));
        Pack(page, footer);
        Show(page);
        if (supported) await Refresh(false);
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
