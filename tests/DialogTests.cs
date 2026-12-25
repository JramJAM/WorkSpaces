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
                Check(ui.ClientArea.InputHitTest(new Point(0, 0)) == ui.BrandBar &&
                      !ui.ClientArea.Focusable && ui.ClientArea.ToolTip == null && ui.ClientArea.Cursor == null,
                      "client corner stays clear at width " + width);
            }

            var point = new Point(4, 4);
            const ModifierKeys shift = ModifierKeys.Shift;
            const MouseButton left = MouseButton.Left;
            Check(!ui.BeginCornerClick(point, left, ModifierKeys.None) &&
                  !ui.BeginCornerClick(point, left, shift | ModifierKeys.Control) &&
                  !ui.BeginCornerClick(point, left, shift | ModifierKeys.Alt) &&
                  !ui.BeginCornerClick(point, left, shift | ModifierKeys.Windows) &&
                  !ui.BeginCornerClick(point, MouseButton.Right, shift) &&
                  !ui.BeginCornerClick(point, MouseButton.Middle, shift) &&
                  !ui.BeginCornerClick(new Point(point.X, point.Y - 9), left, shift),
                  "ordinary, modified, secondary and outside presses are ignored");

            foreach (bool useButton in new[] { true, false })
            {
                Exception? failure = null;
                Check(ui.BeginCornerClick(point, left, shift), "eligible Windows press");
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
                ui.EndCornerClick(point, left, shift);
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
