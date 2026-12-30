// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;

namespace Jam;

internal static class FileAccessPolicy
{
    internal const UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    internal static FileStream CreateTemporary(string path)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = PrivateFile;
        return new FileStream(path, options);
    }

    // Atomic replacement would replace a symbolic link itself, unlike opening it for writing.
    internal static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget != null || new DirectoryInfo(path).LinkTarget != null)
            throw new IOException("Choose the actual file or folder instead of a symbolic link.");
    }

    internal static bool SamePath(string first, string second)
    {
        first = Path.GetFullPath(first);
        second = Path.GetFullPath(second);
        if (OperatingSystem.IsWindows()) return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        if (first == second) return true;
        if (Path.GetFileName(first) != Path.GetFileName(second)) return false;
        return ResolveDirectory(first) == ResolveDirectory(second);
    }

    // An export through an alias of the containing directory must not replace the working file.
    private static string ResolveDirectory(string path)
    {
        string current = "/";
        foreach (string component in Path.GetDirectoryName(path)!.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = new DirectoryInfo(Path.Combine(current, component));
            current = directory.LinkTarget == null ? directory.FullName :
                directory.ResolveLinkTarget(true)?.FullName ?? throw new IOException("The directory link changed.");
        }
        return current;
    }
}
