// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

internal static partial class Native
{
    internal static async Task<bool> PlaceAsync(Live window, Box target, bool maximize, CancellationToken token, bool minimize = false)
    {
        const int restore = 9, showMaximized = 3;
        const uint noActivate = 16, noOwnerZOrder = 512, asyncWindowPos = 16384;
        const uint flags = noActivate | noOwnerZOrder | asyncWindowPos;
        nint hwnd = (nint)window.Handle;
        token.ThrowIfCancellationRequested();
        if (!target.Valid || !StillSame(window)) return false;
        var area = new Rect { Left = target.X, Top = target.Y, Right = target.X + target.W, Bottom = target.Y + target.H };
        var destination = MonitorFromRect(area, 0);
        if (destination == 0) return false;
        if (minimize) return await MinimizeAsync(window, target, destination, maximize, token);
        bool OnDestination() => MonitorFromWindow(hwnd, 0) == destination;
        if (maximize && IsZoomed(hwnd) && !IsIconic(hwnd) && OnDestination())
            return SetWindowPos(hwnd, 0, 0, 0, 0, 0, flags | 3);

        // A minimized window may restore to its previously maximized state.
        for (int pass = 0; pass < 2 && (IsIconic(hwnd) || IsZoomed(hwnd)); pass++)
        {
            if (!StillSame(window) || !ShowWindowAsync(hwnd, restore)) return false;
            await Task.Delay(180, token);
        }

        // SetWindowPos takes the outer rectangle, including invisible resize borders.
        // Measure them again after crossing a DPI boundary and verify the visible frame.
        for (int pass = 0; pass < 3; pass++)
        {
            token.ThrowIfCancellationRequested();
            if (!StillSame(window) || IsIconic(hwnd) || IsZoomed(hwnd) || !GetWindowRect(hwnd, out var outer))
                return false;
            var frame = Frame(hwnd, outer);
            int x = area.Left - frame.Left + outer.Left, y = area.Top - frame.Top + outer.Top;
            int width = target.W + outer.Bounds.W - frame.Bounds.W;
            int height = target.H + outer.Bounds.H - frame.Bounds.H;
            if (width < 1 || height < 1 || !SetWindowPos(hwnd, 0, x, y, width, height, flags)) return false;
            await Task.Delay(160, token);
            if (!StillSame(window) || !GetWindowRect(hwnd, out outer)) return false;
            if (!OnDestination() || IsIconic(hwnd)) continue;
            if (maximize)
            {
                if (!ShowWindowAsync(hwnd, showMaximized)) return false;
                for (int check = 0; check < 8; check++)
                {
                    await Task.Delay(80, token);
                    if (!StillSame(window)) return false;
                    if (IsZoomed(hwnd) && OnDestination() && !IsIconic(hwnd)) return true;
                }
                return false;
            }

            frame = Frame(hwnd, outer);
            if (!IsZoomed(hwnd) && Math.Abs(frame.Left - area.Left) <= 3 && Math.Abs(frame.Top - area.Top) <= 3 &&
                Math.Abs(frame.Right - area.Right) <= 3 && Math.Abs(frame.Bottom - area.Bottom) <= 3)
                return true;
        }
        return false;
    }
}
