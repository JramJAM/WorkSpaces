// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

#if WINDOWS
using System.Windows;
#endif
using Jam;
using Geometry = Jam.VisualEditorGeometry;

static partial class Program
{
    // Synthetic application identities and saved bounds only. Both renderers
    // exercise the same layouts, including closed apps and multiple profiles.
    static Layout[] GallerySamples()
    {
        Display[] screens = [MainScreen, Left];
        Live[] Split(int preset, params Live[] windows) =>
            VisualEditor.Presets[preset].Split(MainScreen.Work).Select((box, i) => windows[i] with
            { Screen = MainScreen, Bounds = box, Maximized = false }).ToArray();
        var research = MonitorProfiles.Create("Research", Split(2, D, C, E), true, screens);
        Live Office(string name, int id) => Sample(name, id, MainScreen, MainScreen.Work);
        return [
            MonitorProfiles.Save(research, [A], [Left]),
            MonitorProfiles.Create("Design studio", [A, B, C], false, screens),
            MonitorProfiles.Create("Weekly planning", Split(3, Office("Mail", 6), Office("Agenda", 7),
                Office("Tasks", 8), Office("Team Chat", 9)), false, screens),
            MonitorProfiles.Create("Writing", [Office("Writer", 10) with { Bounds = D.Bounds },
                Office("Journal", 12) with { Bounds = D.Bounds },
                Office("Books", 11) with { Bounds = E.Bounds, Minimized = true }], true, screens)
        ];
    }

    static void LayoutToolsTests()
    {
        MonitorFitTests();
        var browser = new WorkspaceBrowser();
        Check(browser.List && browser.Details, "the workbench opens with navigation and details");
        browser.List = false;
        var samples = GallerySamples();
        Display[] screens = [MainScreen, Left];
        browser.Search = "  TEam chat ";
        Check(browser.Visible(samples, screens).Single() == samples[2], "search the current arrangement by app name");
        browser.Search = "";
        browser.Filter = 1;
        browser.Sort = 2;
        var focused = browser.Visible(samples, screens);
        Check(focused.SequenceEqual([samples[3], samples[0]]) && samples[0].Name == "Research",
            "focus and descending order do not change storage");
        Check(browser.Move(focused, 8) == samples[0] && browser.Move(focused, -99) == samples[3],
            "navigation stays inside visible workspaces");
        browser.Filter = 3;
        Check(browser.Visible(samples, screens).Single() == samples[1] &&
            browser.Visible(samples, [MainScreen]).Length == 0 && browser.Selected == null,
            "display filters follow mapped windows, clearing a missing selection");
        browser.ToggleDetails();
        Check(browser.List && browser.Details, "details opens the list from the gallery");
        browser.ToggleDetails();
        Check(browser.List && !browser.Details, "details toggles independently in the list");
        var window = D with { Bounds = new(200, 200, 400, 300) };
        var other = E with { Bounds = new(800, 600, 400, 300) };
        Rect frame = new(10, 10, 960, 540);
        Geometry.DragResult Move(double x, double y, bool resize = false, bool snap = true) =>
            Geometry.DragWithGuides(window, [MainScreen], [frame], new(120, 120), new(120 + x, 120 + y),
                resize, [other], snap);
        var move = Move(96, 45);
        Check(move.Item.Bounds == new Box(400, 300, 400, 300) && move.Vertical is { X: 409, Height: 540 } &&
            move.Horizontal is { Y: 309, Width: 960 }, "moving snaps against two neighboring edges with guides");
        var resize = Move(96, 45, true);
        Check(resize.Item.Bounds == new Box(200, 200, 600, 400) &&
            resize.Vertical == move.Vertical && resize.Horizontal == move.Horizontal,
            "resizing snaps only the moving edges");
        Check(Move(-95, -95).Item.Bounds == new Box(0, 0, 400, 300) &&
            Move(656, 285, true).Item.Bounds == new Box(200, 200, 1720, 880),
            "display edges attract moves and resizes within six canvas units");
        Check(Move(303, 201).Item.Bounds == other.Bounds &&
            Move(93, 43) is { Vertical: null, Horizontal: null } &&
            Move(96, 45, snap: false) is { Vertical: null, Horizontal: null, Item.Bounds.X: 392 } &&
            Geometry.Adjust(move.Item, MainScreen, 1, -1, false).Bounds == new Box(401, 299, 400, 300),
            "coincident edges align, moving away releases guides and precise edits bypass snapping");
        var near = window with { Bounds = new(4, 4, 400, 300) };
        Check(Geometry.DragWithGuides(near, [MainScreen], [frame], new(20, 20), new(20, 20),
            false, [], true) == new Geometry.DragResult(near), "click without motion leaves a near-edge draft alone");
        var tiny = other with { Bounds = new(241, 230, 100, 100) };
        var limited = Geometry.DragWithGuides(window, [MainScreen], [frame], new(120, 120),
            new(-100, -100), true, [tiny], true);
        Check(limited.Item.Bounds == new Box(200, 200, 48, 32) && limited.Vertical == null && limited.Horizontal == null,
            "a nearby invalid snap cannot bypass minimum size");
        var across = Geometry.DragWithGuides(window, [MainScreen, Left], [frame, new(-800, 10, 800, 480)],
            new(110, 110), new(-798, 13), false, [other], true);
        Check(across.Item.Screen == Left && across.Item.Bounds is { X: -1600, Y: 0 } &&
            across.Vertical is { X: -801 }, "cross-display snapping uses destination scale and negative coordinates");

        var area = new Box(-1601, -51, 1601, 961);
        var layouts = VisualEditor.Presets.Select(p => p.Split(area)).ToArray();
        foreach (var preset in VisualEditor.Presets)
        {
            var panes = preset.Panes;
            Check(panes.Length >= 2 && panes.All(r => r.Width >= 12 && r.Height >= 10) &&
                panes.Select(r => new Box((int)r.X - 1, (int)r.Y - 1, (int)r.Width + 2, (int)r.Height + 2))
                    .SequenceEqual(preset.Split(preset.Display)), $"picker preview matches Arrange for {preset.Label}");
        }
        Check(layouts.Select(l => l.Length).SequenceEqual([2, 2, 3, 4]) &&
            layouts.All(l => l.Sum(b => b.W * b.H) == area.W * area.H) &&
            layouts[2].SequenceEqual([new Box(-1601, -51, 1067, 961), new(-534, -51, 534, 480),
                new(-534, 429, 534, 481)]), "presets cover odd work areas with shared boundaries and a large left slot");

        var above = MainScreen with { Id = "above", Work = new(0, -1080, 1920, 1080) };
        var preview = WorkspacePreview.Create([A, B, C, C with { Screen = above }]);
        Check(preview.Frames.Length == 3 && preview.Frames[0].Right < preview.Frames[1].X &&
            preview.Frames[2].Bottom < preview.Frames[1].Y &&
            Math.Abs(preview.Tiles[0].Right - preview.Tiles[1].X) < .001 &&
            preview.Tiles[2] == preview.Frames[1] && preview.Description.Contains(A.Name) &&
            preview.DisplayCount(1).Contains("3 displays"), "saved thumbnails preserve adjacent, maximized and disconnected geometry");
        var many = Enumerable.Range(0, 6).Select(i => C with
        {
            Screen = MainScreen with { Id = $"test{i}", Work = MainScreen.Work with { X = 1920 * i } }
        }).ToArray();
        Check(WorkspacePreview.Create(many).Frames.Length == 6 && WorkspacePreview.Create([]).Tiles.Length == 0,
            "thumbnail handles empty and more than four displays");
        var research = GallerySamples()[0];
        var selected = MonitorProfiles.Select(research, [MainScreen, Left]);
        var large = WorkspacePreview.Create(selected.Windows, 520, 178);
        Check(large.Tiles.Length == 3 && large.Tiles[0].Height == large.Frames[0].Height &&
            Math.Abs(large.Tiles[0].Width - 2 * large.Tiles[1].Width) < .001 &&
            Math.Abs(large.Tiles[1].Bottom - large.Tiles[2].Y) < .001 &&
            WorkspacePreview.Create(MonitorProfiles.Select(research, [Left]).Windows).Windows.Single() == A,
            "Gallery scales the selected profile's actual saved bounds");
        var layered = WorkspacePreview.Create([E with { Minimized = true }, C]);
        Check(layered.Stacks.First().Items.Single() == C && layered.Windows[0].Minimized &&
            layered.Tiles[1] == layered.Frames[0] && layered.Description.Contains("Minimized") &&
            WorkspacePreview.Initials("Field Notes") == "FN" && WorkspacePreview.Initials("Sketchpad") == "S",
            "overlapping windows, states and fallback icons are preserved");
        var stack = WorkspacePreview.Create([C, D with { Maximized = true }]).Stacks.Single();
        var identities = WorkspacePreview.Identities(stack.Tile, stack.Items).ToArray();
        Check(identities.Length == 2 && identities[0].Item == C && identities[1].Item.App == D.App &&
            identities[0].Slot.Right == identities[1].Slot.X, "coincident maximized windows share one outline with both icons");
    }

