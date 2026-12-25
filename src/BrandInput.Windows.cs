// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Input;

namespace Jam;

public partial class MainWindow
{
    readonly CornerClick cornerClick = new();
    LicenseWindow? licenseWindow;

    static bool MouseOnly(MouseEventArgs e) =>
        e.StylusDevice == null &&
        !Keyboard.IsKeyDown(Key.LWin) && !Keyboard.IsKeyDown(Key.RWin) &&
        e.RightButton == MouseButtonState.Released && e.MiddleButton == MouseButtonState.Released &&
        e.XButton1 == MouseButtonState.Released && e.XButton2 == MouseButtonState.Released;

    void InitializeCornerInput()
    {
        ClientArea.PreviewMouseDown += (_, e) =>
        {
            if (cornerClick.Active) { CancelCornerClick(); return; }
            if (Mouse.Captured != null || !MouseOnly(e) ||
                !BeginCornerClick(e.GetPosition(ClientArea), e.ChangedButton, Keyboard.Modifiers)) return;
            if (!ClientArea.CaptureMouse()) cornerClick.Cancel();
            else e.Handled = true;
        };
        ClientArea.PreviewMouseMove += (_, e) =>
        {
            if (!cornerClick.Active) return;
            // The final move can already report a released button before MouseUp.
            var point = e.GetPosition(ClientArea);
            cornerClick.Move(point.X, point.Y, MouseOnly(e) && Keyboard.Modifiers == ModifierKeys.Shift);
            if (!cornerClick.Active) ClientArea.ReleaseMouseCapture();
        };
        ClientArea.PreviewMouseUp += (_, e) =>
        {
            if (!cornerClick.Active) return;
            if (!ClientArea.IsMouseCaptured || !MouseOnly(e)) { CancelCornerClick(); return; }
            e.Handled = true;
            EndCornerClick(e.GetPosition(ClientArea), e.ChangedButton, Keyboard.Modifiers);
        };
        ClientArea.LostMouseCapture += (_, _) => cornerClick.Cancel();
        ClientArea.MouseLeave += (_, _) => CancelCornerClick();
        Deactivated += (_, _) => CancelCornerClick();
        LostKeyboardFocus += (_, _) => CancelCornerClick();
        PreviewKeyDown += ModifierChanged;
        PreviewKeyUp += ModifierChanged;
    }

    internal bool BeginCornerClick(Point position, MouseButton button, ModifierKeys modifiers)
    {
        return cornerClick.Begin(position.X, position.Y, button == MouseButton.Left && modifiers == ModifierKeys.Shift);
    }

    internal void EndCornerClick(Point position, MouseButton button, ModifierKeys modifiers)
    {
        bool open = cornerClick.End(position.X, position.Y, button == MouseButton.Left && modifiers == ModifierKeys.Shift);
        ClientArea.ReleaseMouseCapture();
        if (open) ShowLicense();
    }

    void ModifierChanged(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (e.RoutedEvent == Keyboard.PreviewKeyDownEvent && key is (Key.LeftShift or Key.RightShift)) return;
        if (key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) CancelCornerClick();
    }

    void CancelCornerClick()
    {
        if (!cornerClick.Active) return;
        cornerClick.Cancel();
        ClientArea.ReleaseMouseCapture();
    }

    internal void ShowLicense()
    {
        if (licenseWindow != null) return;
        licenseWindow = new LicenseWindow(this);
        licenseWindow.SourceInitialized += (_, _) => RefreshAppearance();
        try { licenseWindow.ShowDialog(); }
        finally { licenseWindow = null; }
    }
}
