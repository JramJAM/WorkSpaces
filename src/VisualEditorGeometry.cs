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

    // Keep the virtual desktop's arrangement, including displays above or left of the primary.
    internal static Rect[] Frames(Display[] displays, Size size)
    {
        var areas = displays.Select(d => d.Work).ToArray();
        int left = areas.Min(a => a.X), top = areas.Min(a => a.Y);
        int width = areas.Max(a => a.X + a.W) - left, height = areas.Max(a => a.Y + a.H) - top;
        double scale = Math.Min(size.Width / width, size.Height / height);
        double x = (size.Width - width * scale) / 2, y = (size.Height - height * scale) / 2;
        return areas.Select(a =>
        {
            // Leave space around each work area for the bezel and display label.
            double fit = Math.Max(scale * .5, Math.Min(scale - 16d / a.W, scale - 44d / a.H));
            return new Rect(x + (a.X - left) * scale + a.W * (scale - fit) / 2,
                y + (a.Y - top) * scale + a.H * (scale - fit) / 2 - Math.Min(14, a.H * (scale - fit) / 3),
                a.W * fit, a.H * fit);
        }).ToArray();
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

    internal static Live Drag(Live item, Display[] displays, Rect[] frames, Point start, Point current, bool resize)
    {
        var source = Screen(item, displays);
        int index = Array.IndexOf(displays, source);
        int hover = Array.FindIndex(frames, frame => frame.Contains(current));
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
