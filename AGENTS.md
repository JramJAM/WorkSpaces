# JAM WorkSpaces

Windows 11 x64 desktop application. The public destination is JramJAM/WorkSpaces on main. Verify the owner, branch, access and both remote URLs before synchronizing. Fetch and fast-forward only when safe. Review every outgoing commit and file for privacy before pushing main, then compare tips. Never create a release without an explicit request.

- See [development](docs/development.md) for building and testing. The local launcher is `dist/windows/JAM WorkSpaces.exe` with lowercase `app/` beside it. Stage a new build first, test it and protect existing distributions and user files.
- Preserve local privacy. Never include user layouts, personal app lists, titles, commands, machine details or profile data in Git, screenshots or distributions. Keep runtime configuration under local application data. No telemetry.
- For tests use isolated temporary profiles, synthetic layouts and disposable test windows only. Never move a user's windows, launch their apps, automate input or change desktop settings. Inspect screenshots and metadata outside Git before including any.
- Use the native system theme and keep the interface keyboard accessible. Keep the beginner manual current before first release. After that, align it with the published release.
