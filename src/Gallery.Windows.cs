// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Jam;

// The scroll viewer supplies a finite width. Keep each line as tall as its
// tallest card, including when a long name or a display warning needs to wrap.
internal sealed class GalleryPanel : Panel
{
    const double Gap = 16;
    internal bool Gallery { get; set; }
    internal int Columns { get; private set; }
    double[] heights = [];

    protected override Size MeasureOverride(Size available)
    {
        double width = available.Width;
        double minimum = Math.Max(358, TextElement.GetFontSize(this) * 26);
        Columns = Gallery ? Math.Clamp((int)((width + Gap) / (minimum + Gap)), 1, 4) : 1;
        double cell = Math.Max(0, (width - (Columns - 1) * Gap) / Columns);
        heights = new double[(Children.Count + Columns - 1) / Columns];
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
    Border WorkspaceCard(Layout item, Display[] displays, int index, out Button action)
    {
        var profile = MonitorProfiles.Select(item, displays);
        var view = WorkspacePreview.Create(profile.Windows);
        var effective = MonitorProfiles.Preview(profile, displays);
        var body = new DockPanel();
        var preview = new Button
        {
            Style = (Style)FindResource("Landscape"), Content = new Preview(view, index),
            ToolTip = new TextBlock { Text = view.Description, MaxWidth = 400, TextWrapping = TextWrapping.Wrap }
        };
        AutomationProperties.SetName(preview, $"Open {item.Name} in Visual Editor");
        AutomationProperties.SetHelpText(preview, view.Description);
        preview.Click += (_, _) => Edit(item);
        DockPanel.SetDock(preview, Dock.Top);
        body.Children.Add(preview);

        var caption = new DockPanel { Margin = new(15, 12, 14, 13) };
        body.Children.Add(caption);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        var name = Text(item.Name, bold: true);
        name.SetResourceReference(TextBlock.FontSizeProperty, "GalleryTitleSize");
        name.Margin = new(0, 0, 9, 0);
        title.Children.Add(name);
        if (item.FocusMode)
        {
            var badge = Text("Focus", bold: true);
            badge.SetResourceReference(TextBlock.FontSizeProperty, "GalleryBadgeSize");
            badge.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            var pill = new Border
            {
                Child = badge, Padding = new(7, 1, 7, 2), CornerRadius = new(10),
                BorderThickness = new(1), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Focus mode on. Minimize other windows when applying."
            };
            pill.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
            title.Children.Add(pill);
        }
        info.Children.Add(title);
        var details = Text($"{Count(profile.Windows.Length, "window")}  ·  " +
            view.DisplayCount(effective.DistinctBy(w => w.Screen.Id).Count()), true);
        details.Margin = new(0, 3, 0, 0);
        details.SetResourceReference(TextBlock.FontSizeProperty, "GalleryCaptionSize");
        details.ToolTip = preview.ToolTip;
        info.Children.Add(details);
        bool exact = MonitorProfiles.Exact(profile, displays);
        if (item.Profiles is { Length: > 0 } || item.Monitors != null && !exact)
        {
            var setup = Text((exact ? "Current setup" : "Using closest layout") +
                $"  ·  {Count(1 + (item.Profiles?.Length ?? 0), "profile")}", true);
            setup.ToolTip = "Quick Update or Save remembers an arrangement for the connected displays.";
            info.Children.Add(setup);
        }

        var commands = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        Button Tool(string label, string glyph, string hint, Action click)
        {
            var button = Command(label, click, forName: item.Name);
            button.Content = new TextBlock
            {
                Text = glyph, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 16, VerticalAlignment = VerticalAlignment.Center
            };
            button.ToolTip = hint;
            button.Padding = new(9);
            button.Margin = new(4, 1, 0, 1);
            button.MinHeight = button.MinWidth = 38;
            return button;
        }
        commands.Children.Add(Tool("Quick Update", "\uE72C",
            "Quick Update — save current positions and states of matching windows.", () => _ = QuickUpdate(item)));
        var edit = Tool("Edit", "\uE70F", "Edit workspace", () => Edit(item));
        var editLabel = Text("Edit");
        editLabel.Margin = new(6, 0, 0, 0);
        var editContent = new StackPanel { Orientation = Orientation.Horizontal };
        var pencil = (TextBlock)edit.Content;
        edit.Content = editContent;
        editContent.Children.Add(pencil);
        editContent.Children.Add(editLabel);
        commands.Children.Add(edit);
        bool undo = UndoFor(item) != null;
        action = Command(undo ? "Undo" : "Apply", () => _ = Run(item), true, item.Name);
        action.MinWidth = 128;
        action.MinHeight = 52;
        action.FontWeight = FontWeights.SemiBold;
        action.ToolTip = undo ? "Put windows back in their previous positions. Newly opened apps stay open."
            : "Open missing apps and put windows in their saved positions.";
        commands.Children.Add(action);
        caption.Children.Add(commands);
        caption.Children.Add(info);
        void ArrangeCaption()
        {
            bool compact = caption.ActualWidth < 27 * FontSize;
            editLabel.Visibility = compact || caption.ActualWidth >= 31 * FontSize ? Visibility.Visible : Visibility.Collapsed;
            DockPanel.SetDock(commands, compact ? Dock.Bottom : Dock.Right);
            commands.Margin = compact ? new(0, 10, 0, 0) : new(8, 0, 0, 0);
        }
        caption.SizeChanged += (_, _) => ArrangeCaption();
        ArrangeCaption();
        var card = Card(body);
        card.Padding = new(0);
        card.Margin = new(0);
        AutomationProperties.SetName(card, $"{item.Name}, {details.Text}, Focus mode {(item.FocusMode ? "on" : "off")}");
        return card;
    }
}
