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
    [DllImport(LIB)] static extern uint gtk_get_current_event_state(out uint state);
    [DllImport("libgdk-3.so.0")] static extern bool gdk_event_get_button(nint ev, out uint button);
    const string Gio = "libgio-2.0.so.0";
    [DllImport(Gio)] static extern nint g_settings_schema_source_get_default();
    [DllImport(Gio)] static extern nint g_settings_schema_source_lookup(nint source, string id, bool recursive);
    [DllImport(Gio)] static extern bool g_settings_schema_has_key(nint schema, string key);
    [DllImport(Gio)] static extern void g_settings_schema_unref(nint schema);
    [DllImport(Gio)] static extern nint g_settings_new(string id);
    [DllImport(Gio)] static extern nint g_settings_get_string(nint settings, string key);

    readonly nint settings = gtk_settings_get_default();
    readonly nint provider = gtk_css_provider_new();
    readonly nint desktop = DesktopSettings();
    readonly nint window;
    internal readonly PaletteLibrary Library;
    const string preferDark = "gtk-application-prefer-dark-theme";
    nint toggle, fade;
    [DllImport(LIB)] static extern uint gtk_widget_add_tick_callback(nint widget, Event callback, nint data, nint destroy);
    [DllImport(LIB)] static extern void gtk_widget_remove_tick_callback(nint widget, uint id);
    [DllImport("libgdk-3.so.0")] static extern long gdk_frame_clock_get_frame_time(nint clock);
    readonly Event tick;
    uint tickId;
    long fadeStart;
    bool updating;
    internal bool Contrast { get; private set; }
    internal bool Dark { get; private set; }
    internal bool IsFading => fade != 0;
    internal event Action? Changed;

    static nint DesktopSettings()
    {
        const string id = "org.gnome.desktop.interface";
        var source = g_settings_schema_source_get_default();
        var schema = source == 0 ? 0 : g_settings_schema_source_lookup(source, id, true);
        if (schema == 0) return 0;
        try { return g_settings_schema_has_key(schema, "color-scheme") ? g_settings_new(id) : 0; }
        finally { g_settings_schema_unref(schema); }
    }

    internal AppearanceController(PaletteLibrary store, nint window, Action<string> tell)
    {
        Library = store;
        tick = Tick;
        this.window = window;
        void Update()
        {
            Apply();
            if (store.Warning is string warning) tell(warning);
        }
        store.AppearanceChanging += BeginFade;
        store.Changed += Update;
        var theme = Connect(settings, "notify::gtk-theme-name", new Notification((_, _, _) => Apply()));
        var animation = Connect(settings, "notify::gtk-enable-animations", new Notification((_, _, _) =>
        {
            if (!Animations) EndFade();
        }));
        if (desktop != 0) Connect(desktop, "changed::color-scheme", new Notification((_, _, _) => Apply()));
        On(window, "unmap", EndFade);
        On(window, "destroy", () =>
        {
            EndFade();
            store.AppearanceChanging -= BeginFade;
            store.Changed -= Update;
            g_signal_handler_disconnect(settings, theme);
            g_signal_handler_disconnect(settings, animation);
            if (desktop != 0) g_object_unref(desktop);
            gtk_style_context_remove_provider_for_screen(gdk_screen_get_default(), provider);
            g_object_unref(provider);
        });
        Apply();
    }

    internal nint ToggleButton()
    {
        toggle = Button("", () => Switch(gtk_get_current_event_state(out uint modifiers) != 0 && (modifiers & 1) != 0));
        Connect(toggle, "button-press-event", new Event((_, ev, _) =>
        {
            if (!gdk_event_get_button(ev, out var button) || button != 3) return 0;
            Switch(true);
            return 1;
        }));
        On(toggle, "destroy", () => toggle = 0);
        UpdateButton();
        return toggle;
    }

    internal void Switch(bool reset) => Library.ToggleAppearance(Dark, reset);

    void UpdateButton()
    {
        if (toggle == 0) return;
        string source = Contrast ? "system high contrast" : Library.Selected?.Name ??
            (Library.Mode == AppAppearance.System ? "System Default" : "app preference");
        string state = $"{(Dark ? "Dark" : "Light")} mode ({source})";
        ButtonSymbol(toggle, Dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic", Dark ? "Dark" : "Light");
        Name(toggle, $"App appearance, {state}");
        Tip(toggle, $"{state}. {Library.ToggleHelp(Dark)}" + (Contrast ? " High contrast takes priority." : ""));
    }

    internal bool Animations
    {
        get { GetFlag(settings, "gtk-enable-animations", out var enabled, 0); return enabled != 0; }
    }

    void BeginFade()
    {
        if (Contrast || !Animations || !gtk_widget_get_mapped(window)) return;
        // GTK transitions retarget from the displayed color. Keep the provider
        // until the most recent change has had a full 200 ms to finish.
        fadeStart = 0;
        if (fade == 0)
        {
            fade = gtk_css_provider_new();
            gtk_css_provider_load_from_data(fade, $$"""
                window, window headerbar, window button, window entry, window viewport, window .workspace,
                window .home-bar, window .card, window .palette-item, window .palette-check, window scrollbar,
                window scrollbar trough, window scrollbar slider, window .modal-shade, window separator {
                    transition-property: color, background-color, background-image, border-color, box-shadow;
                    transition-duration: {{AppearanceTransition.DurationMs}}ms;
                    transition-timing-function: ease-out;
                }
                """, -1, 0);
            gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), fade, 601);
            tickId = gtk_widget_add_tick_callback(window, tick, 0, 0);
        }
    }

    int Tick(nint widget, nint clock, nint data)
    {
        long now = gdk_frame_clock_get_frame_time(clock);
        if (fadeStart == 0) fadeStart = now;
        if (now - fadeStart < AppearanceTransition.DurationMs * 1000L) return 1;
        tickId = 0;
        EndFade();
        return 0;
    }

    void EndFade()
    {
        if (fade == 0) return;
        if (tickId != 0) gtk_widget_remove_tick_callback(window, tickId);
        tickId = 0;
        gtk_style_context_remove_provider_for_screen(gdk_screen_get_default(), fade);
        g_object_unref(fade);
        fade = 0;
    }

    static string TakeString(nint text)
    {
        string result = Marshal.PtrToStringUTF8(text) ?? "";
        g_free(text);
        return result;
    }

    void Apply()
    {
        if (updating) return;
        updating = true;
        gtk_style_context_remove_provider_for_screen(gdk_screen_get_default(), provider);
        g_object_get(settings, "gtk-theme-name", out var value, 0);
        var name = TakeString(value);
        var theme = Environment.GetEnvironmentVariable("GTK_THEME") ?? name;
        Contrast = theme.Replace("-", "").Contains("HighContrast", StringComparison.OrdinalIgnoreCase);
        if (Contrast || !Animations) EndFade();
        var scheme = desktop == 0 ? "" : TakeString(g_settings_get_string(desktop, "color-scheme"));
        var custom = Contrast ? null : Library.Selected;
        bool? requested = Contrast ? null : custom?.Dark ?? Library.Mode switch
        {
            AppAppearance.Light => false,
            AppAppearance.Dark => true,
            _ => scheme switch
            {
                "prefer-dark" => true,
                "prefer-light" => false,
                _ when theme.Contains("dark", StringComparison.OrdinalIgnoreCase) => true,
                _ => null
            }
        };
        if (requested == null) gtk_settings_reset_property(settings, preferDark);
        else g_object_set(settings, preferDark, requested.Value ? 1 : 0, 0);
        bool nativeDark = gtk_style_context_lookup_color(gtk_widget_get_style_context(window), "theme_bg_color", out var bg)
            ? bg.R * .21 + bg.G * .72 + bg.B * .07 < .5 : theme.Contains("dark", StringComparison.OrdinalIgnoreCase);
        Dark = requested ?? nativeDark;
        string css = "";
        if (custom == null && Dark != nativeDark)
        {
            // GTK themes may only supply a single variant.
            var variant = Dark ? "-dark" : "";
            css = $"@import url(\"resource:///org/gtk/libgtk/theme/Adwaita/gtk-contained{variant}.css\");\n";
        }
        css += Layout + HomeStyles + VisualEditor.EditorStyles + PaletteLayout;
        if (custom != null) css += Palette(custom);
        else if (Contrast) css += ".dim-label { opacity: 1; } .card { border-color: currentColor; }";
        else css += NativeSurfaces;
        gtk_css_provider_load_from_data(provider, css, -1, 0);
        gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), provider, 600);
        UpdateButton();
        updating = false;
        Changed?.Invoke();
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
        .workbench-bar { padding: 3px 12px; border-bottom: 1px solid alpha(currentColor,.16); }
        .workbench-bar .section { margin-right: 8px; }
        menubar.workbench-menu { background: transparent; color: inherit; box-shadow: none; }
        menubar.workbench-menu > menuitem { padding: 5px 9px; }
        .page.home { padding: 0; font-size: 93%; }
        .home viewport, .home flowbox { background-color: transparent; }
        .home .home-bar { padding: 9px 12px; border-bottom: 1px solid alpha(currentColor,.14);
            background-color: alpha(currentColor,.035); }
        .home .home-heading { padding: 7px 12px; }
        .home .home-heading .heading { font-size: 117%; }
        .home .navigator .home-heading, .home .workspace-header { padding: 9px 12px;
            border-bottom: 1px solid alpha(currentColor,.15); }
        .home .navigator .workspace-row { min-height: 66px; padding: 0 12px; }
        .home .navigator .workspace-row.picked drawingarea { color: @theme_selected_bg_color; }
        .home .navigator .setup { min-height: 40px; padding: 0 12px; border-top: 1px solid alpha(currentColor,.15); }
        .home .workspace-header .heading { font-size: 138%; }
        .home .workspace-header .focus-mode { font-size: 99%; }
        .home .workspace-header button.apply { padding: 2px 16px; }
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
        .home .workspace, .home .workspace-list {
            border: 1px solid alpha(currentColor,.16); border-radius: 6px; }
        .home .workspace { background-color: alpha(currentColor,.045); }
        .home .details-panel .landscape drawingarea { font-size: 99%; }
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
        .home .meta, .home .summary, .home .table-heading {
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
        .home .summary { min-height: 36px; padding: 0 13px; }
        .home .arrangement { padding: 5px 12px; border-bottom: 1px solid alpha(currentColor,.14); }
        .home .placement-row { padding: 3px 9px; min-height: 30px; border-radius: 0;
            border-bottom: 1px solid alpha(currentColor,.12); }
        .home .placement-row .digits { font-family: monospace; font-size: 90%; }
        .home .application-name { font-size: 96%; }
        .home button.preset { padding: 2px 3px; }
        .home .compact .placement-row { min-height: 26px; padding: 2px 9px; }
        .home .compact .summary { min-height: 29px; }
        .home .compact .workspace-header { padding: 5px 9px; }
        """;

    const string PaletteLayout = """
        .palette-dialog .palette-title { font-size: 156%; font-weight: bold; }
        .palette-dialog button { padding: 7px 15px; min-height: 20px; border-radius: 6px; }
        .palette-dialog button.palette-variant { padding: 4px 8px; }
        .palette-dialog viewport { background: transparent; }
        .palette-dialog button.palette-card, .palette-dialog .palette-item {
            padding: 10px; border: 1px solid alpha(currentColor, .24); border-radius: 12px;
            color: inherit; background: transparent; box-shadow: none; text-shadow: none;
        }
        .palette-dialog button.palette-card:hover { background: alpha(currentColor,.06); border-color: currentColor; }
        .palette-dialog button.palette-card:checked { border-color: currentColor; box-shadow: inset 0 0 0 1.5px currentColor; }
        .palette-dialog button.palette-card:focus { outline: 2px dashed currentColor; outline-offset: -6px; }
        .palette-dialog .palette-item { background: alpha(currentColor,.04); padding: 8px 11px; }
        .palette-dialog .palette-name { font-size: 108%; font-weight: bold; }
        .palette-dialog .palette-badge { border: 1px solid alpha(currentColor,.3); border-radius: 5px; padding: 1px 5px; font-size: 87%; }
        .palette-dialog .palette-check { border: 1px solid currentColor; border-radius: 50%; font-weight: bold; min-width: 20px; min-height: 20px; }
        .palette-dialog button:checked .palette-check { background: @theme_selected_bg_color; color: @theme_selected_fg_color; }
        """;

    static string Palette(AppPalette palette)
    {
        string C(string role) => palette.Color(role);
        string Ink(string fg, string bg, double minimum = 4.5) =>
            ThemeFields.Contrast(C(fg), C(bg)) >= minimum ? C(fg) :
            ThemeFields.Contrast("#000000", C(bg)) >= 4.5 ? "#000000" : "#FFFFFF";
        string Pair(string bg, string fg) => $"background: {C(bg)}; color: {Ink(fg, bg)};";
        string outline = Ink("selectedBorder", "surface", 3);
        return $$"""
            @define-color theme_bg_color {{C("appBackground")}};
            @define-color theme_fg_color {{Ink("primaryText", "appBackground")}};
            @define-color theme_selected_bg_color {{C("selectedBackground")}};
            @define-color theme_selected_fg_color {{Ink("selectedForeground", "selectedBackground")}};
            window, window.background, window headerbar, window viewport {
                {{Pair("appBackground", "primaryText")}} text-shadow: none; }
            .home .home-bar, .editor-header { {{Pair("navigationBackground", "navigationText")}} }
            window .home .workspace, window .home .details-panel, window .card {
                {{Pair("surface", "primaryText")}} border-color: {{C("decorativeBorder")}}; }
            window .home .workspace.picked { border-color: {{outline}}; box-shadow: inset 0 0 0 1px {{outline}}; }
            window .home .workspace-row.picked, window .editor-window.chosen { {{Pair("alternateSurface", "primaryText")}} }
            window .home .picked .workspace-name, window .home .focus-mode, window .home button.active-view,
            window .home .preset drawingarea { color: inherit; }
            window .home .workspace:hover { border-color: {{outline}}; }
            window separator { background: {{C("decorativeBorder")}}; }
            menu, popover, window.messagedialog, window.dialog {
                {{Pair("elevatedSurface", "primaryText")}} border-color: {{C("decorativeBorder")}}; }
            window .modal-shade { background: {{C("modalScrim")}};
                opacity: {{palette.ScrimOpacity.ToString("F8", System.Globalization.CultureInfo.InvariantCulture)}}; }
            window button {
                {{Pair("secondaryAction", "onSecondaryAction")}}
                border-color: {{C("controlBorder")}}; text-shadow: none; box-shadow: none; -gtk-icon-shadow: none; }
            window button:hover { {{Pair("alternateSurface", "primaryText")}} border-color: {{outline}}; }
            window button.suggested-action { {{Pair("primaryAction", "onPrimaryAction")}} }
            window button.suggested-action:hover { {{Pair("primaryHover", "onPrimaryHover")}} }
            window button:active, window button.suggested-action:active { {{Pair("primaryPressed", "onPrimaryPressed")}} }
            window button:checked, window row:selected, window selection, menuitem:hover {
                {{Pair("selectedBackground", "selectedForeground")}} border-color: {{C("selectedBorder")}}; }
            window button:disabled { {{Pair("surface", "disabledText")}} }
            window button:focus, window entry:focus, window checkbutton:focus {
                outline: 2px solid {{Ink("focusIndicator", "appBackground", 3)}}; outline-offset: -2px; }
            .home .home-bar button:focus, .editor-header button:focus {
                outline-color: {{Ink("navigationFocus", "navigationBackground", 3)}}; }
            window entry, window textview, window textview text {
                {{Pair("inputBackground", "inputText")}} border-color: {{C("inputBorder")}};
                caret-color: {{Ink("inputText", "inputBackground")}}; }
            window entry placeholder { color: {{Ink("placeholder", "inputBackground")}}; }
            window link { color: {{Ink("linkText", "appBackground")}}; }
            window link:hover { color: {{Ink("linkHover", "appBackground")}}; }
            window scrollbar, window scrollbar trough { background: {{C("surface")}}; }
            window scrollbar slider { background: {{Ink("graphicAccent", "surface", 3)}}; }
            window.palette-dialog button.palette-card, window.palette-dialog .palette-item {
                {{Pair("surface", "primaryText")}} border-color: {{C("decorativeBorder")}}; }
            window.palette-dialog button.palette-card:hover { border-color: {{outline}}; }
            window.palette-dialog button.palette-card:checked {
                {{Pair("surface", "primaryText")}} border-color: {{outline}}; box-shadow: inset 0 0 0 1.5px {{outline}}; }
            window.palette-dialog button.palette-card:checked .palette-check {
                background: {{Ink("primaryText", "surface")}}; color: {{C("surface")}}; }
            """;
    }
}
