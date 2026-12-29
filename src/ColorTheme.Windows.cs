// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Jam;

// Override the dynamic brushes consumed by WPF's Fluent templates. Retaining
// the templates keeps their native focus, input, scrolling and popup behavior.
internal sealed class PaletteResources : ResourceDictionary
{
    internal AppPalette Theme { get; }
    internal SolidColorBrush Navigation { get; }
    internal SolidColorBrush NavigationText { get; }
    internal SolidColorBrush NavigationFocus { get; }

    internal PaletteResources(AppPalette theme)
    {
        Theme = theme;
        SolidColorBrush Fill(string role) => Brush(theme.Color(role));

        // An author can intentionally export even a single-color theme. Keep
        // text and the keyboard route back to System Default legible without
        // changing the original swatches, the card sample or the live preview.
        SolidColorBrush Ink(string role, string background, double minimum = 4.5)
        {
            var fill = theme.Color(background);
            var text = theme.Color(role);
            double Ratio(string hex) => ThemeFields.Contrast(hex, fill);
            if (Ratio(text) < minimum)
            {
                text = ThemeFile.Swatches.Select(theme.Swatch).MaxBy(Ratio)!;
                if (Ratio(text) < minimum) text = Ratio("#000000") > Ratio("#FFFFFF") ? "#000000" : "#FFFFFF";
            }
            return Brush(text);
        }

        void Set(Brush value, params string[] keys)
        {
            foreach (string key in keys) this[key] = value;
        }

        // Some control templates change only the background on hover.
        // Keep the inherited text readable across those states too.
        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        string Surface(string preferred, string fallback, params SolidColorBrush[] labels) =>
            labels.All(b => ThemeFields.Contrast(Hex(b.Color), theme.Color(preferred)) >= 4.5)
                ? preferred : fallback;

        void Selection(string surround, string foreground, params string[] backgrounds)
        {
            bool invisible = ThemeFields.Contrast(theme.Color("selectedBackground"), theme.Color(surround)) < 1.2;
            Set(invisible ? Ink("selectedBorder", surround) : Fill("selectedBackground"), backgrounds);
            Set(invisible ? Fill(surround) : Ink("selectedForeground", "selectedBackground"), foreground);
        }

        Navigation = Fill("navigationBackground");
        NavigationText = Ink("navigationText", "navigationBackground");
        NavigationFocus = Ink("navigationFocus", "navigationBackground", 3);
        var text = Ink("primaryText", "appBackground");
        var secondary = Ink("secondaryText", "appBackground");
        var input = Ink("inputText", "inputBackground");
        Set(Fill("appBackground"), "ApplicationBackgroundBrush", "WindowBackground", "FocusStrokeColorInnerBrush",
            "SolidBackgroundFillColorBaseBrush", "SolidBackgroundFillColorSecondaryBrush", "ScrollBarTrackFill");
        Set(text, "WindowForeground", "TextFillColorPrimaryBrush", "LabelForeground",
            "ListBoxItemForeground", "RadioButtonForeground", "CheckBoxForegroundUnchecked", "CheckBoxForegroundChecked");
        Set(secondary, "TextFillColorSecondaryBrush", "TextFillColorTertiaryBrush",
            "ScrollBarThumbFill", "ScrollBarButtonArrowForeground");
        Set(Ink("linkText", "appBackground"), "AccentTextFillColorPrimaryBrush", "HyperlinkForeground");
        Set(Ink("linkHover", "appBackground"), "AccentTextFillColorSecondaryBrush", "HyperlinkForegroundPointerOver");
        Set(Ink("errorForeground", "appBackground"), "SystemFillColorCriticalBrush");
        var card = Surface("surface", "appBackground", text, secondary);
        Set(Fill(card), "CardBackgroundFillColorDefaultBrush", "ListBoxBackground", "ControlFillColorDefaultBrush");
        Set(Fill(Surface("alternateSurface", card, text, secondary)), "CardBackgroundFillColorSecondaryBrush",
            "SubtleFillColorSecondaryBrush", "SubtleFillColorTertiaryBrush", "ControlFillColorSecondaryBrush",
            "ScrollBarTrackFillPointerOver", "SliderTrackFill");
        Set(Fill(Surface("alternateSurface", "navigationBackground", NavigationText)), "ListBoxItemUnselectedBackgroundPointerOverThemeBrush");
        Set(Fill("elevatedSurface"), "ContextMenuBackground", "ToolTipBackgroundBrush");
        Set(Ink("primaryText", "elevatedSurface"), "ContextMenuForeground", "ToolTipForegroundBrush");
        Set(Fill("decorativeBorder"), "DividerStrokeColorDefaultBrush", "CardStrokeColorDefaultBrush",
            "ContextMenuBorderBrush", "ToolTipBorderBrush", "ComboBoxDropDownBorderBrush");
        Set(Ink("controlBorder", card, 1.1), "ControlStrokeColorDefaultBrush", "ControlStrongStrokeColorDefaultBrush");
        Set(Ink("controlBorder", "appBackground", 1.1), "ControlElevationBorderBrush", "ButtonBorderBrush", "AccentButtonBorderBrush");
        Set(Fill("controlBorder"), "SliderOuterThumbBackground");
        Set(Fill("selectedBorder"), "AccentControlElevationBorderBrush", "ComboBoxItemPillFillBrush");
        Set(Ink("focusIndicator", "appBackground", 3), "FocusStrokeColorOuterBrush", "KeyboardFocusBorderColorBrush",
            "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "AccentButtonBorderBrushPointerOver",
            "AccentButtonBorderBrushPressed", "ToggleButtonBorderBrushPressed", "ToggleButtonBorderBrushCheckedPressed");
        Set(Ink("graphicAccent", "controlBorder", 3), "SliderThumbBackground", "SliderThumbBackgroundPointerOver");

        Set(Fill("primaryAction"), "AccentFillColorDefaultBrush", "AccentButtonBackground",
            "ProgressBarForeground", "ProgressBarIndeterminateBackground");
        Set(Fill("decorativeBorder"), "ProgressBarBackground");
        Set(Ink("onPrimaryAction", "primaryAction"), "CheckBoxCheckGlyphForeground");
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            Set(Fill("primaryAction"), "CheckBoxCheckBackgroundFillChecked" + state, "CheckBoxCheckBackgroundStrokeChecked" + state);
            Set(Fill("inputBackground"), "CheckBoxCheckBackgroundFillUnchecked" + state);
            Set(Ink("inputBorder", "inputBackground", 1.1), "CheckBoxCheckBackgroundStrokeUnchecked" + state);
        }
        Set(Ink("onPrimaryAction", "primaryAction"), "TextOnAccentFillColorPrimaryBrush", "AccentButtonForeground");
        Set(Fill("primaryHover"), "AccentButtonBackgroundPointerOver");
        Set(Ink("onPrimaryHover", "primaryHover"), "AccentButtonForegroundPointerOver");
        Set(Fill("alternateSurface"), "ButtonBackgroundPointerOver");
        Set(Ink("primaryText", "alternateSurface"), "ButtonForegroundPointerOver");
        Set(Fill("primaryPressed"), "AccentButtonBackgroundPressed", "ButtonBackgroundPressed",
            "ToggleButtonBackgroundPressed", "ToggleButtonBackgroundCheckedPressed");
        Set(Ink("onPrimaryPressed", "primaryPressed"), "AccentButtonForegroundPressed", "ButtonForegroundPressed",
            "ToggleButtonForegroundPressed", "ToggleButtonForegroundCheckedPressed");
        Set(Fill("secondaryAction"), "ButtonBackground", "ToggleButtonBackground", "ToggleButtonBackgroundPointerOver");
        Set(Ink("onSecondaryAction", "secondaryAction"), "ButtonForeground", "ToggleButtonForeground");
        Selection("navigationBackground", "ListBoxItemSelectedForegroundThemeBrush",
            "ListBoxItemSelectedBackgroundThemeBrush", "ListBoxItemSelectedBackgroundPointerOverThemeBrush");
        Selection("secondaryAction", "ToggleButtonForegroundChecked",
            "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver");
        Set(Fill("selectedBackground"), "TextControlSelectionHighlightColor");

