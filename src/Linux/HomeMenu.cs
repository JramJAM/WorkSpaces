// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    [DllImport(LIB)] static extern nint gtk_menu_bar_new();
    [DllImport(LIB)] static extern nint gtk_menu_item_new_with_mnemonic(string title);

    static nint MenuBar()
    {
        var bar = gtk_menu_bar_new();
        Style(bar, "workbench-menu");
        return bar;
    }

    static nint Menu(nint bar, string title)
    {
        var item = gtk_menu_item_new_with_mnemonic(title);
        var menu = gtk_menu_new();
        gtk_menu_shell_append(bar, item);
        gtk_menu_item_set_submenu(item, menu);
        return menu;
    }

    static nint MenuItem(nint menu, string title, Action command, bool enabled = true)
    {
        var item = gtk_menu_item_new_with_mnemonic(title);
        gtk_menu_shell_append(menu, item);
        On(item, "activate", command);
        Enable(item, enabled);
        return item;
    }

    nint renameMenu, applyMenu, updateMenu, clearMenu, moreRename;

    (nint Bar, nint Mode, nint Palette) WorkbenchMenu()
    {
        var row = Gtk.Box(false, 6);
        Style(row, "workbench-bar");
        var title = Label("JAM WorkSpaces", "section");
        Pack(row, title);
        var bar = MenuBar();
        Pack(row, bar, true);
        var toggle = Appearance.ToggleButton();
        Style(toggle, "flat");
        var palette = PaletteButton();
        Pack(row, toggle);
        Pack(row, palette);
        OnResize(row, (width, _) => gtk_widget_set_visible(title, width >= 650));
        Pack(page, row);
        return (bar, toggle, palette);
    }

    void HomeMenu()
    {
        var (bar, _, _) = WorkbenchMenu();
        var workspace = Menu(bar, "_Workspace");
        MenuItem(workspace, "_New workspace     Ctrl+N", () => _ = Edit(null), supported);
        MenuItem(workspace, "_Capture all windows", () => _ = Edit(null, true), supported);
        applyMenu = MenuItem(workspace, "_Apply", () => { if (Browser.Selected is { } item) _ = Run(item); });
        updateMenu = MenuItem(workspace, "_Quick Update", () =>
        {
            if (Browser.Selected is { } item) _ = QuickUpdate(item);
        });
        if (TrayAvailable) MenuItem(workspace, "_Hide to tray", Hide);
        MenuItem(workspace, "E_xit", RequestClose);

        var edit = Menu(bar, "_Edit");
        openEditor = MenuItem(edit, "_Visual Editor     Ctrl+E", () => _ = Edit(Browser.Selected));
        renameMenu = MenuItem(edit, "_Rename     F2", RenameSelected);
        MenuItem(edit, "_Find workspace or app     Ctrl+F", () => HomeKey('f', 4));
        var view = Menu(bar, "_View");
        MenuItem(view, "_List     L", () => View(true));
        MenuItem(view, "_Gallery     G", () => View(false));
        MenuItem(view, "_Toggle details     F4", ToggleDetails);
        MenuItem(view, "Color _themes", Themes);
        var help = Menu(bar, "_Help");
        MenuItem(help, "_Keyboard shortcuts", () => Message(Window,
            "Ctrl+N    New workspace\nCtrl+F    Find workspace or app\nCtrl+E    Open Visual Editor\n" +
            "G / L    Gallery / List\nArrow keys    Select workspace\nEnter    Apply or Undo the selected workspace\n" +
            "F2    Rename\nF4    Toggle details\nEsc    Clear filters or cancel", false));
        MenuItem(help, "_License", ShowLicense);
    }

    void RenameSelected()
    {
        if (Browser.Selected is { } item) _ = Edit(item, rename: true);
    }

    nint MoreCommands()
    {
        var menu = gtk_menu_new();
        moreRename = MenuItem(menu, "_Rename     F2", RenameSelected);
        MenuItem(menu, "_Capture all windows", () => _ = Edit(null, true), supported);
        clearMenu = MenuItem(menu, "C_lear filters     Esc", ClearFilters);
        MenuItem(menu, "Refresh _displays", RefreshMonitors);
        Show(menu);
        var button = gtk_menu_button_new();
        gtk_menu_button_set_popup(button, menu);
        ButtonSymbol(button, "view-more-symbolic", "More");
        Style(button, "flat");
        return button;
    }

    void UpdateHomeMenu(Layout? item)
    {
        bool editable = item != null && CanEdit(item);
        bool live = item != null && supported && Compatible(item);
        Enable(openEditor, editable);
        Enable(renameMenu, editable);
        Enable(moreRename, editable);
        Enable(applyMenu, live);
        Enable(updateMenu, live);
        Enable(clearMenu, Browser.Search.Length > 0 || Browser.Filter != 0);
        gtk_menu_item_set_label(applyMenu, pending != null && pending?.Item == item ? "_Undo" : "_Apply");
    }

    [DllImport(LIB)] static extern void gtk_menu_item_set_label(nint item, string label);
}
