// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Jam;

internal sealed record ColorTheme(string Id, string Name, string Description, bool Dark,
    SolidColorBrush[] Swatches, Dictionary<string, SolidColorBrush> Roles)
{
    internal const int MaxBytes = 16 * 1024 * 1024;
    internal const int MaxThemes = 256;
    internal JsonElement Source { get; private init; }

    // Only these names may become resource keys in the WPF preview.
    static readonly string[] RequiredRoles =
    [
        "appBackground", "surface", "decorativeBorder", "primaryText", "secondaryText",
        "controlBorder", "focusIndicator", "primaryAction", "onPrimaryAction", "primaryHover",
        "onPrimaryHover", "primaryPressed", "onPrimaryPressed", "secondaryAction",
        "onSecondaryAction", "selectedBackground", "selectedForeground", "inputBorder",
        "inputBackground", "inputText", "graphicAccent", "navigationBackground", "navigationText"
    ];

    internal static ColorTheme[] Parse(Stream stream)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        int count;
        while ((count = stream.Read(chunk)) > 0)
        {
            if (buffer.Length + count > MaxBytes)
                throw new InvalidDataException("Choose a theme file no larger than 16 MiB.");
            buffer.Write(chunk, 0, count);
        }

        try
        {
            var json = buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
            if (json.Span.StartsWith("\uFEFF"u8)) json = json[3..];
            // Validate even unused metadata before retaining it for future saves.
            var reader = new Utf8JsonReader(json.Span);
            while (reader.Read())
                if (reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName)
                    _ = reader.GetString();
            using var data = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = data.RootElement;
            if (!root.TryGetProperty("themes", out var items)) return [ReadTheme(root)];
            CheckVersion(root);
            if (items.GetArrayLength() > MaxThemes)
                throw new InvalidDataException($"A collection can contain up to {MaxThemes} themes.");
            var themes = items.EnumerateArray().Select(ReadTheme).ToArray();
            if (themes.DistinctBy(t => t.Id, StringComparer.OrdinalIgnoreCase).Count() != themes.Length)
                throw new InvalidDataException("Each theme needs a unique ID.");
            return themes;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or
                                   ArgumentException or FormatException)
        {
            throw new InvalidDataException("Choose a valid JSON theme or theme collection.", ex);
        }
    }

    static void CheckVersion(JsonElement value)
    {
        if (value.TryGetProperty("schemaVersion", out var version) && version.GetInt32() != 2)
            throw new InvalidDataException("Choose a theme or collection with schema version 2.");
    }

    static ColorTheme ReadTheme(JsonElement item)
    {
        CheckVersion(item);
        string? Read(string key) => item.GetProperty(key).GetString();
        var id = Read("id");
        var name = Read("name");
        var description = Read("description");
        var appearance = Read("appearance");
        if (string.IsNullOrWhiteSpace(id) || id.Trim() != id || id.Any(char.IsControl) ||
            Encoding.UTF8.GetByteCount("theme:" + id) > 160)
            throw new InvalidDataException("The theme ID cannot be saved as an appearance preference.");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 250 || description is null or { Length: > 4096 } ||
            appearance is not ("light" or "dark"))
            throw new InvalidDataException("Check the theme name, description and light or dark appearance.");

        var colors = new Dictionary<string, SolidColorBrush>();
        foreach (var pair in item.GetProperty("swatches").EnumerateObject())
        {
            var hex = pair.Value.GetString();
            if (colors.Count >= 32 || string.IsNullOrWhiteSpace(pair.Name) ||
                hex is not { Length: 7 } || hex[0] != '#' || hex.AsSpan(1).ContainsAnyExcept("0123456789abcdefABCDEF"))
                throw new InvalidDataException("Use up to 32 named swatches with #RRGGBB colors.");
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            colors.Add(pair.Name, brush);
        }

        var mappings = item.GetProperty("roles");
        var roles = new Dictionary<string, SolidColorBrush>();
        foreach (var key in RequiredRoles)
        {
            if (!mappings.TryGetProperty(key, out var value) || value.GetString() is not string swatch ||
                !colors.TryGetValue(swatch, out var brush))
                throw new InvalidDataException($"Assign a valid swatch to {key}.");
            roles.Add(key, brush);
        }
        return new ColorTheme(id, name, description, appearance == "dark", colors.Values.ToArray(), roles)
            { Source = item.Clone() };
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
