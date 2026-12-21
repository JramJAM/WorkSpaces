// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

internal class Desktop
{
    internal virtual Live[] Scan() => Native.Scan();
    internal virtual Display[] Displays() => Native.Displays();
    internal virtual bool CanMinimize(Live window) => Native.CanMinimize(window);
    internal virtual Task<bool> Minimize(Live window, CancellationToken token) =>
        Native.FocusMinimize(window, token);
    internal virtual Task<bool> PutBack(Live window, Display[] displays, CancellationToken token)
    {
        // Keep the exact rectangle, including off-screen edges, unless the
        // display has changed since the snapshot.
        bool unchanged = displays.Any(d => d.Id == window.Screen.Id && d.Work == window.Screen.Work);
        if (unchanged && window.NormalPlacement is { } normal)
            return Native.UndoMaximizeAsync(window, normal, token);
        var target = unchanged ? window.Bounds : window.Map(displays).Target;
        return Place(window, target, window.Maximized, window.Minimized, token);
    }
    internal virtual bool Launch(AppId app) => Native.Launch(app);
    internal virtual Task<bool> Place(Live window, Box box, bool maximize, bool minimize, CancellationToken token) =>
        Native.PlaceAsync(window, box, maximize, token, minimize);
}

internal record Outcome(string Name, bool Placed, string Message);

// Keep exact matches even when several windows belong to one application.
// If identity has expired, only a one-to-one match is safe.
internal static class Matching
{
    internal static (Layout Updated, int Matched) QuickUpdate(Layout layout, Live[] open)
    {
        var matches = Pair(layout.Windows, open);
        if (matches.Count == 0) return (layout, 0);
        var windows = layout.Windows.Select(saved => matches.TryGetValue(saved, out var current)
            ? current with { Name = saved.Name, NormalPlacement = null } : saved).ToArray();
        return (layout with { Windows = windows }, matches.Count);
    }

    internal static Dictionary<Live, Live> Pair(IEnumerable<Live> saved, Live[] open)
    {
        var pairs = new Dictionary<Live, Live>();
        var repeated = open.GroupBy(w => w.Handle).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var group in saved.GroupBy(w => w.App.Key, StringComparer.OrdinalIgnoreCase))
        {
            var pool = open.Where(group.First().SameApp).ToList();
            // Leave duplicate identities unresolved, even when their saved positions differ.
            foreach (var identity in group.GroupBy(w => (w.Handle, w.Pid, w.Started)))
            {
                if (identity.Count() != 1 || repeated.Contains(identity.Key.Handle)) continue;
                var item = identity.Single();
                if (pool.FirstOrDefault(item.SameWindow) is not { } exact) continue;
                pairs[item] = exact;
                pool.Remove(exact);
            }
            var left = group.Where(w => !pairs.ContainsKey(w)).ToArray();
            if (pool.Count == 1 && left.Length == 1 && !repeated.Contains(pool[0].Handle))
                pairs[left[0]] = pool[0];
        }
        return pairs;
    }
}

internal sealed class Restore(Desktop desktop, int attempts = 48, int interval = 500)
{
    internal UndoRestore Undo { get; } = new(desktop);
    internal List<Outcome> FocusResults { get; } = [];

    internal async Task<List<Outcome>> Run(Layout layout, IProgress<string> status, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var before = desktop.Scan();
        Undo.Clear();
        FocusResults.Clear();
        var results = new List<Outcome>();
        var pending = layout.Windows.ToList();
        var launched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, Live>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<long>();

        for (int round = 0; pending.Count > 0 && round <= attempts; round++)
        {
            token.ThrowIfCancellationRequested();
            var open = (round == 0 ? before : desktop.Scan()).Where(w => !used.Contains(w.Handle)).ToArray();
            var matches = Matching.Pair(pending, open);
            foreach (var item in pending.ToArray())
            {
                token.ThrowIfCancellationRequested();
                string key = item.App.Key;
                void Finish(bool placed, string message)
                {
                    results.Add(new(item.Name, placed, message));
                    pending.Remove(item);
                }
                try
                {
                    if (matches.TryGetValue(item, out var live))
                    {
                        // Allow the main window to settle after a splash screen.
                        if (launched.Contains(key) && round < attempts &&
                            (!seen.TryGetValue(key, out var previous) || !previous.SameWindow(live)))
                        {
                            seen[key] = live;
                            continue;
                        }
                        status.Report($"Positioning {item.Name}…");
                        var (box, fallback) = item.Map(desktop.Displays());
                        used.Add(live.Handle);
                        // Record before the first native call, which can partially succeed
                        // even if verification fails or the user cancels.
                        if (round == 0) Undo.Remember(live);
                        bool placed = await desktop.Place(live, box, item.Maximized, item.Minimized, token);
                        Finish(placed, !placed ? "Couldn't confirm placement. Check size or permissions." :
                            item.Minimized ? (fallback ? "Minimized. Will open on the main display." : "Minimized") :
                            fallback ? "Saved display missing. Moved to the main display." :
                            launched.Contains(key) ? "Opened and positioned" : "Positioned");
                    }
                    else if (open.Any(item.SameApp) || layout.Windows.Count(item.SameApp) > 1)
                    {
                        Finish(false, "No unique match. Arrange the windows and update this workspace.");
                    }
                    else if (!launched.Contains(key))
                    {
                        status.Report($"Opening {item.Name}…");
                        if (await Task.Run(() => desktop.Launch(item.App), token).WaitAsync(TimeSpan.FromSeconds(8), token))
                            launched.Add(key);
                        else Finish(false, "Couldn't open. Start the app manually and update this workspace.");
                    }
                    else if (round == attempts)
                        Finish(false, "No window appeared. Check the system tray, then try again.");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception) { Finish(false, "App unavailable. Open it manually and retry."); }
            }
            if (pending.Count > 0)
            {
                status.Report("Waiting for " + string.Join(", ", pending.Select(w => w.Name)) + "…");
                await Task.Delay(interval, token);
            }
        }
        if (layout.FocusMode && results.Any(r => r.Placed))
            await Focus(layout, before, used, status, token);
        return results;
    }

    async Task Focus(Layout layout, Live[] before, HashSet<long> used, IProgress<string> status,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var current = desktop.Scan();
        // Protect all candidates for unresolved members. Only minimize extra
        // windows of a workspace app when every member has been identified.
        var unresolved = layout.Windows.GroupBy(w => w.App.Key, StringComparer.OrdinalIgnoreCase)
            .Where(g => before.Count(w => used.Contains(w.Handle) && g.First().SameApp(w)) < g.Count())
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var window in before)
        {
            token.ThrowIfCancellationRequested();
            if (window.Minimized || used.Contains(window.Handle) || unresolved.Contains(window.App.Key) ||
                !current.Contains(window) || !desktop.CanMinimize(window)) continue;
            status.Report($"Minimizing {window.Name}…");
            Undo.Remember(window);
            bool minimized;
            try { minimized = await desktop.Minimize(window, token); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { minimized = false; }
            FocusResults.Add(new(window.Name, minimized, minimized ? "Minimized by Focus mode" :
                "Focus mode couldn't confirm minimization."));
        }
    }
}
