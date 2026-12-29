// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Jam;

internal static partial class Native
{
    internal static Display[] Displays() => MonitorMap(includeBounds: true).Values.ToArray();

    private static Dictionary<nint, Display> MonitorMap(bool includeBounds = false)
    {
        Dictionary<nint, Display> displays = [];
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info) || !info.Work.Bounds.Valid) return true;
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            // Prefer the monitor interface path over a display number that Windows can reassign.
            var key = EnumDisplayDevices(info.Device, 0, ref device, 1) && !string.IsNullOrEmpty(device.Id)
                ? device.Id : info.Device;
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToUpperInvariant())));
            var number = new string(info.Device.Where(char.IsAsciiDigit).ToArray());
            if (number.Length == 0) number = (displays.Count + 1).ToString();
            displays[monitor] = new Display(id, $"Display {number}", info.Work.Bounds, (info.Flags & 1) != 0)
            {
                MonitorBounds = includeBounds && info.Monitor.Bounds.Valid ? info.Monitor.Bounds : null
            };
            return true;
        }, 0);
        return displays;
    }

    internal static Live[] Scan(int? onlyPid = null)
    {
        var displays = MonitorMap();
        List<Live> result = [];
        EnumWindows((hwnd, _) =>
        {
            if (!Eligible(hwnd, out int pid) || (onlyPid.HasValue && pid != onlyPid.Value) ||
                !displays.TryGetValue(MonitorFromWindow(hwnd, 2), out var screen) ||
                !GetWindowRect(hwnd, out var rect)) return true;

            bool minimized = IsIconic(hwnd);
            bool maximized = IsZoomed(hwnd);
            var bounds = maximized ? screen.Work : Frame(hwnd, rect).Bounds;
            if (minimized)
            {
                if (!ReadMinimized(hwnd, out bounds, out maximized)) return true;
            }
            if (!bounds.Valid || bounds.W < 48 || bounds.H < 32) return true;
            if (Identity(pid, out long started) is not { } app) return true;
            string name = app.Exe.Length > 0 ? Path.GetFileNameWithoutExtension(app.Exe)
                : app.Package.Split('_')[0].Split('.')[^1];
            if (string.IsNullOrWhiteSpace(name)) name = app.Package;
            result.Add(new Live(app, name, hwnd, pid, started, screen, bounds, maximized, minimized)
            {
                NormalPlacement = maximized && !minimized ? NormalBounds(hwnd) : null
            });
            return true;
        }, 0);
        return result.ToArray();
    }

    private static bool Eligible(nint hwnd, out int pid)
    {
        pid = 0;
        const int toolWindow = 0x80, noActivate = 0x08000000, appWindow = 0x40000;
        if (!IsWindowVisible(hwnd) || hwnd == GetShellWindow() ||
            DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) != 0 || cloaked != 0)
            return false;
        var style = GetWindowLong(hwnd, -20);
        if ((style & (toolWindow | noActivate)) != 0 ||
            ((style & appWindow) == 0 && GetWindow(hwnd, 4) != 0)) return false;

        StringBuilder buffer = new(256);
        if (GetClassName(hwnd, buffer, buffer.Capacity) == 0) return false;
        string kind = buffer.ToString();
        if (kind is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or
                    "Windows.UI.Core.CoreWindow" or "#32768" or "#32770" or "tooltips_class32")
            return false;

        GetWindowThreadProcessId(hwnd, out pid);
        if (kind == "ApplicationFrameWindow")
        {
            // Older packaged apps place a child from the real app inside a shared host.
            int host = pid, childPid = 0;
            EnumChildWindows(hwnd, (child, _) =>
            {
                GetWindowThreadProcessId(child, out int candidate);
                if (candidate == host || !IsWindowVisible(child) ||
                    GetClassName(child, buffer, buffer.Capacity) == 0 ||
                    buffer.ToString() != "Windows.UI.Core.CoreWindow") return true;
                childPid = candidate;
                return false;
            }, 0);
            pid = childPid;
        }
        return pid > 0 && pid != Environment.ProcessId;
    }

    private static AppId? Identity(int pid, out long started)
    {
        started = 0;
        using var process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if (process.IsInvalid || !GetProcessTimes(process, out started, out _, out _, out _)) return null;

        StringBuilder buffer = new(512);
        int size = buffer.Capacity;
        if (GetApplicationUserModelId(process, ref size, buffer) == 0 && buffer.Length > 0)
        {
            var packaged = new AppId("", buffer.ToString());
            if (IsValid(packaged)) return packaged;
        }

        size = buffer.Capacity;
        if (!QueryFullProcessImageName(process, 0, buffer, ref size)) return null;
        var desktop = new AppId(buffer.ToString(), "");
        if (!IsValid(desktop) || new DriveInfo(desktop.Exe[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable))
            return null;
        return Path.GetFileName(desktop.Exe).ToLowerInvariant() switch
        {
            "applicationframehost.exe" or "shellexperiencehost.exe" or "systemsettings.exe" or
            "searchhost.exe" or "startmenuexperiencehost.exe" or "textinputhost.exe" => null,
            _ => desktop
        };
    }

    internal static bool StillSame(Live window) =>
        Eligible((nint)window.Handle, out var pid) && pid == window.Pid &&
        Identity(pid, out long started) == window.App && started == window.Started;

    private static Rect Frame(nint hwnd, Rect fallback) =>
        DwmGetWindowAttribute(hwnd, 9, out Rect visible, Marshal.SizeOf<Rect>()) == 0 &&
        visible.Bounds.Valid ? visible : fallback;
}
