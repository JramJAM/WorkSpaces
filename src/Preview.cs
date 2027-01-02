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
    readonly Dictionary<AppId, ImageSource> icons = [];
    internal Live[] Windows { get; }
    static readonly Typeface face = new(new FontFamily("Segoe UI Variable Text, Segoe UI"),
        FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    internal Preview(WorkspacePreview saved)
    {
        Windows = saved.Windows;
        Focusable = false;
        IsTabStop = false;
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
        bool compact = ActualHeight < 60;
        bool detailed = ActualHeight >= 195;
        bool contrast = SystemParameters.HighContrast;
        if (!compact) dc.DrawRectangle(Background, null, canvas);
        if (detailed && !contrast)
        {
            var dots = new DrawingBrush(new GeometryDrawing(BorderBrush, null, new EllipseGeometry(new Point(8, 8), .8, .8)))
            {
                Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 16, 16), ViewboxUnits = BrushMappingMode.Absolute,
                TileMode = TileMode.Tile, Opacity = .35
            };
            dc.DrawRectangle(dots, null, canvas);
        }

        var layout = WorkspacePreview.Create(Windows, ActualWidth, ActualHeight - (detailed ? 22 : 0));
        var screens = Windows.Select(w => w.Screen).DistinctBy(d => d.Id).ToArray();
        for (int i = 0; i < layout.Frames.Length; i++)
        {
            var frame = layout.Frames[i];
            if (compact) continue;
            dc.DrawRoundedRectangle(Background, new Pen(contrast ? Foreground : BorderBrush, 1.2), frame, 2, 2);
            if (!detailed || frame.Width < 76 ||
                layout.Frames.Any(other => other.Top >= frame.Bottom && other.Top < frame.Bottom + 23 &&
                    other.Left < frame.Right && other.Right > frame.Left)) continue;
            var screen = screens[i];
            string display = screen.Label + (screen.Primary ? " · Primary" : "");
            if (frame.Width > 205) display += $"    {screen.Work.W} × {screen.Work.H}";
            Label(dc, display, frame.X + frame.Width / 2, frame.Bottom + 13, frame.Width, FontSize * .88, Foreground);
        }
        foreach (var (tile, items) in layout.Stacks)
        {
            if (compact) dc.DrawRoundedRectangle(Foreground, null, tile, 1, 1);
            else DrawWindow(dc, tile, items, contrast);
        }
    }

    void DrawWindow(DrawingContext dc, Rect r, Live[] items, bool contrast)
    {
        bool minimized = items.All(w => w.Minimized);
        double radius = Math.Min(5, Math.Min(r.Width, r.Height) / 4);
        var outline = new Pen(contrast ? Foreground : BorderBrush, minimized ? 1.6 : .8);
        if (minimized) outline.DashStyle = DashStyles.Dash;
        dc.PushClip(new RectangleGeometry(r, radius, radius));
        dc.DrawRectangle((Brush)FindResource("SolidBackgroundFillColorSecondaryBrush"), null, r);
        foreach (var (window, slot) in WorkspacePreview.Identities(r, items))
            DrawIdentity(dc, window, slot, contrast);
        dc.Pop();
        dc.DrawRoundedRectangle(null, outline, r, radius, radius);
    }

    void DrawIdentity(DrawingContext dc, Live window, Rect r, bool contrast)
    {
        var tint = contrast ? Foreground : (Brush)FindResource("AccentButtonBackground");
        if (ActualHeight < 60) return;
        var strip = r.Height >= 45 && r.Width >= 30 ? (r.Height > 102 ? 20 : 9) : 0;
        if (strip > 0)
        {
            dc.PushOpacity(.08);
            dc.DrawRectangle(Foreground, null, new Rect(r.X, r.Y, r.Width, strip));
            dc.Pop();
            var mark = new Pen(Foreground, 1);
            double cy = r.Y + strip / 2;
            if (strip > 10)
            {
                dc.DrawRectangle(null, mark, new Rect(r.Left + 7, cy - 4, 10, 8));
                dc.DrawLine(mark, new(r.Left + 7, cy - 1), new(r.Left + 17, cy - 1));
            }
            if (window.Minimized) dc.DrawLine(mark, new Point(r.Right - 12, cy + 2), new Point(r.Right - 5, cy + 2));
            if (window.Maximized)
                dc.DrawRectangle(null, mark, new Rect(r.Right - (window.Minimized ? 21 : 12), cy - 3, 6, 6));
        }

        bool showName = r.Width >= 52 && r.Height >= 51;
        bool dimensions = r.Height > 112 && r.Width > FontSize * 7;
        double size = Math.Min(ActualHeight > 185 ? 30 : 23, Math.Min(r.Width - 6, r.Height - strip - (showName ? 22 : 6)));
        double cx = r.X + r.Width / 2, cyIcon = r.Y + (r.Height + strip - (dimensions ? 39 : showName ? 16 : 0)) / 2;
        if (size >= 12)
        {
            var icon = new Rect(cx - size / 2, cyIcon - size / 2, size, size);
            if (icons.TryGetValue(window.App, out var image)) dc.DrawImage(image, icon);
            else
            {
                dc.DrawRoundedRectangle(tint, null, icon, size * .26, size * .26);
                Label(dc, WorkspacePreview.Initials(window.Name), cx, cyIcon, size * .9, size * .42,
                    contrast ? Background : (Brush)FindResource("TextOnAccentFillColorPrimaryBrush"));
            }
        }
        if (showName)
            Label(dc, window.Name, cx, cyIcon + size / 2 + 10, r.Width - 6, dimensions ? FontSize : 11, Foreground);
        if (dimensions)
            Label(dc, $"{window.Bounds.W} × {window.Bounds.H}", cx, cyIcon + size / 2 + 12 + FontSize * 1.25,
                r.Width - 6, FontSize * .84, (Brush)FindResource("TextFillColorSecondaryBrush"));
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
