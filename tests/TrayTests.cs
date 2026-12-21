using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Jam;

static partial class Program
{
    static async Task TrayTests(string folder)
    {
        var desktop = new Fake { Open = [D], Monitors = [MainScreen] };
        var store = new Store(folder);
        var first = MonitorProfiles.Create("Plan_one", [D], false, [Left, MainScreen]);
        var moved = D with { Bounds = E.Bounds };
        store.Save([MonitorProfiles.Save(first, [moved], [MainScreen])]);
        var ui = new MainWindow(store, desktop) { ShowActivated = false };
        ui.Show();
        await Until(() => ui.Heading.Text == ui.Title);
        static MenuItem Entry(ItemsControl parent, string name) =>
            parent.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetName(i) == name);
        MenuItem Command(string name) => Entry(ui.TrayMenu(), name);
        static void Invoke(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        void Click(string name) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == name)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        try
        {
            var icon = ui.StartTray();
            Check(icon.Available, "test launcher registers a Windows notification icon");
            Check(!Command("Undo").IsEnabled, "tray Undo starts disabled");
            Invoke(Command("Hide to tray"));
            Check(!ui.IsVisible, "hide to tray leaves the window available");
            // Use the shell callback's menu path without generating any input.
            var popup = icon.OpenMenu(90, 90) ?? throw new Exception("Tray menu didn't open");
            await Until(() => popup.IsVisible && popup.ActualHeight > 0);
            var menu = Entry(popup, "Apply workspace");
            menu.IsSubmenuOpen = true;
            await Until(() => Entry(menu, "Plan_one").IsVisible);
            Check(!ui.IsVisible && popup.IsOpen && menu.IsSubmenuOpen,
                  "tray menu and literal workspace names render while the main window stays hidden");
            popup.IsOpen = false;
            Invoke(Entry(menu, "Plan_one"));
            await Until(() => ui.Heading.Text == ui.Title && desktop.Moves == 1);
            Check(!ui.IsVisible && desktop.Targets.Single() == moved.Bounds,
                  "tray applies the single-display profile without showing the list");
            Invoke(Command("Undo  ·  Plan_one"));
            await Until(() => ui.Heading.Text == ui.Title && desktop.Moves == 2);
            Check(!ui.IsVisible && desktop.Targets.Last() == D.Bounds && !Command("Undo").IsEnabled,
                  "tray undo shares exact identity and prior positions");
            desktop.Monitors = [MainScreen, Left];
            Invoke(Entry(Command("Apply workspace"), "Plan_one"));
            await Until(() => ui.Heading.Text == ui.Title && desktop.Moves == 3);
            Check(desktop.Targets.Last() == D.Bounds, "tray reads current displays before each Apply");

            Invoke(Command("Capture new workspace"));
            await Until(() => ui.Rows.IsEnabled && ui.Heading.Text == "New workspace");
            Check(ui.IsVisible && All<CheckBox>(ui.Rows).Single().IsChecked == true &&
                  !Command("Apply workspace").IsEnabled && !Command("Capture new workspace").IsEnabled,
                  "tray capture goes directly to review and protects work in progress");
            All<TextBox>(ui).Single().Text = "Captured";
            void Arrange(bool accept)
            {
                _ = ui.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    var editor = ui.OwnedWindows.OfType<VisualEditor>().Single();
                    editor.Monitor.SelectedIndex = 1;
                    editor.State.SelectedIndex = 2;
                    if (accept) editor.Done.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    else editor.Close();
                }));
                Click("Visual layout");
            }
            Arrange(false);
            Check(!All<CheckBox>(ui.Rows).Any(c => AutomationProperties.GetName(c).Contains("Minimized")),
                  "cancel visual changes keeps the original selection");
            Arrange(true);
            Check(store.Load().Length == 1 && desktop.Moves == 3 && desktop.Launches == 0,
                  "accepting a visual draft does not move windows or write the file");
            Click("Save");
            var saved = store.Load().First();
            Check(!ui.IsVisible && saved.Name == "Captured" && saved.Windows.Single().Minimized &&
                  saved.Windows.Single().Screen == Left && desktop.Moves == 3,
                  "save persists the visual draft and returns tray capture to the background");
            Invoke(Command("Open JAM WorkSpaces"));
            desktop.Monitors = [MainScreen];
            Click("Quick Update Captured");
            await Until(() => ui.Rows.IsEnabled);
            var updated = store.Load().First();
            Check(MonitorProfiles.Select(updated, desktop.Monitors).Windows.Single() == D &&
                  MonitorProfiles.Select(updated, [Left, MainScreen]).Windows.Single().Minimized,
                  "Quick Update creates a profile without overwriting the visual arrangement");
            Click("Edit Captured");
            await Until(() => ui.Rows.IsEnabled);
            desktop.Monitors = [MainScreen, Left];
            Click("Save");
            Check(ui.Notice.Text.Contains("changed") && ui.Heading.Text == "Edit workspace",
                  "display changes during editing block a save to the wrong profile");
            Click("Cancel");
            Invoke(Command("Exit"));
            Check(!icon.Available && !ui.IsVisible, "tray Exit disposes the notification icon");
        }
        finally { if (ui.IsLoaded) ui.Close(); }
    }
}
