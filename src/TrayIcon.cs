// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace Jam;

internal sealed class TrayIcon : IDisposable
{
    const int Callback = 0x8001, Context = 0x007B, Select = 0x400, KeySelect = 0x401;
    const uint Add = 0, Modify = 1, Delete = 2, SetVersion = 4;
    readonly int taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    readonly MainWindow owner;
    readonly Func<ContextMenu> menuFactory;
    readonly Action showWindow;
    readonly Border anchor = new();
    HwndSource? host;
    IconData data;
    ContextMenu? menu;
    internal bool Available { get; private set; }
    internal event Action? AvailabilityChanged;

    internal TrayIcon(MainWindow owner, Func<ContextMenu> menuFactory, Action showWindow)
    {
        this.owner = owner;
        this.menuFactory = menuFactory;
        this.showWindow = showWindow;
        if (taskbarCreated == 0 || Environment.ProcessPath is not { } exe) return;

        try
        {
            // A hidden top-level tool window receives shell broadcasts and takes
            // foreground ownership for menus without bringing up the main list.
            host = new HwndSource(new HwndSourceParameters("JAM WorkSpaces notification icon", 1, 1)
            {
                WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80
            });
            host.RootVisual = anchor;
            host.AddHook(Message);
            data.Size = Marshal.SizeOf<IconData>();
            data.Window = host.Handle;
            data.Id = 1;
            data.Callback = Callback;
            data.Flags = 1 | 2 | 4 | 0x80; // Message, icon, tip, show standard tip with version 4.
            data.Tip = "JAM WorkSpaces";
            if (ExtractIconEx(exe, 0, 0, out data.Icon, 1) != 1 || data.Icon == 0)
            {
                Dispose();
                return;
            }
            Register();
        }
        catch (Win32Exception) { Dispose(); }
    }

    void Register()
    {
        // TaskbarCreated can also indicate a DPI change with an existing icon.
        bool registered = Shell_NotifyIcon(Add, ref data) || Shell_NotifyIcon(Modify, ref data);
        data.Version = 4;
        if (registered && !Shell_NotifyIcon(SetVersion, ref data))
        {
            Shell_NotifyIcon(Delete, ref data);
            registered = false;
        }
        if (Available == registered) return;
        Available = registered;
        AvailabilityChanged?.Invoke();
    }

    nint Message(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == taskbarCreated)
        {
            Register();
            return 0;
        }
        if (message != Callback || !Available || ((long)lParam >> 16) != data.Id) return 0;

        handled = true;
        if (!owner.IsEnabled || !IsWindowEnabled(new WindowInteropHelper(owner).Handle)) return 0;
        switch ((int)(lParam & 0xffff))
        {
            case Select:
            case KeySelect:
                CloseMenu();
                showWindow();
                break;
            case Context:
                // Version 4 supplies the screen point even for keyboard activation.
                OpenMenu((short)wParam, (short)(wParam >> 16));
                break;
        }
        return 0;
    }

    internal ContextMenu? OpenMenu(int x, int y)
    {
        CloseMenu();
        // Position the anchor in physical pixels so WPF handles monitor scaling.
        bool positioned = SetWindowPos(data.Window, 0, x, y, 1, 1, 0x14);
        // Request foreground ownership before opening the menu. If the shell
        // declines, activating the popup afterwards can dismiss it on the
        // same call stack. WPF already handles focus and outside clicks.
        SetForegroundWindow(data.Window);
        menu = menuFactory();
        menu.PlacementTarget = anchor;
        menu.Placement = positioned ? PlacementMode.RelativePoint : PlacementMode.MousePoint;
        menu.StaysOpen = false;
        menu.Closed += MenuClosed;
        menu.IsOpen = true;
        menu?.Focus();
        return menu;
    }

    void MenuClosed(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu closed) closed.Closed -= MenuClosed;
        if (menu == sender) menu = null;
    }

    void CloseMenu()
    {
        if (menu is { } current) current.IsOpen = false;
        menu = null;
    }

    public void Dispose()
    {
        CloseMenu();
        if (host == null) return;
        host.RemoveHook(Message);
        if (Available) Shell_NotifyIcon(Delete, ref data);
        Available = false;
        if (data.Icon != 0) DestroyIcon(data.Icon);
        host.Dispose();
        host = null;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct IconData
    {
        public int Size;
        public nint Window;
        public int Id, Flags, Callback;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string? Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string? Title;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [DllImport("shell32", CharSet = CharSet.Unicode)]
    static extern bool Shell_NotifyIcon(uint command, ref IconData data);
    [DllImport("shell32", CharSet = CharSet.Unicode)]
    static extern uint ExtractIconEx(string path, int index, nint large, out nint small, uint count);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32")] static extern bool DestroyIcon(nint icon);
    [DllImport("user32")] static extern bool IsWindowEnabled(nint window);
    [DllImport("user32")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
}
