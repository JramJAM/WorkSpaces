// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#if WINDOWS
using System.Windows;
#endif

namespace Jam;

// Reconstruct the saved desktop, including disconnected displays. Only screens
// with saved windows have recorded work areas. Never sample desktop pixels.
internal sealed record WorkspacePreview(Rect[] Frames, Rect[] Tiles, string Description)
{
    internal const int Width = 130, Height = 80;

    internal static WorkspacePreview Create(Live[] windows)
    {
        if (windows.Length == 0) return new([], [], "Empty workspace");
        var screens = windows.Select(w => w.Screen).DistinctBy(d => d.Id).ToArray();
        var areas = screens.Select(d => d.Work).ToArray();
        int left = areas.Min(a => a.X), top = areas.Min(a => a.Y);
        int width = areas.Max(a => a.X + a.W) - left, height = areas.Max(a => a.Y + a.H) - top;
        double scale = Math.Min((double)Width / width, (double)Height / height);
        double x = (Width - width * scale) / 2, y = (Height - height * scale) / 2;
        var frames = areas.Select(a =>
        {
            // Reserve a narrow bezel without collapsing very small displays.
            double inset = Math.Min(3, Math.Min(a.W, a.H) * scale / 4);
            return new Rect(x + (a.X - left) * scale + inset, y + (a.Y - top) * scale + inset,
                a.W * scale - 2 * inset, a.H * scale - 2 * inset);
        }).ToArray();
        var tiles = windows.Select(w =>
        {
            int index = Array.FindIndex(screens, d => d.Id == w.Screen.Id);
            return VisualEditorGeometry.Preview(w, screens[index], frames[index]);
        }).ToArray();
        string summary = "Saved layout — " + string.Join(" • ", windows.Take(6).Select(w => $"{w.Name}, {w.LocationSummary}"));
        if (windows.Length > 6) summary += $" and {windows.Length - 6} more";
        return new(frames, tiles, summary);
    }

    internal string DisplayCount(int current)
    {
        static string Count(int n) => n == 1 ? "1 display" : $"{n} displays";
        return current == Frames.Length ? Count(current) : $"{Count(Frames.Length)} saved · Uses {Count(current)} now";
    }

    internal static Rect InsetTile(Rect tile) => new(tile.X + .75, tile.Y + .75,
        Math.Max(1, tile.Width - 1.5), Math.Max(1, tile.Height - 1.5));
}
