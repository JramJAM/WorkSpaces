// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Jam;

public partial class MainWindow
{
    Button? detailsDiagram;
    int placementCount;
    double DiagramHeight => Math.Clamp(Inspector.ActualHeight - 150 - Math.Min(5, placementCount) * 36, 208, Math.Max(245, Inspector.ActualHeight * .68));

    StackPanel DetailsPanel(Layout item)
    {
        var profile = MonitorProfiles.Select(item, monitors);
        var windows = MonitorProfiles.Preview(profile, monitors);
        var body = new StackPanel { Margin = new(0, 8, 0, 8) };
        var top = new DockPanel { Margin = new(0, 0, 0, 8) };
        Right(top, WorkspaceCommands(item, top, out _));
        var heading = ItemTitle(item, out var title);
        title.FontSize = FontSize * 1.28;
        top.Children.Add(heading);
        body.Children.Add(top);

        var setup = new DockPanel { Margin = new(0, 4, 0, 4) };
        Right(setup, Caption(Count(windows.Length, "window") + "   ·   " + Count(1 + (item.Profiles?.Length ?? 0), "profile")));
        string source = profile.Monitors == null ? "Saved layout" : MonitorProfiles.Exact(profile, monitors)
            ? "Current setup" : "⚠ Closest layout";
        setup.Children.Add(Caption("Saved positions    |    " + source));
        body.Children.Add(setup);
        placementCount = windows.Length;
        var diagram = detailsDiagram = Diagram(item, WorkspacePreview.Create(windows));
        AutomationProperties.SetName(diagram, "Edit layout preview");
        diagram.Height = DiagramHeight;
        body.Children.Add(diagram);
        var actions = new DockPanel { Margin = new(0, 5, 0, 4) };
        Right(actions, ArrangementTools(item, windows));
        actions.Children.Add(Text("Window placement", bold: true));
        body.Children.Add(actions);
        var table = new StackPanel();
        var border = new Border { Child = table, CornerRadius = new(4), BorderThickness = new(1) };
        border.SetResourceReference(Border.BorderBrushProperty, "DividerStrokeColorDefaultBrush");
        border.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        table.Children.Add(Placement(Caption("Window"), "Display", "Position", "Size", "State", true));
        for (int i = 0; i < windows.Length; i++)
        {
            int index = i;
            var window = windows[i];
            var b = window.Bounds;
            var area = window.Screen.Work;
            var identity = new DockPanel();
            var badge = AppIcons.Badge(window, 21);
            badge.Margin = new(0, 0, 6, 0);
            identity.Children.Add(badge);
            identity.Children.Add(SingleLine(window.Name, true));
            string coordinates = $"{b.X - area.X}, {b.Y - area.Y}", size = $"{b.W} × {b.H}";
            var button = Command("", () => Edit(item, windowIndex: index));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Margin = new(0);
            button.Padding = new(0);
            button.SetResourceReference(StyleProperty, "FlatButton");
            button.Content = Placement(identity, window.Screen.Label, coordinates, size, window.StateLabel);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.ToolTip = $"{window.Name} · {window.Screen.Label} · {window.StateLabel}\nPosition {coordinates} · Size {size}";
            AutomationProperties.SetName(button, $"Edit placement for {window.Name}");
            AutomationProperties.SetHelpText(button, (string)button.ToolTip);
            table.Children.Add(button);
        }
        body.Children.Add(border);
        return body;
    }

    StackPanel ArrangementTools(Layout item, Live[] windows)
    {
        var presets = new StackPanel { Orientation = Orientation.Horizontal };
        var hint = Caption("Arrange in editor");
        hint.Margin = new(0, 0, 8, 0);
        presets.Children.Add(hint);
        var (start, count) = WorkspaceBrowser.Arrangement(windows);
        string[] labels = ["Side by side", "Stacked", "Large left", "Grid"];
        for (int i = 0; i < VisualEditor.Presets.Length; i++)
        {
            int index = i;
            var preset = VisualEditor.Presets[i];
            var button = Command(labels[i], () => Edit(item, windowIndex: start, preset: index));
            button.IsEnabled = count >= preset.Panes.Length;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Margin = new(2, 0, 2, 0);
            button.Padding = new(5);
            button.SetResourceReference(StyleProperty, "FlatButton");
            button.ToolTip = labels[i] + " · " + (button.IsEnabled ? "Preview in Visual Editor before saving"
                : $"Needs {preset.Panes.Length} windows on one display");
            ToolTipService.SetShowOnDisabled(button, true);
            var content = new StackPanel();
            var canvas = new Canvas { Width = 48, Height = 28 };
            foreach (var pane in preset.Panes)
            {
                var tile = new System.Windows.Shapes.Rectangle
                {
                    Width = pane.Width, Height = pane.Height, Opacity = canvas.Children.Count == 0 ? 1 : .55
                };
                tile.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentTextFillColorPrimaryBrush");
                Canvas.SetLeft(tile, pane.X);
                Canvas.SetTop(tile, pane.Y);
                canvas.Children.Add(tile);
            }
            content.Children.Add(new Viewbox { Child = canvas, Height = 15 });
            button.Content = content;
            presets.Children.Add(button);
        }
        return presets;
    }

    static Grid Placement(FrameworkElement identity, string display, string position, string size, string state, bool header = false)
    {
        var line = new Grid { Margin = new(8, 5, 8, 5) };
        foreach (double share in new[] { 1.6, 1, 1, 1.16, 1 })
            line.ColumnDefinitions.Add(new() { Width = new(share, GridUnitType.Star) });
        line.Children.Add(identity);
        foreach (string value in new[] { display, position, size, state })
        {
            var cell = SingleLine(value);
            cell.Margin = new(4, 0, 0, 0);
            if (!header && line.Children.Count is 2 or 3) cell.FontFamily = new("Consolas");
            Grid.SetColumn(cell, line.Children.Count);
            line.Children.Add(cell);
        }
        return line;
    }
}
