// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Input;

namespace Jam;

public partial class MainWindow
{
    readonly BrandClick brandClick = new();
    LicenseWindow? licenseWindow;

    internal Point BrandCenter
    {
        get
        {
            var bounds = BrandLogo.TransformToAncestor(BrandBar).TransformBounds(new Rect(BrandLogo.RenderSize));
            double gap = BrandBar.ActualHeight - BrandBar.BorderThickness.Bottom - bounds.Bottom;
            return new(bounds.Left + bounds.Width / 2, bounds.Bottom + Math.Min(8, gap / 2));
        }
    }

    static bool MouseOnly(MouseEventArgs e) =>
        e.StylusDevice == null &&
        !Keyboard.IsKeyDown(Key.LWin) && !Keyboard.IsKeyDown(Key.RWin) &&
        e.RightButton == MouseButtonState.Released && e.MiddleButton == MouseButtonState.Released &&
        e.XButton1 == MouseButtonState.Released && e.XButton2 == MouseButtonState.Released;

    void InitializeBrandInput()
    {
        BrandBar.PreviewMouseDown += (_, e) =>
        {
            if (brandClick.Active) { CancelBrandClick(); return; }
            if (Mouse.Captured != null || !MouseOnly(e) ||
                !BeginBrandClick(e.GetPosition(BrandBar), e.ChangedButton, Keyboard.Modifiers)) return;
            if (!BrandBar.CaptureMouse()) brandClick.Cancel();
            else e.Handled = true;
        };
        BrandBar.PreviewMouseMove += (_, e) =>
        {
            if (!brandClick.Active) return;
            var delta = e.GetPosition(BrandBar) - BrandCenter;
            brandClick.Move(delta.X, delta.Y, MouseOnly(e) && Keyboard.Modifiers == ModifierKeys.Shift &&
                e.LeftButton == MouseButtonState.Pressed);
            if (!brandClick.Active) BrandBar.ReleaseMouseCapture();
        };
        BrandBar.PreviewMouseUp += (_, e) =>
        {
            if (!brandClick.Active) return;
            if (!BrandBar.IsMouseCaptured || !MouseOnly(e)) { CancelBrandClick(); return; }
            e.Handled = true;
            EndBrandClick(e.GetPosition(BrandBar), e.ChangedButton, Keyboard.Modifiers);
        };
        BrandBar.LostMouseCapture += (_, _) => brandClick.Cancel();
        BrandBar.MouseLeave += (_, _) => CancelBrandClick();
        Deactivated += (_, _) => CancelBrandClick();
        LostKeyboardFocus += (_, _) => CancelBrandClick();
        PreviewKeyDown += ModifierChanged;
        PreviewKeyUp += ModifierChanged;
    }

    internal bool BeginBrandClick(Point position, MouseButton button, ModifierKeys modifiers)
    {
        var delta = position - BrandCenter;
        return brandClick.Begin(delta.X, delta.Y, button == MouseButton.Left && modifiers == ModifierKeys.Shift);
    }

    internal void EndBrandClick(Point position, MouseButton button, ModifierKeys modifiers)
    {
        var delta = position - BrandCenter;
        bool open = brandClick.End(delta.X, delta.Y, button == MouseButton.Left && modifiers == ModifierKeys.Shift);
        BrandBar.ReleaseMouseCapture();
        if (open) ShowLicense();
    }

    void ModifierChanged(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (!e.IsRepeat && key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) CancelBrandClick();
    }

    void CancelBrandClick()
    {
        if (!brandClick.Active) return;
        brandClick.Cancel();
        BrandBar.ReleaseMouseCapture();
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
