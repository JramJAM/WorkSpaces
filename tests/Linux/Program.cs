// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using Jam;

static partial class Program
{
    static async Task Main(string[] args)
    {
        if (args is ["--indicator"])
        {
            IndicatorTest();
            return;
        }
        if (args is ["--dialogs"])
        {
            CornerClickTests();
            X11Tests.RequirePrivateDisplay();
            Gui(dialogsOnly: true);
            return;
        }
        if (args is ["--gui"])
        {
            Gui();
            return;
        }
        if (args is ["--x11"])
        {
            X11Tests.RunOnGtkThread();
            return;
        }
        var root = Directory.CreateTempSubdirectory("jam-ws-core-");
        try
        {
            string In(string folder) => Path.Combine(root.FullName, folder);
            MatchingTests.Run();
            MonitorProfileTests(In("monitors"));
            await RestoreTests();
            await GnomeTests.Run();
            Profiles(In("profiles"));
            ThemeFiles(In("library"));
            Preferences(In("appearance"));
            await Logic(In("store"));
        }
        finally { root.Delete(true); }
    }
}
