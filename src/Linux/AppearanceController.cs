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
    [DllImport(LIB)] static extern void gtk_style_context_remove_provider_for_screen(nint screen, nint provider);
    [DllImport(Gtk.Object)] static extern void g_signal_handler_disconnect(nint instance, ulong id);
    [StructLayout(LayoutKind.Sequential)] struct Rgba { internal double R, G, B, A; }
    [DllImport(LIB)] static extern bool gtk_style_context_lookup_color(nint context, string name, out Rgba value);
    [DllImport(LIB)] static extern void gtk_button_set_label(nint button, string label);
    [DllImport(LIB)] static extern uint gtk_get_current_event_state(out uint state);

    readonly nint settings = gtk_settings_get_default();
    readonly nint provider = gtk_css_provider_new();
    readonly nint window;
    readonly AppearanceStore store;
    readonly Action<string> tell;
    const string preferDark = "gtk-application-prefer-dark-theme";
    nint toggle;
    bool systemDark, contrast, updating, compactToggle;
    internal Appearance Choice { get; private set; }
    internal bool Contrast => contrast;

    internal AppearanceController(AppearanceStore store, nint window, Action<string> tell)
    {
        this.store = store;
        this.window = window;
        this.tell = tell;
        Choice = store.Load();
        var signal = Connect(settings, "notify::gtk-theme-name", new Notification((_, _, _) => Apply()));
        On(window, "destroy", () =>
        {
            g_signal_handler_disconnect(settings, signal);
            gtk_style_context_remove_provider_for_screen(gdk_screen_get_default(), provider);
            g_object_unref(provider);
        });
        Apply();
    }

    internal nint ToggleButton(bool compact = false)
    {
        compactToggle = compact;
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
        bool dark = Choice.IsDark(systemDark, contrast);
        var text = contrast ? "System contrast" : dark ? "Light mode" : "Dark mode";
        if (compactToggle)
            ButtonSymbol(toggle, dark ? "weather-clear-symbolic" : "weather-clear-night-symbolic", text);
        else gtk_button_set_label(toggle, text);
        var hint = compactToggle ? text : "Switch appearance";
        Tip(toggle, contrast ? "Desktop contrast takes priority" : $"{hint}. Shift-click for System Default.");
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
        gtk_style_context_remove_provider_for_screen(gdk_screen_get_default(), provider);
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
        string css = "";
        if (!contrast && custom == null && Choice.Dark is bool requested &&
            gtk_style_context_lookup_color(gtk_widget_get_style_context(window), "theme_bg_color", out var bg) &&
            requested != (bg.R * .21 + bg.G * .72 + bg.B * .07 < .5))
        {
            // A desktop theme may be missing or have just one variant.
            // Respect explicit choices with the toolkit's built-in fallback.
            var variant = requested ? "-dark" : "";
            css = $"@import url(\"resource:///org/gtk/libgtk/theme/Adwaita/gtk-contained{variant}.css\");\n";
        }
        css += Layout;
        if (custom != null) css += Palette(custom);
        else if (contrast) css += ".dim-label { opacity: 1; } .card { border-color: currentColor; }";
        else css += NativeSurfaces;
        css += HomeStyles;
        css += VisualEditor.EditorStyles;
        gtk_css_provider_load_from_data(provider, css, -1, 0);
        gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), provider, 600);
        UpdateButton();
        updating = false;
    }

    const string Layout = """
        .page { padding: 0 22px; }
        .connection, .statusbar { padding: 0 22px; }
        .status { padding-bottom: 8px; }
        .title { font-size: 195%; font-weight: bold; }
        .page-title { padding-top: 17px; }
        .chrome { padding: 11px 0; border-bottom: 1px solid alpha(currentColor, .15); }
        .chrome .title { font-size: 116%; }
        .heading { font-size: 117%; font-weight: bold; }
        .section { font-size: 103%; font-weight: bold; }
        .card { border: 1px solid alpha(currentColor, .19); border-radius: 14px; padding: 14px; }
        .intro { margin: 10px; padding: 26px; }
        .workspaces button, .workspaces entry { border-radius: 8px; }
        .workspaces button.editor-symbol { min-width: 20px; padding-left: 6px; padding-right: 6px; }
        .landscape drawingarea { font-size: 90%; }
        .workspaces button.suggested-action { font-weight: bold; padding-left: 15px; padding-right: 15px; }
        .workspaces button.landscape { background: transparent; box-shadow: none; border: none;
            padding: 0; border-radius: 13px 13px 0 0; }
        .workspaces button.landscape:focus { outline-width: 3px; outline-offset: -6px; outline-style: solid; }
        .workspaces button.landscape:hover { opacity: .89; }
        .workspaces button.landscape:active { opacity: .75; }
        .inspector { padding: 12px; }
        .inspector viewport { background: transparent; }
        .inspector button { padding: 7px; }
        .inspector button.suggested-action { padding: 7px; }
        .inspector .description { font-size: 91%; }
        .mode { padding: 14px; }
        .mode-art { padding: 14px 18px 0; border-radius: 7px;
            background-image: linear-gradient(to bottom right, @theme_selected_bg_color, mix(@theme_selected_bg_color, white, .45)); }
        .mode-art > :first-child { border-top-left-radius: 6px; }
        .mode-art > :last-child { border-top-right-radius: 6px; }
        .light-sample { background-color: #fcfcfe; border-top: 12px solid #d9dce6; }
        .dark-sample { background-color: #32343e; border-top: 12px solid #1e202a; }
        """;

    const string NativeSurfaces = """
        .card { background-color: mix(@theme_bg_color, @theme_base_color, .75);
            box-shadow: 0 2px 3px alpha(black, .06); }
        .dim-label { opacity: .8; }
        .workspaces button:not(.flat):not(.landscape):not(.destructive-action) {
            background-image: none; box-shadow: none; text-shadow: none; }
        .workspaces button.suggested-action { background-color: @theme_selected_bg_color; color: @theme_selected_fg_color; }
        .workspaces button.suggested-action:hover { background-color: shade(@theme_selected_bg_color, .91); }
        .workspaces button.suggested-action:active { background-color: shade(@theme_selected_bg_color, .78); }
        .workspaces button.suggested-action:disabled { opacity: .56; }
        """;

    const string HomeStyles = """
        .page.home { padding: 0; font-size: 93%; }
        .home viewport, .home flowbox { background-color: transparent; }
        .home .home-bar { padding: 9px 12px; border-bottom: 1px solid alpha(currentColor,.14);
            background-color: alpha(currentColor,.035); }
        .home .brand { font-size: 115%; font-weight: bold; }
        .home .home-heading { padding: 7px 12px; }
        .home .home-heading .heading { font-size: 133%; }
        .home .collection { margin: 0 12px 12px; }
        .home .home-footer { padding: 1px 12px; min-height: 30px; font-size: 90%;
            border-top: 1px solid alpha(currentColor,.13); }
        .home button, .home entry { padding: 2px 9px; min-height: 24px; border-radius: 5px; }
        .home button.flat { background: transparent; box-shadow: none; border-color: transparent;
            text-shadow: none; color: inherit; }
        .home button.flat:hover { background-color: alpha(currentColor,.075); }
        .home button.editor-symbol { padding: 2px 5px; min-width: 17px; }
        .home button.active-view { background-color: alpha(currentColor,.07);
            box-shadow: inset 0 -2px @theme_selected_bg_color; }
        .home .gallery flowboxchild { padding: 0; }
        .home .workspace, .home .details-panel, .home .workspace-list {
            border: 1px solid alpha(currentColor,.16); border-radius: 6px; }
        .home .workspace, .home .details-panel { background-color: alpha(currentColor,.045); }
        .home .workspace.picked { border-color: @theme_selected_bg_color;
            box-shadow: inset 0 0 0 1px @theme_selected_bg_color; }
        .home .workspace .caption { padding: 4px 9px 4px 12px; min-height: 50px; }
        .home button.landscape { padding: 0; border: none; border-radius: 4px; }
        .home .landscape drawingarea { font-size: 86%; }
        .home .workspace-name, .home button.apply { font-weight: bold; }
        .home .workspace-name { font-size: 106%; }
        .home .picked .workspace-name, .home .focus-mode, .home button.active-view,
        .home .preset drawingarea { color: mix(@theme_selected_bg_color, @theme_fg_color, .62); }
        .home button.apply { min-width: 52px; padding: 2px 8px; }
        .home .focus-mode { font-size: 88%; font-weight: bold; }
        .home button.select-workspace { padding: 0; border: none; }
        .home button.select-workspace:focus { outline-offset: -1px; }
        .home .meta, .home .summary, .home .details-note, .home .table-heading {
            font-size: 89%; }
        .home .table-heading { background-color: alpha(currentColor,.045); min-height: 30px; }
        .home .table-heading, .home .workspace-row { padding: 0 10px;
            border-bottom: 1px solid alpha(currentColor,.12); }
        .home .workspace-row.picked { background-color: alpha(currentColor,.07);
            box-shadow: inset 3px 0 @theme_selected_bg_color; }
        .home paned > separator.wide { min-width: 11px; min-height: 11px;
            background-color: transparent; border: none;
            background-image: linear-gradient(alpha(currentColor,.65), alpha(currentColor,.65)),
                linear-gradient(alpha(currentColor,.13), alpha(currentColor,.13));
            background-size: 3px 38px, 1px 100%; background-repeat: no-repeat; background-position: center; }
        .home paned.vertical > separator.wide { background-size: 38px 3px, 100% 1px; }
        .home paned > separator.wide:hover { background-color: alpha(@theme_selected_bg_color,.15); }
        .home .details-body { padding: 0 11px; }
        .home .summary { min-height: 33px; border-bottom: 1px solid alpha(currentColor,.14); }
        .home .placement { border: 1px solid alpha(currentColor,.10); border-radius: 4px; }
        .home .placement-row { padding: 5px 9px; min-height: 35px; border-radius: 0;
            border-bottom: 1px solid alpha(currentColor,.12); }
        .home .placement-row .digits { font-family: monospace; font-size: 90%; }
        .home .application-name, .home .arrange-label { font-weight: bold; font-size: 96%; }
        .home .arrange-label { padding: 10px 0 6px; }
        .home .preset { padding: 4px 1px; min-height: 41px; }
        .home .details-note { margin-top: 10px; min-height: 32px;
            border-top: 1px solid alpha(currentColor,.14); }
        .home .compact .placement-row { min-height: 31px; padding: 3px 7px; }
        .home .compact .details-note { margin-top: 6px; min-height: 28px; }
        .home .compact .arrange-label { padding: 6px 0 4px; }
        .home .compact .summary { min-height: 29px; }
        .home .compact .preset { min-height: 36px; }
        .home .compact .details-body { padding: 0 9px; }
        """;

    static string Palette(ColorTheme theme)
    {
        var r = theme.Roles;
        return $$"""
            @define-color theme_bg_color {{r["appBackground"]}};
            @define-color theme_fg_color {{r["primaryText"]}};
            @define-color theme_selected_bg_color {{r["selectedBackground"]}};
            @define-color theme_selected_fg_color {{r["selectedForeground"]}};
            window, viewport, menu, popover { background-color: @theme_bg_color; color: {{r["primaryText"]}}; }
            .card { background-color: {{r["surface"]}}; border-color: {{r["decorativeBorder"]}}; }
            .badge { background-color: @theme_selected_bg_color; color: @theme_selected_fg_color; }
            .workspace:hover { border-color: {{r["focusIndicator"]}}; }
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