    static void MonitorFitTests()
    {
        static bool Near(double a, double b) => Math.Abs(a - b) < .001;
        var main = MainScreen with { MonitorBounds = MainScreen.Work, Work = new(0, 32, 1920, 1048) };
        var left = Left with { MonitorBounds = new(-1080, -420, 1080, 1920), Work = new(-1080, -420, 1040, 1920) };
        Display[] screens = [main, left];
        var wide = Geometry.Frames(screens, new(1512, 1300));
        Check(Near(wide[1].X, 6) && Near(wide[0].Right, 1506) &&
            Near(wide[1].Right, wide[0].X) && Near(wide[0].Y - wide[1].Y, 210) &&
            Near(wide[0].Width, 960) && Near(wide[1].Height, 960),
            "fit uses one scale and keeps adjacent portrait and landscape monitors flush despite panels");
        var tall = Geometry.Frames(screens, new(1512, 516));
        Check(Near(tall[1].Y, 6) && Near(tall[1].Bottom, 486) && Near(tall[0].Width, 480) &&
            Near(tall[1].X, 1512 - tall[0].Right), "height-limited fit centers the desktop with caption space");
        var above = Left with { Work = new(0, -960, 1600, 960) };
        var stacked = Geometry.Frames([main, above], new(800, 700));
        var labels = Geometry.Captions(stacked, 800);
        Check(Near(stacked[1].Bottom, stacked[0].Y) && labels[1].Right <= labels[0].X &&
            labels.All(l => l.Y >= stacked[0].Bottom && l.Y + 18 <= 700),
            "stacked monitors touch and all labels stay below the canvas content");
        var seam = new Point(wide[0].X, wide[0].Y + 20);
        var window = D with { Screen = main, Bounds = new(0, 32, 600, 400) };
        Check(Geometry.Drag(window, screens, wide, new(seam.X + 10, seam.Y), seam, false).Screen == main &&
            Geometry.Drag(window, screens, wide, seam, new(seam.X - 1, seam.Y), false).Screen == left,
            "a window transfers only after the pointer crosses the shared edge");
    }
}
