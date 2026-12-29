// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Jam;

public partial class MainWindow
{
    private void OpenPalettes(object sender, RoutedEventArgs e)
    {
        ShowOwned(new ThemePicker(this));
        OpenThemes.Focus();
    }

    private void ShowOwned(Window dialog) => ShowOwned(this, dialog, DialogScrim);

    internal void ShowOwned(Window owner, Window dialog, Border overlay)
    {
        dialog.Owner = owner;
        var minWidth = dialog.MinWidth;
        var minHeight = dialog.MinHeight;
        void Scale()
        {
            if (dialog is not (ThemePicker or ThemeManager)) return;
            var area = SystemParameters.WorkArea;
            var scale = Math.Max(1, FontSize / 13);
            scale = Math.Min(scale, Math.Min(area.Width / minWidth, area.Height / minHeight));
            dialog.MaxWidth = area.Width;
            dialog.MaxHeight = area.Height;
            dialog.MinWidth = minWidth * scale;
            dialog.MinHeight = minHeight * scale;
            ((FrameworkElement)dialog.Content).LayoutTransform = new ScaleTransform(scale, scale);
        }
        Scale();
        TextScaleChanged += Scale;
        if (dialog is ThemePicker or ThemeManager && !owner.ShowActivated && !owner.ShowInTaskbar &&
            owner.WindowStartupLocation == WindowStartupLocation.Manual)
        {
            dialog.ShowActivated = false;
            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Left = owner.Left;
            dialog.Top = owner.Top;
        }
        void Dim()
        {
            if (AppliedPalette is not { } palette) { overlay.Background = null; return; }
            overlay.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette.Color("modalScrim")));
            overlay.Opacity = palette.ScrimOpacity;
        }
        Dim();
        Palettes.Changed += Dim;
        void Contrast(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SystemParameters.HighContrast)) Dispatcher.InvokeAsync(Dim);
        }
        SystemParameters.StaticPropertyChanged += Contrast;
        try { dialog.ShowDialog(); }
        finally
        {
            TextScaleChanged -= Scale;
            SystemParameters.StaticPropertyChanged -= Contrast;
            Palettes.Changed -= Dim;
            overlay.Background = null;
        }
    }
}

public partial class ThemePicker : Window
{
    private readonly MainWindow editor;
    private PaletteLibrary Library => editor.Palettes;
    private bool compact;
    internal sealed record Card(FrameworkElement Root, RadioButton Option, Button Toggle, PalettePreview? Preview);
    internal readonly List<Card> Cards = [];

    internal ThemePicker(MainWindow editor)
    {
        this.editor = editor;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        compact = Library.Themes.Count == 0;
        if (compact) { Width = 640; Height = 310; }
        Viewport.ScrollChanged += (_, e) => { if (e.ViewportWidthChange != 0) Reflow(); };
        Populate();
        Loaded += (_, _) =>
        {
            Library.Changed += Refresh;
            editor.EffectiveModeChanged += Refresh;
            SystemParameters.StaticPropertyChanged += OnSystemChange;
            Refresh();
            Reflow();
            var card = Cards.FirstOrDefault(c => c.Option.IsChecked == true) ?? Cards[0];
            card.Option.Focus();
            card.Root.BringIntoView();
        };
        Closed += (_, _) =>
        {
            Library.Changed -= Refresh;
            editor.EffectiveModeChanged -= Refresh;
            SystemParameters.StaticPropertyChanged -= OnSystemChange;
        };
    }

