// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Jam;

public partial class MainWindow
{
    TrayIcon? tray;
    bool returnToTray;

    internal TrayIcon StartTray()
    {
        if (tray != null) return tray;
        tray = new TrayIcon(this, TrayMenu, ShowFromTray);
        tray.AvailabilityChanged += TrayChanged;
        Closed += (_, _) =>
        {
            tray.AvailabilityChanged -= TrayChanged;
            tray.Dispose();
        };
        TrayChanged();
        return tray;
    }

    void TrayChanged()
    {
        if (closed) return;
        if (tray?.Available != true && !IsVisible) ShowFromTray();
        if (onList && active == null) Home();
        if (tray?.Available != true) Tell("The notification area is unavailable. Keep the window open or restart to try again.");
    }

    internal void ShowFromTray()
    {
        if (closed) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    void CaptureFromTray()
    {
        bool hidden = !IsVisible || WindowState == WindowState.Minimized;
        Edit(null, captureAll: true);
        returnToTray = hidden && !onList;
        ShowFromTray();
    }

    internal ContextMenu TrayMenu()
    {
        var menu = new ContextMenu { FontSize = FontSize };
        menu.Resources.MergedDictionaries.Add(Resources);
        bool Ready() => onList && active == null && !closed && !OwnedWindows.OfType<Window>().Any(w => w.IsVisible);

        static MenuItem Entry(string label, Action command, bool enabled = true)
        {
            // A workspace name is literal text, including any underscores.
            var entry = new MenuItem { Header = new TextBlock { Text = label }, IsEnabled = enabled };
            AutomationProperties.SetName(entry, label);
            entry.Click += (_, _) => { if (entry.IsEnabled) command(); };
            return entry;
        }

        menu.Items.Add(Entry("Open JAM WorkSpaces", ShowFromTray));
        menu.Items.Add(new Separator());
        var apply = new MenuItem { Header = "Apply workspace", IsEnabled = Ready() && layouts.Length > 0 };
        AutomationProperties.SetName(apply, "Apply workspace");
        foreach (var item in layouts)
            apply.Items.Add(Entry(item.Name, () =>
            {
                if (Ready() && layouts.Contains(item)) _ = Run(item, forceApply: true);
            }));
        menu.Items.Add(apply);
        var undo = pendingUndo;
        menu.Items.Add(Entry(undo == null ? "Undo" : $"Undo  ·  {undo.Owner.Name}", () =>
        {
            if (Ready() && undo != null && pendingUndo == undo) _ = Run(undo.Owner);
        }, Ready() && undo != null));
        menu.Items.Add(Entry("Capture new workspace", () =>
        {
            if (Ready()) CaptureFromTray();
        }, Ready()));
        if (active != null)
        {
            var operation = active;
            menu.Items.Add(Entry("Cancel operation", () => { if (active == operation) operation.Cancel(); }));
        }
        menu.Items.Add(new Separator());
        if (IsVisible && tray?.Available == true)
            menu.Items.Add(Entry("Hide to tray", () => { if (Ready() && tray?.Available == true) Hide(); }, Ready()));
        menu.Items.Add(Entry("Exit", () =>
        {
            if (HasUnsavedChanges) ShowFromTray();
            Close();
        }));
        return menu;
    }
}
