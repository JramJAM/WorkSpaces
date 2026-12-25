// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using Jam;

static partial class Program
{
    static void CornerClickTests()
    {
        Check(AppLicense.Text == File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LICENSE")),
            "embedded terms match the complete distribution license");
        var click = new CornerClick();
        Check(!click.Begin(0, 0, false) && !click.End(0, 0, true), "ineligible press cannot arm later");
        Check(!click.Begin(-0.01, 0, true) && !click.Begin(0, 8, true) &&
              click.Begin(0, 0, true) && click.End(1, 2, true), "eight logical pixel bounds");
        Check(!click.End(0, 0, true), "release is consumed once");
        click.Begin(7, 2, true);
        click.Move(8, 2, true);
        click.Move(7, 2, true);
        Check(!click.End(7, 2, true), "leaving and returning cancels");
        click.Begin(5, 0, true);
        Check(!click.End(1, 0, true), "drag inside cancels even without an intermediate motion");
        click.Begin(0, 7, true);
        Check(!click.End(0, 8, true), "release outside cancels");
        click.Begin(0, 0, true);
        click.Move(0, 0, false);
        Check(!click.End(0, 0, true), "modifier or button change cancels permanently");
        click.Begin(0, 0, true);
        Check(!click.End(0, 0, false), "ineligible release cancels");
        click.Begin(0, 0, true);
        click.Cancel();
        Check(!click.End(0, 0, true), "focus or capture loss cancels");
        Check(click.Begin(0, 0, true) && click.End(0, 0, true), "a fresh click still works");
    }
}
