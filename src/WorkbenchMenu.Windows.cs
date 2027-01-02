// Copyright (C) 2027 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Controls;

namespace Jam;

public partial class MainWindow
{
    void BuildMenus(Button? refresh = null)
    {
        MenuItem Group(string header)
        {
            var menu = new MenuItem { Header = header };
            Commands.Items.Add(menu);
            return menu;
        }

        static MenuItem Add(MenuItem parent, string title, string key, Action command)
        {
            var item = new MenuItem { Header = title, InputGestureText = key };
            item.Click += (_, _) => command();
            parent.Items.Add(item);
            return item;
        }

        var workspace = Group("_Workspace");
        var edit = Group("_Edit");
        var view = Group("_View");
        var help = Group("_Help");
        Add(workspace, "_New workspace", refresh != null ? "" : "Ctrl+N", () => Edit(null));
        if (refresh != null)
        {
            Add(workspace, "_Back to workspaces", "Esc", () => back?.Invoke());
            Add(edit, "_Save", "Ctrl+S", () =>
            {
                if (EditorHost.Content is VisualEditor editor && active == null) editor.SaveDraft?.Invoke();
            });
            Add(view, "_Pop Out or dock canvas", "Ctrl+Shift+P", () =>
            {
                if (EditorHost.Content is VisualEditor editor) editor.ToggleCanvas();
            });
            Add(edit, "_Refresh windows", "", () => refresh.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
        }
        else
        {
            var run = Add(workspace, "_Apply", "Enter", () => { if (browser.Selected is { } item) _ = Run(item); });
            var open = Add(edit, "Visual _Editor", "Ctrl+E", () => { if (browser.Selected is { } item) Edit(item); });
            var rename = Add(edit, "_Rename", "F2", () => { if (browser.Selected is { } item) Edit(item, rename: true); });
            var update = Add(edit, "_Quick Update", "", () => { if (browser.Selected is { } item) _ = QuickUpdate(item); });
            workspace.SubmenuOpened += (_, _) =>
            {
                run.IsEnabled = browser.Selected != null;
                run.Header = browser.Selected is { } item && UndoFor(item) != null ? "_Undo" : "_Apply";
            };
            edit.SubmenuOpened += (_, _) => open.IsEnabled = rename.IsEnabled = update.IsEnabled = browser.Selected != null;
            Add(edit, "_Find workspace or app", "Ctrl+F", () => { Search.Focus(); Search.SelectAll(); });
            Add(view, "_List", "L", () => ChangeView(true));
            Add(view, "_Gallery", "G", () => ChangeView(false));
            Add(view, "_Details", "F4", () => ChangeView(true, true));
        }
        Add(view, "Color _themes", "", () => OpenThemes.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
        Add(help, "_License", "", ShowLicense);
    }
}
