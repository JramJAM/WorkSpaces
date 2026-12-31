// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Text.Json;

namespace Jam;

internal static class GnomeTests
{
    const string Approved = """{"ok":true}""";
    const string Denied = """{"ok":false,"reason":"denied"}""";
    const string Code = "017362";
    static readonly Box Primary = new(0, 32, 1280, 928);
    static readonly Box Target = new(-860, 112, 580, 420);

    static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }

    sealed class Client(int id, Box frame)
    {
        internal readonly int Id = id;
        internal int Pid = int.MaxValue - id;
        internal Box Normal = frame;
        internal bool Maximized, Minimized;
        internal bool CanMinimize = true;
        internal object Snapshot()
        {
            var box = Maximized ? Primary : Normal;
            return new
            {
                id = Id, pid = Pid, monitor = box.X < 0 ? 1 : 0,
                x = box.X, y = box.Y, w = box.W, h = box.H,
                minimized = Minimized, maximized = Maximized, canMinimize = CanMinimize
            };
        }
    }

    sealed class Shell
    {
        internal readonly Client First = new(1, new(40, 66, 500, 340));
        internal readonly Client Second = new(2, new(560, 66, 500, 340));
        internal int Workspace = 2, Height = Primary.H, Changes;
        internal long Started = 100;
        internal string Executable = "/usr/bin/fixture";
        internal bool Revoked, Ignore;
        internal string? Failure;
        internal Action? OnChange;
        internal AppId? Identify(int pid, out long started)
        {
            started = Started;
            return pid == First.Pid || pid == Second.Pid ? new(Executable, "") : null;
        }

        internal string Call(string method, string input)
        {
            if (Revoked) return Denied;
            if (method == "Connect") return input == Code ? Approved : Denied;
            if (method == "Disconnect") { Revoked = true; return Approved; }
            if (method == "Snapshot")
            {
                Check(input == "", "Snapshot takes no parameters");
                return JsonSerializer.Serialize(new
                {
                    workspace = Workspace,
                    displays = new[]
                    {
                        new { id = "DP-1", primary = true, x = 0, y = 32, w = 1280, h = Height },
                        new { id = "DP-2", primary = false, x = -960, y = 32, w = 960, h = 900 }
                    },
                    windows = new[] { First.Snapshot(), Second.Snapshot(),
                        new Client(3, Primary).Snapshot(), new Client(4, Primary) { Pid = Environment.ProcessId }.Snapshot() }
                });
            }
            Check(method == "Change", "Unexpected method");
            Changes++;
            using var json = JsonDocument.Parse(input);
            var change = json.RootElement;
            int Read(string key) => change.GetProperty(key).GetInt32();
            var item = Read("id") == First.Id ? First : Second;
            Check(Read("id") == item.Id && Read("pid") == item.Pid && Read("workspace") == Workspace,
                "Wrong window, process or workspace");
            var action = change.GetProperty("action").GetString();
            Check(change.EnumerateObject().Count() == (action == "move" ? 8 : 4), "Unexpected request fields");
            if (Failure != null) return Failure;
            if (Ignore) return Approved;
            switch (action)
            {
                case "move": item.Normal = new(Read("x"), Read("y"), Read("w"), Read("h")); break;
                case "show": item.Minimized = false; break;
                case "minimize": item.Minimized = true; break;
                case "maximize": item.Maximized = true; break;
                case "unmaximize": item.Maximized = false; break;
                default: throw new InvalidOperationException("Unknown action");
            }
            OnChange?.Invoke();
            return Approved;
        }

        internal GnomeDesktop Connect()
        {
            var desktop = new GnomeDesktop(Call, Identify);
            Check(desktop.Connect(Code) && desktop.Connected && !desktop.Disconnected, "Approval failed");
            return desktop;
        }
    }

    internal static GnomeDesktop ApprovedDesktop() => new Shell().Connect();

    internal static async Task Run()
    {
        var shell = new Shell();
        var unapproved = new GnomeDesktop(shell.Call, shell.Identify);
        Check(!unapproved.Connect("12345x") && !unapproved.Connected && !unapproved.Disconnected,
            "Invalid approval code accepted");
        Check(!unapproved.Connect("000000") && unapproved.Disconnected, "Rejected connection accepted");
        foreach (var invalid in new[] { null, Denied, "{}", "not JSON", """{"workspace":0,"displays":[],"windows":[]}""" })
        {
            var broken = new GnomeDesktop((method, _) => method == "Connect" ? Approved : invalid, shell.Identify);
            Check(!broken.Connect(Code) && broken.Disconnected && broken.CachedDisplays.Length == 0,
                "Bad initial snapshot did not fail closed");
        }

        var desktop = shell.Connect();
        var screens = desktop.CachedDisplays;
        Check(screens.Length == 2 && screens[0].Work == Primary && screens[0].Primary &&
            screens[1].Work.X == -960 && screens.All(s => s.Id.Length == 64) &&
            MonitorProfiles.Identifiable(screens), "Invalid monitor mapping");
        var open = desktop.Scan();
        var first = open[0];
        Check(open.Length == 2 && first.Handle == -1 && first.Started == shell.Started &&
            first.Name == "fixture" && !desktop.Launch(first.App), "Untrusted window or launcher");
        var token = CancellationToken.None;
        Task<bool> Move() => desktop.Place(first, Target, false, false, token);
        shell.Started++;
        Check(!await Move(), "Reused process accepted");
        shell.Started--;
        shell.Executable = "/usr/bin/other";
        Check(!await Move(), "Replaced executable accepted");
        shell.Executable = first.App.Exe;
        shell.Workspace++;
        Check(!await Move(), "Workspace change ignored");
        shell.Workspace--;
        shell.Height--;
        Check(!await Move(), "Monitor change ignored");
        shell.Height++;
        shell.First.Pid--;
        Check(!await Move(), "Window owner change ignored");
        shell.First.Pid++;
        shell.First.CanMinimize = false;
        Check(!desktop.CanMinimize(first) && !await desktop.Minimize(first, token), "Disallowed minimize");
        shell.First.CanMinimize = true;
        Check(!await desktop.Minimize(first with { }, token) && shell.Changes == 0, "Unverified change request");
        shell.Failure = """{"ok":false,"reason":"stale"}""";
        Check(!await Move() && desktop.Connected, "Stale window mishandled");
        shell.Failure = null;
        shell.Ignore = true;
        Check(!await Move(), "Acknowledgement accepted without observing placement");
        shell.Ignore = false;

        var restore = new Restore(desktop, 0);
        var progress = new Progress<string>();
        var layout = MonitorProfiles.Create("Fixture", [first with { Screen = screens[1], Bounds = Target }], true, screens);
        var applied = await restore.Run(layout, progress, token);
        Check(applied is [{ Placed: true }] && restore.FocusResults is [{ Placed: true }] &&
            desktop.Scan()[0].Bounds == Target && shell.Second.Minimized, "Apply or Focus failed");
        var undone = await restore.Undo.Run(progress, token);
        Check(undone.Count == 2 && undone.All(r => r.Placed) && desktop.Scan().SequenceEqual(open), "Undo failed");

        shell.First.Minimized = shell.First.Maximized = true;
        var maximized = desktop.Scan()[0];
        Check(await desktop.Place(maximized, Target, false, true, token) && shell.First.Minimized &&
            !shell.First.Maximized && shell.First.Normal == Target, "Minimized restore failed");
        Check(await desktop.PutBack(maximized, screens, token) && desktop.Scan()[0] == maximized &&
            shell.First.Normal == first.Bounds, "Lost normal bounds behind maximized Undo");
        using var cancelled = new CancellationTokenSource();
        shell.OnChange = cancelled.Cancel;
        int before = shell.Changes;
        try
        {
            await desktop.Place(desktop.Scan()[0], Target, false, false, cancelled.Token);
            throw new InvalidOperationException("Cancellation ignored");
        }
        catch (OperationCanceledException) { }
        Check(shell.Changes == before + 1, "Sent changes after cancellation");
        shell.OnChange = null;
        shell.Failure = Denied;
        try { await Move(); }
        catch (InvalidOperationException) { }
        Check(desktop.Disconnected && !desktop.Connected && desktop.CachedDisplays.Length == 0 &&
            !desktop.Connect(Code), "Revoked connection retained");
        var again = shell.Connect();
        shell.Revoked = true;
        try { again.Scan(); }
        catch (InvalidOperationException) { }
        Check(again.Disconnected && again.CachedDisplays.Length == 0, "Denied snapshot did not revoke access");
        shell.Revoked = false;
        var final = shell.Connect();
        Check(final.Release() && shell.Revoked && final.Disconnected && final.CachedDisplays.Length == 0,
            "Disconnect did not revoke access");
        Console.WriteLine("GNOME simulated access, capture, identity, placement, Focus, Undo and revocation passed.");
    }
}
