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
    readonly nint rows = G.Box(true, 0), count = G.Label(""), list;
    readonly nint activeName = ShortLabel(""), details = G.Label(""), mark, board;
    readonly nint monitor, state, reset, snap, arrange;
    int presetIndex;
    internal nint QuickLayout { get; }
    internal nint DisplayChoice => monitor;
    internal nint PositionLabel => details;
    internal nint MoveSidebar { get; }
    static bool sidebarFirst = true; // Session preference shared by successive workspace editors.
    Live[] baseline = [];
    int index = -1;
    bool updating, reveal;
    Choice? Current => index < 0 ? null : choices[index];
    internal nint Widget { get; }
    internal Live[] Result => choices.Where(c => c.Included).Select(c => c.Item).ToArray();
    internal bool HasChanges => !baseline.SequenceEqual(Result);

    internal VisualEditor(MainWindow owner, Display[] displays, nint focusCheck, nint delete)
    {
        this.displays = displays;
        var columns = G.Box(false, 0);
        Widget = G.Scroll(columns);
        G.Style(columns, "editor-body");
        var panel = G.Box(true, 0);
        G.Pack(columns, panel, true);

        var presets = G.Box(false, 10);
        G.Style(presets, "editor-toolbar");
        var commands = G.Box(false);
        QuickLayout = G.Combo(Presets.Select(p => p.Label), 0, i => { presetIndex = i; UpdatePreset(); });
        LimitCaption(QuickLayout, 22);
        AddPresetDiagrams(QuickLayout);
        G.Name(QuickLayout, "Layout preset");
        G.Pack(commands, QuickLayout);
        arrange = G.Button("Arrange", () => Arrange(presetIndex));
        G.Pack(commands, arrange);
        G.Pack(presets, commands);
        var options = G.Box(false, 12);
        snap = G.Check("Snap to edges", true, _ => { });
        G.Tip(snap, "Hold Ctrl while dragging to temporarily disable snapping.");
        G.Pack(options, snap, true);
        G.Pack(options, focusCheck);
        if (delete != 0) G.Pack(options, delete);
        G.Pack(presets, options, true);
        G.Pack(panel, presets);
        G.StackWhen(panel, presets, width =>
        {
            gtk_widget_get_preferred_width(commands, out _, out int a);
            gtk_widget_get_preferred_width(options, out _, out int b);
            return width < a + b + 42;
        });

        board = MakeBoard();
        G.Style(board, "editor-board");
        AddCanvas(panel, owner);
        var headingRow = G.Box(false, 12);
        G.Style(headingRow, "property-heading");
        G.Pack(headingRow, G.Label("Window properties", "section"), true);
        G.Pack(headingRow, G.Label("Changes stay in this draft until saved.", "dim-label"));
        G.Pack(panel, headingRow);

        var controls = G.Box(false, 14);
        G.Style(controls, "properties");
        G.Pack(panel, controls);
        var tools = G.Box(false, 12);
        G.Pack(controls, tools, true);
        var selected = Field(tools, "Selected window");
        var placement = G.Box(false);
        G.Style(activeName, "section");
        mark = gtk_drawing_area_new();
        G.Size(mark, 18, 18);
        G.gtk_widget_set_valign(mark, 3);
        G.Connect(mark, "draw", new G.Event((widget, cr, _) =>
        {
            if (Current != null) new Painter(widget, cr).AppMark(Current.Item, 9, 9, 18);
            return 1;
        }));
        G.Pack(placement, mark);
        G.Pack(placement, activeName);
        G.gtk_widget_set_valign(placement, 3);
        G.Pack(selected, placement, true);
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
        var position = G.Box(false, 10);
        G.Pack(controls, position, true);
        G.Style(details, "coordinates");
        G.Pack(Field(position, "Position & size"), details, true);
        reset = G.Button("Reset window", ResetWindow);
        G.gtk_widget_set_valign(reset, 2);
        G.Tip(reset, "Undo all edits to this window.");
        G.Pack(position, reset);
        G.StackWhen(panel, controls, width => width < 775);
        G.StackWhen(panel, tools, width => width < 490);
        var footer = G.Box(false, 8);
        G.Style(footer, "editor-footer");
        if (G.gtk_icon_theme_has_icon(G.gtk_icon_theme_get_default(), "input-keyboard-symbolic"))
            G.Pack(footer, G.gtk_image_new_from_icon_name("input-keyboard-symbolic", 1));
        G.Pack(footer, G.Label("Arrows move    Shift resizes    Ctrl adjusts by 1 px    Esc cancels", "dim-label"));
        G.Pack(panel, footer);

        var sidebar = G.Box(true, 0);
        G.Style(sidebar, "editor-windows");
        var heading = G.Box(false, 4);
        G.Style(heading, "window-heading");
        G.Pack(heading, G.Label("Windows", "section"), true);
        G.Style(count, "dim-label");
        G.Pack(heading, count);
        bool stacked = false;
        MoveSidebar = G.Button("", () =>
        {
            sidebarFirst = !sidebarFirst;
            gtk_box_reorder_child(columns, sidebar, sidebarFirst ? 0 : 1);
            UpdateArrow();
        }, "flat");
        G.Style(MoveSidebar, "editor-symbol");
        G.Pack(heading, MoveSidebar);
        void UpdateArrow()
        {
            G.Style(sidebar, "first", sidebarFirst);
            G.Style(sidebar, "stacked", stacked);
            var (arrow, direction) = stacked
                ? (sidebarFirst ? ("↓", "bottom") : ("↑", "top"))
                : (sidebarFirst ? ("→", "right") : ("←", "left"));
            gtk_button_set_label(MoveSidebar, arrow);
            var caption = $"Move Windows panel to the {direction}";
            G.Name(MoveSidebar, caption);
            G.Tip(MoveSidebar, caption);
        }
        UpdateArrow();
        G.Pack(sidebar, heading);
        list = G.Scroll(rows);
        G.Size(list, 202, 150);
        gtk_scrolled_window_set_policy(list, 2, 1);
        G.Name(list, "Available windows");
        G.Pack(sidebar, list, true);
        G.Connect(rows, "size-allocate", new G.Notification((_, _, _) => RevealSelection()));
        G.Pack(columns, sidebar);
        if (sidebarFirst) gtk_box_reorder_child(columns, sidebar, 0);
        G.StackWhen(Widget, columns, width => width < 810);
        G.OnResize(Widget, (width, _) =>
        {
            G.Size(list, Math.Clamp((int)(width * .205), 202, 336), 150);
            if (stacked == (width < 810)) return;
            stacked = width < 810;
            UpdateArrow();
        });
        SelectWindow(-1);
    }

    internal void OpenDraft(int windowIndex, int preset)
    {
        if (windowIndex >= 0 && windowIndex < choices.Count && choices[windowIndex].Included)
        {
            SelectWindow(windowIndex);
            G.Focus(board);
        }
        bool apply = (uint)preset < Presets.Length;
        G.gtk_combo_box_set_active(QuickLayout, apply ? preset : InitialPreset());
        if (apply) Arrange(preset);
    }

    static nint Field(nint parent, string caption)
    {
        var box = G.Box(true, 4);
        G.Pack(parent, box, true);
        G.Pack(box, G.Label(caption, "editor-field"));
        return box;
    }

    static nint Combo(nint parent, string caption, IEnumerable<string> options, Action<int> changed)
    {
        var box = Field(parent, caption);
        var combo = G.Combo(options, -1, changed);
        G.Name(combo, caption);
        LimitCaption(combo, 18);
        G.Pack(box, combo);
        return combo;
    }

    static nint ShortLabel(string text)
    {
        var label = G.Label(text);
        G.gtk_label_set_line_wrap(label, false);
        G.gtk_label_set_ellipsize(label, 3);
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
        {
            if (choices.Count == selected.Length && selected.Length != 0)
                G.Pack(rows, G.Label("Other open windows", "other-windows"));
            AddWindow(window, window, false);
        }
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
        var heading = ShortLabel(item.Name);
        G.Style(heading, "section");
        G.Pack(text, heading);
        choice.Description = ShortLabel("");
        G.Style(choice.Description, "description");
        G.Pack(text, choice.Description);
        var content = G.Box(false, 7);
        G.Pack(content, AppIcon(item));
        G.Pack(content, text, true);
        G.Add(choice.Activate, content);
        G.Style(choice.Row, "editor-window");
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
        if (edits.Length > 0) hint += "\n" + string.Join(" → ", edits.Select(e => e.Item.Name));
        G.Tip(QuickLayout, hint);
        G.Tip(arrange, hint);
        G.Enable(arrange, edits.Length > 0);
        G.Name(arrange, $"Arrange. {hint}");
    }

    static void Describe(Choice choice)
    {
        var item = choice.Item;
        var prefix = choice.Open == null ? "Saved only · " : "";
        var suffix = choice.Open == null || choice.Open.Minimized == item.Minimized ? "" :
            choice.Open.Minimized ? " · Now minimized" : " · Now visible";
        var label = $"{item.Name}, {prefix}{item.Position}{suffix}";
        G.Text(choice.Description, $"{prefix}{item.Screen.Label} · {item.StateLabel}{suffix}");
        G.Name(choice.Check, $"Include {label}");
        G.Name(choice.Activate, $"Arrange {label}");
        G.Tip(choice.Row, label);
    }

    static void Highlight(Choice? choice, bool selected)
    {
        if (choice == null) return;
        G.Style(choice.Row, "chosen", selected);
    }

    void SelectWindow(int next)
    {
        gesture = null;
        Highlight(Current, false);
        index = next;
        Highlight(Current, true);
        reveal = Current != null;
        RevealSelection();
        G.Text(activeName, Current?.Item.Name ?? "None");
        G.Tip(activeName, Current?.Item.Name ?? "");
        gtk_widget_queue_draw(mark);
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
            description = $"{box.W} × {box.H} · X {box.X - screen.Work.X}  Y {box.Y - screen.Work.Y}";
            if (screen.Id != item.Screen.Id) description += $" · Saved display disconnected. Preview on {screen.Label}";
            G.Tip(monitor, screen.Label);
            G.Tip(state, item.StateLabel);
        }
        var title = item == null ? "Select windows to arrange" :
            $"{item.Name}    │    {screen!.Label}" + (screen.Primary ? " · Primary" : "");
        G.Text(canvasTitle, title);
        G.Tip(canvasTitle, title);
        if (detachedTitle != 0) G.Text(detachedTitle, title);
        G.Text(details, description);
        G.Name(board, item == null ? description : $"Arrange {item.Name}, {screen!.Label}, {description}. Arrows move, Shift resizes.");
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
    [DllImport(G.LIB)] static extern void gtk_box_reorder_child(nint box, nint child, int position);
    [DllImport(G.LIB)] static extern void gtk_button_set_label(nint button, string label);
    [DllImport(G.LIB)] static extern void gtk_widget_get_preferred_width(nint widget, out int minimum, out int natural);
    [DllImport(G.LIB)] static extern void gtk_label_set_max_width_chars(nint label, int chars);
}
