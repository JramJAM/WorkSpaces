// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;
using Geometry = Jam.VisualEditorGeometry;

namespace Jam;

// This widget only edits a draft. Scanning, saving and applying belong to the host.
internal sealed partial class VisualEditor
{
    sealed class Choice(Live item, Live? open, bool included)
    {
        internal readonly Live Original = item;
        internal readonly Live? Open = open;
        internal Live Item = item;
        internal bool Included = included;
        internal nint Row, Check, Activate, Description;
    }

    readonly Display[] displays;
    readonly List<Choice> choices = [];
    readonly nint rows = G.Box(true, 4), count = G.Label(""), list;
    readonly nint activeName = ShortLabel(""), details = G.Label(""), board;
    readonly nint monitor, state, reset, snap, arrange, presetHint = G.Label("");
    int presetIndex;
    internal nint QuickLayout { get; }
    Live[] baseline = [];
    int index = -1;
    bool updating, reveal;
    Choice? Current => index < 0 ? null : choices[index];
    internal nint Widget { get; }
    internal Live[] Result => choices.Where(c => c.Included).Select(c => c.Item).ToArray();
    internal bool HasChanges => !baseline.SequenceEqual(Result);

    internal VisualEditor(Display[] displays)
    {
        this.displays = displays;
        var columns = G.Box(false, 16);
        Widget = G.Scroll(columns);
        var sidebar = G.Box(true);
        G.Style(sidebar, "card");
        G.Style(sidebar, "inspector");
        var heading = G.Box(false);
        G.Pack(heading, G.Label("Windows", "section"), true);
        G.Style(count, "dim-label");
        G.Pack(heading, count);
        G.Pack(sidebar, heading);
        list = G.Scroll(rows);
        G.Size(list, 212, 150);
        gtk_scrolled_window_set_policy(list, 2, 1); // Wrapping rows, vertical scrolling only.
        G.Name(list, "Available windows");
        G.Pack(sidebar, list, true);
        G.Connect(rows, "size-allocate", new G.Notification((_, _, _) => RevealSelection()));

        var panel = G.Box(true, 8);
        G.Pack(columns, panel, true);
        G.Pack(columns, sidebar);
        G.StackWhen(Widget, columns, width => width < 770);
        var title = G.Box(false, 12);
        G.Pack(title, G.Label("Visual layout", "heading"));
        gtk_label_set_xalign(activeName, 1);
        G.Pack(title, activeName, true);
        snap = G.Check("Snap to edges", true, _ => { });
        G.Tip(snap, "Hold Ctrl while dragging to temporarily disable snapping.");
        G.Pack(title, snap);
        G.Pack(panel, title);
        var presets = G.Box(false);
        G.Pack(presets, G.Label("Quick layout", "section"));
        QuickLayout = G.Combo(Presets.Select(p => p.Label), 0, i => { presetIndex = i; UpdatePreset(); });
        AddPresetDiagrams(QuickLayout);
        G.Name(QuickLayout, "Quick layout");
        G.Pack(presets, QuickLayout, true);
        arrange = G.Button("Arrange", () => Arrange(presetIndex));
        G.Pack(presets, arrange);
        G.Pack(panel, presets);
        G.Style(presetHint, "dim-label");
        G.Pack(panel, presetHint);
        board = MakeBoard();
        G.Pack(panel, board, true);
        var placement = G.Box(false);
        G.Pack(panel, placement);
        G.Pack(placement, details, true);
        reset = G.Button("Reset window", ResetWindow);
        G.Tip(reset, "Undo all edits to this window");
        G.Pack(placement, reset);
        var tools = G.Box(false);
        G.Pack(panel, tools);
        monitor = Combo(tools, "Display", displays.Select((d, i) =>
            d.Label.Length > 15 ? $"Display {i + 1}" : d.Label), i =>
        {
            if (!updating && Current != null && i >= 0)
                Change(Geometry.Transfer(Current.Item, displays[i]));
        });
        state = Combo(tools, "Window state", ["Normal", "Maximized", "Minimized", "Minimized (opens maximized)"], i =>
        {
            if (!updating && Current != null && i >= 0)
                Change(Current.Item with { Maximized = i is 1 or 3, Minimized = i >= 2, NormalPlacement = null });
        });
        G.Pack(panel, G.Label("Arrows move · Shift + arrows resize · Ctrl for one pixel or drag without snapping.", "dim-label"));
        SelectWindow(-1);
    }

