// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Jam;

internal static class ThemeFields
{
    internal const string DefaultOpacity = "0.48";
    internal static string Mode(JsonNode theme) => theme["appearance"]!.ToString() == "dark" ? "Dark" : "Light";

    internal static bool IsHex(string? hex) => hex is { Length: 7 } && hex[0] == '#' &&
        !hex.AsSpan(1).ContainsAnyExcept("0123456789abcdefABCDEF");

    internal static double Contrast(string hexA, string hexB)
    {
        static double Linear(double channel)
        {
            double value = channel / 255;
            return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
        static double Luminance(string hex)
        {
            int rgb = int.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return .2126 * Linear(rgb >> 16) + .7152 * Linear((rgb >> 8) & 255) + .0722 * Linear(rgb & 255);
        }
        var a = Luminance(hexA);
        var b = Luminance(hexB);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }
}
