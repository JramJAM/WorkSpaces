// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Jam;

internal partial class VisualEditor
{
    internal int SetWindows(Live[] selected, Live[] open, bool capture)
    {
        var matches = Matching.Pair(selected, open);
        var paired = matches.Values.ToHashSet();
        int active = choices.Take(index).Count(c => c.Included);
        Board.ReleaseMouseCapture();
        index = -1;
        choices.Clear();
        WindowsList.Children.Clear();
        foreach (var saved in selected)
        {
            matches.TryGetValue(saved, out var current);
            AddWindow(capture && current != null ? current : saved, current, true);
        }
        foreach (var window in open.Where(w => !paired.Contains(w)))
            AddWindow(window, window, false);

        DrawMonitors();
        SelectWindow(Math.Min(active, selected.Length - 1));
        UpdateCount();
        if (capture && matches.Any(pair => pair.Key != pair.Value)) layoutChanged = true;
        return matches.Count;
    }

    void AddWindow(Live item, Live? current, bool included)
    {
        int i = choices.Count;
        var choice = new WindowChoice(this, i, item, current, included);
        choices.Add(choice);
        WindowsList.Children.Add(choice.Row);
        choice.Activate.Click += (_, _) =>
        {
            if (choice.Included) SelectWindow(i);
            else choice.Check.IsChecked = true;
            Board.Focus();
        };
        choice.Check.Checked += (_, _) =>
        {
            Board.Children.Add(choice.Tile);
            DrawTile(i);
            SelectWindow(i);
            UpdateCount();
            layoutChanged = true;
        };
        choice.Check.Unchecked += (_, _) =>
        {
            Board.Children.Remove(choice.Tile);
            if (index == i)
            {
                int next = choices.FindIndex(i, c => c.Included);
                SelectWindow(next >= 0 ? next : choices.FindLastIndex(c => c.Included));
            }
            UpdateCount();
            layoutChanged = true;
        };
    }

    void UpdateCount()
    {
        Count.Text = $"{choices.Count(c => c.Included)} selected";
        UpdatePreset();
    }

    sealed class WindowChoice
    {
        internal Live Item;
        internal readonly Live Original;
        readonly Live? current;
        internal readonly Border Row;
        internal readonly CheckBox Check;
        internal readonly Button Activate;
        internal readonly ContentControl Tile;
        readonly TextBlock description = new() { TextWrapping = TextWrapping.Wrap };
        internal bool Included => Check.IsChecked == true;

        internal WindowChoice(VisualEditor editor, int i, Live item, Live? current, bool included)
        {
            Original = Item = item;
            this.current = current;
            Tile = editor.MakeTile(i, item);
            Check = new() { IsChecked = included, VerticalAlignment = VerticalAlignment.Center };
            var info = new StackPanel { Margin = new(3, 0, 0, 0) };
            info.Children.Add(new TextBlock
            {
                Text = $"{i + 1}. {item.Name}", FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            description.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            description.Margin = new(0, 2, 0, 0);
            info.Children.Add(description);
            Activate = new() { Content = info, Style = (Style)editor.FindResource("WindowName") };
            var panel = new DockPanel();
            panel.Children.Add(Check);
            panel.Children.Add(Activate);
            Row = new() { Child = panel, Style = (Style)editor.FindResource("WindowRow") };
            Describe();
        }

        internal void Describe()
        {
            var prefix = current == null ? "Saved position only  ·  " : "";
            var suffix = current == null || current.Minimized == Item.Minimized ? "" :
                current.Minimized ? "  ·  Now minimized" : "  ·  Now visible";
            description.Text = prefix + Item.LocationSummary + suffix;
            var label = $"{Item.Name}, {prefix}{Item.Position}{suffix}";
            Row.ToolTip = label;
            AutomationProperties.SetName(Check, label);
            AutomationProperties.SetName(Activate, $"Arrange {label}");
        }

        internal void Highlight(bool active)
        {
            Row.Tag = Tile.Tag = active ? "Selected" : null;
            Panel.SetZIndex(Tile, active ? 1 : 0);
            AutomationProperties.SetItemStatus(Activate, active ? "Editing" : "");
        }
    }
}
