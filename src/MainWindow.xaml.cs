// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Jam;

public partial class MainWindow : Window
{
    readonly Store store;
    readonly Desktop desktop;
    sealed record PendingUndo(Layout Owner, UndoRestore Windows);
    PendingUndo? pendingUndo;

    UndoRestore? UndoFor(Layout item) =>
        pendingUndo is { } pending && pending.Owner == item ? pending.Windows : null;

    Layout[] layouts = [];
    CancellationTokenSource? active;
    bool closed, onList;
    bool HasUnsavedChanges => EditorHost.Content is VisualEditor { HasChanges: true };
    Action? back;
    readonly Func<string, bool> confirm;

    internal MainWindow(Store store, Desktop desktop, Func<string, bool>? confirm = null)
    {
        InitializeComponent();
        this.store = store;
        this.desktop = desktop;
        this.confirm = confirm ?? Confirm;
        InitializeBrowser();
        InitializeAppearance();
        InitializeCornerInput();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 12);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 12);
        Loaded += FirstLoad;
        void FirstLoad(object sender, RoutedEventArgs e)
        {
            Loaded -= FirstLoad;
            ScaleText();
            LoadLayouts();
        }
        SystemEvents.UserPreferenceChanged += PreferenceChanged;
        SystemEvents.DisplaySettingsChanged += DisplaysChanged;
        Closed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= PreferenceChanged;
            SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
            closed = true;
            active?.Cancel();
        };
        Closing += (_, e) => e.Cancel = !Discard();
        PreviewKeyDown += (_, e) =>
        {
            if (Commands.IsKeyboardFocusWithin || e.OriginalSource is MenuItem) return;
            // A held key must not undo a just-applied layout or re-enter an editor.
            if (e.IsRepeat && e.Key is Key.Enter or Key.F2 or Key.F4 or Key.Escape)
            {
                e.Handled = true;
                return;
            }
            if (e.Key != Key.Escape)
            {
                if (active == null && EditorHost.Content is VisualEditor visual) visual.HandleShortcut(e);
                else if (onList && active == null) e.Handled = BrowseKey(e.Key, Keyboard.Modifiers);
                return;
            }
            if (e.OriginalSource is ComboBox { IsDropDownOpen: true } or ComboBoxItem) return;
            if (onList && active == null && (Search.IsKeyboardFocusWithin || Search.Text.Length > 0 || browser.Filter != 0))
            {
                filters.SelectedIndex = 0;
                Search.Clear();
                FocusSelection();
                e.Handled = true;
                return;
            }
            if (EditorHost.Content is VisualEditor editor && editor.CancelGesture())
            {
                e.Handled = true;
                return;
            }
            if (EditorHost.Content is VisualEditor { RenameActions.IsVisible: true, WorkspaceName.IsKeyboardFocusWithin: true })
                return; // The rename field handles Escape locally.
            if (active != null) active.Cancel();
            else back?.Invoke();
            e.Handled = true;
        };
    }

    void DisplaysChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        if (closed || !onList || active != null) return;
        var offset = Scroll.VerticalOffset;
        Home();
        Scroll.ScrollToVerticalOffset(offset);
    });

    Display[] Connected()
    {
        try { return desktop.Displays(); }
        catch (Exception) { return []; }
    }

    void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            if (closed) return;
            ScaleText();
            RefreshAppearance();
        });

    void ScaleText()
    {
        try
        {
            int scale = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility",
                "TextScaleFactor", 100) as int? ?? 100;
            FontSize = Math.Max(SystemFonts.MessageFontSize, 13 * Math.Clamp(scale, 100, 225) / 100d);
        }
        catch (Exception) { FontSize = SystemFonts.MessageFontSize; }
    }

    event Action? TextScaleChanged;

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != FontSizeProperty || Heading == null) return;
        ScaleBrowser();
        TextScaleChanged?.Invoke();
    }

    bool Confirm(string question) => MessageBox.Show(this, question, Title,
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    bool Discard() => !HasUnsavedChanges || confirm("Discard your unsaved changes?");

    void LoadLayouts()
    {
        try { layouts = store.Load(); Home(); }
        catch (Exception)
        {
            Page("Can't read workspaces", "Your saved file has been left untouched.");
            Rows.Children.Add(Text($"Close JAM WorkSpaces and open %LOCALAPPDATA%\\{store.FolderName}. " +
                "Keep a copy of workspaces.json, then move it out of the folder. If available, copy " +
                "workspaces.json.bak to workspaces.json before reopening the app."));
            Actions.Children.Add(Command("Retry", LoadLayouts));
        }
    }

    bool Save(Layout[] next, Layout? replacement = null)
    {
        try { store.Save(next); }
        catch (Exception)
        {
            Tell("Couldn't save. Check folder access, disk space and the limit of 250 workspaces. Your previous file is unchanged.");
            return false;
        }
        // Keep Undo on the same workspace through edits, including a rename.
        // Deleting that workspace discards its snapshot.
        if (pendingUndo is { } pending && !next.Contains(pending.Owner))
            pendingUndo = replacement == null ? null : pending with { Owner = replacement };
        layouts = next;
        if (replacement != null)
        {
            browser.Selected = replacement;
            if (!browser.Visible(layouts, Connected()).Contains(replacement))
            {
                browser.Filter = 0;
                Search.Clear();
            }
        }
        Home(replacement);
        return true;
    }

    void Page(string title, string hint, bool editing = false)
    {
        onList = false;
        BrandBar.Visibility = Visibility.Collapsed;
        TitleRow.Visibility = Visibility.Visible;
        Filters.Children.Clear();
        BrandTools.Children.Clear();
        Commands.Items.Clear();
        Navigation.Visibility = CurrentSetup.Visibility = Visibility.Collapsed;
        EditorBack.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        SearchBox.Visibility = Visibility.Collapsed;
        BrowseArea.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        TitleRow.Margin = new(0, 5, 0, 5);
        Bottom.Margin = new(0);
        EditorHeadingContent.Children.Clear();
        EditorActions.Children.Clear();
        ListHeading.Content = InspectorScroll.Content = null;
        cards.Clear();
        SetDocking(0);
        Heading.Text = title;
        Hint.Text = hint;
        Hint.Visibility = hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        HomeTools.Children.Clear();
        Rows.List = Rows.Gallery = false;
        Actions.Children.Clear();
        (EditorHost.Content as VisualEditor)?.DockCanvas();
        EditorHost.Content = null;
        EditorHost.Visibility = Visibility.Collapsed;
        Scroll.Visibility = Visibility.Visible;
        Rows.Children.Clear();
        Footer.Children.Clear();
        Footer.LastChildFill = true;
        Tell("");
        if (editing) StatusLine(Connected(), false);
        Collection.Margin = new(12, 0, 12, 0);
        ScaleBrowser();
        back = null;
        Scroll.ScrollToHome();
    }

    void Tell(string message)
    {
        Notice.Text = message;
        Notice.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (UIElementAutomationPeer.FromElement(Notice) is { } peer)
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    static Button Command(string label, Action click, bool primary = false, string? forName = null)
    {
        var button = new Button { Content = label, Padding = new(10, 3, 10, 3), Margin = new(6, 0, 0, 0), MinHeight = 30,
            VerticalAlignment = VerticalAlignment.Center };
        if (primary) button.SetResourceReference(StyleProperty, "AccentButtonStyle");
        AutomationProperties.SetName(button, forName == null ? label : $"{label} {forName}");
        button.Click += (_, _) => click();
        return button;
    }

    static TextBlock Text(string value, bool secondary = false, bool bold = false)
    {
        var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center };
        if (secondary) text.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        if (bold) text.FontWeight = FontWeights.SemiBold;
        return text;
    }

    static Border Card(UIElement child)
    {
        var panel = new Border { Child = child, Margin = new(1, 2, 1, 7), Padding = new(16, 14, 16, 14),
            CornerRadius = new(14), BorderThickness = new(1) };
        panel.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        panel.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        return panel;
    }

    static void Right(DockPanel panel, UIElement child)
    {
        DockPanel.SetDock(child, Dock.Right);
        panel.Children.Add(child);
    }

    internal static Button ToolButton(string glyph, string label, string tooltip, Action click)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        if (glyph.Length > 0)
            content.Children.Add(new TextBlock
            {
                Text = glyph, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 14, VerticalAlignment = VerticalAlignment.Center,
                Margin = new(0, 0, label.Length == 0 ? 0 : 6, 0)
            });
        if (label.Length > 0) content.Children.Add(Text(label));
        var button = Command(label, click);
        button.SetResourceReference(StyleProperty, "FlatButton");
        button.Margin = new(2, 0, 0, 0);
        button.Padding = new(label.Length == 0 ? 3 : 8, 3, label.Length == 0 ? 3 : 8, 3);
        button.MinWidth = 30;
        button.Content = content;
        button.ToolTip = tooltip;
        AutomationProperties.SetName(button, label.Length == 0 ? tooltip : label);
        return button;
    }

    static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    async Task QuickUpdate(Layout item)
    {
        if (active != null) return;
        browser.Selected = item;
        ShowSelection();
        using var cancel = active = new();
        SearchBox.IsEnabled = Inspector.IsEnabled = HomeTools.IsEnabled = Filters.IsEnabled = BrandTools.IsEnabled = Commands.IsEnabled =
            Actions.IsEnabled = Rows.IsEnabled = Footer.IsEnabled = false;
        Tell("Finding matching windows… Press Esc to cancel.");
        try
        {
            var displays = Connected();
            var profile = MonitorProfiles.Select(item, displays);
            var (updated, matched) = await Task.Run(() =>
                Matching.QuickUpdate(item with { Windows = profile.Windows }, desktop.Scan()), cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            if (!MonitorProfiles.Identifiable(displays) || !MonitorProfiles.SameSetup(displays, Connected()))
            {
                Tell("Displays changed or unavailable. Check your connections and try Quick Update again.");
                return;
            }
            if (matched == 0)
            {
                Tell("No unique matches. Your saved workspace is unchanged.");
                return;
            }
            if (!MonitorProfiles.Exact(profile, displays) || !profile.Windows.SequenceEqual(updated.Windows))
            {
                updated = MonitorProfiles.Save(item, updated.Windows, displays);
                double offset = Scroll.VerticalOffset;
                if (!Save(layouts.Select(l => l == item ? updated : l).ToArray(), updated)) return;
                Scroll.ScrollToVerticalOffset(offset);
            }
            int skipped = profile.Windows.Length - matched;
            Tell($"{item.Name}  ·  {Count(matched, "window")} up to date." +
                (skipped == 0 ? "" : $" Kept {Count(skipped, "saved position")} unchanged."));
        }
        catch (OperationCanceledException) { Tell("Quick Update canceled. No changes saved."); }
        catch (Exception) { Tell("Couldn't list windows. Try Quick Update again."); }
        finally
        {
            active = null;
            SearchBox.IsEnabled = Inspector.IsEnabled = HomeTools.IsEnabled = Filters.IsEnabled = BrandTools.IsEnabled = Commands.IsEnabled =
                Actions.IsEnabled = Rows.IsEnabled = Footer.IsEnabled = true;
        }
    }

    async Task Run(Layout item, bool forceApply = false)
    {
        if (active != null) return;
        using var cancel = active = new();
        double offset = Scroll.VerticalOffset;
        void ReturnToList()
        {
            Home(item);
            Scroll.ScrollToVerticalOffset(offset);
        }

        var undo = forceApply ? null : UndoFor(item);
        var apply = undo == null ? new Restore(desktop) : null;
        Page(undo == null ? "Applying workspace" : "Undoing changes", item.Name);
        Rows.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 5 });
        Actions.Children.Add(Command("Cancel", cancel.Cancel));
        var progress = new Progress<string>(value => { if (active == cancel) Tell(value); });
        bool success = false;
        try
        {
            var results = await Task.Run(() =>
            {
                if (undo != null) return undo.Run(progress, cancel.Token);
                var displays = desktop.Displays();
                if (!MonitorProfiles.Identifiable(displays)) throw new InvalidOperationException();
                var profile = MonitorProfiles.Select(item, displays);
                return apply!.Run(item with { Windows = profile.Windows }, progress, cancel.Token);
            });
            if (closed) return;
            int count = results.Count(r => r.Placed);
            string summary = undo != null ? $"{count} of {results.Count} put back. Apps stayed open." :
                $"{item.Name}  ·  {count} of {results.Count} positioned";
            if (apply != null && item.FocusMode)
            {
                var focus = apply.FocusResults;
                summary += count == 0 ? "  ·  Focus mode skipped" :
                    $"  ·  Focus mode minimized {focus.Count(r => r.Placed)} of {focus.Count}";
                results.AddRange(focus.Where(r => !r.Placed));
            }
            success = results.All(r => r.Placed);
            if (!success)
            {
                Page("Check your windows", summary);
                foreach (var result in results)
                {
                    var details = new StackPanel();
                    details.Children.Add(Text(result.Name, bold: true));
                    details.Children.Add(Text(result.Message, true));
                    Rows.Children.Add(Card(details));
                }
            }
        }
        catch (OperationCanceledException)
        {
            Page(undo == null ? "Apply canceled" : "Undo canceled", "Changes already made remain in place.");
        }
        catch (Exception)
        {
            Page(undo == null ? "Apply interrupted" : "Undo interrupted", "Check your displays and open apps, then try again.");
        }
        finally
        {
            active = null;
            // A partial apply can still be reversed. An attempt that failed
            // before touching any existing windows keeps the previous Undo.
            if (apply?.Undo.Available == true) pendingUndo = new(item, apply.Undo);
            else if (success || undo?.Available == false) pendingUndo = null;
        }
        if (closed) return;
        if (success)
        {
            ReturnToList();
            return;
        }
        if (!IsVisible || WindowState == WindowState.Minimized) ShowFromTray();
        back = ReturnToList;
        var done = Command("Done", ReturnToList, true);
        Actions.Children.Add(done);
        done.Focus();
    }
}
