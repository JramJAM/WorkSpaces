// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

// Use GApplication's shared session bus connection. Opening a new connection
// per call would lose the unique sender name approved by the Shell dialog.
internal static class GnomeBus
{
    const string Gio = "libgio-2.0.so.0";
    const string Path = "/io/github/JramJAM/WorkSpaces";
    const string Interface = "io.github.JramJAM.WorkSpaces1";
    [DllImport(Gio)] static extern nint g_bus_get_sync(int type, nint cancellable, nint error);
    [DllImport(Gio)] static extern nint g_cancellable_new();
    [DllImport(Gio)] static extern void g_cancellable_cancel(nint cancellable);
    [DllImport(Gio)] static extern nint g_dbus_connection_call_sync(nint connection,
        string destination, string path, string contract, string method, nint parameters,
        string replyType, int flags, int timeout, nint cancellable, nint error);
    [DllImport(Glib)] static extern nint g_variant_new_string(string value);
    [DllImport(Glib)] static extern nint g_variant_new_tuple(ref nint children, nuint count);
    [DllImport(Glib)] static extern nint g_variant_get_child_value(nint value, nuint index);
    [DllImport(Glib)] static extern nint g_variant_get_string(nint value, out nuint length);
    [DllImport(Glib)] static extern void g_variant_unref(nint value);

    // Worker threads only. Never auto-start a Shell, log a reply or include
    // a private snapshot or pairing code in an exception.
    internal static string? Call(string method, string input)
    {
        const int session = 2, noAutoStart = 1;
        int timeout = method == "Connect" ? 65_000 : 2_000;
        nint cancel = g_cancellable_new(), bus = 0, reply = 0, child = 0;
        try
        {
            using var timer = new CancellationTokenSource(timeout);
            using var registration = timer.Token.Register(() => g_cancellable_cancel(cancel));
            bus = g_bus_get_sync(session, cancel, 0);
            if (bus == 0) return null;
            // The tuple consumes the floating string and call_sync consumes
            // the floating tuple. GVariantType uses the literal "(s)".
            var argument = g_variant_new_string(input);
            var parameters = g_variant_new_tuple(ref argument, 1);
            reply = g_dbus_connection_call_sync(bus, "org.gnome.Shell", Path, Interface,
                method, parameters, "(s)", noAutoStart, timeout, cancel, 0);
            if (reply == 0) return null;
            child = g_variant_get_child_value(reply, 0);
            var data = g_variant_get_string(child, out var length);
            return length is > 0 and <= 1_048_576 ? Marshal.PtrToStringUTF8(data, (int)length) : null;
        }
        finally
        {
            if (child != 0) g_variant_unref(child);
            if (reply != 0) g_variant_unref(reply);
            if (bus != 0) g_object_unref(bus);
            g_object_unref(cancel);
        }
    }
}
