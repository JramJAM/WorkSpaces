// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using Jam;

static partial class Program
{
    static async Task RestoreTests()
    {
        var progress = new Progress<string>();
        var moved = A with { Bounds = B.Bounds };
        var small = B with { Minimized = true };
        var other = A with { Handle = 32 };
        var fake = new Fake { Open = [moved, small, C, other] };
        var restore = new Restore(fake, 1, 1);
        await restore.Run(new("Default", [A]), progress, default);
        Check(fake.Focused.Count == 0, "default restore never minimizes unrelated windows");
        await restore.Run(new("Focus", [A], true), progress, default);
        Check(fake.Focused.SequenceEqual([C, other]), "focus protects members and previously minimized windows");
        fake.Open = [moved, small, C with { Started = 444 }, other];
        fake.Placements.Clear();
        var undone = await restore.Undo.Run(progress, default);
        Check(undone.Count == 3 && undone.Count(r => r.Placed) == 2 && !restore.Undo.Available &&
              fake.Launches == 0 && fake.Placements.SequenceEqual([other, moved]),
              "undo skips recycled identities, including reused handles, without opening apps");

        fake.Open = [other, other with { Handle = 33 }, B, D];
        fake.Focused.Clear();
        await restore.Run(new("Ambiguous", [A, B], true), progress, default);
        Check(fake.Focused.SequenceEqual([D]), "focus protects ambiguous candidates in a partial restore");
        fake.Focused.Clear();
        await restore.Run(new("Failed", [A], true), progress, default);
        Check(fake.Focused.Count == 0 && !restore.Undo.Available, "no minimization after failed restore");

        fake.Open = [A, E];
        await restore.Run(new("Failed focus", [A], true), progress, default);
        Check(!restore.FocusResults.Single().Placed, "focus failures are reported");
        await restore.Undo.Run(progress, default);
        fake.Placements.Clear();
        await restore.Undo.Run(progress, default);
        Check(fake.Placements.SequenceEqual([E]), "retry only unconfirmed undo placements");

        using var stop = new CancellationTokenSource();
        fake.Open = [A, B, C];
        fake.Stop = stop;
        try { await restore.Run(new("Cancel", [A], true), progress, stop.Token); throw new Exception(); }
        catch (OperationCanceledException) { }
        fake.Placements.Clear();
        await restore.Undo.Run(progress, default);
        Check(fake.Placements.SequenceEqual([B, A]), "canceled focus keeps partial undo without touching later windows");

        fake.Stop = null;
        await restore.Run(new("Multiple", [A, B, C]), progress, default);
        using var pause = new CancellationTokenSource();
        fake.StopAfterPlace = pause;
        try { await restore.Undo.Run(progress, pause.Token); throw new Exception(); }
        catch (OperationCanceledException) { }
        fake.StopAfterPlace = null;
        fake.Placements.Clear();
        await restore.Undo.Run(progress, default);
        Check(fake.Placements.SequenceEqual([B, A]) && !restore.Undo.Available,
              "resuming canceled undo leaves already restored windows alone");
    }
}