    static nint Combo(nint parent, string caption, IEnumerable<string> options, Action<int> changed)
    {
        var box = G.Box(true, 4);
        G.Pack(parent, box, true);
        G.Pack(box, G.Label(caption, "section"));
        var combo = G.Combo(options, -1, changed);
        G.Name(combo, caption);
        G.Pack(box, combo);
        return combo;
    }

    static nint ShortLabel(string text)
    {
        var label = G.Label(text);
        gtk_label_set_line_wrap(label, 0);
        gtk_label_set_ellipsize(label, 3);
        gtk_label_set_max_width_chars(label, 18);
        return label;
    }

    internal int SetWindows(Live[] selected, Live[] open, bool capture)
    {
        var matches = Matching.Pair(selected, open);
        var paired = matches.Values.ToHashSet();
        int active = choices.Take(index).Count(c => c.Included);
        if (!capture) baseline = selected;
        gesture = null;
        index = -1;
        choices.Clear();
        G.Clear(rows);
        foreach (var saved in selected)
        {
            matches.TryGetValue(saved, out var current);
            AddWindow(capture && current != null ? current : saved, current, true);
        }
        foreach (var window in open.Where(w => !paired.Contains(w)))
            AddWindow(window, window, false);
        G.Show(rows);
        SelectWindow(Math.Min(active, selected.Length - 1));
        UpdateCount();
        return matches.Count;
    }

    void AddWindow(Live item, Live? open, bool included)
    {
        int i = choices.Count;
        var choice = new Choice(item, open, included);
        choices.Add(choice);
        choice.Row = G.Box(false, 2);
        choice.Check = G.Check("", included, enabled =>
        {
            choice.Included = enabled;
            if (enabled) SelectWindow(i);
            else if (i == index)
            {
                int next = choices.FindIndex(i, c => c.Included);
                SelectWindow(next >= 0 ? next : choices.FindLastIndex(c => c.Included));
            }
            else gtk_widget_queue_draw(board);
            UpdateCount();
        });
        choice.Activate = G.Button("", () =>
        {
            if (choice.Included) SelectWindow(i);
            else G.Active(choice.Check, true);
            G.Focus(board);
        }, "flat");
        G.Clear(choice.Activate);
        var text = G.Box(true, 2);
        var heading = ShortLabel($"{i + 1}. {item.Name}");
        G.Style(heading, "section");
        G.Pack(text, heading);
        choice.Description = G.Label("", "description");
        gtk_label_set_max_width_chars(choice.Description, 21);
        G.Pack(text, choice.Description);
        G.Add(choice.Activate, text);
        G.Pack(choice.Row, choice.Check);
        G.Pack(choice.Row, choice.Activate, true);
        G.Pack(rows, choice.Row);
        Describe(choice);
    }

    void UpdateCount()
    {
        G.Text(count, $"{choices.Count(c => c.Included)} selected");
        UpdatePreset();
    }

    void UpdatePreset()
    {
        if (gesture != null) return;
        var (hint, edits) = Plan(presetIndex);
        G.Text(presetHint, hint);
        G.Enable(arrange, edits.Length > 0);
        G.Name(arrange, $"Arrange. {hint}");
    }

    static void Describe(Choice choice)
    {
        var item = choice.Item;
        var prefix = choice.Open == null ? "Saved position only\n" : "";
        var suffix = choice.Open == null || choice.Open.Minimized == item.Minimized ? "" :
            choice.Open.Minimized ? "\nNow minimized" : "\nNow visible";
        var label = $"{item.Name}, {prefix}{item.Position}{suffix}";
        G.Text(choice.Description, prefix + item.LocationSummary.Replace("  ·  ", ", ") + suffix);
        G.Name(choice.Check, $"Include {label}");
        G.Name(choice.Activate, $"Arrange {label}");
        G.Tip(choice.Row, label);
    }

