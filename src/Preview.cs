// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Jam;

// Only draw saved rectangles, application identities and states. The preview
// button supplies keyboard focus and describes the layout to assistive tools.
internal sealed class Preview : Control
{
    readonly GalleryArt art;
    readonly Dictionary<AppId, ImageSource> icons = [];
    internal Live[] Windows { get; }
    readonly Brush backdrop;
    static readonly Typeface face = new(new FontFamily("Segoe UI Variable Text, Segoe UI"),
        FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    internal Preview(WorkspacePreview saved, int index)
    {
        Windows = saved.Windows;
        art = GalleryArt.For(index);
        var gradient = new LinearGradientBrush();
        gradient.GradientStops.Add(new(ColorOf(art.Start), 0));
        gradient.GradientStops.Add(new(ColorOf(art.Middle), .55));
        gradient.GradientStops.Add(new(ColorOf(art.End), 1));
        gradient.Freeze();
        backdrop = gradient;
        Focusable = false;
        IsTabStop = false;
        SetResourceReference(HeightProperty, "GalleryPreviewHeight");
        ClipToBounds = true;
        SetResourceReference(BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        SetResourceReference(BorderBrushProperty, "TextFillColorSecondaryBrush");
        Loaded += LoadIcons;
    }

    async void LoadIcons(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadIcons;
        foreach (var app in Windows.Select(w => w.App).Distinct())
        {
            if (!IsLoaded) return;
            if (await AppIcons.LoadAsync(app) is { } icon)
            {
                icons[app] = icon;
                InvalidateVisual();
            }
        }
    }

    static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    // These are the fixed illustration and monogram colors, shared on the UI thread.
    static readonly Dictionary<string, SolidColorBrush> inks = [];
    static SolidColorBrush Ink(string hex)
    {
        if (inks.TryGetValue(hex, out var ink)) return ink;
        var brush = new SolidColorBrush(ColorOf(hex));
        brush.Freeze();
        return inks[hex] = brush;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ForegroundProperty || e.Property == BackgroundProperty || e.Property == BorderBrushProperty)
            InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth < 1 || ActualHeight < 1) return;
        var canvas = new Rect(RenderSize);
        var clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight + 14), 14, 14);
        dc.PushClip(clip);
        bool contrast = SystemParameters.HighContrast;
        dc.DrawRectangle(contrast ? Background : backdrop, null, canvas);
        if (!contrast)
        {
            foreach (var layer in art.Layers)
            {
                var path = new StreamGeometry();
                Point Map(Point point) => new(point.X * canvas.Width, point.Y * canvas.Height);
                using (var g = path.Open())
                {
                    g.BeginFigure(Map(layer.Points[0]), true, true);
                    g.PolyLineTo(layer.Points.Skip(1).Select(Map).ToArray(), false, false);
                }
                dc.PushOpacity(layer.Opacity);
                dc.DrawGeometry(Ink(layer.Color), null, path);
                dc.Pop();
            }
        }

        var layout = WorkspacePreview.Create(Windows, ActualWidth, ActualHeight);
        foreach (var frame in layout.Frames)
        {
            var bezel = Rect.Inflate(frame, 3, 3);
            if (!contrast)
            {
                for (int i = 1; i <= 6; i++)
                {
                    var shadow = Rect.Inflate(bezel, i, i * .7);
                    shadow.Offset(0, 3);
                    dc.DrawRoundedRectangle(Ink("#0E151033"), null, shadow, 8 + i, 8 + i);
                }
            }
            dc.DrawRoundedRectangle(contrast ? Background : Ink("#62121A38"),
                new Pen(contrast ? Foreground : Ink("#BFFFFFFF"), 1), bezel, 8, 8);
        }
        foreach (var (tile, items) in layout.Stacks) DrawWindow(dc, tile, items, contrast);
        dc.Pop();
    }

    void DrawWindow(DrawingContext dc, Rect r, Live[] items, bool contrast)
    {
        bool minimized = items.All(w => w.Minimized);
        double radius = Math.Min(5, Math.Min(r.Width, r.Height) / 4);
        var outline = new Pen(contrast ? Foreground : BorderBrush, minimized ? 1.6 : .8);
        if (minimized) outline.DashStyle = DashStyles.Dash;
        dc.PushClip(new RectangleGeometry(r, radius, radius));
        dc.DrawRectangle(Background, null, r);
        foreach (var (window, slot) in WorkspacePreview.Identities(r, items))
            DrawIdentity(dc, window, slot, contrast);
        dc.Pop();
        dc.DrawRoundedRectangle(null, outline, r, radius, radius);
    }

    void DrawIdentity(DrawingContext dc, Live window, Rect r, bool contrast)
    {
        var tint = contrast ? Foreground : Ink(WorkspacePreview.Tint(window.Name));
        var strip = r.Height >= 32 && r.Width >= 23 ? 12 : 0;
        if (strip > 0)
        {
            dc.PushOpacity(contrast ? .15 : .24);
            dc.DrawRectangle(tint, null, new Rect(r.X, r.Y, r.Width, strip));
            dc.Pop();
            var mark = new Pen(Foreground, 1);
            double cy = r.Y + strip / 2;
            if (window.Minimized) dc.DrawLine(mark, new Point(r.Right - 12, cy + 2), new Point(r.Right - 5, cy + 2));
            if (window.Maximized)
                dc.DrawRectangle(null, mark, new Rect(r.Right - (window.Minimized ? 21 : 12), cy - 3, 6, 6));
            if (!window.Minimized && !window.Maximized)
                for (int i = 0; i < 3; i++) dc.DrawEllipse(BorderBrush, null, new Point(r.Right - 6 - i * 4, cy), 1, 1);
        }

        bool showName = r.Width >= 56 && r.Height >= 60;
        double size = Math.Min(32, Math.Min(r.Width - 6, r.Height - strip - (showName ? 22 : 6)));
        double cx = r.X + r.Width / 2, cyIcon = r.Y + (r.Height + strip - (showName ? 16 : 0)) / 2;
        if (size >= 12)
        {
            var icon = new Rect(cx - size / 2, cyIcon - size / 2, size, size);
            if (icons.TryGetValue(window.App, out var image)) dc.DrawImage(image, icon);
            else
            {
                dc.DrawRoundedRectangle(tint, null, icon, size * .26, size * .26);
                Label(dc, WorkspacePreview.Initials(window.Name), cx, cyIcon, size * .9, size * .42,
                    contrast ? Background : Brushes.White);
            }
        }
        if (showName)
            Label(dc, window.Name, cx, cyIcon + size / 2 + 10, r.Width - 6, 11, Foreground);
    }

    void Label(DrawingContext dc, string label, double x, double y, double width, double size, Brush brush)
    {
        var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            face, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = width, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };
        dc.DrawText(text, new Point(x - width / 2, y - text.Height / 2));
    }
}
