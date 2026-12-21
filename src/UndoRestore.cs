// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

namespace Jam;

// One restore, in memory only. Never use application-level matching or launch
// to replace a window that disappeared between Restore and Undo.
internal sealed class UndoRestore(Desktop desktop)
{
    readonly List<Live> pending = [];
    internal bool Available => pending.Count > 0;
    internal void Clear() => pending.Clear();
    internal void Remember(Live window) => pending.Add(window);

    internal async Task<List<Outcome>> Run(IProgress<string> status, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var open = desktop.Scan();
        var displays = desktop.Displays();
        var results = new List<Outcome>();
        foreach (var window in pending.ToArray().Reverse())
        {
            token.ThrowIfCancellationRequested();
            if (!open.Any(window.SameWindow))
            {
                pending.Remove(window);
                results.Add(new(window.Name, false, "Original window no longer available. Skipped."));
                continue;
            }

            status.Report($"Putting {window.Name} back…");
            bool restored;
            try
            {
                restored = await desktop.PutBack(window, displays, token);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { restored = false; }

            if (restored) pending.Remove(window);
            results.Add(new(window.Name, restored, restored ? "Previous layout restored" :
                "Couldn't confirm the previous layout. Try Undo again from the workspace list."));
        }
        return results;
    }
}
