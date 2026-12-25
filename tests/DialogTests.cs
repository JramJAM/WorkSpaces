// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Jam;

static partial class Program
{
    static void DialogTests(string folder)
    {
        var desktop = new Fake();
        var ui = new MainWindow(new Store(folder), desktop) { ShowActivated = false };
        ui.Show();
        try
        {
            foreach (var width in new[] { 1120, 560 })
            {
                ui.Width = width;
                ui.UpdateLayout();
                var center = ui.BrandCenter;
                var logo = ui.BrandLogo.TransformToAncestor(ui.BrandBar).TransformBounds(new Rect(ui.BrandLogo.RenderSize));
                Check(Math.Abs(center.X - logo.Left - logo.Width / 2) < .01 &&
                      center.Y - 4 >= logo.Bottom && center.Y + 4 < ui.BrandBar.ActualHeight &&
                      ui.BrandBar.InputHitTest(center) == ui.BrandBar &&
                      !ui.BrandBar.Focusable && ui.BrandBar.ToolTip == null && ui.BrandBar.Cursor == null,
                      "logo gap stays clear and non-interactive at width " + width);
            }

            var point = ui.BrandCenter;
            const ModifierKeys shift = ModifierKeys.Shift;
            const MouseButton left = MouseButton.Left;
            Check(!ui.BeginBrandClick(point, left, ModifierKeys.None) &&
                  !ui.BeginBrandClick(point, left, shift | ModifierKeys.Control) &&
                  !ui.BeginBrandClick(point, left, shift | ModifierKeys.Alt) &&
                  !ui.BeginBrandClick(point, left, shift | ModifierKeys.Windows) &&
                  !ui.BeginBrandClick(point, MouseButton.Right, shift) &&
                  !ui.BeginBrandClick(point, MouseButton.Middle, shift) &&
                  !ui.BeginBrandClick(new Point(point.X, point.Y - 9), left, shift),
                  "ordinary, modified, secondary and logo presses are ignored");

            foreach (bool useButton in new[] { true, false })
            {
                Exception? failure = null;
                Check(ui.BeginBrandClick(point, left, shift), "eligible Windows press");
                var verify = ui.Dispatcher.InvokeAsync(() =>
                {
                    var dialog = ui.OwnedWindows.OfType<LicenseWindow>().Single();
                    try
                    {
                        ui.ShowLicense();
                        Check(ui.OwnedWindows.Count == 1 && dialog.Owner == ui && dialog.Title == AppLicense.Title &&
                              dialog.WindowStartupLocation == WindowStartupLocation.CenterOwner &&
                              dialog.ResizeMode == ResizeMode.CanResize && dialog.Dismiss.IsCancel,
                              "one resizable owned dialog with Escape dismissal");
                        var terms = dialog.Terms;
                        Check(terms.Text.ReplaceLineEndings("\n") == AppLicense.Text.ReplaceLineEndings("\n") &&
                              dialog.Notices.Text.Contains("app/dotnet-host-LICENSE.txt") &&
                              dialog.Notices.Text.Contains("app/dotnet-host-NOTICES.txt"), "complete text and host references");
                        terms.Select(0, 3);
                        Check(terms.IsReadOnly && terms.SelectedText == "MIT" && terms.TextWrapping == TextWrapping.Wrap &&
                              terms.VerticalOffset == 0 && terms.ExtentHeight > terms.ViewportHeight,
                              "selectable wrapped text opens at the top");
                        if (useButton) dialog.Dismiss.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        else dialog.Close();
                        Check(!dialog.IsVisible, "dismissal returns to the owner");
                    }
                    catch (Exception e) { failure = e; dialog.Close(); }
                }, DispatcherPriority.ApplicationIdle);
                ui.EndBrandClick(point, left, shift);
                Check(verify.Task.IsCompleted, "eligible Windows release ran the modal loop");
                verify.Task.GetAwaiter().GetResult();
                if (failure != null) throw failure;
            }
            Check(ui.OwnedWindows.Count == 0 && ui.OpenThemes.IsEnabled && ui.SwitchAppearance.IsEnabled &&
                  desktop.Launches == 0 && desktop.Moves == 0, "owner controls remain available without desktop changes");
        }
        finally { ui.Close(); }
    }
}
