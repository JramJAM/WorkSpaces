// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Jam;

internal static class AppIcons
{
    internal static FrameworkElement Badge(Live item, double size)
    {
        var badge = new Border
        {
            Width = size, Height = size, CornerRadius = new(size * .24),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = WorkspacePreview.Initials(item.Name), FontSize = size * .43, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        badge.SetResourceReference(Border.BackgroundProperty, "AccentButtonBackground");
        ((TextBlock)badge.Child).SetResourceReference(TextBlock.ForegroundProperty, "TextOnAccentFillColorPrimaryBrush");
        badge.Loaded += Loaded;
        async void Loaded(object sender, RoutedEventArgs args)
        {
            badge.Loaded -= Loaded;
            if (await LoadAsync(item.App) is not { } icon) return;
            badge.Background = null;
            badge.Child = new Image { Source = icon, Stretch = Stretch.Uniform };
        }
        return badge;
    }

    const int Capacity = 256;
    static readonly Dictionary<string, Task<ImageSource?>> Cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentExclusiveSchedulerPair Workers = new(TaskScheduler.Default, 2);

    internal static Task<ImageSource?> LoadAsync(AppId app)
    {
        if (app.Package != "" || app.Exe is not { Length: > 0 and < 260 } path)
            return Task.FromResult<ImageSource?>(null);

        lock (Cache)
        {
            if (Cache.TryGetValue(path, out var cached)) return cached;
            if (Cache.Count >= Capacity)
            {
                var completed = Cache.FirstOrDefault(entry => entry.Value.IsCompleted).Key;
                if (completed == null) return Task.FromResult<ImageSource?>(null);
                Cache.Remove(completed);
            }
            return Cache[path] = Task.Factory.StartNew(() => Extract(app), CancellationToken.None,
                TaskCreationOptions.RunContinuationsAsynchronously, Workers.ConcurrentScheduler);
        }
    }

    static ImageSource? Extract(AppId app)
    {
        nint icon = 0;
        try
        {
            // Path.GetFullPath in Native.IsValid can expand DOS short names via the file system.
            if (app.Exe.Contains('~') || !Native.IsValid(app) || !IsLocalFile(app.Exe)) return null;
            if (ExtractIconEx(app.Exe, 0, out icon, 0, 1) != 1 || icon == 0) return null;
            var source = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            ArgumentException or InvalidOperationException or NotSupportedException or COMException or
            System.ComponentModel.Win32Exception)
        {
            return null;
        }
        finally
        {
            if (icon != 0) DestroyIcon(icon);
        }
    }

    static bool IsLocalFile(string path)
    {
        // Exclude mapped and substituted drives before querying any file metadata.
        var device = new char[512];
        if (path.Contains('%') || QueryDosDevice(path[..2], device, device.Length) == 0 ||
            !device.AsSpan().StartsWith(@"\Device\HarddiskVolume", StringComparison.OrdinalIgnoreCase) ||
            new DriveInfo(path[..3]).DriveType != DriveType.Fixed) return false;

        // Walk from the root so a junction or cloud placeholder is never traversed.
        const FileAttributes recall = (FileAttributes)(0x40000 | 0x400000);
        const FileAttributes skip = FileAttributes.ReparsePoint | FileAttributes.Offline |
                                    FileAttributes.Device | recall;
        for (int start = 3; ; )
        {
            int end = path.IndexOf('\\', start);
            if (end < 0) return (File.GetAttributes(path) & (skip | FileAttributes.Directory)) == 0;
            if (end == start || path[end - 1] is '.' or ' ' ||
                (File.GetAttributes(path[..end]) & (skip | FileAttributes.Directory)) != FileAttributes.Directory)
                return false;
            start = end + 1;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern uint QueryDosDevice(string name, [Out] char[] target, int size);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint ExtractIconEx(string path, int index, out nint large, nint small, uint count);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint icon);
}
