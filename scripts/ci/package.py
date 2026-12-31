"""Build from a clean checkout and test an extracted copy outside the tree."""
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

WINDOWS = os.name == "nt"
APP = "JAM WorkSpaces"
LAUNCHER = APP + (".exe" if WINDOWS else "")
IMAGES = {f"docs/screenshots/{name}.png" for name in ("workspaces", "editor", "themes", "linux", "details", "manager")}
NOTICES = {"dotnet-host-LICENSE.txt", "dotnet-host-NOTICES.txt"}


def run(*args, timeout=360, **kwargs):
    subprocess.run(args, check=True, timeout=timeout, **kwargs)


def verify(folder, sha):
    common = {"README.md", "LICENSE", "assets/JAM Themes.json"} | IMAGES
    support = folder / "app"
    manual = (support / "README.md").read_text(encoding="utf8")
    if set(re.findall(r"!\[.*?\]\((.*?)\)", manual)) != IMAGES:
        raise ValueError("Unexpected manual image links")
    for item in common:
        if (support / item).read_bytes() != Path(item).read_bytes():
            raise ValueError(item)
    if WINDOWS:
        extra = NOTICES | {"SOURCE.txt"}
        if f"/archive/{sha}.zip" not in (support / "SOURCE.txt").read_text():
            raise ValueError("Wrong source revision")
        for item in NOTICES:
            if (support / item).read_bytes() != (Path("packaging") / item).read_bytes():
                raise ValueError(item)
    else:
        extra = {"WorkSpaces.Linux.dll", "WorkSpaces.Linux.deps.json",
                 "WorkSpaces.Linux.runtimeconfig.json", "WorkSpaces.png", "wayland", "gnome/COPYING"}
        extra.update(f"gnome/{v}/{f}" for v in (43, 46) for f in ("extension.js", "metadata.json"))
        for file in (folder / APP, support / "wayland"):
            if file.stat().st_mode & 0o777 != 0o755:
                raise ValueError(file)
    expected = {LAUNCHER} | {"app/" + item for item in common | extra}
    actual = set()
    for path in folder.rglob("*"):
        if path.is_symlink():
            raise ValueError("Unexpected symlink")
        if not path.is_dir():
            actual.add(path.relative_to(folder).as_posix())
    if actual != expected:
        raise ValueError(actual ^ expected)


def main():
    sha = os.environ["GITHUB_SHA"]
    version = os.environ["GITHUB_REF_NAME"] if os.environ["GITHUB_REF_TYPE"] == "tag" else sha[:12]
    if not re.fullmatch("[0-9a-f]{12}|[0-9]{8}", version):
        raise ValueError("Unexpected package version")
    base = Path(tempfile.mkdtemp(prefix="portable "))
    stage = base / "stage" / APP
    stage.parent.mkdir()
    out = base / "install"
    out.mkdir()
    if WINDOWS:
        archive = base / f"{APP}-Windows-{version}.zip"
        run("pwsh", "-File", "scripts/build.ps1", "-ReleaseCommit", sha, "-Output", stage)
        shutil.make_archive(str(archive.with_suffix("")), "zip", stage.parent, APP)
        shutil.unpack_archive(archive, out)
        command = [out / APP / LAUNCHER]
    else:
        archive = base / f"{APP}-Linux-{version}.tar.gz"
        run("bash", "scripts/build-linux.sh", stage)
        run("tar", "-C", stage.parent, "-czf", archive, APP)
        run("tar", "-C", out, "-xzf", archive)
        command = ["xvfb-run", "-a", "dbus-run-session", "--", out / APP / APP]
    verify(out / APP, sha)
    if WINDOWS:
        run(*command, "--smoke-test", cwd=out, timeout=60)
    else:
        env = dict(os.environ, GDK_BACKEND="x11", XDG_SESSION_TYPE="x11", HOME=str(base))
        for name in ("WAYLAND_DISPLAY", "WAYLAND_SOCKET", "DBUS_SESSION_BUS_ADDRESS"):
            env.pop(name, None)
        run(*command, "--smoke-test", cwd=out, timeout=60, env=env)
        run("bash", Path("scripts/test-wayland.sh").resolve(), out / APP / APP, cwd=out, timeout=60)
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    with open(os.environ["GITHUB_STEP_SUMMARY"], "a", encoding="utf8") as summary:
        print(f"Verified `{archive.name}`  \nSHA-256 `{digest}`", file=summary)
    with open(os.environ["GITHUB_ENV"], "a", encoding="utf8") as env:
        print(f"PACKAGE={archive}", file=env)


if __name__ == "__main__":
    main()
