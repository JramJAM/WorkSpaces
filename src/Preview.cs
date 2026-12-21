// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Jam;

// A schematic drawn entirely from the saved rectangles, never from screen pixels.
internal sealed class Preview : StackPanel
{
    internal Preview(Live[] windows)
    {
        Width = 94;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new(0, 0, 18, 0);
        var monitors = windows.GroupBy(w => w.Screen.Id).Take(4).ToList();
        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        Children.Add(strip);
        foreach (var group in monitors)
        {
            var work = group.First().Screen.Work;
            double width = 94d / monitors.Count - 6;
            double height = Math.Clamp(width * work.H / work.W, 24, 62);
            var surface = new Canvas { Width = width, Height = height, ClipToBounds = true };
            var monitor = new Border { Child = surface, Padding = new(1), CornerRadius = new(4),
                BorderThickness = new(1), Margin = new(0, 0, 2, 0) };
            monitor.SetResourceReference(Border.BorderBrushProperty, "TextFillColorSecondaryBrush");
            strip.Children.Add(monitor);
            foreach (var item in group.Reverse())
            {
                var box = item.Maximized ? work : item.Bounds;
                var tile = new Rectangle { RadiusX = 2, RadiusY = 2,
                    Width = Math.Max(1, width * box.W / work.W - 2),
                    Height = Math.Max(1, height * box.H / work.H - 2),
                    Opacity = .78 };
                tile.SetResourceReference(Shape.FillProperty, "AccentFillColorDefaultBrush");
                Canvas.SetLeft(tile, (box.X - work.X) * width / work.W + 1);
                Canvas.SetTop(tile, (box.Y - work.Y) * height / work.H + 1);
                surface.Children.Add(tile);
            }
        }
    }
}
