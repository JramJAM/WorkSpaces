// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#if WINDOWS
using System.Windows;
#endif

namespace Jam;

internal static class VisualEditorGeometry
{
    // Match Apply's fallback for an absent display. Merely previewing it leaves the saved entry intact.
    internal static Display Screen(Live item, Display[] displays) =>
        displays.FirstOrDefault(d => d.Id == item.Screen.Id) ??
        displays.FirstOrDefault(d => d.Primary) ?? displays[0];

    static Box Normal(Live item, Display display) =>
        (item with { Maximized = false }).Map([display]).Target;

    internal static Box Visible(Live item, Display display) =>
        item.Maximized ? display.Work : Normal(item, display);

    internal static Live Transfer(Live item, Display display) =>
        item with { Screen = display, Bounds = Normal(item, display), NormalPlacement = null };

    // Fit the desktop once. Matching edges must use the same transform even
    // when monitors have different dimensions, offsets or reserved panels.
    internal static Rect[] Frames(Display[] displays, Size size, double captionHeight = 24)
    {
        if (displays.Length == 0) return [];
        const double margin = 6;
        var areas = displays.Select(d => d.Bounds).ToArray();
        int left = areas.Min(a => a.X), top = areas.Min(a => a.Y);
        int width = areas.Max(a => a.X + a.W) - left, height = areas.Max(a => a.Y + a.H) - top;
        double w = Math.Max(1, size.Width - 2 * margin);
        double h = Math.Max(1, size.Height - 2 * margin - captionHeight);
        double scale = Math.Min(w / width, h / height);
        double x = margin + (w - width * scale) / 2, y = margin + (h - height * scale) / 2;
        return areas.Select(a => new Rect(x + (a.X - left) * scale, y + (a.Y - top) * scale,
            a.W * scale, a.H * scale)).ToArray();
    }

    // Stacked monitors share horizontal space. Put their captions in reading
    // order below the entire desktop so labels never cover another display.
    internal static Rect[] Captions(Rect[] frames, double width)
    {
        if (frames.Length == 0) return [];
        double top = frames.Max(f => f.Bottom) + 6;
        var order = Enumerable.Range(0, frames.Length).OrderBy(i => frames[i].X).ToArray();
        bool stacked = order.Zip(order.Skip(1)).Any(p => frames[p.First].Right > frames[p.Second].X + .01);
        if (!stacked) return frames.Select(f => new Rect(f.X, top, f.Width, 0)).ToArray();
        var labels = new Rect[frames.Length];
        double slot = width / frames.Length;
        int column = 0;
        foreach (int i in order.OrderBy(i => frames[i].Y))
        {
            labels[i] = new Rect(column++ * slot, top, slot, 0);
        }
        return labels;
    }

    internal static Rect Preview(Live item, Display display, Rect frame)
    {
        var box = Visible(item, display);
        var area = display.Work;
        double sx = frame.Width / area.W, sy = frame.Height / area.H;
        return new(frame.X + (box.X - area.X) * sx, frame.Y + (box.Y - area.Y) * sy,
            box.W * sx, box.H * sy);
    }

    internal static Live Adjust(Live item, Display display, int dx, int dy, bool resize)
    {
        var area = display.Work;
        var box = Visible(item, display);
        int right = area.X + area.W, bottom = area.Y + area.H;
        var next = resize ? box with
        {
            W = Math.Clamp(box.W + dx, Math.Min(48, box.W), right - box.X),
            H = Math.Clamp(box.H + dy, Math.Min(32, box.H), bottom - box.Y)
        } : box with
        {
            X = Math.Clamp(box.X + dx, area.X, right - box.W),
            Y = Math.Clamp(box.Y + dy, area.Y, bottom - box.H)
        };
        if (next == box) return item;
        return item with { Screen = display, Bounds = next, Maximized = false, NormalPlacement = null };
    }