        Set(Fill(Surface("elevatedSurface", "inputBackground", input)), "ComboBoxDropDownBackground");
        Set(Fill(Surface("alternateSurface", "inputBackground", input)), "ComboBoxItemBackgroundSelected");
        Set(Fill("inputBackground"), "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
            "ComboBoxBackground", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed");
        Set(input, "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
            "ComboBoxForeground", "ComboBoxForegroundPointerOver", "ComboBoxForegroundPressed", "ComboBoxForegroundFocused",
            "ComboBoxDropDownForeground", "ComboBoxItemForegroundSelected",
            "ComboBoxForegroundFocusedPressed", "ComboBoxDropDownGlyphForeground", "ComboBoxDropDownGlyphForegroundFocused",
            "ComboBoxDropDownGlyphForegroundFocusedPressed");
        Set(Ink("placeholder", "inputBackground"), "TextControlPlaceholderForeground");
        Set(Ink("inputBorder", "appBackground", 1.1), "TextControlElevationBorderBrush", "ComboBoxBorderBrush");
        Set(Ink("focusIndicator", "inputBackground", 3), "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
            "ComboBoxBorderBrushPointerOver", "ComboBoxBorderBrushPressed", "ComboBoxBorderBrushFocused");
        foreach (var control in new[] { "Button", "ToggleButton", "AccentButton", "TextControl", "ComboBox" })
        {
            Set(Fill("surface"), control + "BackgroundDisabled");
            Set(Ink("disabledText", "surface", 3), control + "ForegroundDisabled");
            Set(Fill("decorativeBorder"), control + "BorderBrushDisabled");
        }
        foreach (var severity in new[] { "success", "warning", "error", "information" })
        {
            var background = severity + "Background";
            Set(Fill(background), background);
            Set(Ink(severity + "Foreground", background), severity + "Foreground");
        }
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    static PaletteResources()
    {
        // Windows created after the selection (including owned dialogs)
        // have no native handle until they are shown.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) =>
            {
                if (!SystemParameters.HighContrast &&
                    Application.Current.Resources.MergedDictionaries.OfType<PaletteResources>().LastOrDefault() is { } colors)
                    ApplyCaption((Window)sender, colors);
            }));
    }

    internal static void ApplyCaption(Window window, PaletteResources? colors)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0) return;
        // Windows 11 DWM takes a COLORREF. -1 restores the Windows default.
        void Set(int attribute, SolidColorBrush? brush)
        {
            int value = brush?.Color is Color c ? c.R | c.G << 8 | c.B << 16 : -1;
            DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
        }
        Set(34, colors?["DividerStrokeColorDefaultBrush"] as SolidColorBrush);
        Set(35, colors?.Navigation);
        Set(36, colors?.NavigationText);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint handle, int attribute, ref int value, int size);
}
