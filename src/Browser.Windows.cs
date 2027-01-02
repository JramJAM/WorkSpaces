// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Jam;

public partial class MainWindow
{
    readonly WorkspaceBrowser browser = new();
    Layout[] visible = [];
    Display[] monitors = [];
    Button galleryView = null!, listView = null!, detailsView = null!, openEditor = null!;
    ComboBox filters = null!;
    TextBlock? shortcuts;
    int docking;
    double sideShare = .21, topShare = .38;

    void InitializeBrowser()
    {
        Navigation.SizeChanged += (_, _) =>
        {
            bool inline = Navigation.ActualWidth >= Math.Max(450, FontSize * 22);
            Grid.SetRow(Filters, inline ? 0 : 1);
            Grid.SetColumn(Filters, inline ? 1 : 0);
            Filters.Width = inline ? Math.Min(Navigation.ActualWidth * .54, FontSize * 19) : double.NaN;
            NavigatorTitle.Margin = inline ? new(0, 0, 14, 0) : new(0, 0, 0, 9);
        };
        EditorBack.Click += (_, _) => { if (active == null) back?.Invoke(); };
        Scroll.SizeChanged += (_, _) =>
        {
            Rows.Viewport = Scroll.ActualHeight;
            Rows.InvalidateMeasure();
        };
        Search.TextChanged += (_, _) =>
        {
            browser.Search = Search.Text;
            SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (onList) RefreshCollection();
        };
        SizeChanged += (_, _) => ScaleBrowser();
        BrowseArea.SizeChanged += (_, _) => UpdateDocking();
        Inspector.SizeChanged += (_, _) =>
        {
            if (detailsDiagram != null) detailsDiagram.Height = DiagramHeight;
        };
        ScaleBrowser();
    }

    void ScaleBrowser()
    {
        Heading.FontSize = FontSize * 1.31;
        Resources["GalleryTitleSize"] = FontSize * 1.12;
        Resources["GalleryCaptionSize"] = FontSize * .91;
        double width = Math.Max(ActualWidth, MinWidth) - 40;
        bool editor = EditorBack.Visibility == Visibility.Visible;
        bool compact = width < 62 * FontSize;
        bool stacked = width < (editor ? 74 : 49) * FontSize;
        Grid.SetRow(HeadingTools, stacked ? 1 : 0);
        Grid.SetColumn(HeadingTools, stacked ? 0 : 1);
        Grid.SetColumnSpan(HeadingLeft, stacked ? 2 : 1);
        Grid.SetColumnSpan(HeadingTools, stacked ? 2 : 1);
        HeadingTools.Margin = stacked ? new(0, 5, 0, 0) : new(0);
        Grid.SetRow(SearchBox, compact ? 1 : 0);
        Grid.SetColumn(SearchBox, compact ? 0 : 1);
        Grid.SetColumnSpan(SearchBox, compact ? 3 : 1);
        SearchBox.Margin = compact ? new(4, 4, 4, 0) : new(6, 0, 6, 0);
        SearchBox.Width = compact ? double.NaN : Math.Clamp(width - FontSize * 42, 145, 282);
        if (shortcuts != null) shortcuts.Visibility = width > FontSize * 66 ? Visibility.Visible : Visibility.Collapsed;
        if (onList)
        {
            bool iconsOnly = width < FontSize * 38;
            foreach (var button in new[] { galleryView, listView, detailsView })
                ((StackPanel)button.Content).Children[1].Visibility = iconsOnly ? Visibility.Collapsed : Visibility.Visible;
        }
        UpdateDocking();
    }

    void UpdateDocking()
    {
        bool show = onList && browser.List && browser.Details && visible.Length > 0;
        SetDocking(!show ? 0 : BrowseArea.ActualWidth >= Math.Max(810, FontSize * 61) ? 1 : 2);
    }

