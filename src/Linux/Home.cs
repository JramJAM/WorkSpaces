// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    internal WorkspaceBrowser Browser { get; } = new();
    internal nint SearchEntry, FilterChoice, SortButton, GalleryButton, ListButton, DetailsButton, Split;
    internal readonly List<nint> SelectButtons = [], PlacementButtons = [], PresetButtons = [];
    Layout[] rows = [];
    Display[] screens = [];
    nint openEditor, countLabel, collection, panel, footer, information, hints;
    int columns = 3;
    double detailsWidth = .41;

    internal void Home()
    {
        ResetPage();
        Style(page, "home");
        gtk_box_set_spacing(page, 0);
        screens = Connected();
        HomeToolbar();
        HomeHeading();
        collection = Gtk.Box(true, 0);
        Style(collection, "collection");
        Pack(page, collection, true);
        footer = Gtk.Box(false, 14);
        Style(footer, "home-footer");
        information = Line("");
        hints = Line("");
        var keyHints = hints;
        OnResize(footer, (width, _) => gtk_widget_set_visible(keyHints, width >= 690 && rows.Length > 0 &&
            statusMessage.Length == 0));
        Pack(footer, information, true);
        Pack(footer, hints);
        if (TrayAvailable) Pack(footer, IconButton("Hide to tray", "go-bottom-symbolic", Hide, "flat"));
        Pack(page, footer);
        HomeVisible = true;
        if (offerWayland) ConnectionBar();
        Show(page);
        RefreshRows();
        if (returnToTray && TrayAvailable) Hide();
        returnToTray = false;
    }

    void HomeToolbar()
    {
        var bar = Gtk.Box(false, 8);
        Style(bar, "home-bar");
        var commands = Gtk.Box(false, 8);
        var brand = Button("", ShowLicense, "flat");
        Name(brand, "JAM WorkSpaces license");
        Tip(brand, "JAM WorkSpaces license");
        Clear(brand);
        var title = Gtk.Box(false, 7);
        if (IconLoaded) AddBrand(title);
        Pack(title, Label("JAM WorkSpaces", "brand"));
        Add(brand, title);
        Pack(commands, brand);
        var create = IconButton("New workspace", "list-add-symbolic", () => _ = Edit(null), "suggested-action");
        Enable(create, supported);
        Tip(create, "New workspace · Ctrl+N");
        Pack(commands, create);
        openEditor = IconButton("Visual Editor", "view-dual-symbolic", () => _ = Edit(Browser.Selected));
        Tip(openEditor, "Open Visual Editor · Ctrl+E");
        Pack(commands, openEditor);
        Pack(bar, commands, true);

        var tools = Gtk.Box(false, 5);
        SearchEntry = gtk_search_entry_new();
        const string search = "Find workspace or app";
        gtk_entry_set_placeholder_text(SearchEntry, search);
        gtk_entry_set_text(SearchEntry, Browser.Search);
        Name(SearchEntry, search);
        Tip(SearchEntry, search + " · Ctrl+F");
        Size(SearchEntry, 242, -1);
        gtk_widget_set_valign(SearchEntry, 3);
        On(SearchEntry, "changed", () =>
        {
            if (!HomeVisible) return;
            Browser.Search = Read(SearchEntry);
            RefreshRows(false);
        });
        Pack(tools, SearchEntry, true);
        Pack(tools, Symbol("Appearance", "applications-graphics-symbolic", Themes));
        var toggle = Appearance.ToggleButton(compact: true);
        Style(toggle, "flat");
        Pack(tools, toggle);
        Pack(bar, tools);
        ResponsiveBar(bar, commands, tools);
    }

    void HomeHeading()
    {
        var row = Gtk.Box(false, 6);
        Style(row, "home-heading");
        var title = Gtk.Box(false);
        Pack(title, Label("Workspaces", "heading"));
        countLabel = Label("", "dim-label");
        Pack(title, countLabel);
        Pack(row, title, true);
        var tools = Gtk.Box(false, 4);
        FilterChoice = Combo(["All workspaces", "Focus mode", "One display", "Two displays"], Browser.Filter, index =>
        {
            Browser.Filter = index;
            RefreshRows(false);
        });
        Name(FilterChoice, "Filter workspaces");
        gtk_widget_set_valign(FilterChoice, 3);
        Pack(tools, FilterChoice);
        SortButton = Button("", () =>
        {
            Browser.Sort = (Browser.Sort + 1) % 3;
            RefreshRows(false);
        }, "flat");
        Pack(tools, SortButton);
        GalleryButton = IconButton("Gallery", "view-grid-symbolic", () => View(false), "flat");
        ListButton = IconButton("List", "view-list-symbolic", () => View(true), "flat");
        DetailsButton = IconButton("Details", "sidebar-show-right-symbolic", ToggleDetails, "flat");
        Tip(GalleryButton, "Gallery view · G");
        Tip(ListButton, "List view · L");
        Pack(tools, GalleryButton);
        Pack(tools, ListButton);
        Pack(tools, DetailsButton);
        Pack(row, tools);
        ResponsiveBar(row, title, tools);
    }

    void ResponsiveBar(nint bar, nint left, nint right)
    {
        // The scroller lets a narrow window shrink past the natural width of both groups.
        var wrapper = Scroll(bar);
        gtk_scrolled_window_set_policy(wrapper, 1, 2);
        gtk_scrolled_window_set_propagate_natural_height(wrapper, true);
        Pack(page, wrapper);
        StackWhen(wrapper, bar, width =>
        {
            gtk_widget_get_preferred_width(left, out _, out int a);
            gtk_widget_get_preferred_width(right, out _, out int b);
            return width < a + b + 40;
        });
    }

    void HomeStatus(string message)
    {
        statusMessage = message;
        if (Busy) { gtk_widget_hide(footer); return; }
        gtk_widget_hide(status);
        Show(footer);
        string note = message.Length > 0 ? message : "Saved on this device    │    " + Count(screens.Length, "display") + " connected";
        Text(information, note);
        Tip(information, note);
        if (message.Length > 0 || rows.Length == 0) gtk_widget_hide(hints);
        else Text(hints, (Browser.List ? "↑ ↓" : "← ↑ ↓ →") + "  Select     Enter  " +
            (pending?.Item == Browser.Selected ? "Undo" : "Apply") + "     F2  Rename     F4  Details");
        if (gtk_widget_get_allocated_width(footer) < 690) gtk_widget_hide(hints);
    }

    void ToggleDetails()
    {
        Browser.ToggleDetails();
        RefreshRows();
    }

    void View(bool list)
    {
        Browser.List = list;
        RefreshRows();
    }

    void RefreshRows(bool focus = true)
    {
        rows = Browser.Visible(Layouts, screens);
        Text(countLabel, rows.Length.ToString());
        Style(GalleryButton, "active-view", !Browser.List);
        Style(ListButton, "active-view", Browser.List);
        Style(DetailsButton, "active-view", Browser.List && Browser.Details);
        Name(GalleryButton, Browser.List ? "Gallery" : "Gallery, selected");
        Name(ListButton, Browser.List ? "List, selected" : "List");
        Name(DetailsButton, Browser.List && Browser.Details ? "Hide details" : "Show details in list view");
        Tip(DetailsButton, (Browser.List && Browser.Details ? "Hide details" : "Show details in list view") + " · F4");
        string[] orders = ["Saved order", "A to Z", "Z to A"];
        string[] icons = ["view-sort-descending-symbolic", "view-sort-ascending-symbolic", "view-sort-descending-symbolic"];
        ButtonSymbol(SortButton, icons[Browser.Sort], "Sort");
        Name(SortButton, "Sort by name · " + orders[Browser.Sort]);
        Tip(SortButton, "Sort by name · " + orders[Browser.Sort]);
        Style(SortButton, "active-view", Browser.Sort != 0);
        Clear(collection);
        Cards.Clear();
        SelectButtons.Clear();
        PlacementButtons.Clear();
        PresetButtons.Clear();
        Split = panel = 0;
        if (rows.Length == 0) Pack(collection, EmptyHome(), true);
        else if (Browser.List) Pack(collection, ListView(), true);
        else Pack(collection, Gallery(), true);
        Show(collection);
        SelectWorkspace(Browser.Selected, focus);
    }

    nint EmptyHome()
    {
        var intro = Gtk.Box(true, 12);
        Style(intro, "card");
        Style(intro, "intro");
        gtk_widget_set_valign(intro, 3);
        if (Layouts.Length == 0)
        {
            Pack(intro, Label("Start with your windows in place", "heading"));
            Pack(intro, Label(supported
                ? "Arrange your apps and choose New workspace. Pick the windows to remember and name your layout."
                : offerWayland ? "Enable the companion extension, then connect to GNOME to capture Wayland windows."
                : "Use an X11 desktop with a compatible window manager to capture and apply layouts."));
            if (supported) Pack(intro, Button("New workspace", () => _ = Edit(null), "suggested-action"));
        }
        else
        {
            Pack(intro, Label("No matching workspaces", "heading"));
            Pack(intro, Label("Try another name or remove the filter."));
            Pack(intro, Button("Clear filters", ClearFilters));
        }
        return Scroll(intro);
    }

    void ClearFilters()
    {
        Browser.Search = "";
        Browser.Filter = 0;
        Home();
    }

    void SelectWorkspace(Layout? item, bool focus = true)
    {
        Browser.Selected = item;
        Enable(openEditor, item != null && Compatible(item));
        for (int i = 0; i < Cards.Count; i++)
        {
            bool selected = rows[i] == item;
            Style(Cards[i].Card, "picked", selected);
            Style(Cards[i].Apply, "suggested-action", selected || pending?.Item == rows[i]);
            if (selected && focus) Focus(SelectButtons[i]);
        }
        if (panel != 0 && item != null) Details(item);
        HomeStatus("");
    }

    internal bool HomeKey(uint key, uint modifiers)
    {
        if ((modifiers & (1 | 8 | 0x1c000000)) != 0) return false;
        var focused = gtk_window_get_focus(Window);
        var selected = Browser.Selected;
        if ((modifiers & 4) != 0)
        {
            switch (key)
            {
                case 'f': Focus(SearchEntry); gtk_editable_select_region(SearchEntry, 0, -1); return true;
                case 'n' when supported: _ = Edit(null); return true;
                case 'e' when selected != null: _ = Edit(selected); return true;
                default: return false;
            }
        }
        const uint enter = 0xff0d, keypadEnter = 0xff8d, down = 0xff54, escape = 0xff1b;
        if (key == escape && (Browser.Search.Length > 0 || Browser.Filter != 0)) { ClearFilters(); return true; }
        if (focused == SearchEntry)
        {
            if (key is not (down or enter or keypadEnter) || rows.Length == 0) return false;
            SelectWorkspace(key == down ? rows[0] : selected);
            return true;
        }
        if (focused == FilterChoice || (focused != 0 && gtk_widget_is_ancestor(focused, FilterChoice))) return false;
        if (key == 'g') { View(false); return true; }
        if (key == 'l') { View(true); return true; }
        if (key == 0xffc1) { ToggleDetails(); return true; } // F4
        if (selected == null || (Split != 0 && focused == Split)) return false;
        int target = SelectButtons.IndexOf(focused);
        if (key == 0xffbf) // F2
        {
            if (target < 0 && focused != 0)
                target = Cards.FindIndex(c => gtk_widget_is_ancestor(focused, c.Card));
            _ = Edit(target < 0 ? selected : rows[target], rename: true);
            return true;
        }
        if (key is enter or keypadEnter && (target >= 0 || focused == 0))
        {
            var item = target < 0 ? selected : rows[target];
            if (supported && Compatible(item)) _ = Run(item);
            else Tell(Compatible(item) ? limitation : BackendHint);
            return true;
        }
        int step = key switch
        {
            0xff51 => -1, 0xff53 => 1, 0xff52 => -columns, down => columns,
            0xff50 => -rows.Length, 0xff57 => rows.Length, _ => 0
        };
        if (step == 0) return false;
        SelectWorkspace(Browser.Move(rows, step));
        return true;
    }

    [DllImport(LIB)] static extern nint gtk_search_entry_new();
    [DllImport(LIB)] static extern bool gtk_widget_is_ancestor(nint widget, nint ancestor);
    [DllImport(LIB)] static extern void gtk_scrolled_window_set_propagate_natural_height(nint scroll, bool propagate);
}
