// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;

namespace Jam;

internal static partial class Native
{
    private static Box? NormalBounds(nint hwnd)
    {
        var placement = new Placement { Size = Marshal.SizeOf<Placement>() };
        return GetWindowPlacement(hwnd, ref placement) && placement.Normal.Bounds.Valid
            ? placement.Normal.Bounds : null;
    }

    [DllImport("user32")]
    private static extern bool IsWindowEnabled(nint hwnd);

    internal static bool CanMinimize(Live window)
    {
        const int style = -16, minimizeBox = 0x20000;
        var hwnd = (nint)window.Handle;
        return !IsIconic(hwnd) && IsWindowEnabled(hwnd) && (GetWindowLong(hwnd, style) & minimizeBox) != 0;
    }

    // Minimize in place. Passing the visible frame to SetWindowPlacement
    // would change the normal rectangle by the invisible resize border.
    internal static async Task<bool> FocusMinimize(Live window, CancellationToken token)
    {
        const int minimize = 6;
        var hwnd = (nint)window.Handle;
        token.ThrowIfCancellationRequested();
        if (!CanMinimize(window) || !StillSame(window) || !ShowWindowAsync(hwnd, minimize)) return false;
        for (int check = 0; check < 12; check++)
        {
            await Task.Delay(80, token);
            if (!StillSame(window)) return false;
            if (IsIconic(hwnd)) return true;
        }
        return false;
    }

    internal static async Task<bool> UndoMaximizeAsync(Live window, Box normal, CancellationToken token)
    {
        const int asyncPlacement = 4, showMaximized = 3;
        var hwnd = (nint)window.Handle;
        var placement = new Placement
        {
            Size = Marshal.SizeOf<Placement>(), Flags = asyncPlacement, Command = showMaximized,
            MinX = -1, MinY = -1, MaxX = -1, MaxY = -1,
            Normal = new Rect { Left = normal.X, Top = normal.Y, Right = normal.X + normal.W, Bottom = normal.Y + normal.H }
        };
        token.ThrowIfCancellationRequested();
        if (!StillSame(window) || !SetWindowPlacement(hwnd, placement)) return false;
        for (int check = 0; check < 12; check++)
        {
            await Task.Delay(80, token);
            if (!StillSame(window)) return false;
            if (IsZoomed(hwnd) && !IsIconic(hwnd) && NormalBounds(hwnd) == normal &&
                MonitorMap().GetValueOrDefault(MonitorFromWindow(hwnd, 0))?.Id == window.Screen.Id) return true;
        }
        return false;
    }
}
