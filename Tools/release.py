#!/usr/bin/env python3
"""Version bookkeeping. `bump patch|minor|major` edits VERSION, CHANGELOG.md and the Unity version; `notes` prints the latest entry.
`package WINDOWS_FOLDER MAC_APP OUT` zips the finished builds and signs them with the LEDGEFALL_SIGNING_KEY secret (automated builds only)."""
import base64, datetime, hashlib, json, os, pathlib, re, sys, zipfile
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

def package(build, mac, out):
    build, mac, out = pathlib.Path(build), pathlib.Path(mac), pathlib.Path(out)
    name = f"Ledgefall-Windows-x64-v{(root / 'VERSION').read_text().strip()}.zip"
    out.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(out / name, "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(build.rglob("*")):
            if f.is_file(): z.write(f, f.relative_to(build).as_posix())
    apple = name.replace("Windows-x64", "macOS")
    with zipfile.ZipFile(out / apple, "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(mac.rglob("*")):
            if not f.is_file(): continue
            data = f.read_bytes()
            entry = zipfile.ZipInfo("Ledgefall.app/" + f.relative_to(mac).as_posix(), (2000, 1, 1, 0, 0, 0))
            entry.create_system, entry.compress_type = 3, zipfile.ZIP_DEFLATED
            entry.external_attr = (0o100755 if data[:4] in (b"\xca\xfe\xba\xbe", b"\xca\xfe\xba\xbf", b"\xcf\xfa\xed\xfe") else 0o100644) << 16 # macOS only starts files marked as programs
            z.writestr(entry, data)
    sums = "".join(f"{hashlib.sha256((out / n).read_bytes()).hexdigest()}  {n}\n" for n in (name, apple)).encode()
    k = {n: int.from_bytes(base64.b64decode(v), "big") for n, v in json.loads(os.environ["LEDGEFALL_SIGNING_KEY"]).items()}
    size = (k["Modulus"].bit_length() + 7) // 8
    t = bytes.fromhex("3031300d060960864801650304020105000420") + hashlib.sha256(sums).digest()
    block = int.from_bytes(b"\x00\x01" + b"\xff" * (size - len(t) - 3) + b"\x00" + t, "big")
    (out / "SHA256SUMS.txt").write_bytes(sums)
    (out / "SHA256SUMS.txt.sig").write_text(base64.b64encode(pow(block, k["D"], k["Modulus"]).to_bytes(size, "big")).decode() + "\n")
    return name

if sys.argv[1] == "package": print(package(*sys.argv[2:5])); sys.exit()
print(bump(sys.argv[2]) if sys.argv[1] == "bump" else notes())
