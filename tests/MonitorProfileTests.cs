// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using Jam;

static partial class Program
{
    static void MonitorProfileTests(string folder)
    {
        var store = new Store(folder);
        var single = new[] { MainScreen };
        var dual = new[] { MainScreen, Left };
        var moved = D with { Bounds = E.Bounds };
        var layout = MonitorProfiles.Create("Plan", [D], true, dual);
        layout = MonitorProfiles.Save(layout, [moved], single);
        store.Save([layout]);
        layout = store.Load().Single();
        Check(MonitorProfiles.Select(layout, [Left, MainScreen]).Windows.Single() == D &&
              MonitorProfiles.Select(layout, single).Windows.Single() == moved && layout.FocusMode,
              "monitor profiles distinguish unused screens, ignore enumeration order and reopen");
        var scaled = MainScreen with { Work = new Box(0, 0, 960, 540) };
        Check(MonitorProfiles.Select(layout, [scaled]).Windows.Single().Map([scaled]).Target ==
              new Box(640, 0, 320, 540), "resolution changes scale the same monitor profile");
        var changed = D with { Minimized = true };
        layout = MonitorProfiles.Save(layout, [changed], [Left, MainScreen]);
        Check(layout.Profiles?.Length == 1 && MonitorProfiles.Select(layout, single).Windows.Single() == moved &&
              MonitorProfiles.Select(layout, dual).Windows.Single() == changed,
              "updating a profile leaves the other arrangement intact");
        Check(MonitorProfiles.Select(layout, [MainScreen, Left, Left with { Id = "third" }]).Windows.Single() == changed,
              "unseen setup selects closest saved profile");
        Check(MonitorProfiles.Select(layout, []).Windows.Single() == changed,
              "without a desktop use the latest arrangement even if it has more displays");
        var original = new MonitorProfile(null, [A, D]);
        var preview = MonitorProfiles.Preview(original, single);
        Check(preview[0].Screen == MainScreen && preview[0].Bounds == A.Map(single).Target &&
              original.Windows[0] == A, "home preview maps missing displays without changing saved positions");
        var migrated = MonitorProfiles.Save(new Layout("Legacy", [A, D]), [moved], single);
        store.Save([migrated]);
        Check(MonitorProfiles.Select(store.Load().Single(), dual).Windows.SequenceEqual([A, D]),
              "saving a new monitor setup keeps legacy positions");
        var path = Path.Combine(folder, "workspaces.json");
        var prior = File.ReadAllBytes(path);
        foreach (var invalid in new MonitorProfile[] {
            new(["main"], [A]), new(["x"], []), new(["x"], [A with { Pid = -1 }]), new(["x", "x"], [B]) })
        {
            try { store.Save([migrated with { Profiles = [invalid] }]); throw new Exception(); }
            catch (InvalidDataException) { }
        }
        Check(prior.SequenceEqual(File.ReadAllBytes(path)), "duplicate or invalid profiles never replace valid data");
    }
}
