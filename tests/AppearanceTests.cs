// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Jam;

static partial class Program
{
    static bool Fading(Window dialog) => ((Grid)dialog.Content).Children.OfType<AppearanceFade>().Any();

    static bool UsesPalette(FrameworkElement element, MainWindow ui, bool dark) =>
        ui.AppliedPalette is { } theme && theme.Dark == dark &&
        element.FindResource("SolidBackgroundFillColorBaseBrush") is SolidColorBrush brush &&
        brush.Color == (Color)ColorConverter.ConvertFromString(theme.Color("appBackground"));

    static void PaletteDialog<T>(Window owner, Button open, Func<T, Task> action) where T : Window
    {
        Exception? failure = null;
        _ = owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
        {
            var dialog = owner.OwnedWindows.OfType<T>().Single();
            try { await action(dialog); }
            catch (Exception ex) { failure = ex; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        }));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (failure != null) throw failure;
    }

    static void PressPaletteKey(UIElement item, Key key)
    {
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(item), 0, key)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        item.RaiseEvent(args);
        Check(args.Handled, $"Theme picker handles {key}");
    }

    static void CheckModeToggle(MainWindow ui)
    {
        Check(AppearanceTransition.DurationMs == 200 && AppearanceFade.Enabled(false, true) &&
              !AppearanceFade.Enabled(false, false) && !AppearanceFade.Enabled(true, true),
              "200 ms fade respects contrast themes and reduced motion");
        ui.ChangeAppearance(reset: true);
        bool dark = ui.IsDark;
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ui.Palettes.Mode == (dark ? AppAppearance.Light : AppAppearance.Dark), "manual mode switch");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(ui.Palettes.Mode == (dark ? AppAppearance.Dark : AppAppearance.Light), "manual mode stays manual");
        var reset = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
            { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent };
        ui.SwitchAppearance.RaiseEvent(reset);
        Check(reset.Handled && ui.Palettes.Mode == AppAppearance.System && ui.Palettes.Selected == null,
              "right-click restores System Default");
    }

    static async Task CheckPickerMode(MainWindow ui, ThemePicker picker, string folder, bool? dark,
        string? shot, Func<string, Window?, Task> capture)
    {
        await Until(() => !Fading(ui));
        Check(picker.Cards.Count == ui.Palettes.CreatePreviews(ui.IsDark).Count + 1 && picker.Cards[0].Preview == null && !picker.Cards[0].Toggle.IsVisible &&
              picker.Cards.Skip(1).All(c => c.Preview!.Current.Dark == ui.IsDark && c.Toggle.IsVisible && c.Toggle.Focusable) &&
              picker.Cards.Skip(1).Select(c => c.Preview!.Current.Name).SequenceEqual(
                  ui.Palettes.Themes.Where(t => t.Dark).Select(t => t.Name).Order(StringComparer.CurrentCultureIgnoreCase)),
              "System Default and alphabetical pairs open in the active mode");
        var card = picker.Cards.Single(c => c.Preview?.Current.Name == "Apple");
        if (dark == null)
        {
            PressPaletteKey(card.Option, Key.Home);
            Check(picker.Cards[0].Option.IsChecked == true && ui.Palettes.Selected == null, "Home restores Windows");
            PressPaletteKey(picker, Key.Escape);
            return;
        }
        var previous = ui.Palettes.Selected;
        var preview = card.Preview!;
        void CheckSample()
        {
            var sample = All<Viewbox>(card.Root).Single(v => v.Resources.Contains("appBackground"));
            Check(ThemeFile.Roles.All(role => sample.Resources[role] is SolidColorBrush brush &&
                      brush.Color == (Color)ColorConverter.ConvertFromString(preview.Current.Color(role))) &&
                  sample.Child is Border border && border.Background == sample.Resources["appBackground"] &&
                  All<TextBlock>(sample).Select(t => t.Text).ToHashSet().SetEquals(
                      ["Workspaces", "+  New workspace", "Workspace", "Apply", "2 windows", "Edit"]) &&
                  All<Border>(sample).Count(b => b.Background == sample.Resources["primaryAction"]) == 2 &&
                  All<Border>(sample).Any(b => b.Background == sample.Resources["graphicAccent"]) &&
                  All<Border>(sample).Any(b => b.Background == sample.Resources["selectedBackground"]),
                  $"preview resolves all forty roles and renders the {preview.Current.Mode} workspace miniature");
        }
        CheckSample();
        bool oldDark = preview.Current.Dark;
        card.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await picker.Dispatcher.InvokeAsync(picker.UpdateLayout, DispatcherPriority.ApplicationIdle);
        CheckSample();
        Check(preview.Current.Dark != oldDark && !Fading(ui) && !Fading(picker) && ui.Palettes.Selected == previous &&
              AutomationProperties.GetName(card.Toggle).Contains(oldDark ? "Dark" : "Light"),
              "local preview updates its accessible name without applying, saving or fading");
        if (preview.Current.Dark != dark) card.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        PressPaletteKey(card.Option, Key.Enter);
        bool animate = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        Check(Fading(ui) == animate && Fading(picker) == animate &&
              All<AppearanceFade>(picker).All(f => !f.IsHitTestVisible), "all open windows fade without intercepting input");
        Check(card.Option.IsChecked == true && ui.Palettes.Selected == preview.Current &&
              new Store(folder).Appearance.Selected?.Id == preview.Current.Id &&
              picker.Cards.Skip(1).All(c => c.Preview!.Current.Dark == ui.IsDark),
              "applied card persists and refreshes linked previews");
        await Until(() => !Fading(ui) && !Fading(picker));
        if (shot != null)
        {
            picker.Viewport.ScrollToTop();
            await capture(shot, picker);
        }
        card.Option.RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
        Check(!Fading(ui) && !Fading(picker), "reselecting a theme skips the animation");
        card.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(card.Option.IsChecked == false && picker.Selection.Text.Contains($"Apple ({(dark == true ? "Dark" : "Light")})") &&
              ui.Palettes.Selected?.Dark == dark && ui.DialogScrim.Opacity == ui.Palettes.Selected.ScrimOpacity,
              "previewing the active card hides its check and keeps the footer, scrim and applied choice");
        picker.Width = 520;
        await Until(() => picker.Choices.ColumnDefinitions.Count == 1);
        Check(picker.Done.IsVisible && picker.Manage.IsVisible, "compact picker keeps its actions");
        picker.Done.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    static void Reopen(string folder, Desktop desktop)
    {
        var library = new Store(folder).Appearance;
        library.Select(library.Themes.Single(t => t.Dark && t.Name == "Sky").Id);
        var ui = new MainWindow(new Store(folder), desktop) { ShowActivated = false };
        ui.Show();
        ui.UpdateLayout();
        Check(ui.MoonIcon.IsVisible && UsesPalette(ui, ui, dark: true) &&
              ui.Background.ToString() == "#FF16212D" &&
              AutomationProperties.GetHelpText(ui.SwitchAppearance).Contains("Sky (Light)"),
              "reopened window uses saved background, moon and linked toggle");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.UpdateLayout();
        Check(ui.SunIcon.IsVisible && ui.Palettes.Selected is { Name: "Sky", Dark: false } &&
              ui.Background.ToString() == "#FFF5F9FC", "toggle selects linked light variant");
        ui.ChangeAppearance(reset: true);
        Check(new Store(folder).Appearance.Selected == null && ui.Palettes.Mode == AppAppearance.System,
              "Shift-click reset path clears a linked preference");
        ui.Close();
    }
}
