// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;

namespace Jam;

// Keep the desktop connection independent of GTK. XCB returns errors to this
// connection when a window disappears, without changing global Xlib handlers.
internal sealed partial class X11Connection : IDisposable
{
    const string Xcb = "libxcb.so.1";
    const string Res = "libxcb-res.so.0";
    const string Randr = "libxcb-randr.so.0";
    [StructLayout(LayoutKind.Sequential)]
    struct Iterator { public nint Data; public int Remaining, Index; }

    [DllImport(Xcb)] static extern nint xcb_connect(nint display, out int screen);
    [DllImport(Xcb)] static extern int xcb_connection_has_error(nint connection);
    [DllImport(Xcb)] static extern nint xcb_get_setup(nint connection);
    [DllImport(Xcb)] static extern Iterator xcb_setup_roots_iterator(nint setup);
    [DllImport(Xcb)] static extern void xcb_screen_next(ref Iterator iterator);
    [DllImport(Xcb)] static extern void xcb_disconnect(nint connection);
    [DllImport(Xcb)] static extern int xcb_flush(nint connection);
    [DllImport(Xcb)] static extern nint xcb_wait_for_reply(nint connection, uint sequence, nint error);
    [DllImport(Xcb)] static extern uint xcb_intern_atom(nint connection, byte existing, ushort length, string name);
    [DllImport(Xcb)] static extern uint xcb_get_atom_name(nint connection, uint atom);
    [DllImport(Xcb)] static extern uint xcb_get_property(nint connection, byte delete, uint window, uint property,
        uint type, uint offset, uint length);
    [DllImport(Xcb)] static extern uint xcb_get_geometry(nint connection, uint window);
    [DllImport(Xcb)] static extern uint xcb_translate_coordinates(nint connection, uint source, uint destination,
        short x, short y);
    [DllImport(Xcb)] static extern uint xcb_get_window_attributes(nint connection, uint window);
    [DllImport(Xcb)] static extern uint xcb_send_event(nint connection, byte propagate, uint destination,
        uint eventMask, uint[] message);
    [DllImport(Xcb)] static extern uint xcb_map_window(nint connection, uint window);
    [DllImport(Res)] static extern uint xcb_res_query_version(nint connection, byte major, byte minor);
    [DllImport(Res)] static extern uint xcb_res_query_client_ids(nint connection, uint count, uint[] specs);
    [DllImport(Randr)] static extern uint xcb_randr_get_monitors(nint connection, uint root, byte active);
    [DllImport(Randr)] static extern Iterator xcb_randr_get_monitors_monitors_iterator(nint reply);
    [DllImport(Randr)] static extern void xcb_randr_monitor_info_next(ref Iterator iterator);

    // Offsets refer to the fixed X11 protocol layouts in xproto.h, res.h and
    // randr.h. The 32-byte reply header is followed by Length words of payload.
    readonly struct Reply(nint data) : IDisposable
    {
        public void Dispose() => Marshal.FreeHGlobal(data);
        internal nint Data => data;
        internal byte Byte(int offset) => data == 0 ? (byte)0 : Marshal.ReadByte(data, offset);
        internal short Short(int offset) => data == 0 ? (short)0 : Marshal.ReadInt16(data, offset);
        internal ushort UShort(int offset) => (ushort)Short(offset);
        internal uint Word(int offset) => data == 0 ? 0 : (uint)Marshal.ReadInt32(data, offset);
        internal uint Length => Word(4);
    }

    readonly nint connection;
    readonly Dictionary<string, uint> atoms = [];
    internal uint Root { get; }
    internal bool HasIdentity { get; }

