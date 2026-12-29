// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Jam;

internal sealed partial class X11Connection
{
    internal bool Managed => Root != 0 && Property(Root, "_NET_SUPPORTED").Contains(Atom("_NET_CLIENT_LIST"));
    uint[]? Clients()
    {
        var clients = Property(Root, "_NET_CLIENT_LIST", out uint type);
        return type == 33 ? clients : null; // WINDOW
    }
    internal bool Supported => HasIdentity && Managed && Desktop != null && Clients() != null;
    uint? Desktop => Property(Root, "_NET_CURRENT_DESKTOP") is [var index] && index != uint.MaxValue ? index : null;
    internal bool HasClient(AppId app) => Clients() is not { } clients || clients.Any(id =>
    {
        int pid = Owner(id);
        return pid > 0 && Native.Identity(pid, out _) == app;
    });

    Box? WorkArea()
    {
        uint index = Desktop ?? 0;
        var areas = Property(Root, "_NET_WORKAREA");
        if (index >= areas.Length / 4) return null;
        int start = (int)index * 4;
        var area = new Box((int)areas[start], (int)areas[start + 1], (int)areas[start + 2], (int)areas[start + 3]);
        return area.Valid ? area : null;
    }

    static Box Intersect(Box a, Box b)
    {
        int x = Math.Max(a.X, b.X), y = Math.Max(a.Y, b.Y);
        return new(x, y, Math.Max(0, Math.Min(a.X + a.W, b.X + b.W) - x),
            Math.Max(0, Math.Min(a.Y + a.H, b.Y + b.H) - y));
    }

    internal static Display Destination(Display[] screens, Box box) =>
        screens.MaxBy(s =>
        {
            var overlap = Intersect(s.Work, box);
            return (long)overlap.W * overlap.H;
        })!;

