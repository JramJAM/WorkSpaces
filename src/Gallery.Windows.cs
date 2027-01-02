// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Jam;

// The scroll viewer supplies a finite width. Keep each line as tall as its
// tallest card, including when a long name or a display warning needs to wrap.
internal sealed class GalleryPanel : Panel
{
    const double Gap = 10;
    internal bool List { get; set; }
    internal double Viewport { get; set; }
    internal bool Gallery { get; set; }
    internal int Columns { get; private set; }
    double[] heights = [];

    protected override Size MeasureOverride(Size available)
    {
        double width = available.Width;
        double minimum = Math.Max(303, TextElement.GetFontSize(this) * 23);
        Columns = Gallery ? Math.Clamp((int)((width + Gap) / (minimum + Gap)), 1, 3) : 1;
        double cell = Math.Max(0, (width - (Columns - 1) * Gap) / Columns);
        heights = new double[(Children.Count + Columns - 1) / Columns];
        if (Gallery || List)
            Array.Fill(heights, Gallery ? Math.Max(164, Math.Floor((Viewport - Gap * 2) / 3))
                                        : Math.Max(62, Math.Min(76, Math.Floor(Viewport / 9))));
        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Measure(new Size(cell, double.PositiveInfinity));
            heights[i / Columns] = Math.Max(heights[i / Columns], Children[i].DesiredSize.Height);
        }
        return new(width, heights.Sum() + (Gallery ? Gap * Math.Max(0, heights.Length - 1) : 0));
    }

    protected override Size ArrangeOverride(Size size)
    {
        double cell = Math.Max(0, (size.Width - (Columns - 1) * Gap) / Columns);
        double top = 0;
        for (int i = 0; i < Children.Count; i++)
        {
            double height = heights[i / Columns];
            Children[i].Arrange(new Rect(i % Columns * (cell + Gap), top, cell, height));
            if ((i + 1) % Columns == 0) top += height + (Gallery ? Gap : 0);
        }
        return size;
    }
}

public partial class MainWindow
{
    sealed record WorkspaceRow(Border Frame, Button Select, TextBlock Title, Button? Apply);
    readonly Dictionary<Layout, WorkspaceRow> cards = [];

    static TextBlock Caption(string value)
    {
        var label = Text(value, true);
        label.SetResourceReference(TextBlock.FontSizeProperty, "GalleryCaptionSize");
        return label;
    }

    static TextBlock SingleLine(string value, bool title = false)
    {
        var label = title ? Text(value, bold: true) : Caption(value);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.ToolTip = value;
        return label;
    }

