"""Keep a single actionable update report without unguarded bot runs."""
import json
from pathlib import Path
import re
import subprocess


def api(path, *args):
    return json.loads(subprocess.check_output(["gh", "api", path, *args], timeout=30))


workflow = Path(".github/workflows/workspaces.yml").read_text()
updates = []
pins = set(re.findall(r"uses: ([^/]+/[^/@]+)(?:/[^@]+)?@([a-f0-9]{40})", workflow))
for repo, pin in sorted(pins):
    tags = api(f"repos/{repo}/tags?per_page=100")
    latest = next(t for t in tags if re.fullmatch(r"v\d+\.\d+\.\d+", t["name"]))
    if latest["commit"]["sha"] != pin:
        updates.append(f"- {repo} → [{latest['name']}](https://github.com/{repo}/releases/tag/{latest['name']}) "
                       f"(`{latest['commit']['sha']}`)")
lint = api("repos/rhysd/actionlint/releases/latest")
if lint["tag_name"] not in workflow:
    updates.append(f"- Update actionlint and its SHA-256 using {lint['html_url']}")
issues = "repos/JramJAM/WorkSpaces/issues"
title = "Review CI dependency updates"
issue = next((i for i in api(issues + "?state=open&creator=github-actions%5Bbot%5D&per_page=100")
              if i["title"] == title and "pull_request" not in i), None)
body = "\n".join(updates)
if issue and not updates:
    api(issues + "/" + str(issue["number"]), "-X", "PATCH", "-f", "state=closed")
elif updates and not issue:
    api(issues, "-f", "title=" + title, "-f", "body=" + body)
elif updates and issue["body"] != body:
    api(issues + "/" + str(issue["number"]), "-X", "PATCH", "-f", "body=" + body)
