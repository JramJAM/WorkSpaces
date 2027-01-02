// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

// View state belongs to this session. Browsing never rewrites the library or its saved order.
internal sealed class WorkspaceBrowser
{
    internal string Search { get; set; } = "";
    internal int Filter { get; set; } // All, Focus mode, one display, two displays
    internal int Sort { get; set; } // Saved order, A–Z, Z–A
    internal bool List { get; set; } = true;
    internal bool Details { get; set; } = true;
    internal Layout? Selected { get; set; }

    internal Layout[] Visible(Layout[] layouts, Display[] displays)
    {
        string term = Search.Trim();
        bool Contains(string name) => name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
        bool Included(Layout layout)
        {
            if (Filter == 1 && !layout.FocusMode) return false;
            if (Filter < 2 && Contains(layout.Name)) return true;
            var profile = MonitorProfiles.Select(layout, displays);
            if (!Contains(layout.Name) && !profile.Windows.Any(w => Contains(w.Name))) return false;
            return Filter < 2 || MonitorProfiles.Preview(profile, displays)
                .DistinctBy(w => w.Screen.Id).Count() == Filter - 1;
        }
        var matches = layouts.Where(Included);
        var rows = (Sort switch
        {
            1 => matches.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase),
            2 => matches.OrderByDescending(l => l.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => matches
        }).ToArray();
        Selected = rows.FirstOrDefault(l => l.Name.Equals(Selected?.Name, StringComparison.OrdinalIgnoreCase))
                   ?? rows.FirstOrDefault();
        return rows;
    }

    internal Layout? Move(Layout[] rows, int delta)
    {
        if (rows.Length == 0) return Selected = null;
        int current = Array.FindIndex(rows, l => l == Selected);
        int index = (int)Math.Clamp((long)Math.Max(0, current) + delta, 0, rows.Length - 1);
        return Selected = rows[index];
    }

    internal void ToggleDetails()
    {
        Details = !List || !Details;
        List = true;
    }

    // Choose the display with the most entries. The first saved window on it goes first.
    internal static (int Index, int Count) Arrangement(Live[] windows)
    {
        var group = windows.Select((w, index) => (w.Screen.Id, index))
            .GroupBy(w => w.Id).MaxBy(g => g.Count());
        return group == null ? (-1, 0) : (group.First().index, group.Count());
    }
}
