// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jam;

internal sealed partial class GnomeDesktop : Desktop
{
    internal delegate AppId? Identify(int pid, out long started);
    readonly Func<string, string, string?> call;
    readonly Identify identify;

    internal GnomeDesktop() : this(GnomeBus.Call, Native.Identity) { }

    internal GnomeDesktop(Func<string, string, string?> call, Identify identify)
    {
        this.call = call;
        this.identify = identify;
    }

    enum Session { New, Ready, Closed }
    volatile Session session;
    volatile Display[] cached = [];
    internal bool Connected => session == Session.Ready;
    internal bool Disconnected => session == Session.Closed;
    internal Display[] CachedDisplays => Connected ? [.. cached] : [];

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    sealed record Reply(bool Ok, string? Reason = null);
    sealed record Monitor(string Id, bool Primary, int X, int Y, int W, int H);
    sealed record Window(long Id, int Pid, int Monitor, int X, int Y, int W, int H,
        bool Maximized, bool Minimized, bool CanMinimize);
    sealed record Snapshot(int Workspace, Monitor[] Displays, Window[] Windows);

    // Keep the workspace and monitor topology tied to the exact object
    // scanned for Restore/Undo. A saved layout alone never grants control.
    sealed record Source(int Workspace, Display[] Screens)
    {
        internal Box? Normal { get; set; }
    }
    readonly ConditionalWeakTable<Live, Source> sources = new();

    internal void Revoke()
    {
        session = Session.Closed;
        cached = [];
    }

    InvalidOperationException Disconnect()
    {
        Revoke();
        return new("GNOME window access ended. Reconnect to the JAM WorkSpaces extension.");
    }

    T Request<T>(string method, string input) where T : class
    {
        try
        {
            if (call(method, input) is { } text && JsonSerializer.Deserialize<T>(text, Json) is { } result)
                return result;
        }
        catch (Exception e) when (e is JsonException or DllNotFoundException or EntryPointNotFoundException) { }
        throw Disconnect();
    }

    internal bool Connect(string code)
    {
        if (session != Session.New || code.Length != 6 || !code.All(char.IsAsciiDigit)) return false;
        try
        {
            if (Request<Reply>("Connect", code) is not { Ok: true, Reason: null }) throw Disconnect();
        }
        catch (InvalidOperationException) { return false; }
        try
        {
            Read();
            session = Session.Ready;
            return true;
        }
        catch (InvalidOperationException) { Release(); return false; }
    }

    internal bool Release()
    {
        Revoke();
        try { return Request<Reply>("Disconnect", "") is { Ok: true, Reason: null }; }
        catch (InvalidOperationException) { return false; }
    }

    (Snapshot Data, Display[] Screens) Read()
    {
        var data = Request<Snapshot>("Snapshot", "");
        if (data.Workspace < 0 || data.Displays.Length is < 1 or > 128 ||
            data.Displays.Any(d => d == null || string.IsNullOrWhiteSpace(d.Id) || d.Id.Length > 512 ||
                !new Box(d.X, d.Y, d.W, d.H).Valid) || data.Displays.Count(d => d.Primary) != 1 ||
            data.Windows.Length > 4096 || data.Windows.Any(w => w == null || w.Id is <= 0 or > uint.MaxValue ||
                w.Pid <= 0 || w.Monitor < 0 || w.Monitor >= data.Displays.Length || !new Box(w.X, w.Y, w.W, w.H).Valid) ||
            data.Windows.DistinctBy(w => w.Id).Count() != data.Windows.Length) throw Disconnect();

        var screens = data.Displays.Select((d, i) => new Display(
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(d.Id))),
            $"Display {i + 1}", new(d.X, d.Y, d.W, d.H), d.Primary)).ToArray();
        if (!MonitorProfiles.Identifiable(screens)) throw Disconnect();
        cached = screens;
        return (data, screens);
    }

    (Snapshot Data, Display[] Screens) Refresh() =>
        Connected ? Read() : throw new InvalidOperationException("Connect to the JAM WorkSpaces extension first.");

    internal override Display[] Displays() => [.. Refresh().Screens];
    internal override bool Launch(AppId app) => false;

    Live? Inspect(Window window, Display[] screens)
    {
        if (window.Pid == Environment.ProcessId || window.W < 48 || window.H < 32 ||
            identify(window.Pid, out long started) is not { } app || started <= 0) return null;
        // GNOME stable sequence numbers must never collide with X11 IDs.
        return new(app, Path.GetFileName(app.Exe), -window.Id, window.Pid, started,
            screens[window.Monitor], new(window.X, window.Y, window.W, window.H), window.Maximized, window.Minimized);
    }

    internal override Live[] Scan()
    {
        var (data, screens) = Refresh();
        var list = new List<Live>();
        foreach (var window in data.Windows)
        {
            if (Inspect(window, screens) is not { } item) continue;
            sources.Add(item, new(data.Workspace, screens));
            list.Add(item);
        }
        return list.ToArray();
    }

    sealed record Observed(Live Item, bool CanMinimize);

    Observed? Current(Live original, Source source)
    {
        var (data, screens) = Refresh();
        if (data.Workspace != source.Workspace || !screens.SequenceEqual(source.Screens) ||
            data.Windows.FirstOrDefault(w => -w.Id == original.Handle && w.Pid == original.Pid) is not { } window ||
            Inspect(window, screens) is not { } item || !original.SameWindow(item) || item.App != original.App)
            return null;
        return new(item, window.CanMinimize && !item.Minimized);
    }
}
