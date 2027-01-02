// Copyright (C) 2027 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Jam;

internal partial class VisualEditor
{
    Window? canvasWindow;

    void PopOut_Click(object sender, RoutedEventArgs e) => ToggleCanvas();
    void DockButton_Click(object sender, RoutedEventArgs e) => DockCanvas();

    void ShowCanvas_Click(object sender, RoutedEventArgs e)
    {
        if (canvasWindow is not { } window) return;
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        FocusCanvas();
    }

    void CanvasSurface_SizeChanged(object sender, SizeChangedEventArgs e) =>
        DraftLabel.Visibility = e.NewSize.Width >= FontSize * 34 ? Visibility.Visible : Visibility.Collapsed;

    void FocusCanvas()
    {
        if (Board.Focusable) Board.Focus();
        else PopOut.Focus();
    }

    internal void DockCanvas() => canvasWindow?.Close();

    internal void ToggleCanvas()
    {
        if (canvasWindow != null)
        {
            DockCanvas();
            return;
        }
        if (!LayoutArea.IsEnabled || Window.GetWindow(this) is not { IsVisible: true } owner) return;

        // Keep the same board, tiles and editing session. Only their visual parent changes.
        EndDrag();
        var host = new Grid();
        var window = new Window
        {
            Title = "Layout canvas · JAM WorkSpaces",
            Owner = owner, Content = host, ShowActivated = owner.IsActive,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            MinWidth = 360, MinHeight = 280, ResizeMode = ResizeMode.CanResize,
            Width = Math.Min(1040, SystemParameters.WorkArea.Width * .8),
            Height = Math.Min(680, SystemParameters.WorkArea.Height * .8),
            UseLayoutRounding = true
        };
        window.SetResourceReference(BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        window.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        window.SetBinding(FontSizeProperty, new Binding(nameof(FontSize)) { Source = this });
        host.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = LayoutArea });
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (!e.IsRepeat && !CancelGesture()) DockCanvas();
                return;
            }
            if (!LayoutArea.IsEnabled || e.IsRepeat) return;
            if (e.Key == Key.F2 || (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control))
                owner.Activate();
            HandleShortcut(e);
        };
        window.Closed += (_, _) =>
        {
            EndDrag();
            canvasWindow = null;
            host.Children.Remove(CanvasSurface);
            CanvasDock.Children.Add(CanvasSurface);
            UpdateCanvasActions();
            if (IsVisible && owner.IsActive) FocusCanvas();
        };

        canvasWindow = window;
        CanvasDock.Children.Remove(CanvasSurface);
        host.Children.Add(CanvasSurface);
        UpdateCanvasActions();
        window.Show();
        if (window.IsActive) FocusCanvas();
    }

    void UpdateCanvasActions()
    {
        bool detached = canvasWindow != null;
        DetachedNotice.Visibility = detached ? Visibility.Visible : Visibility.Collapsed;
        PopLabel.Text = detached ? "Dock" : "Pop Out";
        PopGlyph.Text = detached ? "\uE73F" : "\uE8A7";
        PopOut.ToolTip = detached ? "Return the canvas to the Visual Editor (Ctrl+Shift+P)"
            : "Open this canvas in a movable window (Ctrl+Shift+P)";
        AutomationProperties.SetName(PopOut, PopLabel.Text);
    }
}
