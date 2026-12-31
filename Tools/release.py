#!/usr/bin/env python3
"""Version bookkeeping. `bump patch|minor|major` edits VERSION, CHANGELOG.md and the Unity version; `notes` prints the latest entry."""
import datetime, pathlib, re, sys
root = pathlib.Path(__file__).resolve().parent.parent
log = root / "CHANGELOG.md"

def bump(kind):
    text = log.read_text(encoding="utf-8")
    m = re.search(r"## \[Unreleased\]\n(.*?)(?=\n## \[|\Z)", text, re.S)
    if not m or not m.group(1).strip():
        sys.exit("CHANGELOG.md has nothing under [Unreleased]. Describe the changes first.")
    major, minor, patch = map(int, (root / "VERSION").read_text().split("."))
    new = {"major": (major + 1, 0, 0), "minor": (major, minor + 1, 0), "patch": (major, minor, patch + 1)}[kind]
    v = ".".join(map(str, new))
    (root / "VERSION").write_text(v + "\n")
    log.write_text(text.replace("## [Unreleased]\n", f"## [Unreleased]\n\n## [{v}] - {datetime.date.today()}\n", 1), encoding="utf-8")
    settings = root / "ProjectSettings/ProjectSettings.asset"
    settings.write_text(re.sub(r"(?m)^(  bundleVersion: ).*$", r"\g<1>" + v, settings.read_text()))
    return v

def notes():
    v = (root / "VERSION").read_text().strip()
    m = re.search(rf"## \[{re.escape(v)}\][^\n]*\n(.*?)(?=\n## \[|\Z)", log.read_text(encoding="utf-8"), re.S)
    if not m: sys.exit(f"CHANGELOG.md has no entry for {v}.")
    return m.group(1).strip()

print(bump(sys.argv[2]) if sys.argv[1] == "bump" else notes())
