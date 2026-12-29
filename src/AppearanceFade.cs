// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Jam;

// Keep the live controls and their new Fluent resources fully interactive.
// Only the previous frame fades away, even when Fluent rebuilds templates.
internal sealed class AppearanceFade : Border
{
    internal static bool Enabled(bool contrast, bool animations) => !contrast && animations;

    internal static void Start()
    {
        if (!Enabled(SystemParameters.HighContrast, SystemParameters.ClientAreaAnimation)) return;
        foreach (Window window in Application.Current.Windows)
        {
            if (!window.IsVisible || window.WindowState == WindowState.Minimized ||
                window.Content is not Grid root || root.ActualWidth < 1 || root.ActualHeight < 1) continue;

            // On quick switches, let the previous frame finish on top. Never
            // copy a fade into a new one or retain a chain of old drawings.
            var previous = root.Children.OfType<AppearanceFade>().FirstOrDefault();
            if (previous?.Opacity == 1) continue;
            var fade = new AppearanceFade
            {
                IsHitTestVisible = false,
                Background = Snapshot(window, root),
                Margin = new Thickness(-root.Margin.Left, -root.Margin.Top, -root.Margin.Right, -root.Margin.Bottom)
            };
            Grid.SetRowSpan(fade, Math.Max(1, root.RowDefinitions.Count));
            root.Children.Insert(previous == null ? root.Children.Count : root.Children.IndexOf(previous), fade);

            // Count from the first layout with the new resources, so loading
            // the Fluent templates doesn't consume the animation time.
            fade.Dispatcher.InvokeAsync(() =>
            {
                if (fade.Parent != root) return;
                var animation = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(AppearanceTransition.DurationMs))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                animation.Completed += (_, _) => root.Children.Remove(fade);
                fade.BeginAnimation(OpacityProperty, animation);
            }, DispatcherPriority.Loaded);
        }
    }

    internal static void Stop()
    {
        foreach (Window window in Application.Current.Windows)
            if (window.Content is Grid root)
                foreach (var fade in root.Children.OfType<AppearanceFade>().ToArray())
                    root.Children.Remove(fade);
    }

    // Reuse WPF's retained drawings at native resolution. Rasterizing each
    // window synchronously would delay every click, especially at high DPI.
    private static Brush Snapshot(Window window, Grid root)
    {
        var rect = new Rect(0, 0, root.ActualWidth + root.Margin.Left + root.Margin.Right,
            root.ActualHeight + root.Margin.Top + root.Margin.Bottom);
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            context.DrawRectangle(window.Background, null, rect);
            Draw(context, root);
        }
        return new DrawingBrush(drawing) { Viewbox = rect, ViewboxUnits = BrushMappingMode.Absolute };
    }

    private static void Draw(DrawingContext context, Visual visual)
    {
        if (visual is AppearanceFade or UIElement { IsVisible: false }) return;
        double opacity = VisualTreeHelper.GetOpacity(visual);
        if (opacity <= 0) return;
        var offset = VisualTreeHelper.GetOffset(visual);
        var transform = VisualTreeHelper.GetTransform(visual)?.Value ?? Matrix.Identity;
        transform.Translate(offset.X, offset.Y);
        var clip = VisualTreeHelper.GetClip(visual);
        if (!transform.IsIdentity) context.PushTransform(new MatrixTransform(transform));
        if (clip != null) context.PushClip(clip);
        if (opacity != 1) context.PushOpacity(opacity);
        if (VisualTreeHelper.GetDrawing(visual) is { } drawing) context.DrawDrawing(drawing);
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); ++i)
            if (VisualTreeHelper.GetChild(visual, i) is Visual child) Draw(context, child);
        if (opacity != 1) context.Pop();
        if (clip != null) context.Pop();
        if (!transform.IsIdentity) context.Pop();
    }
}
