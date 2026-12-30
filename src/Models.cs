// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Text.Json;

namespace Jam;

internal record Box(int X, int Y, int W, int H)
{
    internal bool Valid => Math.Abs((long)X) <= 1_000_000 && Math.Abs((long)Y) <= 1_000_000 &&
                           W is > 0 and <= 100_000 && H is > 0 and <= 100_000;
}

internal record Display(string Id, string Label, Box Work, bool Primary)
{
    // Live desktop geometry for the editor. Saved positions only depend on Work.
    internal Box? MonitorBounds { get; init; }
    internal Box Bounds => MonitorBounds ?? Work;
}

internal record AppId(string Exe, string Package)
{
    internal static StringComparer Comparer => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    internal string Key => Package.Length > 0 ? Package : Native.VersionedRoot(Exe) ?? Exe;
}

internal record Live(AppId App, string Name, long Handle, int Pid, long Started,
                     Display Screen, Box Bounds, bool Maximized, bool Minimized)
{
    // Windows keeps a separate normal rectangle behind a maximized window.
    // It is only needed for undo in the current session.
    [System.Text.Json.Serialization.JsonIgnore]
    public Box? NormalPlacement { get; init; }

    internal bool SameApp(Live other) => AppId.Comparer.Equals(App.Key, other.App.Key);
    internal bool SameWindow(Live other) => SameApp(other) && Pid == other.Pid &&
        Handle == other.Handle && Started == other.Started && Started > 0;

    internal string StateLabel => Minimized
        ? Maximized ? "Minimized (opens maximized)" : "Minimized"
        : Maximized ? "Maximized" : "Normal";

    internal string LocationSummary
    {
        get
        {
            if (Maximized) return Minimized ? $"{Screen.Label}  ·  Minimized (opens maximized)" :
                $"{Screen.Label}  ·  Maximized";
            var area = Screen.Work;
            double center = (Bounds.X - area.X + Bounds.W * .5) / area.W;
            var side = center < .39 ? "Left" : center > .61 ? "Right" : "Center";
            var state = Minimized ? "Minimized" : "Visible";
            return $"{Screen.Label}  ·  {state}  ·  {side}";
        }
    }

    internal string Position => Maximized ? LocationSummary : $"{LocationSummary}  ·  {Bounds.W} × {Bounds.H}";

    internal (Box Target, bool Fallback) Map(Display[] screens)
    {
        var matching = screens.FirstOrDefault(s => s.Id == Screen.Id);
        var area = (matching ?? screens.FirstOrDefault(s => s.Primary) ?? screens.First()).Work;
        var old = Screen.Work;
        if (Maximized && !Minimized) return (area, matching == null);
        // Map both edges so adjacent windows share the same rounding boundary.
        int X(int x) => area.X + (int)Math.Round((x - old.X) * (double)area.W / old.W);
        int Y(int y) => area.Y + (int)Math.Round((y - old.Y) * (double)area.H / old.H);
        int x = X(Bounds.X), y = Y(Bounds.Y);
        int w = Math.Clamp(X(Bounds.X + Bounds.W) - x, 1, area.W);
        int h = Math.Clamp(Y(Bounds.Y + Bounds.H) - y, 1, area.H);
        return (new(Math.Clamp(x, area.X, area.X + area.W - w),
                    Math.Clamp(y, area.Y, area.Y + area.H - h), w, h), matching == null);
    }
}

internal record Layout(string Name, Live[] Windows, bool FocusMode = false,
    string[]? Monitors = null, MonitorProfile[]? Profiles = null);
internal record Library(int Version, Layout[] Layouts);

internal sealed class Store(string folder, string? defaultThemes = null)
{
    internal static string DefaultFolder => OperatingSystem.IsWindows() ? ProfileFolder(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify))
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), "jam-workspaces");

    // Reuse the original profile in place so upgrades and rollbacks share one file.
    internal static string ProfileFolder(string localData)
    {
        var current = Path.Combine(localData, "JAM WorkSpaces");
        var legacy = Path.Combine(localData, "JAM Workspace");
        static bool HasData(string directory) =>
            File.Exists(Path.Combine(directory, "workspaces.json")) ||
            File.Exists(Path.Combine(directory, "workspaces.json.bak"));
        return !HasData(current) && HasData(legacy) ? legacy : current;
    }

    internal string FolderName => Path.GetFileName(folder);
    internal PaletteLibrary Appearance => field ??= new(folder, defaultThemes);

    internal static bool IsLocalProfile(string location)
    {
        if (!Path.IsPathFullyQualified(location)) return false;
        if (!OperatingSystem.IsWindows())
            return !(Path.TrimEndingDirectorySeparator(Path.GetFullPath(location)) + "/")
                .StartsWith(AppContext.BaseDirectory, StringComparison.Ordinal);
        if (!char.IsAsciiLetter(location[0])) return false;
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(location)) + Path.DirectorySeparatorChar;
        return !path.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase) &&
            new DriveInfo(path[..3]).DriveType == DriveType.Fixed;
    }
    readonly string path = Path.Combine(folder, "workspaces.json");

    static void Validate(Layout[] layouts)
    {
        if (layouts.Length > 250 || layouts.Any(l => l.Name.Length is < 1 or > 64 ||
            l.Name != l.Name.Trim() || l.Name.Any(char.IsControl) || !MonitorProfiles.Valid(l) ||
            MonitorProfiles.All(l).Any(profile => profile.Windows.Length is < 1 or > 64 ||
            profile.Windows.Any(w => string.IsNullOrWhiteSpace(w.Name) || w.Name.Length > 256 ||
                w.Name.Any(char.IsControl) || w.Screen.Id.Length is < 1 or > 512 ||
                w.Screen.Label.Length is < 1 or > 128 || w.Handle == 0 || w.Pid < 1 ||
                !w.Bounds.Valid || !w.Screen.Work.Valid || !Native.IsValid(w.App)))) ||
            layouts.DistinctBy(l => l.Name, StringComparer.OrdinalIgnoreCase).Count() != layouts.Length)
            throw new InvalidDataException();
    }

    internal Layout[] Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > 32_000_000) throw new InvalidDataException();
            var data = JsonSerializer.Deserialize<Library>(file);
            if (data?.Version != 1) throw new InvalidDataException();
            Validate(data.Layouts);
            return data.Layouts;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return []; }
    }

    internal void Save(Layout[] layouts)
    {
        Validate(layouts);
        Directory.CreateDirectory(folder);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, new Library(1, layouts));
                if (file.Length > 32_000_000) throw new InvalidDataException();
                file.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
}
