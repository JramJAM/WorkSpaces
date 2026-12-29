"""Publish only a matching, complete pair of native packages."""
from datetime import date
import hashlib
import io
import json
import os
from pathlib import Path
import re
import subprocess
import zipfile

REPO = "JramJAM/WorkSpaces"


def gh(*args):
    return subprocess.check_output(["gh", *args], timeout=120)


def api(path):
    return json.loads(gh("api", f"repos/{REPO}{path}"))


def guard(tag, sha):
    if not re.fullmatch("[0-9]{8}", tag):
        raise ValueError("Expected YYYYMMDD")
    date.fromisoformat(tag[:4] + "-" + tag[4:6] + "-" + tag[6:])
    repo = api("")
    if repo["visibility"] != "public" or repo["full_name"] != REPO or repo["default_branch"] != "main":
        raise ValueError("Unexpected destination")
    if api("/commits/" + tag)["sha"] != sha or api("/commits/main")["sha"] != sha:
        raise ValueError("Tag must still match the main tip")


def existing(tag, marker):
    pages = json.loads(gh("api", "--paginate", "--slurp", f"repos/{REPO}/releases?per_page=100"))
    matches = [r for page in pages for r in page if tag in (r["name"], r["tag_name"])]
    if not matches:
        return None
    release, = matches
    if (release["tag_name"] != tag or release["name"] != tag or not release["draft"]
            or marker not in (release["body"] or "") or release["prerelease"]):
        raise ValueError("Conflicting or already published release")
    return release


def verify(release, expected):
    assets = {item["name"]: item for item in release["assets"]}
    if assets.keys() != expected.keys():
        raise ValueError("Unexpected or incomplete package set")
    for name, digest in expected.items():
        asset = assets[name]
        data = gh("api", "-H", "Accept: application/octet-stream", asset["url"])
        if asset["state"] != "uploaded" or hashlib.sha256(data).hexdigest() != digest:
            raise ValueError("Download failed verification: " + name)


def main():
    tag, sha = os.environ["GITHUB_REF_NAME"], os.environ["GITHUB_SHA"]
    guard(tag, sha)
    package = Path(os.environ["PACKAGE"])
    windows = f"JAM.WorkSpaces-Windows-{tag}.zip"
    linux = f"JAM.WorkSpaces-Linux-{tag}.tar.gz"
    name = windows if os.name == "nt" else linux
    if package.name.replace(" ", ".") != name:
        raise ValueError("Wrong package")
    digest = hashlib.sha256(package.read_bytes()).hexdigest()
    marker = f"<!-- WorkSpaces {sha} run {os.environ['GITHUB_RUN_ID']} -->"
    source = f"https://github.com/{REPO}/archive/{sha}.zip"
    notes = (f"Extract the entire archive for your platform. Keep the launcher beside app/.\n\n"
             f"[Requirements and installation](https://github.com/{REPO}/blob/{sha}/README.md) "
             f"· [Source ZIP]({source})\n\n{marker}")
    release = existing(tag, marker)
    if not release:
        if name != windows:
            raise ValueError("Missing Windows draft")
        archive = zipfile.ZipFile(io.BytesIO(gh("api", f"repos/{REPO}/zipball/{sha}")))
        prefix = archive.namelist()[0]
        for path in ("assets/WorkSpaces.ico", "assets/JAM Themes.json", "scripts/build.ps1", "scripts/build-linux.sh",
                     "src/WorkSpaces.csproj", "src/Linux/WorkSpaces.Linux.csproj",
                     "packaging/dotnet-host-NOTICES.txt", "docs/development.md", "LICENSE"):
            if archive.read(prefix + path) != Path(path).read_bytes():
                raise ValueError(path)
        gh("release", "create", tag, "--repo", REPO, "--draft", "--verify-tag",
           "--title", tag, "--notes", notes)
        release = existing(tag, marker)
    expected = {name: digest}
    if name == linux:
        expected[windows] = os.environ["WINDOWS_DIGEST"]
    if any(item["name"] not in expected for item in release["assets"]):
        raise ValueError("Unexpected draft assets")
    gh("release", "upload", tag, str(package), "--repo", REPO, "--clobber")
    verify(existing(tag, marker), expected)
    if name == windows:
        with open(os.environ["GITHUB_OUTPUT"], "a") as output:
            print("digest=" + digest, file=output)
        return
    guard(tag, sha)
    notes += "\n\n### SHA-256\n" + "".join(f"\n- {key} `{value}`" for key, value in expected.items())
    gh("release", "edit", tag, "--repo", REPO, "--notes", notes, "--draft=false")
    verify(api("/releases/tags/" + tag), expected)


if __name__ == "__main__":
    main()
