# JAM WorkSpaces

Windows 11 and Linux x64 desktop application. The public destination is JramJAM/WorkSpaces on main. Verify the owner, branch, access and both remote URLs before synchronizing. Fetch and fast-forward only when safe. Review every outgoing commit and file for privacy before pushing main, then compare tips. Never create a release without an explicit request.

- See [development](docs/development.md) for building and testing. Launch `dist/windows/JAM WorkSpaces.exe` or `dist/linux/JAM WorkSpaces` with lowercase `app/` beside it. Stage a new build first, test it and protect existing distributions and user files.
- Preserve local privacy. Never include user layouts, personal app lists, titles, commands, machine details or profile data in Git, screenshots or distributions. Keep runtime configuration under Windows local application data or the Linux XDG configuration directory. No telemetry.
- For tests use isolated temporary profiles, synthetic layouts and disposable test windows only. Never move a user's windows, launch their apps, automate input or change desktop settings. Inspect screenshots and metadata outside Git before including any.
- Share layout, matching, restore, Undo, geometry, theme and storage logic across both targets. Keep WPF and Win32 out of the GTK, X11 and GNOME Wayland target. Run Linux placement tests on an isolated Xvfb desktop with disposable clients only. Test GNOME integration only in a private nested session with isolated user data and D-Bus. Never use the main display for placement tests.
- Use the native system theme and keep the interface keyboard accessible. Keep the beginner manual current before first release. After that, align it with the published release.
