// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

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

    internal async Task Edit(Layout? original, bool captureAll = false)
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
        var header = Header(original == null ? "New workspace" : "Visual Editor", Cancel);
        if (original != null)
        {
            lastEdited = original;
            int index = Array.IndexOf(Layouts, original);
            nint picker = 0;
            async void Switch(int next)
            {
                if (next < 0 || next == index) return;
                var previous = Editor;
                await Edit(Layouts[next]);
                if (previous == Editor) gtk_combo_box_set_active(picker, index);
            }
            picker = Combo(Layouts.Select(l => l.Name), index, Switch);
            Name(picker, "Workspace");
            Pack(header, picker);
        }
        var row = Gtk.Box(false);
        Pack(row, Label("Name"));
        NameEntry = Entry(original?.Name ?? "", "Workspace name");
        Pack(row, NameEntry, true);
        FocusCheck = Check("Focus mode", original?.FocusMode ?? false, _ => { });
        Tip(FocusCheck, "Minimize other windows when applying this layout.");
        Name(FocusCheck, "Focus mode, minimize other windows when applying");
        Pack(row, FocusCheck);
        Pack(page, row);
        var editor = Editor = new VisualEditor(displays);
        Pack(page, editor.Widget, true);
        dirty = () => editor.HasChanges || Read(NameEntry) != (original?.Name ?? "") ||
            Active(FocusCheck) != (original?.FocusMode ?? false);
        var selected = profile?.Windows ?? [];
        editor.SetWindows(selected, [], false);

        SaveDraft = () =>
        {
            if (Busy || !SameSetup()) return;
            var title = Read(NameEntry).Trim();
            if (title.Length is < 1 or > 64 || title.Any(char.IsControl))
            {
                Tell("Enter a workspace name of up to 64 characters.");
                Focus(NameEntry);
                return;
            }
            if (Layouts.Any(l => l != original && title.Equals(l.Name, StringComparison.OrdinalIgnoreCase)))
            {
                Tell("This name is taken. Choose another name.");
                Focus(NameEntry);
                return;
            }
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
                    : "Drag to move. Resize from the corner. Apps stay in place until you apply.");
        });
        RefreshDraft = () => Refresh(true);
        var palette = Button("", EditorThemes);
        ButtonSymbol(palette, "applications-graphics-symbolic", "Appearance");
        var mode = Appearance.ToggleButton(compact: true);
        Pack(header, palette);
        Pack(header, mode);
        var refresh = Button("Refresh", () => _ = Refresh(true));
        Enable(refresh, supported);
        Tip(refresh, "Replace matching positions and states with their current values.");
        Pack(header, refresh);
        EditorControls = (palette, mode, refresh);
        var footer = Gtk.Box(false);
        if (original != null)
        {
            Pack(footer, Button("Delete", () =>
            {
                if (Message(Window, $"Delete “{original.Name}” and all its arrangements? Apps will stay open.", true))
                    Save(original, null);
            }, "destructive-action"));
        }
        Pack(footer, Label(""), true);
        Pack(footer, Button("Cancel", Cancel));
        Pack(footer, Button("Save", SaveDraft, "suggested-action"));
        Pack(page, footer);
        Show(page);
        if (supported) await Refresh(false);
        if (original == null) Focus(NameEntry);
    }
}