    internal readonly record struct DragResult(Live Item, Rect? Vertical = null, Rect? Horizontal = null);

    // Resolve from the original grab on every motion, so moving away releases the snap
    // immediately. Measure the attraction radius in canvas units, even across displays.
    internal static DragResult DragWithGuides(Live item, Display[] displays, Rect[] frames,
        Point start, Point current, bool resize, IEnumerable<Live> others, bool snap)
    {
        if (start == current) return new(item);
        var raw = Drag(item, displays, frames, start, current, resize);
        if (!snap) return new(raw);
        var screen = Screen(raw, displays);
        var frame = frames[Array.IndexOf(displays, screen)];
        var area = screen.Work;
        var box = Visible(raw, screen);
        var targets = others.Where(w => Screen(w, displays) == screen).Select(w => Visible(w, screen))
            .Append(area).ToArray();
        double sx = frame.Width / area.W, sy = frame.Height / area.H;
        var x = Nearest(box.X, box.W, area.X, area.W, 48, sx, resize, targets.Select(b => (b.X, b.W)));
        var y = Nearest(box.Y, box.H, area.Y, area.H, 32, sy, resize, targets.Select(b => (b.Y, b.H)));
        var aligned = Adjust(raw, screen, x.Offset, y.Offset, resize);
        // A round trip to the original bounds must not rewrite a saved fallback or maximized state.
        if (screen == Screen(item, displays) && Visible(aligned, screen) == Visible(item, screen))
            aligned = item;
        return new(aligned,
            x.Edge is int left ? new Rect(frame.X + (left - area.X) * sx - 1, frame.Y, 2, frame.Height) : null,
            y.Edge is int top ? new Rect(frame.X, frame.Y + (top - area.Y) * sy - 1, frame.Width, 2) : null);
    }

    static (int Offset, int? Edge) Nearest(int start, int length, int origin, int extent, int minimum,
        double scale, bool resize, IEnumerable<(int Start, int Length)> targets)
    {
        int low = resize ? Math.Min(minimum, length) - length : origin - start;
        int high = origin + extent - start - length;
        int offset = 0;
        int? edge = null;
        void Consider(int target, int delta)
        {
            if (delta < low || delta > high || Math.Abs(delta) * scale > 6 ||
                edge != null && Math.Abs(delta) >= Math.Abs(offset)) return;
            offset = delta;
            edge = target;
        }
        foreach (var (position, size) in targets)
        {
            if (!resize)
            {
                Consider(position, position - start);
                Consider(position + size, position + size - start);
            }
            Consider(position, position - start - length);
            Consider(position + size, position + size - start - length);
        }
        return (offset, edge);
    }

    internal static Live Drag(Live item, Display[] displays, Rect[] frames, Point start, Point current, bool resize)
    {
        var source = Screen(item, displays);
        int index = Array.IndexOf(displays, source);
        // A shared edge belongs to the source until the pointer crosses it.
        int hover = frames[index].Contains(current) ? index : Array.FindIndex(frames, frame => frame.Contains(current));
        if (resize || hover == -1 || hover == index)
        {
            var frame = frames[index];
            return Adjust(item, source,
                (int)Math.Round((current.X - start.X) * source.Work.W / frame.Width),
                (int)Math.Round((current.Y - start.Y) * source.Work.H / frame.Height), resize);
        }

        // Keep the same point under the cursor even when destination scale or orientation changes.
        var target = displays[hover];
        var moved = Transfer(item, target);
        var from = Preview(item, source, frames[index]);
        var to = Preview(moved, target, frames[hover]);
        double x = to.X + (start.X - from.X) * to.Width / from.Width;
        double y = to.Y + (start.Y - from.Y) * to.Height / from.Height;
        return Adjust(moved, target,
            (int)Math.Round((current.X - x) * target.Work.W / frames[hover].Width),
            (int)Math.Round((current.Y - y) * target.Work.H / frames[hover].Height), false);
    }
}
