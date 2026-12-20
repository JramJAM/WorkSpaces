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
    Layout[] layouts = [];
    CancellationTokenSource? active;
    bool dirty, closed;
    Action? back;
    internal MainWindow(Store store, Desktop desktop)
    {
        InitializeComponent();
        this.store = store;
        this.desktop = desktop;
        InitializeAppearance();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 12);
        Loaded += (_, _) => { ScaleText(); LoadLayouts(); };
        SystemEvents.UserPreferenceChanged += PreferenceChanged;
        Closed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= PreferenceChanged;
            closed = true;
            active?.Cancel();
        };
        Closing += (_, e) => e.Cancel = !Discard();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            if (active != null) active.Cancel();
            else back?.Invoke();
            e.Handled = true;
        };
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
            Heading.FontSize = FontSize * 2;
        }
        catch (Exception) { FontSize = SystemFonts.MessageFontSize; }
    }

    bool Confirm(string question) => MessageBox.Show(this, question, Title,
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    bool Discard() => !dirty || Confirm("Discard your unsaved changes?");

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

    void Save(Layout[] next)
    {
        try { store.Save(next); }
        catch (Exception)
        {
            Tell("Couldn't save. Check folder access, disk space and the limit of 250 workspaces. Your previous file is unchanged.");
            return;
        }
        layouts = next;
        Home();
    }

    void Page(string title, string hint)
    {
        Heading.Text = title;
        Hint.Text = hint;
        Actions.Children.Clear();
        Fields.Children.Clear();
        Rows.Children.Clear();
        Footer.Children.Clear();
        Notice.Text = "";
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
            CornerRadius = new(9), BorderThickness = new(1) };
        panel.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        panel.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        return panel;
    }

    static void Right(DockPanel panel, UIElement child)
    {
        DockPanel.SetDock(child, Dock.Right);
        panel.Children.Add(child);
    }

    void Home()
    {
        dirty = false;
        Page("JAM WorkSpaces", layouts.Length == 0 ? "Save your first window layout." :
            "Restore a layout to open missing apps and put windows back in place.");
        var create = Command("+  New workspace", () => Edit(null), true);
        Actions.Children.Add(create);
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
        foreach (var item in layouts)
        {
            var row = new DockPanel();
            Right(row, Command("Edit", () => Edit(item), forName: item.Name));
            Right(row, Command("Restore", () => _ = Run(item), true, item.Name));
            var screens = item.Windows.GroupBy(w => w.Screen.Id).ToArray();
            row.Children.Add(new Preview(item.Windows));
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = Text(item.Name, bold: true);
            name.FontSize = FontSize * 1.3;
            info.Children.Add(name);
            var names = Text(string.Join("  ·  ", item.Windows.Select(w => w.Name)));
            names.Margin = new(0, 4, 0, 5);
            info.Children.Add(names);
            info.Children.Add(Text($"{Count(item.Windows.Length, "window")}  ·  {Count(screens.Length, "display")}", true));
            row.Children.Add(info);
            Rows.Children.Add(Card(row));
        }
        Footer.Children.Add(Text("Saved on this PC  ·  Other apps stay open", true));
        create.Focus();
    }

    static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    async Task Run(Layout item)
    {
        if (active != null) return;
        using var cancel = active = new();
        Page("Restoring workspace", item.Name);
        Rows.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 5 });
        Actions.Children.Add(Command("Cancel", cancel.Cancel));
        var progress = new Progress<string>(value => { if (active == cancel) Tell(value); });
        try
        {
            var results = await Task.Run(() => new Restore(desktop).Run(item, progress, cancel.Token));
            if (closed) return;
            int count = results.Count(r => r.Placed);
            Page(count == results.Count ? "Workspace restored" : "Check your windows",
                $"{item.Name}  ·  {count} of {results.Count} positioned");
            foreach (var result in results)
            {
                var details = new StackPanel();
                details.Children.Add(Text(result.Name, bold: true));
                details.Children.Add(Text(result.Message, true));
                Rows.Children.Add(Card(details));
            }
        }
        catch (OperationCanceledException) { Page("Restore canceled", "Apps already opened or positioned were left in place."); }
        catch (Exception) { Page("Restore interrupted", "Check your displays and open apps, then try again."); }
        finally { active = null; }
        back = Home;
        var done = Command("Done", Home, true);
        Actions.Children.Add(done);
        done.Focus();
    }
}
