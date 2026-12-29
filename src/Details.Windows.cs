// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Jam;

public partial class MainWindow
{
    Button? detailsDiagram;
    double DiagramHeight => Math.Clamp(BrowseArea.ActualHeight * .32, 134, 224);

    StackPanel DetailsPanel(Layout item)
    {
        var profile = MonitorProfiles.Select(item, monitors);
        var windows = MonitorProfiles.Preview(profile, monitors);
        var body = new StackPanel { Margin = new(0, 8, 0, 8) };
        var top = new DockPanel { Margin = new(0, 0, 0, 7) };
        Right(top, ToolButton("\uE711", "", "Close details", () => ChangeView(true, true)));
        Right(top, ToolButton("\uE70F", "", "Rename workspace (F2)", () => Edit(item, rename: true)));
        top.Children.Add(ItemTitle(item, out _));
        body.Children.Add(top);
        var diagram = detailsDiagram = Diagram(item, WorkspacePreview.Create(windows), Array.IndexOf(layouts, item));
        AutomationProperties.SetName(diagram, "Edit layout preview");
        diagram.Height = DiagramHeight;
        body.Children.Add(diagram);
        var setup = new DockPanel { Margin = new(0, 8, 0, 10) };
        Right(setup, Caption(profile.Monitors == null ? "Saved layout" : MonitorProfiles.Exact(profile, monitors)
            ? "Current setup" : "⚠ Closest layout"));
        setup.Children.Add(Caption(Count(windows.DistinctBy(w => w.Screen.Id).Count(), "display") +
            " · " + Count(1 + (item.Profiles?.Length ?? 0), "profile")));
        body.Children.Add(setup);
        var actions = new DockPanel { Margin = new(0, 8, 0, 7) };
        var edit = ToolButton("\uECA5", "Edit layout", "Open Visual Editor", () => Edit(item));
        edit.ClearValue(StyleProperty);
        Right(actions, edit);
        actions.Children.Add(Text("Window placement", bold: true));
        body.Children.Add(actions);
        var table = new StackPanel();
        var border = new Border { Child = table, CornerRadius = new(4), BorderThickness = new(1) };
        border.SetResourceReference(Border.BorderBrushProperty, "DividerStrokeColorDefaultBrush");
        border.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        table.Children.Add(Placement(Caption("Application"), "Position", "Size", true));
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
            var info = new StackPanel();
            info.Children.Add(SingleLine(window.Name, true));
            info.Children.Add(SingleLine($"{window.Screen.Label} · {window.StateLabel}"));
            identity.Children.Add(info);
            string coordinates = $"{b.X - area.X}, {b.Y - area.Y}", size = $"{b.W} × {b.H}";
            var button = Command("", () => Edit(item, windowIndex: index));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Margin = new(0);
            button.Padding = new(0);
            button.SetResourceReference(StyleProperty, "FlatButton");
            button.Content = Placement(identity, coordinates, size);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.ToolTip = $"{window.Name} · {window.Screen.Label} · {window.StateLabel}\nPosition {coordinates} · Size {size}";
            AutomationProperties.SetName(button, $"Edit placement for {window.Name}");
            AutomationProperties.SetHelpText(button, (string)button.ToolTip);
            table.Children.Add(button);
        }
        body.Children.Add(border);
        var heading = Text("Arrange in editor", bold: true);
        heading.Margin = new(0, 10, 0, 6);
        body.Children.Add(heading);
        var presets = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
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
            button.Padding = new(1, 6, 1, 6);
            button.ToolTip = button.IsEnabled ? "Preview in Visual Editor before saving"
                : $"Needs {preset.Panes.Length} windows on one display";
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
            content.Children.Add(new Viewbox { Child = canvas, Height = 18, Margin = new(0, 0, 0, 4) });
            var label = Caption(labels[i]);
            label.TextAlignment = TextAlignment.Center;
            content.Children.Add(label);
            button.Content = content;
            presets.Children.Add(button);
        }
        body.Children.Add(presets);
        var hint = Caption(item.FocusMode ? "◎  Other windows minimize on Apply" : "Other windows stay open and in place");
        hint.Margin = new(0, 12, 0, 0);
        body.Children.Add(hint);
        return body;
    }

    static Grid Placement(FrameworkElement identity, string position, string size, bool header = false)
    {
        var line = new Grid { Margin = new(8, 6, 8, 6) };
        foreach (double share in new[] { 1.75, 1, 1.14 })
            line.ColumnDefinitions.Add(new() { Width = new(share, GridUnitType.Star) });
        line.Children.Add(identity);
        foreach (string value in new[] { position, size })
        {
            var cell = Caption(value);
            cell.Margin = new(4, 0, 0, 0);
            if (!header) cell.FontFamily = new("Consolas");
            Grid.SetColumn(cell, line.Children.Count);
            line.Children.Add(cell);
        }
        return line;
    }
}
