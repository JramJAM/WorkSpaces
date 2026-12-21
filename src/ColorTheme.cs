using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Jam;

internal sealed record ColorTheme(string Id, string Name, string Description, bool Dark,
    SolidColorBrush[] Swatches, Dictionary<string, SolidColorBrush> Roles)
{
    internal static readonly ColorTheme[] All = Load();

    // A build without a collection still offers System Default.
    static ColorTheme[] Load()
    {
        using var stream = typeof(ColorTheme).Assembly.GetManifestResourceStream("modern-color-schemes.json");
        return stream == null ? [] : Parse(stream);
    }

    internal static ColorTheme[] Parse(Stream stream)
    {
        try
        {
            using var data = JsonDocument.Parse(stream);
            return data.RootElement.GetProperty("themes").EnumerateArray().Select(item =>
            {
                string Read(string key) => item.GetProperty(key).GetString()!;
                var colors = item.GetProperty("swatches").EnumerateObject().ToDictionary(pair => pair.Name, pair =>
                {
                    var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Value.GetString()!));
                    brush.Freeze();
                    return brush;
                });
                var roles = item.GetProperty("roles").EnumerateObject()
                    .ToDictionary(pair => pair.Name, pair => colors[pair.Value.GetString()!]);
                return new ColorTheme(Read("id"), Read("name"), Read("description"),
                    Read("appearance") == "dark", colors.Values.ToArray(), roles);
            }).ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or
                                   InvalidOperationException or ArgumentException or FormatException) { return []; }
    }

    // Scope Fluent overrides to this window. Removing the dictionary restores the live Windows resources.
    internal ResourceDictionary Brushes()
    {
        var map = new ResourceDictionary();
        void Set(string role, params string[] keys)
        {
            foreach (var key in keys) map[key] = Roles[role];
        }
        Set("appBackground", "SolidBackgroundFillColorBaseBrush", "ScrollBarTrackFill", "ScrollBarTrackFillPointerOver");
        Set("surface", "CardBackgroundFillColorDefaultBrush", "ToolTipBackground");
        Set("decorativeBorder", "CardStrokeColorDefaultBrush", "ProgressBarBackground");
        Set("primaryText", "TextFillColorPrimaryBrush", "WindowForeground", "CheckBoxForegroundUnchecked",
            "ToolTipForeground", "ScrollBarButtonArrowForeground");
        Set("secondaryText", "TextFillColorSecondaryBrush", "ScrollBarThumbFill");
        Set("controlBorder", "ButtonBorderBrush", "ControlStrongStrokeColorDefaultBrush", "ToolTipBorderBrush");
        Set("focusIndicator", "FocusStrokeColorOuterBrush", "KeyboardFocusBorderColorBrush", "ButtonBorderBrushPointerOver");
        Set("primaryAction", "AccentButtonBackground", "AccentButtonBorderBrush",
            "AccentTextFillColorPrimaryBrush", "ProgressBarForeground", "ProgressBarIndeterminateBackground");
        Set("onPrimaryAction", "TextOnAccentFillColorPrimaryBrush", "AccentButtonForeground", "CheckBoxCheckGlyphForeground");
        Set("primaryHover", "AccentButtonBackgroundPointerOver");
        Set("onPrimaryHover", "AccentButtonForegroundPointerOver", "AccentButtonBorderBrushPointerOver");
        Set("primaryPressed", "AccentButtonBackgroundPressed");
        Set("onPrimaryPressed", "AccentButtonForegroundPressed", "AccentButtonBorderBrushPressed");
        Set("secondaryAction", "ButtonBackground", "ButtonBackgroundPointerOver");
        Set("onSecondaryAction", "ButtonForeground", "ButtonForegroundPointerOver");
        Set("selectedBackground", "ButtonBackgroundPressed", "ButtonBorderBrushPressed", "TextControlSelectionHighlightColor");
        Set("selectedForeground", "ButtonForegroundPressed");
        Set("inputBorder", "TextControlElevationBorderBrush", "TextControlElevationBorderFocusedBrush",
            "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused");
        Set("inputBackground", "TextControlBackground", "TextControlBackgroundFocused", "TextControlBackgroundPointerOver");
        Set("inputText", "TextControlForeground", "TextControlForegroundFocused", "TextControlForegroundPointerOver");
        Set("graphicAccent", "AccentFillColorDefaultBrush");
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            Set("primaryAction", "CheckBoxCheckBackgroundFillChecked" + state, "CheckBoxCheckBackgroundStrokeChecked" + state);
            Set("inputBackground", "CheckBoxCheckBackgroundFillUnchecked" + state);
            Set("inputBorder", "CheckBoxCheckBackgroundStrokeUnchecked" + state);
        }
        return map;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    internal static void StyleWindow(Window window, ColorTheme? theme)
    {
        if (theme != null) window.Background = theme.Roles["appBackground"];
        else window.ClearValue(Window.BackgroundProperty);
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0) return;
        void Set(int attribute, string role)
        {
            // DWM uses COLORREF. -1 restores the system default.
            var color = theme?.Roles[role].Color;
            int value = color is Color c ? c.R | c.G << 8 | c.B << 16 : -1;
            DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
        }
        Set(34, "decorativeBorder");
        Set(35, "navigationBackground");
        Set(36, "navigationText");
    }
}