    void SetDocking(int mode)
    {
        if (mode == docking) return;
        if (mode == 0) detailsDiagram = null;
        // Star sizes track the user's splitter position as the window resizes.
        if (docking == 1 && CollectionWidth.Width.IsStar && InspectorWidth.Width.IsStar)
            sideShare = CollectionWidth.Width.Value / (CollectionWidth.Width.Value + InspectorWidth.Width.Value);
        if (docking == 2 && CollectionHeight.Height.IsStar && InspectorHeight.Height.IsStar)
            topShare = CollectionHeight.Height.Value / (CollectionHeight.Height.Value + InspectorHeight.Height.Value);
        docking = mode;
        CurrentSetup.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
        bool side = mode == 1, below = mode == 2;
        CollectionWidth.MinWidth = side ? Math.Min(FontSize * 17, BrowseArea.ActualWidth * .36) : 0;
        InspectorWidth.MinWidth = side ? 515 : 0;
        CollectionWidth.Width = new(side ? sideShare : 1, GridUnitType.Star);
        InspectorWidth.Width = side ? new(1 - sideShare, GridUnitType.Star) : new(0);
        CollectionHeight.MinHeight = InspectorHeight.MinHeight = below ? 65 : 0;
        CollectionHeight.Height = new(below ? topShare : 1, GridUnitType.Star);
        InspectorHeight.Height = below ? new(1 - topShare, GridUnitType.Star) : new(0);
        Grid.SetColumn(Inspector, side ? 2 : 0);
        Grid.SetRow(Inspector, below ? 2 : 0);
        Grid.SetColumn(Divider, side ? 1 : 0);
        Grid.SetRow(Divider, below ? 1 : 0);
        Divider.Width = side ? 8 : double.NaN;
        Divider.Height = below ? 12 : double.NaN;
        Divider.ResizeDirection = side ? GridResizeDirection.Columns : GridResizeDirection.Rows;
        Divider.Visibility = Inspector.Visibility = mode == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    void Home(Layout? selected = null)
    {
        if (returnToTray)
        {
            returnToTray = false;
            if (tray?.Available == true) Hide();
        }
        Page("Workspaces", "");
        monitors = Connected();
        if (selected != null) browser.Selected = selected;
        BrandBar.Visibility = SearchBox.Visibility = Visibility.Visible;
        DisplayCount.Text = Count(monitors.Length, "display");
        var create = ToolButton("\uE710", "New workspace", "New workspace (Ctrl+N)", () => Edit(null));
        create.FontWeight = FontWeights.SemiBold;
        AutomationProperties.SetName(create, "+  New workspace");
        HomeTools.Children.Add(create);
        openEditor = ToolButton("\uECA5", "", "Open selected workspace (Ctrl+E)",
            () => { if (browser.Selected is { } current) Edit(current); });

        openEditor.Margin = new(6, 0, 0, 0);
        AutomationProperties.SetName(openEditor, "Open Visual Editor");

        filters = new ComboBox
        {
            ItemsSource = new[] { "All workspaces", "Focus mode", "1 display", "2 displays" },
            SelectedIndex = browser.Filter, MinHeight = 30, Padding = new(8, 3, 8, 3),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(filters, "Filter workspaces");
        filters.SelectionChanged += (_, _) =>
        {
            browser.Filter = filters.SelectedIndex;
            RefreshCollection();
        };
        var menu = new ContextMenu();
        string[] orders = ["Saved order", "Name A–Z", "Name Z–A"];
        var sort = ToolButton("\uE8CB", "", "Sort workspaces", () => menu.IsOpen = true);
        sort.Margin = new(5, 0, 10, 0);
        menu.PlacementTarget = sort;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        sort.ContextMenu = menu;
        foreach (string order in orders)
        {
            var option = new MenuItem { Header = order, IsChecked = order == orders[browser.Sort] };
            option.Click += (_, _) =>
            {
                browser.Sort = menu.Items.IndexOf(option);
                foreach (MenuItem other in menu.Items) other.IsChecked = other == option;
                RefreshCollection();
            };
            menu.Items.Add(option);
        }
        galleryView = ToolButton("\uE80A", "Gallery", "Gallery (G)", () => ChangeView(false));
        listView = ToolButton("\uEA37", "List", "List (L)", () => ChangeView(true));
        detailsView = ToolButton("\uE8A0", "Details", "Toggle details (F4)", () => ChangeView(true, true));
        HomeTools.Children.Add(listView);
        HomeTools.Children.Add(galleryView);
        BrandTools.Children.Add(detailsView);
        BrandTools.Children.Add(openEditor);
        Right(Filters, sort);
        Filters.Children.Add(filters);
        onList = true;
        BuildMenus();
        StatusLine(monitors, true);
        ScaleBrowser();
        RefreshCollection();
        if (browser.Selected != null) FocusSelection();
        else create.Focus();
    }

    void StatusLine(Display[] screens, bool home)
    {
        shortcuts = null;
        Right(Footer, ToolButton("", "License", "View license", ShowLicense));
        if (home && tray?.Available == true)
            Right(Footer, ToolButton("\uE7F4", "Hide to tray", "Use the tray icon to apply, undo or capture a workspace.", Hide));
        if (home && layouts.Length > 0)
        {
            shortcuts = Caption("");
            Right(Footer, shortcuts);
        }
        var status = Caption(Count(screens.Length, "display") + " connected");
        status.TextWrapping = TextWrapping.NoWrap;
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        Footer.Children.Add(status);
    }

    void ChangeView(bool list, bool toggle = false)
    {
        if (toggle) browser.ToggleDetails();
        else browser.List = list;
        RefreshCollection();
        FocusSelection();
    }

    void RefreshCollection()
    {
        visible = browser.Visible(layouts, monitors);
        openEditor.IsEnabled = visible.Length != 0;
        Rows.Children.Clear();
        cards.Clear();
        Rows.Gallery = !browser.List && visible.Length > 0;
        Rows.List = browser.List && visible.Length > 0;
        WorkspaceCount.Text = visible.Length == layouts.Length ? $"{layouts.Length}" : $"{visible.Length} of {layouts.Length}";
        void Mark(Button button, bool selected)
        {
            if (selected) button.SetResourceReference(BackgroundProperty, "ControlFillColorDefaultBrush");
            else button.ClearValue(BackgroundProperty);
            button.SetResourceReference(ForegroundProperty, selected ? "AccentTextFillColorPrimaryBrush" : "TextFillColorPrimaryBrush");
            if (selected) button.SetResourceReference(BorderBrushProperty, "ControlStrokeColorDefaultBrush");
            else button.ClearValue(BorderBrushProperty);
            AutomationProperties.SetItemStatus(button, selected ? "Selected" : "");
        }
        Mark(galleryView, !browser.List);
        Mark(listView, browser.List);
        Mark(detailsView, browser.List && browser.Details);
        UpdateDocking();
        TitleRow.Visibility = Visibility.Collapsed;
        Navigation.Visibility = Visibility.Visible;
        CurrentSetup.Visibility = docking == 1 ? Visibility.Visible : Visibility.Collapsed;
        Collection.Margin = Rows.Gallery ? new(10, 0, 10, 6) : new(0);
        ListHeading.Content = Rows.List && docking == 0 ? ListHeader() : null;
        if (visible.Length == 0)
        {
            bool empty = layouts.Length == 0;
            var intro = new StackPanel { Margin = new(12, 25, 12, 25), HorizontalAlignment = HorizontalAlignment.Center };
            var title = Text(empty ? "Start with your windows in place" : "No matching workspaces", bold: true);
            title.FontSize = FontSize * 1.35;
            title.Margin = new(0, 0, 0, 9);
            intro.Children.Add(title);
            if (empty) intro.Children.Add(Text("Arrange your apps, then choose New workspace.\nPick the windows to remember and give the layout a name.", true));
            else intro.Children.Add(Command("Clear filters", () => { filters.SelectedIndex = 0; Search.Clear(); }));
            Rows.Children.Add(Card(intro));
        }
        foreach (var item in visible) Rows.Children.Add(WorkspaceCard(item));
        Scroll.ScrollToHome();
        ShowSelection();
    }

    void FocusSelection()
    {
        if (browser.Selected is { } item && cards.TryGetValue(item, out var card))
        {
            card.Select.Focus();
            card.Frame.BringIntoView();
        }
    }

    internal bool BrowseKey(Key key, ModifierKeys modifiers)
    {
        if (!onList || active != null || filters.IsDropDownOpen) return false;
        if (modifiers == ModifierKeys.Control)
        {
            if (key == Key.F) { Search.Focus(); Search.SelectAll(); }
            else if (key == Key.N) Edit(null);
            else if (key == Key.E && browser.Selected != null) Edit(browser.Selected);
            else return false;
            return true;
        }
        if (modifiers != ModifierKeys.None) return false;
        if (Search.IsKeyboardFocusWithin)
        {
            if (key is not (Key.Enter or Key.Down) || visible.Length == 0) return false;
            if (key == Key.Down) { browser.Selected = visible[0]; ShowSelection(); }
            FocusSelection();
            return true;
        }
        if (filters.IsKeyboardFocusWithin || Divider.IsKeyboardFocusWithin) return false;
        if (key == Key.F4) ChangeView(true, true);
        else if (key is Key.G or Key.L) ChangeView(key == Key.L);
        else if (browser.Selected is not { } item) return false;
        else if (key == Key.F2) Edit(item, rename: true);
        else if (key == Key.Enter && cards[item].Select.IsKeyboardFocused) _ = Run(item);
        else
        {
            int delta = key switch
            {
                Key.Left => -1, Key.Right => 1, Key.Up => -Rows.Columns, Key.Down => Rows.Columns,
                Key.Home => -visible.Length, Key.End => visible.Length, _ => 0
            };
            if (delta == 0 || Inspector.IsKeyboardFocusWithin) return false;
            browser.Move(visible, delta);
            ShowSelection();
            FocusSelection();
        }
        return true;
    }
}
