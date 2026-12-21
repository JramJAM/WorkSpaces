// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Diagnostics;
using System.Text.Json;

namespace Jam;

internal sealed partial class GnomeDesktop
{
    internal override bool CanMinimize(Live window) => sources.TryGetValue(window, out var source) &&
        Current(window, source) is { CanMinimize: true } current && current.Item == window;

    internal override async Task<bool> Minimize(Live window, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!sources.TryGetValue(window, out var source) ||
            Current(window, source) is not { CanMinimize: true } current || current.Item != window) return false;
        return await Change(window, source, "minimize", w => w.Minimized, token) != null;
    }

    async Task<Observed?> Change(Live window, Source source, string action, Func<Live, bool> expected,
        CancellationToken token, Box? frame = null)
    {
        var workspace = source.Workspace;
        var id = -window.Handle;
        var pid = window.Pid;
        var input = frame == null ? JsonSerializer.Serialize(new { workspace, id, pid, action }) :
            JsonSerializer.Serialize(new { workspace, id, pid, action, frame.X, frame.Y, frame.W, frame.H }, Json);
        token.ThrowIfCancellationRequested();
        if (!Connected) return null;
        var reply = Request<Reply>("Change", input);
        if (!reply.Ok || reply.Reason != null)
        {
            if (reply.Reason is "stale" or "unsupported") return null;
            throw Disconnect();
        }

        // Mutter acknowledges a request before its client has settled.
        // Observe two matching snapshots. If cancelled during unmaximize,
        // finish reading the hidden normal bounds for Undo, then stop.
        bool remember = action == "unmaximize" && window.Maximized && source.Normal == null;
        Live? previous = null;
        var wait = Stopwatch.StartNew();
        while (wait.ElapsedMilliseconds < 1500)
        {
            await Task.Delay(60, remember ? CancellationToken.None : token);
            if (Current(window, source) is not { } current) break;
            if (previous == current.Item && expected(current.Item))
            {
                if (remember) source.Normal = current.Item.Bounds;
                token.ThrowIfCancellationRequested();
                return current;
            }
            previous = current.Item;
        }
        token.ThrowIfCancellationRequested();
        return null;
    }

    static long Overlap(Box a, Box b) =>
        (long)Math.Max(0, Math.Min(a.X + a.W, b.X + b.W) - Math.Max(a.X, b.X)) *
        Math.Max(0, Math.Min(a.Y + a.H, b.Y + b.H) - Math.Max(a.Y, b.Y));

    static bool Near(Box a, Box b) => Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3 &&
        Math.Abs(a.W - b.W) <= 3 && Math.Abs(a.H - b.H) <= 3;

    internal override async Task<bool> Place(Live window, Box box, bool maximize, bool minimize, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!box.Valid || !sources.TryGetValue(window, out var source) ||
            Current(window, source) is not { } current) return false;
        var screen = source.Screens.MaxBy(s => Overlap(s.Work, box))!;
        if (Overlap(screen.Work, box) == 0) return false;
        var normal = maximize && window.Screen == screen ? source.Normal : null;
        bool OnScreen(Live item) => item.Screen == screen;
        bool AtTarget(Live item) => OnScreen(item) && item.Maximized == maximize &&
            Near(item.Bounds, maximize ? screen.Work : box);

        if (normal == null && AtTarget(current.Item) && current.Item.Minimized == minimize) return true;
        if (current.Item.Minimized)
        {
            if (await Change(window, source, "show", w => !w.Minimized, token) is not { } shown) return false;
            current = shown;
        }
        if (current.Item.Maximized && (normal != null || !AtTarget(current.Item)))
        {
            if (await Change(window, source, "unmaximize", w => !w.Maximized, token) is not { } restored) return false;
            current = restored;
        }
        if (normal != null || !OnScreen(current.Item) || (!maximize && !AtTarget(current.Item)))
        {
            var frame = normal ?? box;
            bool Moved(Live item) => OnScreen(item) && ((maximize && normal == null) || Near(item.Bounds, frame));
            if (await Change(window, source, "move", Moved, token, frame) is not { } moved) return false;
            current = moved;
        }
        if (maximize && !current.Item.Maximized)
        {
            if (await Change(window, source, "maximize", AtTarget, token) is not { } maximized) return false;
            current = maximized;
        }
        if (!minimize) return !current.Item.Minimized && AtTarget(current.Item);
        return current.CanMinimize && await Change(window, source, "minimize",
            w => w.Minimized && AtTarget(w), token) != null;
    }
}
