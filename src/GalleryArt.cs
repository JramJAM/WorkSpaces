// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#if WINDOWS
using System.Windows;
#endif

namespace Jam;

// Normalized artwork shared by the two native renderers. Nothing is loaded
// from a wallpaper, application, personal file or network resource.
internal sealed record GalleryArt(string Start, string Middle, string End, GalleryLayer[] Layers)
{
    internal static GalleryArt For(int index) => styles[index % styles.Length];

    static GalleryLayer Wave(string ink, double opacity, double height, double amplitude, double phase)
    {
        var points = Enumerable.Range(0, 81).Select(i =>
        {
            double x = i / 80d;
            return new Point(x, height + amplitude * Math.Sin(x * 6 + phase) - x * .22);
        });
        return new(ink, opacity, [.. points, new(1, 1), new(0, 1)]);
    }

    static GalleryLayer Ridge(string ink, double opacity, params double[] heights) =>
        new(ink, opacity, [.. heights.Select((y, i) => new Point((double)i / (heights.Length - 1), y)),
            new(1, 1), new(0, 1)]);

    static readonly GalleryArt[] styles =
    [
        new("#4436B4", "#9991FF", "#F1BAFF", [
            Wave("#DDC1FF", .45, .42, .31, 4.9),
            Wave("#6551D9", .72, .65, .27, .12),
            Wave("#37239F", .55, .91, .21, 3.65)]),
        new("#075E79", "#41BBB0", "#D1F4D3", [
            Ridge("#075D66", .55, .52, .2, .54, .26, .43, .36, .59, .23, .55),
            Ridge("#39B5A9", .9, .75, .49, .68, .64, .38),
            Wave("#07596C", .56, .87, .16, 4.1)]),
        new("#A63F53", "#FF986E", "#FFE8A4", [
            Wave("#FFDC9D", .58, .53, .26, .8),
            Wave("#DC5D53", .82, .69, .2, 2.6),
            Wave("#95314A", .7, .88, .32, 5.15)]),
        new("#354F9E", "#72A2F0", "#C6EAFF", [
            Ridge("#3754A3", .48, .12, .76, .36, .54, .09),
            Ridge("#36529B", .74, .53, .75, .55, .78, .46),
            Wave("#89C9FF", .6, .89, .13, 4.5)])
    ];
}

internal sealed record GalleryLayer(string Color, double Opacity, Point[] Points);
