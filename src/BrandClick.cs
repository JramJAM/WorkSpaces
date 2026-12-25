// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;

namespace Jam;

internal static class AppLicense
{
    internal const string Title = "JAM WorkSpaces — License";
    internal static readonly string Text = Read();

    static string Read()
    {
        using var reader = new StreamReader(typeof(AppLicense).Assembly.GetManifestResourceStream("Jam.LICENSE")!);
        return reader.ReadToEnd();
    }
}

// Coordinates are logical pixels from the upper-left corner of the client area.
internal sealed class CornerClick
{
    double startX, startY;
    internal bool Active { get; private set; }

    static bool Inside(double x, double y) => x is >= 0 and < 8 && y is >= 0 and < 8;

    internal bool Begin(double x, double y, bool eligible)
    {
        startX = x;
        startY = y;
        Active = !Active && eligible && Inside(x, y);
        return Active;
    }

    internal void Move(double x, double y, bool eligible)
    {
        if (!eligible || !Inside(x, y) || Math.Abs(x - startX) >= 4 || Math.Abs(y - startY) >= 4)
            Cancel();
    }

    internal bool End(double x, double y, bool eligible)
    {
        Move(x, y, eligible);
        bool open = Active;
        Cancel();
        return open;
    }

    internal void Cancel() => Active = false;
}
