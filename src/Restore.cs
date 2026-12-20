namespace Jam;

internal class Desktop
{
    internal virtual Live[] Scan() => Native.Scan();
    internal virtual Display[] Displays() => Native.Displays();
    internal virtual bool Launch(AppId app) => Native.Launch(app);
    internal virtual Task<bool> Place(Live window, Box box, bool maximize, bool minimize, CancellationToken token) =>
        Native.PlaceAsync(window, box, maximize, token, minimize);
}

internal record Outcome(string Name, bool Placed, string Message);

// Keep exact matches even when several windows belong to one application.
// If identity has expired, only a one-to-one match is safe.
internal static class Matching
{
    internal static Dictionary<Live, Live> Pair(IEnumerable<Live> saved, Live[] open)
    {
        var pairs = new Dictionary<Live, Live>();
        foreach (var group in saved.GroupBy(w => w.App.Key, StringComparer.OrdinalIgnoreCase))
        {
            var pool = open.Where(group.First().SameApp).ToList();
            foreach (var item in group)
            {
                if (pool.FirstOrDefault(item.SameWindow) is not { } exact) continue;
                pairs[item] = exact;
                pool.Remove(exact);
            }
            var left = group.Where(w => !pairs.ContainsKey(w)).ToArray();
            if (pool.Count == 1 && left.Length == 1) pairs[left[0]] = pool[0];
        }
        return pairs;
    }
}

internal sealed class Restore(Desktop desktop, int attempts = 48, int interval = 500)
{
    internal async Task<List<Outcome>> Run(Layout layout, IProgress<string> status, CancellationToken token)
    {
        var results = new List<Outcome>();
        var pending = layout.Windows.ToList();
        var launched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, Live>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<long>();

        for (int round = 0; pending.Count > 0 && round <= attempts; round++)
        {
            token.ThrowIfCancellationRequested();
            var open = desktop.Scan().Where(w => !used.Contains(w.Handle)).ToArray();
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
                            (!seen.TryGetValue(key, out var previous) || previous.Handle != live.Handle))
                        {
                            seen[key] = live;
                            continue;
                        }
                        status.Report($"Positioning {item.Name}…");
                        var (box, fallback) = item.Map(desktop.Displays());
                        used.Add(live.Handle);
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
        return results;
    }
}