    static DockPanel ItemTitle(Layout item, out TextBlock title)
    {
        var row = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
        title = SingleLine(item.Name, true);
        title.SetResourceReference(TextBlock.FontSizeProperty, "GalleryTitleSize");
        if (item.FocusMode)
        {
            var badge = Caption("◎  Focus");
            badge.FontWeight = FontWeights.SemiBold;
            badge.Margin = new(7, 0, 0, 0);
            badge.ToolTip = "Apply minimizes other windows.";
            badge.SetResourceReference(ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            Right(row, badge);
        }
        row.Children.Add(title);
        return row;
    }

    Button Diagram(Layout item, WorkspacePreview view)
    {
        var preview = new Button
        {
            Style = (Style)FindResource("Landscape"), Content = new Preview(view),
            ToolTip = new TextBlock { Text = view.Description, MaxWidth = 400, TextWrapping = TextWrapping.Wrap }
        };
        AutomationProperties.SetName(preview, $"Open {item.Name} in Visual Editor");
        AutomationProperties.SetHelpText(preview, view.Description);
        preview.Click += (_, _) => Edit(item);
        return preview;
    }

    static Grid ListColumns(FrameworkElement workspace, FrameworkElement apps, FrameworkElement profiles)
    {
        var grid = new Grid();
        foreach (var part in new[] { workspace, apps, profiles })
        {
            grid.ColumnDefinitions.Add(new());
            Grid.SetColumn(part, grid.Children.Count);
            grid.Children.Add(part);
        }
        grid.SizeChanged += (_, _) =>
        {
            double width = grid.ActualWidth;
            double font = TextElement.GetFontSize(grid);
            bool full = width >= font * 51, wide = width >= font * 31;
            grid.ColumnDefinitions[0].Width = new(1.25, GridUnitType.Star);
            grid.ColumnDefinitions[1].Width = wide ? new(1, GridUnitType.Star) : new(0);
            grid.ColumnDefinitions[2].Width = full ? new(.74, GridUnitType.Star) : new(0);
            apps.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
            profiles.Visibility = full ? Visibility.Visible : Visibility.Collapsed;
        };
        return grid;
    }

    static Border ListHeader()
    {
        var panel = new DockPanel();
        var actions = Caption("Actions");
        actions.TextAlignment = TextAlignment.Right;
        actions.Width = 150;
        Right(panel, actions);
        var workspace = Caption("Workspace");
        workspace.Margin = new(-80, 0, 0, 0);
        var labels = ListColumns(workspace, Caption("Windows"), Caption("Display setup"));
        labels.Margin = new(80, 0, 0, 0);
        panel.Children.Add(labels);
        var border = new Border { Child = panel, Padding = new(12, 7, 16, 7), CornerRadius = new(4, 4, 0, 0) };
        border.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        return border;
    }

    StackPanel WorkspaceCommands(Layout item, DockPanel? header, out Button apply)
    {
        bool expanded = header != null;
        var commands = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var quick = ToolButton("\uE72C", expanded ? "Quick Update" : "", "Quick Update — save matching positions and states.", () => _ = QuickUpdate(item));
        var edit = ToolButton("\uE70F", expanded ? "Edit" : "", "Edit workspace", () => Edit(item));
        AutomationProperties.SetName(quick, "Quick Update " + item.Name);
        AutomationProperties.SetName(edit, "Edit " + item.Name);
        if (header != null)
        {
            edit.ClearValue(StyleProperty);
            edit.Margin = new(6, 0, 0, 0);
            header.SizeChanged += (_, _) => ((StackPanel)quick.Content).Children[1].Visibility =
                header.ActualWidth < FontSize * 45 ? Visibility.Collapsed : Visibility.Visible;
        }
        commands.Children.Add(quick);
        commands.Children.Add(edit);
        bool undo = UndoFor(item) != null;
        apply = Command(undo ? "Undo" : "Apply", () => _ = Run(item), expanded || undo, item.Name);
        apply.MinWidth = 70;
        apply.FontWeight = FontWeights.SemiBold;
        apply.ToolTip = undo ? "Put windows back in their previous positions. Newly opened apps stay open."
            : "Open missing apps and put windows in their saved positions.";
        commands.Children.Add(apply);

        return commands;
    }

    Border WorkspaceCard(Layout item)
    {
        var profile = MonitorProfiles.Select(item, monitors);
        var view = WorkspacePreview.Create(profile.Windows);
        var effective = MonitorProfiles.Preview(profile, monitors);
        string details = $"{Count(profile.Windows.Length, "window")} · " +
            view.DisplayCount(effective.DistinctBy(w => w.Screen.Id).Count());
        bool closest = profile.Monitors != null && !MonitorProfiles.Exact(profile, monitors);
        int count = 1 + (item.Profiles?.Length ?? 0);
        if (!browser.List && count > 1) details += $" · {count} profiles";
        if (closest) details += " · ⚠ Closest layout";
        var summary = SingleLine(details);
        string compact = Count(profile.Windows.Length, "window") + " · " +
            Count(effective.DistinctBy(w => w.Screen.Id).Count(), "display") + (closest ? " · ⚠" : "");
        summary.SizeChanged += (_, _) =>
        {
            double space = summary.ActualWidth / summary.FontSize;
            summary.Text = space < 16 || closest && space < 19 ? compact : details;
        };
        summary.Margin = new(0, 2, 0, 0);
        summary.ToolTip = details + "\n" + view.Description;
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(ItemTitle(item, out var title));
        info.Children.Add(summary);

        bool navigator = docking != 0;
        var select = new Button
        {
            Style = (Style)FindResource("FlatButton"), Padding = new(2), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center, Content = info, ToolTip = item.Name
        };
        AutomationProperties.SetName(select, "Select " + item.Name);
        AutomationProperties.SetHelpText(select, $"{details}, Focus mode {(item.FocusMode ? "on" : "off")}");
        select.Click += (_, _) => SelectRow();
        var body = new DockPanel();
        var caption = new DockPanel { Margin = browser.List ? new(9, 2, 9, 2) : new(9, 5, 9, 5), MinHeight = 44 };
        Button? apply = null;
        if (!navigator) Right(caption, WorkspaceCommands(item, null, out apply));
        if (browser.List)
        {
            var preview = new Preview(view)
            {
                Width = navigator ? 54 : 73, Height = 46, Margin = new(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center
            };
            info.Margin = new(0, 0, 8, 0);
            select.Content = null;
            var content = new DockPanel();
            content.Children.Add(preview);
            if (navigator) content.Children.Add(info);
            else
            {
                var apps = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0) };
                var badges = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var window in profile.Windows.Take(4))
                {
                    var icon = AppIcons.Badge(window, 19);
                    icon.Margin = new(0, 0, 4, 0);
                    badges.Children.Add(icon);
                }
                if (profile.Windows.Length > 4) badges.Children.Add(Caption($"+{profile.Windows.Length - 4}"));
                apps.Children.Add(badges);
                var names = SingleLine(string.Join(", ", profile.Windows.Select(w => w.Name)));
                names.Margin = new(0, 3, 0, 0);
                apps.Children.Add(names);
                var setup = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                setup.Children.Add(SingleLine(closest ? "Closest layout" : profile.Monitors == null ? "Saved layout" : "Current setup", true));
                setup.Children.Add(Caption(Count(count, "profile")));
                content.Children.Add(ListColumns(info, apps, setup));
            }
            select.Content = content;
            caption.Children.Add(select);
            body.Children.Add(caption);
        }
        else
        {
            caption.Children.Add(select);
            DockPanel.SetDock(caption, Dock.Bottom);
            body.Children.Add(caption);
            var preview = Diagram(item, view);
            preview.MinHeight = 98;
            body.Children.Add(preview);
        }
        var frame = new Border
        {
            Child = body, CornerRadius = new(browser.List ? 0 : 5),
            BorderThickness = browser.List ? new(3, 0, 0, 1) : new(2)
        };
        void SelectRow()
        {
            if (browser.Selected == item || !onList || active != null) return;
            browser.Selected = item;
            ShowSelection();
        }
        frame.GotKeyboardFocus += (_, _) => SelectRow();
        cards[item] = new(frame, select, title, apply);
        return frame;
    }

    void ShowSelection()
    {
        foreach (var (item, row) in cards)
        {
            bool current = browser.Selected == item;
            row.Frame.SetResourceReference(Border.BorderBrushProperty, current ?
                "AccentFillColorDefaultBrush" : "CardStrokeColorDefaultBrush");
            row.Frame.SetResourceReference(Border.BackgroundProperty, current || !browser.List ?
                "CardBackgroundFillColorDefaultBrush" : "SolidBackgroundFillColorBaseBrush");
            row.Title.SetResourceReference(TextBlock.ForegroundProperty, current ?
                "AccentTextFillColorPrimaryBrush" : "TextFillColorPrimaryBrush");
            if (row.Apply is { } apply)
            {
                if (current || UndoFor(item) != null) apply.SetResourceReference(StyleProperty, "AccentButtonStyle");
                else apply.ClearValue(StyleProperty);
            }
            AutomationProperties.SetItemStatus(row.Select, current ? "Selected" : "");
        }
        if (shortcuts != null)
            shortcuts.Text = (browser.List ? "↑ ↓" : "← ↑ ↓ →") + "  Select      Enter  " +
                (browser.Selected != null && UndoFor(browser.Selected) != null ? "Undo" : "Apply") +
                "      F2  Rename      F4  Details     ";
        InspectorScroll.Content = docking != 0 && browser.Selected != null ? DetailsPanel(browser.Selected) : null;
        InspectorScroll.ScrollToTop();
    }
}
