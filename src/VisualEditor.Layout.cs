// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#if WINDOWS
using System.Windows;
#endif
using Geometry = Jam.VisualEditorGeometry;

namespace Jam;

internal partial class VisualEditor
{
    internal sealed record Preset(string Label, Func<Box, Box[]> Split)
    {
        // Use the actual layout on a miniature display, leaving a gap between panes.
        static readonly Box area = new(0, 0, 48, 28);
        public Box Display => area;
        public Rect[] Panes { get; } = Split(area)
            .Select(b => new Rect(b.X + 1, b.Y + 1, b.W - 2, b.H - 2)).ToArray();
        public override string ToString() => Label;
    }

    // Split at shared boundaries so odd-sized work areas never lose a pixel.
    internal static readonly Preset[] Presets =
    [
        new("2 · Side by side", a => Columns(a, a.W / 2)),
        new("2 · Stacked", Rows),
        new("3 · Large left, two right", a =>
        {
            var columns = Columns(a, a.W * 2 / 3);
            return [columns[0], .. Rows(columns[1])];
        }),
        new("4 · Grid", a => Rows(a).SelectMany(row => Columns(row, row.W / 2)).ToArray())
    ];

    static Box[] Columns(Box a, int cut) =>
        [a with { W = cut }, a with { X = a.X + cut, W = a.W - cut }];
    static Box[] Rows(Box a) =>
        [a with { H = a.H / 2 }, a with { Y = a.Y + a.H / 2, H = a.H - a.H / 2 }];

    sealed record Gesture(Point Start, Live Item, bool Resize, Rect[] Frames);
    Gesture? gesture;

    internal void BeginDrag(Point start, bool resize)
    {
        if (Current == null) return;
        gesture = new(start, Current.Item, resize, BoardFrames);
        ShowGuides(null, null);
    }

    internal void DragToPoint(Point point, bool control)
    {
        if (gesture is not { } drag) return;
        var others = choices.Where(c => c.Included && c != Current).Select(c => c.Item);
        var result = Geometry.DragWithGuides(drag.Item, displays, drag.Frames, drag.Start, point, drag.Resize,
            others, SnapEnabled && !control);
        Change(result.Item);
        ShowGuides(result.Vertical, result.Horizontal);
    }

    internal bool CancelGesture()
    {
        if (gesture is not { } drag) return false;
        Change(drag.Item);
        EndDrag();
        return true;
    }

    internal int InitialPreset()
    {
        if (Current == null) return 0;
        var screen = Geometry.Screen(Current.Item, displays);
        var group = choices.Where(c => c.Included && Geometry.Screen(c.Item, displays) == screen).ToArray();
        if (group.Length >= 4) return 3;
        if (group.Length == 3) return 2;
        return group.Length == 2 && group.All(c => Geometry.Visible(c.Item, screen).W > screen.Work.W * .75)
            ? 1 : 0;
    }

    // Compute all edits before changing any choice. The active window gets the first slot,
    // then checked windows on that display in sidebar order. Leave other displays alone.
    (string Hint, (int Index, Live Item)[] Edits) Plan(int preset)
    {
        if (Current == null || preset < 0) return ("Select a window to arrange.", []);
        var screen = Geometry.Screen(Current.Item, displays);
        var slots = Presets[preset].Split(screen.Work);
        if (slots.Any(b => b.W < 48 || b.H < 32)) return ("This display is too small for this layout.", []);
        var order = Enumerable.Range(0, choices.Count).Where(i => i != index && choices[i].Included &&
            Geometry.Screen(choices[i].Item, displays) == screen).Prepend(index).Take(slots.Length).ToArray();
        if (order.Length != slots.Length)
            return ($"Check {slots.Length} windows on {screen.Label} to use this layout.", []);
        var edits = order.Select((i, slot) => (i, choices[i].Item with
        {
            Screen = screen, Bounds = slots[slot], Maximized = false, NormalPlacement = null
        })).ToArray();
        return ($"{screen.Label} · Window order  {string.Join(" → ", order.Select(i => i + 1))}", edits);
    }

    internal void Arrange(int preset)
    {
        if (gesture != null) return;
        var (_, edits) = Plan(preset);
        foreach (var (i, item) in edits)
        {
            if (choices[i].Item == item) continue;
            choices[i].Item = item;
            RefreshWindow(i);
        }
        ShowPlacement();
    }
}
