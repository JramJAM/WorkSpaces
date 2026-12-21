// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Jam;

internal static partial class Native
{
    [DllImport("libc")] static extern uint geteuid();

    internal static string? VersionedRoot(string exe) => null;

    // A runtime path alone cannot distinguish unrelated hosted applications.
    // Exact matches still work without reading scripts or command lines.
    internal static bool CanMatchByApp(AppId app)
    {
        string name = Path.GetFileName(app.Exe).ToLowerInvariant();
        return !name.StartsWith("python", StringComparison.Ordinal) &&
            !name.StartsWith("pypy", StringComparison.Ordinal) &&
            !name.StartsWith("electron", StringComparison.Ordinal) &&
            !name.StartsWith("wine", StringComparison.Ordinal) &&
            name is not ("dotnet" or "java" or "javaw" or "node" or "nodejs" or "mono" or
                "mono-sgen" or "ruby" or "perl" or "gjs" or "wish" or "tclsh" or "lua" or "php" or
                "sh" or "bash" or "dash" or "zsh" or "pwsh" or "env");
    }

    internal static bool IsValid(AppId app) =>
        app is { Package: "", Exe.Length: >= 2 and < 4096 } && app.Exe.StartsWith('/') &&
        !app.Exe.Any(char.IsControl) && Path.GetFullPath(app.Exe) == app.Exe &&
        Path.GetFileName(app.Exe) is { Length: > 0 and <= 255 } name && !string.IsNullOrWhiteSpace(name);

    // Process.StartTime estimates Linux boot time independently for each
    // reader. Use the kernel's boot timestamp and start tick instead, so two
    // WorkSpaces sessions agree on the identity of an existing window.
    static readonly Lazy<long> BootSeconds = new(() =>
    {
        var line = File.ReadLines("/proc/stat").FirstOrDefault(s => s.StartsWith("btime ", StringComparison.Ordinal));
        return line != null && long.TryParse(line.AsSpan(6), out long seconds) ? seconds : 0;
    });

    static long StartId(string folder)
    {
        string stat = File.ReadAllText(folder + "/stat");
        int end = stat.LastIndexOf(')'); // field 2 may contain spaces and parentheses
        if (end < 0 || BootSeconds.Value <= 0) return 0;
        var fields = stat[(end + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 20 || !long.TryParse(fields[19], out long ticks)) return 0; // field 22
        return BootSeconds.Value * 1_000_000 + ticks;
    }

    internal static AppId? Identity(int pid, out long started)
    {
        started = 0;
        try
        {
            string folder = $"/proc/{pid}";
            started = StartId(folder);
            if (started <= 0) return null;
            var uid = File.ReadLines(folder + "/status").FirstOrDefault(line => line.StartsWith("Uid:", StringComparison.Ordinal));
            if (uid == null || uid.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is not
                ["Uid:", var real, var effective, _, _] || real != effective || !uint.TryParse(real, out var user) ||
                user != geteuid()) return null;
            if (new FileInfo(folder + "/exe").LinkTarget is not { } exe ||
                exe.EndsWith(" (deleted)", StringComparison.Ordinal) || StartId(folder) != started) return null;
            var app = new AppId(exe, "");
            return IsValid(app) ? app : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or Win32Exception) { return null; }
    }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    struct FileStatus
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(20)] public uint Owner;
        [FieldOffset(28)] public ushort Mode;
    }
    [DllImport("libc")] static extern int statx(int directory, string path, int flags, uint mask, out FileStatus status);

    // Only simple system-installed graphical launchers are safe to reopen
    // from an editable layout. Never replay a command line or invoke a shell.
    static bool Trusted(string path, bool directory)
    {
        const uint typeModeAndOwner = 11;
        const int noFollow = 0x100, currentDirectory = -100;
        if (statx(currentDirectory, path, noFollow, typeModeAndOwner, out var status) != 0 ||
            (status.Mask & typeModeAndOwner) != typeModeAndOwner || status.Owner != 0) return false;
        const int setIdOrWritableByOthers = 0xc12;
        return (status.Mode & 0xf000) == (directory ? 0x4000 : 0x8000) &&
            (status.Mode & setIdOrWritableByOthers) == 0;
    }

    static bool DesktopEntryMatches(string file, string path)
    {
        if (!Trusted(file, false) || new FileInfo(file).Length > 256_000) return false;
        string? command = null;
        bool main = false, application = false;
        foreach (string line in File.ReadLines(file))
        {
            if (line.StartsWith('[')) main = line == "[Desktop Entry]";
            if (!main) continue;
            if (line is "Hidden=true" or "Terminal=true" or "NoDisplay=true") return false;
            if (line == "Type=Application") application = true;
            if (line.StartsWith("Exec=", StringComparison.Ordinal)) command = line[5..];
        }
        if (!application || command == null) return false;
        var args = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return (args is [_] or [_, "%f" or "%F" or "%u" or "%U"]) &&
            (args[0] == path || args[0] == Path.GetFileName(path));
    }

    static bool NativeBinary(string path)
    {
        using var file = File.OpenRead(path);
        Span<byte> magic = stackalloc byte[4];
        return file.Read(magic) == 4 && magic.SequenceEqual("\u007fELF"u8);
    }

    internal static bool Launch(AppId app)
    {
        if (!IsValid(app) || !CanMatchByApp(app) || Path.GetDirectoryName(app.Exe) != "/usr/bin" || Wayland)
            return false;
        try
        {
            using var x = new X11Connection();
            const string launchers = "/usr/share/applications";
            if (!x.Supported || !Trusted("/usr", true) || !Trusted("/usr/bin", true) ||
                !Trusted(app.Exe, false) || !NativeBinary(app.Exe) ||
                !Trusted("/usr/share", true) || !Trusted(launchers, true) ||
                !Directory.EnumerateFiles(launchers, "*.desktop").Any(file => DesktopEntryMatches(file, app.Exe)) ||
                x.HasClient(app))
                return false;
            using var process = Process.Start(new ProcessStartInfo(app.Exe) { UseShellExecute = false, WorkingDirectory = "/usr/bin" });
            return process != null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
            or Win32Exception or EntryPointNotFoundException) { return false; }
    }
}
