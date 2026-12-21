// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed class AppearanceController
{
    [DllImport(LIB)] static extern nint gtk_settings_get_default();
    [DllImport(Gtk.Object)] static extern void g_object_get(nint obj, string key, out nint value, nint end);
    [DllImport(Gtk.Object, EntryPoint = "g_object_get")] static extern void GetFlag(nint obj, string key, out int value, nint end);
    [DllImport(Gtk.Object)] static extern void g_object_set(nint obj, string key, int value, nint end);
    [DllImport(LIB)] static extern void gtk_settings_reset_property(nint settings, string key);
    [DllImport(LIB)] static extern nint gtk_css_provider_new();
    [DllImport(LIB)] static extern bool gtk_css_provider_load_from_data(nint css, string data, nint size, nint error);
    [DllImport(LIB)] static extern void gtk_style_context_add_provider_for_screen(nint screen, nint provider, uint priority);
    [DllImport(LIB)] static extern void gtk_button_set_label(nint button, string label);
    [DllImport(LIB)] static extern uint gtk_get_current_event_state(out uint state);

    readonly nint settings = gtk_settings_get_default();
    readonly nint provider = gtk_css_provider_new();
    readonly AppearanceStore store;
    readonly Action<string> tell;
    const string preferDark = "gtk-application-prefer-dark-theme";
    nint toggle;
    bool systemDark, contrast, updating;
    internal Appearance Choice { get; private set; }

    internal AppearanceController(AppearanceStore store, nint window, Action<string> tell)
    {
        this.store = store;
        this.tell = tell;
        Choice = store.Load();
        gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), provider, 600);
        Connect(settings, "notify::gtk-theme-name", new Notification((_, _, _) => Apply()));
        On(window, "destroy", () => g_object_unref(provider));
        Apply();
    }

    internal nint ToggleButton()
    {
        toggle = Button("", () =>
        {
            bool reset = gtk_get_current_event_state(out uint modifiers) != 0 && (modifiers & 1) != 0;
            Choose(reset ? new() : Choice.Toggle(systemDark, contrast));
        });
        On(toggle, "destroy", () => toggle = 0);
        UpdateButton();
        return toggle;
    }

    void UpdateButton()
    {
        if (toggle == 0) return;
        var text = contrast ? "System contrast" : Choice.IsDark(systemDark, contrast) ? "Light mode" : "Dark mode";
        gtk_button_set_label(toggle, text);
        Tip(toggle, contrast ? "Desktop contrast takes priority" : "Switch appearance. Shift-click for System Default.");
        Enable(toggle, !contrast);
    }

    internal void Choose(Appearance next)
    {
        store.Save(next, Choice.Theme);
        Choice = next;
        Apply();
        tell(store.Warning ?? "");
    }

    void Apply()
    {
        if (updating) return;
        updating = true;
        g_object_get(settings, "gtk-theme-name", out var value, 0);
        var theme = Marshal.PtrToStringUTF8(value) ?? "";
        g_free(value);
        theme = Environment.GetEnvironmentVariable("GTK_THEME") ?? theme;
        contrast = theme.Replace("-", "").Contains("HighContrast", StringComparison.OrdinalIgnoreCase);
        gtk_settings_reset_property(settings, preferDark);
        GetFlag(settings, preferDark, out var dark, 0);
        systemDark = theme.Contains("dark", StringComparison.OrdinalIgnoreCase) || dark != 0;
        var custom = contrast ? null : Choice.Theme;
        if (!contrast && (Choice.Dark != null || custom != null))
            g_object_set(settings, preferDark, Choice.IsDark(systemDark, false) ? 1 : 0, 0);
        string css = """
            .title { font-size: 175%; font-weight: bold; }
            .heading { font-size: 115%; font-weight: bold; }
            .card { border: 1px solid alpha(currentColor, 0.22); border-radius: 10px; padding: 14px; }
            .card { background-color: alpha(currentColor, 0.025); }
            """;
        if (custom != null) css += Palette(custom);
        else if (!contrast && systemDark && Choice.Dark == false)
        {
            // A named dark-only desktop theme may have no light variant.
            // Use the toolkit's light Adwaita colors for this application.
            css += "\n@import url(\"resource:///org/gtk/libgtk/theme/Adwaita/gtk-contained.css\");";
        }
        gtk_css_provider_load_from_data(provider, css, -1, 0);
        UpdateButton();
        updating = false;
    }

    static string Palette(ColorTheme theme)
    {
        var r = theme.Roles;
        return $$"""
            @define-color theme_bg_color {{r["appBackground"]}};
            @define-color theme_selected_bg_color {{r["selectedBackground"]}};
            @define-color theme_selected_fg_color {{r["selectedForeground"]}};
            window, viewport, menu, popover { background-color: @theme_bg_color; color: {{r["primaryText"]}}; }
            .card { background-color: {{r["surface"]}}; border-color: {{r["decorativeBorder"]}}; }
            .dim-label { color: {{r["secondaryText"]}}; opacity: 1; }
            button { background-image: none; background-color: {{r["secondaryAction"]}};
                color: {{r["onSecondaryAction"]}}; border-color: {{r["controlBorder"]}}; text-shadow: none; }
            button.suggested-action { background-color: {{r["primaryAction"]}}; color: {{r["onPrimaryAction"]}}; }
            button:hover { background-color: {{r["primaryHover"]}}; color: {{r["onPrimaryHover"]}}; }
            button:active { background-color: {{r["primaryPressed"]}}; color: {{r["onPrimaryPressed"]}}; }
            button:disabled { opacity: 0.55; }
            entry { background-color: {{r["inputBackground"]}}; color: {{r["inputText"]}};
                border-color: {{r["inputBorder"]}}; }
            selection, menuitem:hover { background-color: @theme_selected_bg_color; color: @theme_selected_fg_color; }
            *:focus { outline-color: {{r["focusIndicator"]}}; outline-width: 2px; outline-style: solid; }
            """;
    }
}
