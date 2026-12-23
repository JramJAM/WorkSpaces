// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#if WINDOWS
using System.Windows;
#endif

namespace Jam;

// Reconstruct the saved desktop, including disconnected displays. Only screens
// with saved windows have recorded work areas. Never sample desktop pixels.
internal sealed record WorkspacePreview(Rect[] Frames, Rect[] Tiles, Live[] Windows, string Description)
{
    // There is no saved z-order. Paint small windows last. Windows occupying
    // exactly the same space share an outline, with a row of app identities.
    internal IEnumerable<(Rect Tile, Live[] Items)> Stacks => Enumerable.Range(0, Tiles.Length)
        .GroupBy(i => Tiles[i]).OrderByDescending(g => g.Key.Width * g.Key.Height)
        .ThenByDescending(g => g.First()).Select(g => (InsetTile(g.Key), g.Select(i => Windows[i]).ToArray()));

    internal static IEnumerable<(Live Item, Rect Slot)> Identities(Rect tile, Live[] items)
    {
        int count = Math.Clamp((int)(tile.Width / 23), 1, items.Length);
        double width = tile.Width / count;
        for (int i = 0; i < count; i++)
            yield return (items[i], new(tile.X + i * width, tile.Y, width, tile.Height));
    }

    internal static WorkspacePreview Create(Live[] windows, double width = 460, double height = 168)
    {
        if (windows.Length == 0) return new([], [], [], "Empty workspace");
        var screens = windows.Select(w => w.Screen).DistinctBy(d => d.Id).ToArray();
        var areas = screens.Select(d => d.Work).ToArray();
        int left = areas.Min(a => a.X), top = areas.Min(a => a.Y);
        int spanX = areas.Max(a => a.X + a.W) - left, spanY = areas.Max(a => a.Y + a.H) - top;
        double scale = Math.Max(0, Math.Min(width * .91 / spanX, height * .82 / spanY));
        double x = (width - spanX * scale) / 2, y = (height - spanY * scale) / 2;
        var frames = areas.Select(a =>
        {
            double fit = Math.Max(scale * .8, scale - 8d / Math.Min(a.W, a.H));
            return new Rect(x + (a.X - left) * scale + a.W * (scale - fit) / 2,
                y + (a.Y - top) * scale + a.H * (scale - fit) / 2, a.W * fit, a.H * fit);
        }).ToArray();
        var tiles = windows.Select(w =>
        {
            int index = Array.FindIndex(screens, d => d.Id == w.Screen.Id);
            return VisualEditorGeometry.Preview(w, screens[index], frames[index]);
        }).ToArray();
        string summary = string.Join(" • ", windows.Select(w => $"{w.Name}, {w.LocationSummary}"));
        return new(frames, tiles, windows, summary);
    }

    internal static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        static string First(string word) => System.Globalization.StringInfo.GetNextTextElement(word).ToUpperInvariant();
        return words.Length == 1 ? First(words[0]) : First(words[0]) + First(words[^1]);
    }

    static readonly string[] tints = ["#8548A5", "#116F82", "#B23C59", "#2658BA", "#5546BF", "#A24920", "#10705D", "#A13867"];
    internal static string Tint(string name)
    {
        uint color = 0;
        foreach (char c in name) color = unchecked(color * 31 + c);
        return tints[color % tints.Length];
    }

    internal string DisplayCount(int current)
    {
        static string Count(int n) => n == 1 ? "1 display" : $"{n} displays";
        return current == Frames.Length ? Count(current) : $"{Count(Frames.Length)} saved · Uses {Count(current)} now";
    }

    internal static Rect InsetTile(Rect tile) => new(tile.X + .75, tile.Y + .75,
        Math.Max(1, tile.Width - 1.5), Math.Max(1, tile.Height - 1.5));
}