    internal X11Connection()
    {
        string? display = Environment.GetEnvironmentVariable("DISPLAY");
        if (display is null || !display.StartsWith(':')) return;
        // Only the optional X11 adapter needs a direct XCB connection.
        if (!NativeLibrary.TryLoad(Xcb, out var library)) return;
        NativeLibrary.Free(library);
        connection = xcb_connect(0, out int screen);
        if (connection == 0 || xcb_connection_has_error(connection) != 0) return;
        var roots = xcb_setup_roots_iterator(xcb_get_setup(connection));
        while (roots.Remaining > 0 && screen-- > 0) xcb_screen_next(ref roots);
        if (roots.Remaining <= 0) return;
        Root = (uint)Marshal.ReadInt32(roots.Data);
        try
        {
            using var version = Read(xcb_res_query_version(connection, 1, 2));
            HasIdentity = version.UShort(8) > 1 || (version.UShort(8) == 1 && version.UShort(10) >= 2);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }

    public void Dispose()
    {
        if (connection != 0) xcb_disconnect(connection);
    }

    Reply Read(uint sequence) => new(sequence == 0 ? 0 : xcb_wait_for_reply(connection, sequence, 0));

    internal uint Atom(string name)
    {
        if (atoms.TryGetValue(name, out var atom)) return atom;
        using var reply = Read(xcb_intern_atom(connection, 0, (ushort)name.Length, name));
        return atoms[name] = reply.Word(8);
    }

    uint[] Property(uint window, string name) => Property(window, name, out _);

    uint[] Property(uint window, string name, out uint type)
    {
        type = 0;
        if (window == 0) return [];
        using var reply = Read(xcb_get_property(connection, 0, window, Atom(name), 0, 0, 4096));
        if (reply.Byte(1) != 32 || reply.Word(12) != 0 || reply.Word(16) != reply.Length || reply.Length > 4096)
            return [];
        type = reply.Word(8);
        var result = new uint[reply.Length];
        for (int i = 0; i < result.Length; i++) result[i] = reply.Word(32 + i * 4);
        return result;
    }

    int Owner(uint window)
    {
        // The server supplies the local client's PID. A client-provided
        // _NET_WM_PID by itself is never sufficient evidence of ownership.
        const uint localPid = 2;
        using var reply = Read(xcb_res_query_client_ids(connection, 1, [window, localPid]));
        return reply.Length >= 4 && reply.Word(8) == 1 && reply.Word(36) == localPid && reply.Word(40) == 4
            ? (int)reply.Word(44) : 0;
    }

    internal bool Show(uint window) =>
        xcb_map_window(connection, window) != 0 && xcb_flush(connection) > 0;

    bool Send(uint window, string type, uint a, uint b = 0, uint c = 0, uint d = 0, uint e = 0)
    {
        const uint clientMessage32 = 33 | (32 << 8);
        const uint substructureNotifyAndRedirect = (1 << 19) | (1 << 20);
        return xcb_send_event(connection, 0, Root, substructureNotifyAndRedirect,
            [clientMessage32, window, Atom(type), a, b, c, d, e]) != 0 && xcb_flush(connection) > 0;
    }

    internal bool Minimize(uint window) => Send(window, "WM_CHANGE_STATE", 3);

    internal bool Maximize(uint window, bool enable) => Send(window, "_NET_WM_STATE", enable ? 1u : 0,
        Atom("_NET_WM_STATE_MAXIMIZED_VERT"), Atom("_NET_WM_STATE_MAXIMIZED_HORZ"), 2);

    internal bool Move(uint window, Box frame, int clientWidth, int clientHeight)
    {
        // NorthWest gravity, all four fields, pager source. Position the
        // decorated frame and size the client area excluding decorations.
        const uint flags = 1 | (15 << 8) | (2 << 12);
        return clientWidth is > 0 and <= 65535 && clientHeight is > 0 and <= 65535 &&
            frame.X is >= short.MinValue and <= short.MaxValue && frame.Y is >= short.MinValue and <= short.MaxValue &&
            Send(window, "_NET_MOVERESIZE_WINDOW", flags, (uint)frame.X, (uint)frame.Y,
                (uint)clientWidth, (uint)clientHeight);
    }
}