    internal Display[] Displays(bool includeBounds = false)
    {
        if (Root == 0) return [];
        var area = WorkArea();
        var screens = new List<Display>();
        void Add(string id, Box box, bool primary)
        {
            if (!box.Valid) return;
            var usable = area != null && Intersect(box, area) is { Valid: true } work ? work : box;
            screens.Add(new(id, $"Display {screens.Count + 1}", usable, primary)
            {
                MonitorBounds = includeBounds ? box : null
            });
        }

        // RandR 1.5 names survive changes in output ordering. Only keep a
        // digest in profiles, since a custom monitor name may be personal.
        try
        {
            using var monitors = Read(xcb_randr_get_monitors(connection, Root, 1));
            if (monitors.Data != 0)
            {
                for (var it = xcb_randr_get_monitors_monitors_iterator(monitors.Data);
                     it.Remaining > 0; xcb_randr_monitor_info_next(ref it))
                {
                    var data = it.Data;
                    using var name = Read(xcb_get_atom_name(connection, (uint)Marshal.ReadInt32(data)));
                    int length = name.UShort(8);
                    if (length < 1 || length > name.Length * 4) continue;
                    byte[] bytes = new byte[length];
                    Marshal.Copy(name.Data + 32, bytes, 0, length);
                    var box = new Box(Marshal.ReadInt16(data, 8), Marshal.ReadInt16(data, 10),
                        (ushort)Marshal.ReadInt16(data, 12), (ushort)Marshal.ReadInt16(data, 14));
                    Add(Convert.ToHexString(SHA256.HashData(bytes)), box, Marshal.ReadByte(data, 4) != 0);
                }
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        if (screens.Count == 0)
        {
            using var root = Read(xcb_get_geometry(connection, Root));
            Add("X11-root", new(0, 0, root.UShort(16), root.UShort(18)), true);
        }
        if (screens.Count > 0 && !screens.Any(d => d.Primary)) screens[0] = screens[0] with { Primary = true };
        return screens.ToArray();
    }

    internal record Window(Live Item, bool CanMinimize, int BorderWidth, int BorderHeight);

    Window? Inspect(uint window, int? onlyPid, Display[] screens, uint desktop)
    {
        int pid = Owner(window);
        if (pid <= 0 || (onlyPid.HasValue ? pid != onlyPid : pid == Environment.ProcessId)) return null;
        if (Property(window, "_NET_WM_PID") is [var claimed] && claimed != pid) return null;
        if (Property(window, "_NET_WM_DESKTOP") is not [var membership] || membership != desktop) return null;
        if (Property(window, "WM_TRANSIENT_FOR").Length > 0) return null;
        var type = Property(window, "_NET_WM_WINDOW_TYPE");
        if (type.Length > 0 && type[0] != Atom("_NET_WM_WINDOW_TYPE_NORMAL")) return null;
        var state = Property(window, "_NET_WM_STATE");
        if (state.Contains(Atom("_NET_WM_STATE_SKIP_TASKBAR")) || state.Contains(Atom("_NET_WM_STATE_STICKY")) ||
            state.Contains(Atom("_NET_WM_STATE_MODAL")) || state.Contains(Atom("_NET_WM_STATE_FULLSCREEN")) ||
            state.Contains(Atom("_NET_WM_STATE_SHADED"))) return null;
        bool maximize = state.Contains(Atom("_NET_WM_STATE_MAXIMIZED_VERT"));
        if (maximize != state.Contains(Atom("_NET_WM_STATE_MAXIMIZED_HORZ"))) return null;
        bool minimized = state.Contains(Atom("_NET_WM_STATE_HIDDEN")) ||
            Property(window, "WM_STATE").FirstOrDefault() == 3;
        using var attributes = Read(xcb_get_window_attributes(connection, window));
        if (attributes.Data == 0 || attributes.Byte(27) != 0 || (!minimized && attributes.Byte(26) != 2)) return null;

        using var geometry = Read(xcb_get_geometry(connection, window));
        using var position = Read(xcb_translate_coordinates(connection, window, Root, 0, 0));
        if (position.Byte(1) == 0 || geometry.Word(8) != Root) return null;
        int x = position.Short(12), y = position.Short(14), w = geometry.UShort(16), h = geometry.UShort(18);
        var frame = new Box(x, y, w, h);
        if (Property(window, "_NET_FRAME_EXTENTS") is [var l, var r, var t, var b] &&
            l <= 2048 && r <= 2048 && t <= 2048 && b <= 2048)
            frame = new(x - (int)l, y - (int)t, w + (int)(l + r), h + (int)(t + b));
        if (!frame.Valid || frame.W < 48 || frame.H < 32 ||
            Native.Identity(pid, out long started) is not { } app) return null;
        var screen = Destination(screens, frame);
        var live = new Live(app, Path.GetFileName(app.Exe), window, pid, started, screen, frame, maximize, minimized);
        var actions = Property(window, "_NET_WM_ALLOWED_ACTIONS");
        bool canMinimize = !minimized && actions.Contains(Atom("_NET_WM_ACTION_MINIMIZE"));
        return new(live, canMinimize, frame.W - w, frame.H - h);
    }

    internal Live[] Scan(int? onlyPid)
    {
        if (!HasIdentity || !Managed || Desktop is not { } desktop || Clients() is not { } clients ||
            Displays() is not { Length: > 0 } screens)
            throw new InvalidOperationException("Cannot verify the current X11 window list.");
        var result = new List<Live>();
        foreach (uint id in clients.Distinct())
            if (Inspect(id, onlyPid, screens, desktop) is { } window) result.Add(window.Item);
        if (Desktop != desktop) throw new InvalidOperationException("The active X11 desktop changed.");
        return result.ToArray();
    }

    internal Window? Current(Live original)
    {
        if (original.Handle is <= 0 or > uint.MaxValue || !HasIdentity || !Managed || Desktop is not { } desktop ||
            Clients()?.Contains((uint)original.Handle) != true || Displays() is not { Length: > 0 } screens) return null;
        var current = Inspect((uint)original.Handle, original.Pid, screens, desktop);
        return current != null && original.SameWindow(current.Item) && original.App == current.Item.App &&
            Desktop == desktop && Owner((uint)original.Handle) == original.Pid
            ? current : null;
    }
}
