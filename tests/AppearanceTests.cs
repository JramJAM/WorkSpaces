using System.IO;
using System.Windows;
using System.Windows.Controls;
using Jam;

static partial class Program
{
    static ColorTheme[] SampleThemes()
    {
        object Sample(string appearance, string paper, string ink) => new
        {
            id = appearance, name = "Test " + appearance, description = "Test preview", appearance,
            swatches = new { paper, ink, accent = "#397BC0" },
            roles = new
            {
                appBackground = "paper", surface = "paper", decorativeBorder = "ink", primaryText = "ink",
                secondaryText = "ink", controlBorder = "ink", focusIndicator = "accent", primaryAction = "accent",
                onPrimaryAction = "paper", primaryHover = "ink", onPrimaryHover = "paper", primaryPressed = "ink",
                onPrimaryPressed = "paper", secondaryAction = "paper", onSecondaryAction = "ink",
                selectedBackground = "ink", selectedForeground = "paper", inputBorder = "ink",
                inputBackground = "paper", inputText = "ink", graphicAccent = "accent",
                navigationBackground = "paper", navigationText = "ink"
            }
        };
        var collection = new { themes = new[] { Sample("light", "#FFFFFF", "#111111"), Sample("dark", "#111111", "#FFFFFF") } };
        using var stream = new MemoryStream(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(collection));
        var themes = ColorTheme.Parse(stream);
        Check(themes.Length == 2, "replacement collection loads");
        return themes;
    }

    static void Preferences(string directory)
    {
        var bundled = ColorTheme.All;
        bool embedded = typeof(ColorTheme).Assembly.GetManifestResourceNames().Contains("modern-color-schemes.json");
        Check(embedded == (bundled.Length > 0) &&
              bundled.Select(t => t.Id).Distinct().Count() == bundled.Length &&
              bundled.All(t => t.Brushes().Count > 0 && t.Roles.ContainsKey("navigationBackground") &&
                  t.Roles.ContainsKey("navigationText")), "optional bundled collection has usable, unique themes");
        var themes = SampleThemes();
        var settings = new AppearanceStore(directory, themes);
        var file = Path.Combine(directory, "appearance.txt");
        var system = new Appearance();
        Check(settings.Load() == system && !Directory.Exists(directory), "system default without writes");
        foreach (bool dark in new[] { false, true })
        {
            var manual = system.Toggle(dark, false);
            settings.Save(manual);
            Check(manual.Dark == !dark && new AppearanceStore(directory).Load() == manual &&
                  manual.Toggle(dark, false) == system, "manual switch persists and returns to system");
        }

        Check(themes.All(t => t.Roles.Values.All(t.Swatches.Contains) && t.Brushes().Count > 0),
              "replacement themes supply the application brushes");
        foreach (var theme in themes)
        {
            var choice = new Appearance(Theme: theme);
            settings.Save(choice);
            if (new AppearanceStore(directory, themes).Load() != choice ||
                choice.Toggle(theme.Dark, false) != new Appearance(!theme.Dark) ||
                choice.Toggle(!theme.Dark, false) != system || choice.Toggle(true, true) != system)
                throw new Exception("Theme round trip or reset failed for " + theme.Name);
        }
        Check(true, "every custom theme reopens, exits to standard colors and respects contrast");

        File.WriteAllText(file, "theme:missing");
        Check(settings.Load() == system && settings.Warning != null && File.ReadAllText(file) == "theme:missing",
              "unknown preference preserved with warning");
        settings.Save(system);
        Check(File.ReadAllText(Directory.GetFiles(directory, "*.damaged").Single()) == "theme:missing" &&
              settings.Load() == system && settings.Warning == null, "repair preserves damaged preference");
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            settings.Save(new(true));
            Check(settings.Warning != null, "failed appearance write reported");
        }
        Check(settings.Load() == system && Directory.GetFiles(directory, "*.tmp").Length == 0,
              "failed write keeps prior setting and removes temporary file");
    }

    static void Reopen(Store store, Desktop desktop)
    {
        var theme = store.Appearance.Themes.First(t => t.Dark);
        store.Appearance.Save(new(Theme: theme));
        var ui = new MainWindow(store, desktop) { ShowActivated = false };
        ui.Show();
        ui.UpdateLayout();
        Check(ui.MoonIcon.IsVisible && ui.Background == theme.Roles["appBackground"] &&
              All<Button>(ui).Any(b => b.Background == theme.Roles["primaryAction"]),
              "reopened window uses saved background, buttons and moon");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.UpdateLayout();
        Check(ui.SunIcon.IsVisible && store.Appearance.Load().Theme == null, "toggle leaves custom theme");
        ui.Close();
    }
}
