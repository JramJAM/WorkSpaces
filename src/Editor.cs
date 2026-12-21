using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Jam;

public partial class MainWindow
{
    async void Edit(Layout? previous, bool captureAll = false)
    {
        if (active != null) return;
        var displays = Connected();
        if (!MonitorProfiles.Identifiable(displays))
        {
            Tell("Can't identify the displays. Check your connections and try again.");
            return;
        }
        var profile = previous == null ? null : MonitorProfiles.Select(previous, displays);
        Page(previous == null ? "New workspace" : "Edit workspace",
            captureAll ? "Review the captured windows and give this workspace a name." :
            previous == null ? "Select windows, then arrange them visually or refresh to capture their positions." :
            "Refresh captures open windows. Visual layout changes only the saved positions.");
        back = () => { if (Discard()) Home(); };
        var name = new TextBox { Text = previous?.Name ?? "", MaxLength = 64, Margin = new(0, 5, 1, 12) };
        AutomationProperties.SetName(name, "Workspace name");
        name.TextChanged += (_, _) => dirty = true;
        Fields.Children.Add(new Border { Margin = new(0, 14, 0, 0), Child = Text("Workspace name", bold: true) });
        Fields.Children.Add(name);
        var focus = new CheckBox
        {
            Content = Text("Focus mode  ·  Minimize other windows when applying"),
            IsChecked = previous?.FocusMode ?? false,
            Margin = new(0, 0, 0, 10)
        };
        AutomationProperties.SetName(focus, "Focus mode, minimize other windows when applying");
        focus.Click += (_, _) => dirty = true;
        Fields.Children.Add(focus);
        Dictionary<CheckBox, Live> choices = [];
        Live[] Selection() => choices.Where(i => i.Key.IsChecked == true).Select(i => i.Value).ToArray();
        var count = Text("", true);
        void UpdateCount() => count.Text = $"{Selection().Length} selected";

        var header = new DockPanel { Margin = new(0, 0, 0, 5) };
        Right(header, Command("Visual layout", Arrange));
        header.Children.Add(Text($"Open windows  ·  {Count(displays.Length, "display")} connected", bold: true));
        Fields.Children.Add(header);
        if (profile != null && !MonitorProfiles.Exact(profile, displays))
            Fields.Children.Add(Text("Save to remember this setup separately. Other layouts will be kept.", true));

        bool SameSetup(Display[]? current = null)
        {
            if (MonitorProfiles.SameSetup(displays, current ?? Connected())) return true;
            Tell("The connected displays changed. Reconnect the original setup or reopen the editor.");
            return false;
        }

        void Arrange()
        {
            if (active != null) return;
            var selected = Selection();
            if (selected.Length is < 1 or > 64) { Tell("Select between 1 and 64 windows."); return; }
            var currentDisplays = Connected();
            if (!SameSetup(currentDisplays)) return;
            var editor = new VisualEditor(this, selected, currentDisplays);
            if (editor.ShowDialog() != true || selected.SequenceEqual(editor.Result)) return;
            var entries = choices.ToArray();
            choices.Clear();
            Rows.Children.Clear();
            int index = 0;
            foreach (var (box, window) in entries)
            {
                bool included = box.IsChecked == true;
                var item = included ? editor.Result[index++] : window;
                var current = box.Tag as Live;
                Add(item, included, current == null, current);
            }
            dirty = true;
            Tell("Preview updated. Save to keep this layout. Open windows haven't moved.");
        }

        void Apply()
        {
            if (!SameSetup()) return;
            string title = name.Text.Trim();
            if (string.IsNullOrEmpty(title) || title.Any(char.IsControl))
            {
                Tell("Enter a workspace name.");
                name.Focus();
                return;
            }
            if (layouts.Any(l => l != previous && l.Name.Equals(title, StringComparison.OrdinalIgnoreCase)))
            {
                Tell("This name is taken. Choose another name.");
                return;
            }
            var windows = Selection();
            if (windows.Length is < 1 or > 64) { Tell("Select between 1 and 64 windows."); return; }
            var updated = previous == null
                ? MonitorProfiles.Create(title, windows, focus.IsChecked == true, displays)
                : MonitorProfiles.Save(previous, windows, displays) with { Name = title, FocusMode = focus.IsChecked == true };
            Save(previous == null ? [updated, ..layouts] : layouts.Select(l => l == previous ? updated : l).ToArray(), updated);
        }

        var save = Command("Save", Apply, true);
        save.IsDefault = true;
        Right(Footer, save);
        Right(Footer, Command("Cancel", () => back?.Invoke()));
        if (previous != null)
        {
            var delete = Command("Delete", () =>
            {
                if (Confirm($"Delete “{previous.Name}” and all its display arrangements from this PC? Your apps will stay open."))
                    Save(layouts.Where(l => l != previous).ToArray());
            });
            delete.Margin = new(0, 1, 12, 1);
            Footer.Children.Add(delete);
        }
        Footer.Children.Add(count);

        void Add(Live item, bool selected, bool unavailable, Live? current = null)
        {
            var info = new StackPanel { Margin = new(9, 1, 0, 1) };
            info.Children.Add(Text(item.Name, bold: true));
            var description = (unavailable ? "Saved position only  ·  " : "") + item.Position;
            if (current != null && current.Minimized != item.Minimized)
                description += current.Minimized ? "  ·  Now minimized" : "  ·  Now visible";
            info.Children.Add(Text(description, true));
            var choice = new CheckBox { Content = info, IsChecked = selected,
                VerticalContentAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(choice, $"{item.Name}, {description}");
            choice.Tag = unavailable ? null : current ?? item;
            choices.Add(choice, item);
            choice.Click += (_, _) => { dirty = true; UpdateCount(); };
            var row = new DockPanel();
            Right(row, new Preview([item]) { Margin = new(10, 0, 0, 0) });
            row.Children.Add(choice);
            Rows.Children.Add(Card(row));
        }

        async Task Refresh(Live[] selected, bool capture = true)
        {
            if (active != null || !SameSetup()) return;
            using var cancel = active = new();
            Actions.IsEnabled = header.IsEnabled = Footer.IsEnabled = Rows.IsEnabled = false;
            Tell("Finding open windows…");
            try
            {
                var open = (await Task.Run(desktop.Scan, cancel.Token))
                    .OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
                if (closed || !SameSetup()) return;
                if (cancel.IsCancellationRequested) { Tell("Scan canceled. Select Refresh to try again."); return; }
                if (captureAll && !capture && open.Length <= 64) selected = open;
                var matches = Matching.Pair(selected, open);
                choices.Clear();
                Rows.Children.Clear();
                foreach (var old in selected.Where(w => !matches.ContainsKey(w))) Add(old, true, true);
                var originals = matches.ToDictionary(p => p.Value, p => p.Key);
                foreach (var window in open.OrderByDescending(originals.ContainsKey))
                {
                    bool wasSelected = originals.TryGetValue(window, out var saved);
                    Add(!capture && saved != null ? saved : window, wasSelected, false, window);
                }
                if (capture && matches.Any(p => p.Key != p.Value)) dirty = true;
                UpdateCount();
                Tell(choices.Count == 0 ? "Open an app, then select Refresh." :
                    captureAll && !capture && open.Length > 64 ? "Choose up to 64 windows to capture." :
                    matches.Count < selected.Length ? "Some windows couldn't be matched. Uncheck saved positions to replace them." :
                    "");
            }
            catch (Exception) { Tell("Couldn't list windows. Try Refresh again."); }
            finally
            {
                active = null;
                Actions.IsEnabled = header.IsEnabled = Footer.IsEnabled = Rows.IsEnabled = true;
            }
        }

        Actions.Children.Add(Command("Refresh", async () => await Refresh(Selection())));
        name.Focus();
        await Refresh(profile?.Windows ?? [], false);
    }
}
