// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Jam;

internal static partial class Native
{
    internal static bool CanMatchByApp(AppId app) => true;

    internal static bool IsValid(AppId app)
    {
        if (app.Package is null || app.Exe is null) return false;
        if (app.Package.Length > 0)
            return app.Exe.Length == 0 && app.Package.Length <= 130 &&
                Regex.IsMatch(app.Package, @"\A[a-zA-Z0-9.-]{3,50}_[a-zA-Z0-9]{13}![a-zA-Z0-9._-]{1,64}\z");

        string path = app.Exe;
        if (path.Length is < 8 or > 32766 || !char.IsAsciiLetter(path[0]) ||
            path[1] != ':' || path[2] != '\\' || path.AsSpan(3).IndexOfAny(":/*?\"<>|") >= 0 ||
            path.Any(char.IsControl) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            return Path.GetFullPath(path) == path;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static string? VersionedRoot(string exe)
    {
        string name = Path.GetFileNameWithoutExtension(exe);
        if (!Regex.IsMatch(name, @"\A[a-zA-Z0-9][a-zA-Z0-9._-]{0,79}\z") ||
            !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;

        var version = Path.GetDirectoryName(exe);
        if (version is null || !Regex.IsMatch(Path.GetFileName(version), @"\Aapp-[0-9]+(?:\.[0-9]+){1,3}\z"))
            return null;

        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
        return expected.Equals(Path.GetDirectoryName(version), StringComparison.OrdinalIgnoreCase) ? expected : null;
    }

    internal static bool Launch(AppId app)
    {
        if (!IsValid(app)) return false;
        try
        {
            if (app.Package.Length > 0)
            {
                var manager = (IApplicationActivationManager)new ActivationManager();
                try { return manager.ActivateApplication(app.Package, 0, 0, out _) >= 0; }
                finally { Marshal.ReleaseComObject(manager); }
            }

            if (new DriveInfo(app.Exe[..3]).DriveType is not (DriveType.Fixed or DriveType.Removable))
                return false;
            var start = new ProcessStartInfo(app.Exe) { UseShellExecute = false };
            if (VersionedRoot(app.Exe) is { } root && File.Exists(Path.Combine(root, "Update.exe")))
            {
                // Use the app's own launcher so updates can change its versioned subdirectory.
                start.FileName = Path.Combine(root, "Update.exe");
                start.ArgumentList.Add("--processStart");
                start.ArgumentList.Add(Path.GetFileName(app.Exe));
            }
            if (!File.Exists(start.FileName)) return false;
            start.WorkingDirectory = Path.GetDirectoryName(start.FileName)!;
            using var process = Process.Start(start);
            return process is not null;
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException
                                      or InvalidOperationException or COMException or InvalidCastException)
        {
            return false;
        }
    }
}
