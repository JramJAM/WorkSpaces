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
    Layout? lastEdited;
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
        Scroll.SizeChanged += (_, _) =>
            Resources["GalleryPreviewHeight"] = Math.Clamp(Scroll.ActualHeight - 96, 110, 184);
        SizeChanged += (_, _) => ScaleHeading();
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
            if (e.Key != Key.Escape) return;
            if (e.OriginalSource is ComboBox { IsDropDownOpen: true } or ComboBoxItem) return;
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
            FontSize = Math.Max(SystemFonts.MessageFontSize, 14 * Math.Clamp(scale, 100, 225) / 100d);
        }
        catch (Exception) { FontSize = SystemFonts.MessageFontSize; }
    }

    // Leave the list scrollable when large text and a small window coincide.
    void ScaleHeading() => Heading.FontSize = Math.Clamp(ActualWidth / 20, FontSize, FontSize * 2);

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != FontSizeProperty || Heading == null) return;
        ScaleHeading();
        Resources["GalleryTitleSize"] = FontSize * 1.22;
        Resources["GalleryCaptionSize"] = FontSize * .94;
        Resources["GalleryBadgeSize"] = FontSize * .9;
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
        if (EditorHost.Content is VisualEditor || (lastEdited != null && !next.Contains(lastEdited)))
            lastEdited = replacement;
        layouts = next;
        Home();
        return true;
    }

    void Page(string title, string hint, bool editing = false)
    {
        onList = false;
        BrandBar.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        // Let editor instructions use the full width below the tools on narrow windows.
        Grid.SetColumnSpan(Hint, editing ? 2 : 1);
        Grid.SetRowSpan(HeadingTools, editing ? 1 : 2);
        // Keep the same controls and handlers when switching between pages.
        var tools = editing ? HeadingTools : BrandTools;
        if (AppearanceTools.Parent != tools)
        {
            ((Panel)AppearanceTools.Parent).Children.Remove(AppearanceTools);
            tools.Children.Insert(editing ? 0 : tools.Children.Count, AppearanceTools);
        }
        Heading.Text = title;
        Hint.Text = hint;
        Hint.Visibility = hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        HomeTools.Children.Clear();
        Rows.Gallery = false;
        Actions.Children.Clear();
        EditorHost.Content = null;
        EditorHost.Visibility = Visibility.Collapsed;
        Scroll.Visibility = Visibility.Visible;
        Rows.Children.Clear();
        Footer.Children.Clear();
        Footer.LastChildFill = true;
        Tell("");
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
        var button = new Button { Content = label, Padding = new(15, 6, 15, 6), Margin = new(8, 1, 1, 1),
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

    void Home(Layout? selected = null)
    {
        if (returnToTray)
        {
            returnToTray = false;
            if (tray?.Available == true) Hide();
        }
        Page("Workspaces", "");
        var create = Command("+  New workspace", () => Edit(null), true);
        create.MinHeight = 38;
        create.FontWeight = FontWeights.SemiBold;
        create.Margin = new(8, 0, 1, 2);
        Actions.Children.Add(create);
        var open = Command("Open Visual Editor", () =>
        {
            if (layouts.Length > 0) Edit(lastEdited ?? layouts[0]);
        });
        open.Margin = new(8, 0, 14, 0);
        open.IsEnabled = layouts.Length > 0;
        if (!open.IsEnabled)
        {
            open.ToolTip = "Save your first workspace to edit it here.";
            ToolTipService.SetShowOnDisabled(open, true);
        }
        HomeTools.Children.Add(open);
        if (layouts.Length == 0)
        {
            var intro = new StackPanel { Margin = new(12, 30, 12, 38), HorizontalAlignment = HorizontalAlignment.Center };
            var symbol = Text("\uECA5");
            symbol.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets");
            symbol.FontSize = 52;
            symbol.HorizontalAlignment = HorizontalAlignment.Center;
            symbol.SetResourceReference(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            intro.Children.Add(symbol);
            var title = Text("Start with your windows in place", bold: true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.FontSize = FontSize * 1.35;
            title.Margin = new(0, 15, 0, 9);
            intro.Children.Add(title);
            var tip = Text("Open and arrange your apps, then choose New workspace.\nPick the windows to remember and give the layout a name.", true);
            tip.TextAlignment = TextAlignment.Center;
            intro.Children.Add(tip);
            Rows.Children.Add(Card(intro));
        }
        onList = true;
        var displays = Connected();
        Button focus = create;
        Rows.Gallery = layouts.Length > 0;
        for (int i = 0; i < layouts.Length; i++)
        {
            var card = WorkspaceCard(layouts[i], displays, i, out var action);
            Rows.Children.Add(card);
            if (layouts[i] == selected) focus = action;
        }
        if (tray?.Available == true)
        {
            var hide = Command("Hide to tray", Hide);
            hide.ToolTip = "Right-click the JAM WorkSpaces icon in the notification area to apply, undo or capture a workspace.";
            Right(Footer, hide);
        }
        Footer.Children.Add(Text("Saved on this PC  ·  Other apps stay open", true));
        focus.Focus();
    }

    static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    async Task QuickUpdate(Layout item)
    {
        if (active != null) return;
        using var cancel = active = new();
        HomeTools.IsEnabled = Actions.IsEnabled = Rows.IsEnabled = Footer.IsEnabled = false;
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
            HomeTools.IsEnabled = Actions.IsEnabled = Rows.IsEnabled = Footer.IsEnabled = true;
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
