// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using Jam;
using System.Runtime.InteropServices;
using static Jam.Gtk;

static partial class Program
{
    [DllImport(LIB)] static extern nint gtk_settings_get_default();
    [DllImport(Gtk.Object)] static extern void g_object_set(nint settings, string key, string value, nint end);
    [DllImport(Gtk.Object)] static extern void g_object_set(nint settings, string key, int value, nint end);
    [DllImport(LIB)] static extern void gtk_settings_reset_property(nint settings, string key);
    [DllImport(LIB)] static extern void gtk_style_context_get_color(nint context, int flags, out Rgba color);
    [StructLayout(LayoutKind.Sequential)] struct Rgba { internal double R, G, B, A; }

    static string Foreground(nint widget)
    {
        gtk_style_context_get_color(gtk_widget_get_style_context(widget), 0, out var c);
        return $"#{(int)Math.Round(255 * c.R):X2}{(int)Math.Round(255 * c.G):X2}{(int)Math.Round(255 * c.B):X2}";
    }

    static async Task TestPalettePicker(MainWindow ui, string folder)
    {
        var appearance = ui.Appearance;
        var library = appearance.Library;
        int countBefore = library.Themes.Count;
        var settings = gtk_settings_get_default();
        const string animations = "gtk-enable-animations", desktop = "gtk-theme-name";
        // GtkSettings overrides affect this test process only.
        try
        {
            g_object_set(settings, desktop, "Adwaita", 0);
            g_object_set(settings, animations, 1, 0);
            library.Switch(AppAppearance.System);
            gtk_button_clicked(ui.PaletteControl);
            var picker = ui.Picker!;
            var cards = picker.Cards;
            bool AllInMode(bool dark) => cards.Skip(1).All(c => c.Preview!.Current.Dark == dark);
            await Render(ui, "palette-defaults", picker.Window);
            Check(gtk_window_get_modal(picker.Window) && gtk_window_get_transient_for(picker.Window) == ui.Window &&
                cards.Count == library.CreatePreviews(appearance.Dark).Count + 1 && cards.Skip(1).All(c => c.Variant != 0) && Active(cards[0].Button) &&
                gtk_widget_is_focus(cards[0].Button) && AllInMode(appearance.Dark), "GTK paired defaults and modal ownership");
            if (Environment.GetEnvironmentVariable("GTK_THEME") == null)
            {
                g_object_set(settings, desktop, "Adwaita-dark", 0);
                Check(AllInMode(true), "GTK System Default follows dark desktop");
                g_object_set(settings, desktop, "Adwaita", 0);
                Check(AllInMode(false), "GTK System Default follows light desktop");
            }
            var sky = cards.Single(c => c.Preview?.Current.Name == "Sky");
            Focus(sky.Variant);
            Check(!picker.Key(0xff0d), "GTK separate preview keyboard target");
            gtk_button_clicked(sky.Variant);
            Check(sky.Preview!.Current.Dark != appearance.Dark && Active(cards[0].Button) &&
                gtk_widget_is_focus(sky.Variant) && library.Selected == null && !appearance.IsFading &&
                new PaletteLibrary(folder).Selected == null, "GTK manual preview leaves focus and appearance unchanged");
            await Render(ui, "workspace-preview", picker.Window);
            if (!sky.Preview.Current.Dark) gtk_button_clicked(sky.Variant);
            Focus(sky.Button);
            Check(picker.Key(0x20) && library.Selected is { Name: "Sky", Dark: true } && Active(sky.Button) &&
                appearance.IsFading == !appearance.Contrast && AllInMode(appearance.Dark), "GTK Space applies the preview and starts a fade");
            await Render(ui, "themes", picker.Window);
            Check(!appearance.IsFading && (appearance.Contrast || (Foreground(ui.Window) == "#E0EBF5" &&
                Foreground(picker.Window) == "#E0EBF5")), "GTK fade finishes on both windows");
            gtk_button_clicked(sky.Variant);
            Check(!Active(sky.Button) && !appearance.IsFading && library.Selected!.Dark &&
                Marshal.PtrToStringUTF8(gtk_label_get_text(picker.Status))!.Contains("Sky (Dark)"), "GTK active check follows displayed variant only");
            Check(picker.Key(0xff1b) && ui.Picker == null && gtk_widget_is_focus(ui.PaletteControl), "GTK Escape restores toolbar focus");
            await Render(ui, "palette-home");
            WriteCollection(library.PalettePath, SampleTheme("outside", "External"));
            ui.Themes();
            Check(ui.Picker!.Cards.Any(c => c.Preview?.Current.Id == "outside") && library.Selected?.Name == "Sky",
                "GTK picker rereads personal themes without disturbing the applied default");
            gtk_button_clicked(ui.ThemesDone);
            File.Delete(library.PalettePath);
            ui.Themes();
            Check(library.Themes.Count == countBefore, "GTK picker detects missing personal themes");
            picker = ui.Picker!;
            cards = picker.Cards;
            sky = cards.Single(c => c.Preview?.Current.Name == "Sky");
            Check(gtk_widget_is_focus(sky.Button) && Active(sky.Button) && AllInMode(true), "GTK reopening follows saved mode");
            foreach (var (width, count) in new[] { (720, 2), (416, 1), (1040, 3) })
            {
                gtk_window_resize(picker.Window, width, 540);
                await Render(ui, $"palette-{count}", picker.Window);
                Check(picker.Columns == count && gtk_widget_is_focus(sky.Button), "GTK responsive reflow preserves focus");
            }
            Check(picker.Key(0xff57) && Active(cards[^1].Button) && picker.Key(0xff50) && Active(cards[0].Button) &&
                picker.Key(0xff54) && Active(cards[1].Button) && picker.Key(0xff53) && Active(cards[2].Button) &&
                picker.Key(0xff0d), "GTK keyboard Home, End, arrows and Enter");
            library.Select(library.Themes.Single(t => t.Name == "Sky" && t.Dark).Id);
            g_object_set(settings, animations, 0, 0);
            appearance.Switch(false);
            Check(!appearance.IsFading && library.Selected is { Name: "Sky", Dark: false }, "GTK reduced motion still switches the pair");
            g_object_set(settings, animations, 1, 0);
            if (Environment.GetEnvironmentVariable("GTK_THEME") == null)
            {
                g_object_set(settings, desktop, "HighContrast", 0);
                appearance.Switch(false);
                Check(appearance.Contrast && !appearance.IsFading && !gtk_widget_get_mapped(sky.Sample) &&
                    Foreground(ui.Window) != "#E0EBF5", "GTK high contrast suppresses palette and fade");
                g_object_set(settings, desktop, "Adwaita", 0);
                Check(gtk_widget_get_mapped(sky.Sample) && library.Selected!.Dark, "GTK leaving high contrast restores selection");
            }
            else if (!library.Selected!.Dark) appearance.Switch(false);
            gtk_button_clicked(picker.Manage);
            var manager = picker.Manager!;
            Check(gtk_window_get_transient_for(manager.Window) == picker.Window && gtk_window_get_modal(manager.Window) &&
                manager.RemoveButtons.Count == countBefore && gtk_widget_get_sensitive(manager.ExportAll), "GTK manager exposes all variants");
            await Render(ui, "palette-manager", manager.Window);
            var path = Path.Combine(folder, "sample.json");
            var sample = ReadThemes(PaletteLibrary.DefaultPath)[0]!.DeepClone().AsObject();
            sample["name"] = "Test garden";
            sample["id"] = "test-garden";
            sample.Remove("pairedThemeId");
            File.WriteAllText(path, sample.ToJsonString());
            await manager.Import(path);
            await manager.Import(path);
            Check(library.Themes.Count == countBefore + 1 && cards.Single(c => c.Preview?.Current.Id == "test-garden").Variant == 0 &&
                Marshal.PtrToStringUTF8(gtk_label_get_text(manager.Status))!.StartsWith("Skipped 1") &&
                !appearance.IsFading && new PaletteLibrary(folder).Themes.Count == countBefore + 1, "GTK unpaired import, duplicate suppression and reopen");
            library.Select("test-garden");
            int selected = library.Themes.ToList().IndexOf(library.Selected!);
            foreach (var response in new[] { -6, -3 })
            {
                new GtkContext().Post(_ => gtk_button_clicked(gtk_dialog_get_widget_for_response(manager.Confirmation, response)), null);
                gtk_button_clicked(manager.RemoveButtons[selected]);
                Check(response == -6 ? library.Selected != null : library.Selected == null &&
                    library.Mode == AppAppearance.System && new PaletteLibrary(folder).Selected == null,
                    "GTK cancel or confirm active removal");
            }
            gtk_widget_destroy(manager.Window);
            Check(picker.Manager == null && gtk_widget_is_focus(picker.Manage), "GTK manager restores picker focus");
            gtk_button_clicked(ui.ThemesDone);
            library.Switch(AppAppearance.Light);
            await Render(ui, "light");
            library.Switch(AppAppearance.Dark);
            await Render(ui, "dark");
            appearance.Switch(true);
            Check(library.Mode == AppAppearance.System && (appearance.Contrast || appearance.IsFading),
                "GTK System Default reset uses fade");
        }
        finally
        {
            gtk_settings_reset_property(settings, desktop);
            gtk_settings_reset_property(settings, animations);
        }
    }
}
