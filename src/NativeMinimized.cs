// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;

namespace Jam;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Size, Flags, Command;
        public int MinX, MinY, MaxX, MaxY;
        public Rect Normal;
    }

    [DllImport("user32")]
    private static extern bool GetWindowPlacement(nint hwnd, ref Placement placement);

    [DllImport("user32")]
    private static extern bool SetWindowPlacement(nint hwnd, in Placement placement);

    private const int RestoreMaximized = 2;

    // WINDOWPLACEMENT uses workspace coordinates for non-tool windows. Keep its
    // outer rectangle intact, including the resize border invisible to DWM.
    private static (int X, int Y) WorkOffset(nint monitor)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(monitor, ref info)
            ? (info.Work.Left - info.Monitor.Left, info.Work.Top - info.Monitor.Top)
            : (0, 0);
    }

    private static bool ReadMinimized(nint hwnd, out Box bounds, out bool maximize)
    {
        var placement = new Placement { Size = Marshal.SizeOf<Placement>() };
        bool valid = GetWindowPlacement(hwnd, ref placement);
        maximize = (placement.Flags & RestoreMaximized) != 0;
        bounds = placement.Normal.Bounds;
        if (!valid || !bounds.Valid || !IsIconic(hwnd)) return false;
        var offset = WorkOffset(MonitorFromWindow(hwnd, 2));
        bounds = bounds with { X = bounds.X + offset.X, Y = bounds.Y + offset.Y };
        return true;
    }

    private static async Task<bool> MinimizeAsync(Live window, Box box, nint destination,
        bool maximize, CancellationToken token)
    {
        const int asyncPlacement = 4, showMinimized = 2;
        var hwnd = (nint)window.Handle;
        var offset = WorkOffset(destination);
        int x = box.X - offset.X, y = box.Y - offset.Y;
        var placement = new Placement
        {
            Size = Marshal.SizeOf<Placement>(),
            Flags = asyncPlacement | (maximize ? RestoreMaximized : 0),
            Command = showMinimized,
            MinX = -1, MinY = -1, MaxX = -1, MaxY = -1,
            Normal = new Rect { Left = x, Top = y, Right = x + box.W, Bottom = y + box.H }
        };
        token.ThrowIfCancellationRequested();
        if (!StillSame(window) || !SetWindowPlacement(hwnd, placement)) return false;
        for (int check = 0; check < 12; check++)
        {
            await Task.Delay(100, token);
            if (!StillSame(window)) return false;
            if (ReadMinimized(hwnd, out var normal, out bool restoreMax) && restoreMax == maximize &&
                Math.Abs(normal.X - box.X) <= 3 && Math.Abs(normal.Y - box.Y) <= 3 &&
                Math.Abs(normal.W - box.W) <= 3 && Math.Abs(normal.H - box.H) <= 3)
                return true;
        }
        return false;
    }
}