    static void Highlight(Choice? choice, bool selected)
    {
        if (choice == null) return;
        G.Style(choice.Activate, "flat", !selected);
        G.Style(choice.Activate, "suggested-action", selected);
    }

    void SelectWindow(int next)
    {
        gesture = null;
        Highlight(Current, false);
        index = next;
        Highlight(Current, true);
        reveal = Current != null;
        RevealSelection();
        G.Text(activeName, Current == null ? "" : $"{index + 1}. {Current.Item.Name}");
        gtk_widget_set_can_focus(board, Current == null ? 0 : 1);
        G.Enable(monitor, Current != null);
        G.Enable(state, Current != null);
        ShowPlacement();
    }

    void RevealSelection()
    {
        if (!reveal || Current == null) return;
        gtk_widget_get_allocation(Current.Row, out var area);
        if (area.Height <= 1) return; // Wait for the first allocation after a refresh.
        reveal = false;
        gtk_adjustment_clamp_page(gtk_scrolled_window_get_vadjustment(list), area.Y, area.Y + area.Height);
    }

    void ShowPlacement()
    {
        var item = Current?.Item;
        var screen = item == null ? null : Geometry.Screen(item, displays);
        updating = true;
        G.gtk_combo_box_set_active(monitor, screen == null ? -1 : Array.IndexOf(displays, screen));
        G.gtk_combo_box_set_active(state, item == null ? -1 : (item.Minimized ? 2 : 0) + (item.Maximized ? 1 : 0));
        updating = false;
        G.Enable(reset, item != Current?.Original);
        UpdatePreset();
        var description = "Check a window to add it to the layout.";
        if (item != null && screen != null)
        {
            var box = Geometry.Visible(item, screen);
            var prefix = screen.Id == item.Screen.Id ? "" : "Saved display disconnected. Preview on ";
            description = $"{prefix}{screen.Label} · Left {box.X - screen.Work.X} · Top {box.Y - screen.Work.Y} · {box.W} × {box.H}";
        }
        G.Text(details, description);
        G.Name(board, item == null ? description : $"Arrange {item.Name}, {description}");
        gtk_widget_queue_draw(board);
    }

    void RefreshWindow(int i) => Describe(choices[i]);

    bool Change(Live item)
    {
        if (Current == null || item == Current.Item) return false;
        Current.Item = item;
        RefreshWindow(index);
        ShowPlacement();
        return true;
    }

    internal void ResetWindow()
    {
        if (Current != null) Change(Current.Original);
    }

    internal bool Nudge(int dx, int dy, bool resize = false) =>
        gesture == null && Current is { Item: var item } &&
        Change(Geometry.Adjust(item, Geometry.Screen(item, displays), dx, dy, resize));

    [StructLayout(LayoutKind.Sequential)] struct Allocation { internal int X, Y, Width, Height; }
    [DllImport(G.LIB)] static extern void gtk_widget_get_allocation(nint widget, out Allocation allocation);
    [DllImport(G.LIB)] static extern void gtk_widget_queue_draw(nint widget);
    [DllImport(G.LIB)] static extern void gtk_widget_set_can_focus(nint widget, int enabled);
    [DllImport(G.LIB)] static extern void gtk_scrolled_window_set_policy(nint scroll, int horizontal, int vertical);
    [DllImport(G.LIB)] static extern nint gtk_scrolled_window_get_vadjustment(nint scroll);
    [DllImport(G.LIB)] static extern void gtk_adjustment_clamp_page(nint adjustment, double lower, double upper);
    [DllImport(G.LIB)] static extern void gtk_label_set_xalign(nint label, float align);
    [DllImport(G.LIB)] static extern void gtk_label_set_ellipsize(nint label, int mode);
    [DllImport(G.LIB)] static extern void gtk_label_set_line_wrap(nint label, int wrap);
    [DllImport(G.LIB)] static extern void gtk_label_set_max_width_chars(nint label, int chars);
}
