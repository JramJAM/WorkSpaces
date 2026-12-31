// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

// The most recently saved arrangement remains in Layout.Windows, so older
// files still load and earlier builds can read the most recent arrangement.
internal record MonitorProfile(string[]? Monitors, Live[] Windows);

internal static class MonitorProfiles
{
    internal static IEnumerable<MonitorProfile> All(Layout layout)
    {
        yield return new(layout.Monitors, layout.Windows);
        foreach (var other in layout.Profiles ?? []) yield return other;
    }

    static string[] Ids(Display[] displays) => displays.Select(d => d.Id).Order(StringComparer.Ordinal).ToArray();

    internal static bool Identifiable(Display[] displays) =>
        displays.Length > 0 && displays.DistinctBy(d => d.Id).Count() == displays.Length;

    internal static bool SameSetup(Display[] first, Display[] second) =>
        first.Length > 0 && Ids(first).SequenceEqual(Ids(second));

    internal static bool Valid(Layout layout)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in All(layout))
        {
            var ids = profile.Monitors;
            if (ids != null && (ids.Length == 0 || ids.Any(id => string.IsNullOrWhiteSpace(id) ||
                id.Length > 512 || id.Any(char.IsControl)) || ids.Distinct().Count() != ids.Length ||
                !ids.SequenceEqual(ids.Order(StringComparer.Ordinal)))) return false;
            if (!seen.Add(ids == null ? "" : string.Join('\u001f', ids))) return false;
        }
        return true;
    }

    internal static bool Exact(MonitorProfile profile, Display[] displays) =>
        profile.Monitors != null && profile.Monitors.SequenceEqual(Ids(displays));

    internal static MonitorProfile Select(Layout layout, Display[] displays)
    {
        if (displays.Length == 0) return new(layout.Monitors, layout.Windows);
        var ids = Ids(displays);
        // Prefer an exact connected set, then the most shared displays and
        // fewest missing ones. In a tie keep the most recently saved profile.
        // Old files only identify displays that held a workspace window.
        (bool Exact, int Shared, int MissingPenalty) Score(MonitorProfile profile)
        {
            bool exact = profile.Monitors?.SequenceEqual(ids) == true;
            var known = profile.Monitors ?? profile.Windows.Select(w => w.Screen.Id).Distinct().ToArray();
            int shared = known.Intersect(ids).Count();
            return (exact, shared, shared - known.Length);
        }
        return All(layout).MaxBy(Score)!;
    }

    // The home display count describes effective placement. Keep unmatched entries
    // in storage exactly as captured so reconnecting a display remains safe.
    internal static Live[] Preview(MonitorProfile profile, Display[] displays)
    {
        if (!Identifiable(displays)) return profile.Windows;
        var primary = displays.FirstOrDefault(d => d.Primary) ?? displays[0];
        return profile.Windows.Select(w => w with
        {
            Screen = displays.FirstOrDefault(d => d.Id == w.Screen.Id) ?? primary,
            Bounds = w.Map(displays).Target
        }).ToArray();
    }

    internal static Layout Save(Layout layout, Live[] windows, Display[] displays)
    {
        var ids = Ids(displays);
        if (ids.Length == 0 || ids.Distinct().Count() != ids.Length)
            throw new InvalidOperationException("Cannot identify the connected displays.");
        var others = All(layout).Where(p => p.Monitors == null || !p.Monitors.SequenceEqual(ids)).ToArray();
        return layout with { Windows = windows, Monitors = ids, Profiles = others };
    }

    internal static Layout Create(string name, Live[] windows, bool focus, Display[] displays) =>
        new(name, windows, focus, Ids(displays));
}
