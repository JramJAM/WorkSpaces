// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using Jam;

static partial class Program
{
    static class MatchingTests
    {
        internal static void Run()
        {
            var sibling = A with { Handle = 10 };
            var moved = A with { Screen = MainScreen, Bounds = D.Bounds, Maximized = true, Minimized = true };
            var reopened = A with { Handle = 11, Pid = 11, Started = 11, Bounds = B.Bounds, Name = "New label" };
            var saved = new Layout("Studio", [sibling, B, A], true);
            var (updated, matched) = Matching.QuickUpdate(saved, [C, reopened, moved]);
            Check(matched == 2 && updated.Name == saved.Name && updated.FocusMode &&
                  updated.Windows.SequenceEqual([reopened with { Name = sibling.Name }, B, moved]) &&
                  saved.Windows.SequenceEqual([sibling, B, A]),
                  "quick update resolves exact matches first, preserves missing members, order and original layout");

            var extra = reopened with { Handle = 12 };
            var partialUpdate = Matching.QuickUpdate(saved, [extra, moved, reopened]);
            Check(partialUpdate.Matched == 1 && partialUpdate.Updated.Windows.SequenceEqual([sibling, B, moved]),
                  "quick update skips ambiguous windows without losing an exact match");
            Check(Matching.QuickUpdate(saved, [reopened]).Matched == 0 &&
                  Matching.QuickUpdate(saved, []).Updated == saved,
                  "quick update never guesses between saved members or clears a missing workspace");

            Check(Matching.Pair([A, A], [moved]).Count == 0 &&
                  Matching.Pair([A, moved, sibling], [moved, reopened, sibling]).Single().Key == sibling,
                  "duplicate saved identities stay unresolved, including entries with different geometry");
            Check(Matching.Pair([A], [moved, A]).Count == 0 &&
                  Matching.Pair([A], [reopened, reopened with { App = B.App }]).Count == 0,
                  "duplicate open handles cannot be assigned by exact or fallback matching");
            Check(Matching.Pair([A], [A with { Started = 99 }, reopened]).Count == 0,
                  "reused handle and process ID do not identify a restarted window");
        }
    }
}
