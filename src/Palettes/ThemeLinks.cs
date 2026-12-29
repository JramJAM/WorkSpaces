// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace Jam;

internal static class ThemeLinks
{
    internal static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // Share the collection order and pairing rules between exports and the picker.
    // A one-way, absent or same-mode partner never hides an entry.
    internal static IEnumerable<(int First, int? Partner)> Groups(JsonArray themes)
    {
        var indices = themes.Index().ToDictionary(entry => entry.Item!["id"]!.ToString(),
            entry => entry.Index, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < themes.Count; i++)
        {
            var theme = themes[i]!;
            if (theme["pairedThemeId"]?.ToString() is string target &&
                indices.TryGetValue(target, out int other) &&
                Same(themes[other]!["pairedThemeId"]?.ToString(), theme["id"]!.ToString()) &&
                ThemeFields.Mode(themes[other]!) != ThemeFields.Mode(theme))
            {
                if (i < other) yield return (i, other);
            }
            else yield return (i, null);
        }
    }
}