    private void OnSystemChange(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast)) Dispatcher.InvokeAsync(Refresh);
    }

    private void Populate()
    {
        var previews = Library.CreatePreviews(editor.IsDark, Cards.Select(c => c.Preview));
        Choices.Children.Clear();
        Cards.Clear();
        Choices.ColumnDefinitions.Clear();
        Add(null);
        foreach (var preview in previews) Add(preview);
        Reflow();
        Refresh();
    }

    private void Add(PalettePreview? preview)
    {
        var root = (FrameworkElement)((DataTemplate)FindResource("PaletteCard")).LoadContent();
        var card = new Card(root, (RadioButton)root.FindName("Option"), (Button)root.FindName("Switch"), preview);
        card.Option.Click += (_, _) => Select(card);
        if (preview?.Alternate != null)
        {
            card.Toggle.Click += (_, _) =>
            {
                preview.Toggle();
                Render(card);
                if (preview.ChangesName) Resort();
                Refresh();
                card.Root.BringIntoView();
            };
        }
        Render(card);
        Cards.Add(card);
        Choices.Children.Add(root);
    }

    private void Render(Card card)
    {
        var palette = card.Preview?.Current;
        var name = palette?.Name ?? "System Default";
        var description = palette?.Description ?? "";
        var label = palette == null ? name : $"{name}, {palette.Mode}";
        AutomationProperties.SetName(card.Option, label);
        AutomationProperties.SetHelpText(card.Option, palette == null ? "Follow Windows colors and appearance." : description);
        card.Option.ToolTip = description.Length == 0 ? label : $"{label}\n{description}";
        StackPanel? content = null;
        if (palette != null)
        {
            content = new StackPanel { IsHitTestVisible = false };
            var sample = (FrameworkElement)((DataTemplate)FindResource("Sample")).LoadContent();
            foreach (string role in ThemeFile.Roles)
                sample.Resources[role] = ColorBrush(palette.Color(role));
            var cover = new AlbumCover();
            cover.Update(palette.Swatch, palette.Color);
            ((Border)sample.FindName("Landscape")).Child = cover;
            content.Children.Add(sample);
            var swatches = new UniformGrid { Rows = 1, Height = 15, Margin = new Thickness(-1, 9, -1, 6) };
            foreach (string key in ThemeFile.Swatches)
            {
                var chip = new Border { Margin = new Thickness(1, 0, 1, 0), CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1), Background = ColorBrush(palette.Swatch(key)) };
                chip.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
                swatches.Children.Add(chip);
            }
            content.Children.Add(swatches);
        }
        bool paired = card.Preview?.Alternate != null;
        card.Root.DataContext = new
        {
            Name = name, Description = description, Sample = content, Mode = palette?.Mode,
            Glyph = palette?.Dark == true ? "\uE708" : "\uE706", ToggleHelp = card.Preview?.ToggleHelp,
            SwitchVisibility = paired ? Visibility.Visible : Visibility.Collapsed,
            SystemVisibility = palette == null ? Visibility.Visible : Visibility.Collapsed,
            BadgeVisibility = palette != null && !paired ? Visibility.Visible : Visibility.Collapsed,
            DetailVisibility = description.Length == 0 ? Visibility.Collapsed : Visibility.Visible
        };
    }

    private static SolidColorBrush ColorBrush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private void Select(Card card)
    {
        if (card.Preview is { } preview) Library.Select(preview.Current.Id);
        else Library.Switch(AppAppearance.System);
        // A light/dark change rebuilds the Fluent scroll viewer template.
        // Restore keyboard focus to the same card after it is attached again.
        UpdateLayout();
        card.Option.Focus();
        card.Root.BringIntoView();
    }

    private void Refresh()
    {
        bool dark = editor.IsDark;
        bool renamed = false;
        foreach (var card in Cards)
        {
            if (card.Preview?.FollowMode(dark) == true)
            {
                renamed |= card.Preview.ChangesName;
                Render(card);
            }
            card.Option.IsChecked = Library.Mode == AppAppearance.System && card.Preview?.Current.Id == Library.Selected?.Id;
        }
        if (renamed) Resort();
        Hint.Text = SystemParameters.HighContrast ? "Windows contrast is active. Your choice will apply when it ends."
            : Library.Themes.Count == 0 ? "Use Add/remove themes to import a JSON theme or collection."
            : Cards.Any(c => c.Preview?.Alternate != null) ? "Use the sun or moon to preview. Select a card to apply it."
            : Library.Mode != AppAppearance.System ? "Choose System Default to follow Windows."
            : "Choose a theme to apply it immediately.";
        Selection.Text = Library.SelectionLabel + " selected.";
        Selection.ToolTip = Selection.Text;
        Warning.Text = Library.Warning ?? "";
        Warning.Visibility = Library.Warning == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Resort()
    {
        Cards.Sort((a, b) => PalettePreview.Compare(a.Preview, b.Preview));
        if (Cards.Index().All(entry => Choices.Children[entry.Index] == entry.Item.Root)) return;
        var focused = Choices.IsKeyboardFocusWithin ? Keyboard.FocusedElement : null;
        Choices.Children.Clear();
        foreach (var card in Cards) Choices.Children.Add(card.Root);
        Choices.ColumnDefinitions.Clear();
        Reflow();
        focused?.Focus();
    }

    private void Reflow()
    {
        bool narrow = Viewport.ViewportWidth < 470;
        DockPanel.SetDock(Actions, narrow ? Dock.Bottom : Dock.Right);
        int columns = Math.Clamp((int)(Viewport.ViewportWidth / 300), 1, 3);
        if (columns == Choices.ColumnDefinitions.Count) return;
        Choices.ColumnDefinitions.Clear();
        Choices.RowDefinitions.Clear();
        for (int i = 0; i < columns; i++) Choices.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumnSpan(Choices.Children[0], columns);
        Choices.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 1; i < Choices.Children.Count; i++)
        {
            int col = (i - 1) % columns;
            if (col == 0) Choices.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(Choices.Children[i], col);
            Grid.SetRow(Choices.Children[i], 1 + (i - 1) / columns);
        }
        if (Cards.FirstOrDefault(c => c.Root.IsKeyboardFocusWithin) is { } focused)
            Dispatcher.InvokeAsync(() =>
            {
                if (focused.Root.IsKeyboardFocusWithin) focused.Root.BringIntoView();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ManageThemes(object sender, RoutedEventArgs e)
    {
        var before = Library.Themes;
        editor.ShowOwned(this, new ThemeManager(Library), Scrim);
        if (before != Library.Themes) Populate();
        if (compact && Library.Themes.Count > 0)
        {
            compact = false;
            var area = SystemParameters.WorkArea;
            double width = Math.Min(area.Width, 1056), height = Math.Min(area.Height, 730);
            Left = Math.Clamp(Left + (ActualWidth - width) / 2, area.Left, area.Right - width);
            Top = Math.Clamp(Top + (ActualHeight - height) / 2, area.Top, area.Bottom - height);
            Width = width;
            Height = height;
        }
        Manage.Focus();
    }

    private void Navigate(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (e.OriginalSource is not RadioButton current) return;
        int index = Cards.FindIndex(c => c.Option == current);
        if (index < 0) return;
        int columns = Choices.ColumnDefinitions.Count;
        int last = Choices.Children.Count - 1;
        switch (e.Key)
        {
            case Key.Home: index = 0; break;
            case Key.End: index = last; break;
            case Key.Left: index--; break;
            case Key.Right: index++; break;
            case Key.Up: index = Math.Max(0, index - columns); break;
            case Key.Down:
                if (index == 0) index = 1;
                else if (Grid.GetRow(Cards[index].Root) < Choices.RowDefinitions.Count - 1) index = Math.Min(last, index + columns);
                break;
            case Key.Enter: break;
            default: return;
        }
        e.Handled = true;
        if (index < 0 || index > last) return;
        Select(Cards[index]);
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();
}
