// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Jam;

public partial class ThemePicker : Window
{
    readonly Action<ColorTheme?> select;

    ColorTheme? active;

    internal ThemePicker(MainWindow owner, ThemeLibrary library, Action<ColorTheme?> select, Action refresh)
    {
        InitializeComponent();
        Owner = owner;
        Resources.MergedDictionaries.Add(owner.Resources);
        this.select = select;
        Add(null);
        foreach (var theme in library.Themes) Add(theme);
        if (library.Themes.Length == 0)
        {
            Width = 560;
            Height = 340;
        }
        Manage.Click += (_, _) =>
        {
            bool wasEmpty = library.Themes.Length == 0;
            var manager = new ThemeManager(this, library, active, () =>
            {
                if (Choices.Children.Count > 1) Choices.Children.RemoveRange(1, Choices.Children.Count - 1);
                foreach (var theme in library.Themes) Add(theme);
                Choices.ColumnDefinitions.Clear();
                Reflow();
                if (active != null && !library.Themes.Contains(active)) select(null);
                else refresh();
            });
            manager.ShowDialog();
            if (wasEmpty && library.Themes.Length > 0)
            {
                // Grow around the existing dialog on the owner's display.
                double width = Math.Max(ActualWidth, Math.Min(Owner.ActualWidth, 1056));
                double height = Math.Max(ActualHeight, Math.Min(Owner.ActualHeight, 858));
                Left -= (width - ActualWidth) / 2;
                Top -= (height - ActualHeight) / 2;
                Width = width;
                Height = height;
            }
            Manage.Focus();
        };
        Viewport.ScrollChanged += (_, e) => { if (e.ViewportWidthChange != 0) Reflow(); };
        Done.Click += (_, _) => Close();
        PreviewKeyDown += Navigate;
        Loaded += (_, _) =>
        {
            Reflow();
            var target = Choices.Children.OfType<RadioButton>().FirstOrDefault(item => item.IsChecked == true)
                ?? (RadioButton)Choices.Children[0];
            target.Focus();
            target.BringIntoView();
        };
    }

    void Add(ColorTheme? theme)
    {
        var option = new RadioButton
        {
            Style = (Style)FindResource("Choice"), GroupName = "Themes", Tag = theme, TabIndex = 0,
            DataContext = new
            {
                Name = theme?.Name ?? "System Default",
                Description = theme?.Description ?? "Follow Windows colors and appearance.",
                Mode = theme?.Dark == true ? "Dark" : "Light",
                Swatches = theme?.Swatches
            }
        };
        if (theme != null)
        {
            var sample = (FrameworkElement)((DataTemplate)FindResource("Miniature")).LoadContent();
            foreach (var (role, brush) in theme.Roles) sample.Resources[role] = brush;
            option.Content = sample;
        }
        option.Click += (_, _) => select(theme);
        Choices.Children.Add(option);
    }

    internal void Update(Appearance choice, bool contrast, double scale, string? warning)
    {
        active = choice.Theme;
        ColorTheme.StyleWindow(this, contrast ? null : choice.Theme);
        Tag = contrast;
        foreach (RadioButton option in Choices.Children)
            option.IsChecked = choice.Dark == null && ReferenceEquals(option.Tag, choice.Theme);
        string current = choice.Theme?.Name ?? choice.Dark switch
        {
            true => "Windows dark", false => "Windows light", null => "System Default"
        };
        Summary.Text = contrast ? "Windows contrast is active. Your selection will apply when it ends." :
            choice.Dark.HasValue ? current + "  ·  Choose System Default to follow Windows." :
            Choices.Children.Count == 1 ? "No custom themes are installed." :
            "Choose a theme to apply it immediately.";
        Selection.Text = current + " selected.";
        Message.Text = warning;
        Message.Visibility = string.IsNullOrEmpty(Message.Text) ? Visibility.Collapsed : Visibility.Visible;
        Page.LayoutTransform = new ScaleTransform(scale, scale);
        foreach (var manager in OwnedWindows.OfType<ThemeManager>()) manager.Update(contrast, scale);
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;
        MinWidth = Math.Min(MaxWidth, 360 * scale);
        MinHeight = Math.Min(MaxHeight, 310 * scale);
    }

    void Reflow()
    {
        int columns = Math.Clamp((int)(Viewport.ViewportWidth / 300), 1, 3);
        if (Choices.ColumnDefinitions.Count == columns) return;
        Choices.ColumnDefinitions.Clear();
        Choices.RowDefinitions.Clear();
        for (int i = 0; i < columns; i++) Choices.ColumnDefinitions.Add(new());
        Grid.SetColumnSpan(Choices.Children[0], columns);
        Choices.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (int i = 1; i < Choices.Children.Count; i++)
        {
            int column = (i - 1) % columns;
            if (column == 0) Choices.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetRow(Choices.Children[i], 1 + (i - 1) / columns);
            Grid.SetColumn(Choices.Children[i], column);
        }
        if (Keyboard.FocusedElement is RadioButton focused) focused.BringIntoView();
    }

    void Navigate(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (e.OriginalSource is not RadioButton option || Keyboard.Modifiers != ModifierKeys.None) return;
        int index = Choices.Children.IndexOf(option);
        int columns = Choices.ColumnDefinitions.Count;
        int last = Choices.Children.Count - 1;
        switch (e.Key)
        {
            case Key.Up: index -= columns; break;
            case Key.Left: index--; break;
            case Key.Down:
                if (index == 0) index = 1;
                else if (Grid.GetRow(option) < Choices.RowDefinitions.Count - 1) index += columns;
                break;
            case Key.Right: index++; break;
            case Key.Home: index = 0; break;
            case Key.End: index = last; break;
            case Key.Enter: break;
            default: return;
        }
        e.Handled = true;
        var target = (RadioButton)Choices.Children[Math.Clamp(index, 0, last)];
        select((ColorTheme?)target.Tag);
        UpdateLayout();
        target.Focus();
        target.BringIntoView();
    }
}
