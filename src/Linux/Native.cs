// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.CompilerServices;

namespace Jam;

internal static partial class Native
{
    static bool Wayland => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_SOCKET")) ||
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) ||
        Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland";

    internal static bool Supported
    {
        get
        {
            using var x = new X11Connection();
            return x.Supported;
        }
    }

    internal static string Notice
    {
        get
        {
            using var x = new X11Connection();
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WSL_DISTRO_NAME")) &&
                Environment.GetEnvironmentVariable("DISPLAY") is null or "" or ":0" or ":0.0")
                return "WSLg controls placement and may hide Linux windows. Windows apps are unavailable. Use a full Linux X11 desktop for restore.";
            if (x.Root == 0 && Wayland)
                return "Native window placement needs GNOME Wayland with the companion. No XWayland display is available.";
            if (x.Root == 0)
                return "No local X11 display. Use an X11 session to capture or restore windows.";
            if (!x.HasIdentity)
                return "Window access needs libxcb-res0 and local XRes 1.2 process identification.";
            if (!x.Supported)
                return "No compatible X11 window manager. Use an X11 desktop with EWMH window management.";
            return Wayland ? "Only XWayland windows are visible. Start apps yourself. Your compositor may restrict placement." : "";
        }
    }

    internal static Display[] Displays()
    {
        using var x = new X11Connection();
        return x.Displays(includeBounds: true);
    }

    internal static Live[] Scan(int? onlyPid = null)
    {
        using var x = new X11Connection();
        return x.Scan(onlyPid);
    }

    internal static bool CanMinimize(Live window)
    {
        using var x = new X11Connection();
        return x.Current(window) is { CanMinimize: true } current && current.Item == window;
    }

    static async Task<X11Connection.Window?> Confirm(X11Connection x, Live original,
        Func<Live, bool> matches, CancellationToken token)
    {
        // Window managers can report the new state before their frame
        // animation finishes. Wait for two matching, stable observations.
        Live? previous = null;
        for (int i = 0; i < 16; i++)
        {
            await Task.Delay(60, token);
            if (x.Current(original) is not { } current) return null;
            if (previous == current.Item && matches(current.Item)) return current;
            previous = current.Item;
        }
        return null;
    }

    internal static async Task<bool> FocusMinimize(Live window, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var x = new X11Connection();
        if (x.Current(window) is not { CanMinimize: true } current || current.Item != window) return false;
        token.ThrowIfCancellationRequested();
        return x.Minimize((uint)window.Handle) && await Confirm(x, window, w => w.Minimized, token) != null;
    }

    internal static Task<bool> UndoMaximizeAsync(Live window, Box normal, CancellationToken token) =>
        PlaceAsync(window, normal, true, token, window.Minimized);

    static bool Near(Box box, Box target) => Math.Abs(box.X - target.X) <= 3 &&
        Math.Abs(box.Y - target.Y) <= 3 && Math.Abs(box.W - target.W) <= 3 && Math.Abs(box.H - target.H) <= 3;

    // X11 exposes the underlying normal rectangle only after unmaximizing.
    // Associate it with the exact pre-restore snapshot retained by Undo.
    static readonly ConditionalWeakTable<Live, Box> NormalBounds = new();

    internal static async Task<bool> PlaceAsync(Live window, Box target, bool maximize,
        CancellationToken token, bool minimize = false)
    {
        token.ThrowIfCancellationRequested();
        using var x = new X11Connection();
        if (!target.Valid || x.Current(window) is not { } current || x.Displays() is not { Length: > 0 } screens)
            return false;
        var destination = X11Connection.Destination(screens, target);
        Box? normal = maximize && NormalBounds.TryGetValue(window, out var remembered) &&
            destination.Id == window.Screen.Id && destination.Work == window.Screen.Work ? remembered : null;
        bool AtTarget(Live item) => item.Screen.Id == destination.Id && item.Maximized == maximize &&
            (maximize || Near(item.Bounds, target));
        if (AtTarget(current.Item) && current.Item.Minimized == minimize) return true;
        uint id = (uint)window.Handle;
        token.ThrowIfCancellationRequested();
        if (current.Item.Minimized)
        {
            if (!x.Show(id) || await Confirm(x, window, w => !w.Minimized, token) is not { } shown) return false;
            current = shown;
        }
        if (current.Item.Maximized && !AtTarget(current.Item))
        {
            token.ThrowIfCancellationRequested();
            if (!x.Maximize(id, false) || await Confirm(x, window, w => !w.Maximized, token) is not { } restored)
                return false;
            current = restored;
            if (window.Maximized) NormalBounds.AddOrUpdate(window, restored.Item.Bounds);
        }
        if (!AtTarget(current.Item))
        {
            if (!maximize || current.Item.Screen.Id != destination.Id || normal != null)
            {
                Box frame = normal ?? target;
                token.ThrowIfCancellationRequested();
                if (!x.Move(id, frame, frame.W - current.BorderWidth, frame.H - current.BorderHeight) ||
                    await Confirm(x, window, w => w.Screen.Id == destination.Id &&
                        ((maximize && normal == null) || Near(w.Bounds, frame)), token) is not { } moved) return false;
                current = moved;
            }
            if (maximize)
            {
                token.ThrowIfCancellationRequested();
                if (!x.Maximize(id, true) || await Confirm(x, window, AtTarget, token) is not { } maximized) return false;
                current = maximized;
            }
        }
        if (!minimize) return !current.Item.Minimized && AtTarget(current.Item);
        token.ThrowIfCancellationRequested();
        return current.CanMinimize && x.Minimize(id) &&
            await Confirm(x, window, w => w.Minimized && AtTarget(w), token) != null;
    }
}
