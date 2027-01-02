#!/usr/bin/env python3
"""Quality and security gate. Exit code 0 only when everything mandatory passed.

  gate.py --base origin/main     check an update: picks tests from the files that changed
  gate.py --full                 every automated check
  gate.py --release --package Builds/Release
                                 full check, plus the finished signed package and the checks recorded in Unity

Nothing is ever reported as passed unless it ran here, or was recorded for exactly this source code.
"""
import argparse, base64, datetime, hashlib, io, json, os, pathlib, re, subprocess, sys, zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
FINDINGS = ROOT / "Documentation/Security/SECURITY_FINDINGS.md"
EVIDENCE = ROOT / "Documentation/QA/release-evidence.json"
REPORT = ROOT / "Documentation/QA/LATEST_QA_REPORT.md"

# system: (path pattern, tests to run). "*" means every test.
SYSTEMS = {
    "gameplay":     (r"^Assets/Ledgefall/Simulation/", ["CombatTests", "MovementTests", "RecoveryTests", "MatchRuleTests", "DeterminismTests", "RollbackTests", "MonkeyTests"]),
    "network":      (r"^(Assets/Ledgefall/Netcode/|Server/)", ["RollbackTests", "OnlineTests", "AttackTests", "DeterminismTests"]),
    "updates":      (r"^Assets/Ledgefall/(Client/Updates/|Editor/)", ["UpdateTests"]),
    "saves":        (r"^Assets/Ledgefall/Client/(SaveData|Wallet)", ["SaveTests", "FighterHubTests", "ScreenTests"]),
    "controls":     (r"^Assets/Ledgefall/(Client/Input/|UnityHost/DeviceReader)", ["ControllerTests", "ControllerRecoveryTests", "ScreenTests", "MonkeyTests"]),
    "interface":    (r"^Assets/Ledgefall/(Client/(Screens|Rendering|Audio|App|Tutorial)|UnityHost/)", ["ScreenTests", "FighterHubTests", "SolidTests", "MonkeyTests", "AudioTests"]),
    "dependencies": (r"(\.csproj$|\.asmdef$|^Packages/|Dockerfile$|^ProjectSettings/)", ["*"]),
    "pipeline":     (r"^(\.github/|\.githooks/|Tools/|VERSION$)", ["*"]),
    "tests":        (r"^Assets/Ledgefall/Tests/", ["*"]),
}
SOURCE = ["Assets", "Packages", "ProjectSettings", "Server", "VERSION"]
DOTNET_SUPPORT = {"net10.0": "2028-11-14"}  # Long-term support end dates. Review when raising the target.
SECRETS = {
    "private key": r"-----BEGIN [A-Z ]*PRIVATE KEY", "RSA key parts": r'"?InverseQ"?\s*[:=>]\s*"?[A-Za-z0-9+/]{60}', "GitHub token": r"\bgh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}",
    "AWS key": r"\bAKIA[0-9A-Z]{16}\b", "Google key": r"\bAIza[0-9A-Za-z_-]{35}\b", "Slack token": r"\bxox[abprs]-[0-9A-Za-z-]{10,}", "Unity licence": r"<SerialMasked|<DeveloperData Value",
    "password in code": r"""(?i)\b(password|passwd|secret|api_?key)\b\s*[=:]\s*["'][^"'${}<\s]{8,}["']""", "personal path": r"(?i)C:[\\/]+Users[\\/]+(?!Public\b|<|%)[a-z0-9]+", }

results = []  # (status, name, detail)
def add(status, name, detail=""):
    results.append((status, name, detail))
    print(f"{status:8} {name}{'  - ' + detail if detail else ''}", flush=True)

def run(*cmd, timeout=1200):
    p = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, timeout=timeout)
    return p.returncode, p.stdout + p.stderr

def git(*a): return run("git", *a)[1]

def source_hash():
    """Identifies the exact game source, so recorded checks expire when code changes. Line endings do not count."""
    h = hashlib.sha256()
    for f in sorted(git("ls-files", "-z", "--", *SOURCE).split("\0")):
        if f and (ROOT / f).is_file(): h.update(f.encode() + b"\0" + hashlib.sha256((ROOT / f).read_bytes().replace(b"\r\n", b"\n")).digest())
    return h.hexdigest()[:16]

def changed(base):
    code, out = run("git", "diff", "--name-only", f"{base}...HEAD")
    if code: return None
    return sorted({f for f in (out + git("diff", "--name-only", "HEAD")).splitlines() if f})

def pick(files):
    systems, tests = set(), set()
    for f in files:
        hit = [n for n, (p, _) in SYSTEMS.items() if re.search(p, f)]
        systems.update(hit)
        if not hit and not re.search(r"(\.md|\.gitignore|\.json|LICENSE)$", f): systems.add("unclassified"); tests.add("*")
        for n in hit: tests.update(SYSTEMS[n][1])
    return systems, (["*"] if "*" in tests else sorted(tests))

def run_tests(filters):
    if not filters: return
    args = [] if filters == ["*"] else filters
    try: code, out = run("dotnet", "run", "-c", "Release", "--project", "Tools/HeadlessTests", "--", *args)
    except FileNotFoundError: return add("BLOCKED", "Automated tests", "the .NET SDK is not installed")
    m = re.search(r"(\d+) passed, (\d+) failed", out)
    failed = [l.strip()[:160] for l in out.split("failed")[-1].splitlines() if l.strip()] if code else []
    add("PASSED" if code == 0 and m else "FAILED", "Automated tests" + ("" if not args else " (" + ", ".join(args) + ")"), (m.group(0) if m else "did not run") + ("; " + "; ".join(failed[:4]) if failed else ""))

def build(name, *extra):
    code, out = run("dotnet", "build", "-c", "Release", *extra)
    bad = sorted(set(re.findall(r"\): error (.{0,140})", out)))
    add("FAILED" if code else "PASSED", name, "; ".join(bad[:3]))

def scan_secrets(full):
    hits = []
    for f in git("ls-files", "-co", "--exclude-standard").splitlines():
        p = ROOT / f
        if f == "Tools/qa/gate.py" or not p.is_file() or p.stat().st_size > 2_000_000: continue
        text = p.read_text(encoding="utf-8", errors="ignore")
        hits += [f"{kind} in {f}" for kind, rx in SECRETS.items() if re.search(rx, text)]  # Never prints the secret.
        if re.search(r"(private-key|\.pfx|\.pem|\.ulf|\.env)", f): hits.append(f"secret-looking file {f}")
    if full:
        history = "\n".join(l for l in git("log", "-p", "--all", "--no-color", "--", ".", ":!Tools/qa/gate.py").splitlines() if l.startswith("+"))
        hits += [f"{kind} in git history" for kind, rx in SECRETS.items() if re.search(rx, history)]
    add("FAILED" if hits else "PASSED", "Secret scan" + (" with history" if full else ""), "; ".join(hits[:6]))

def check_dependencies():
    bad = []
    today = datetime.date.today().isoformat()
    for p in ROOT.glob("**/*.csproj"):
        if "Library" in p.parts: continue
        t = p.read_text()
        fw = re.search(r"<TargetFramework>(.*?)<", t).group(1)
        if fw != "netstandard2.1" and DOTNET_SUPPORT.get(fw, "0") < today: bad.append(f"{p.name} targets unsupported {fw}")
        if "<PackageReference" in t: bad.append(f"{p.name} adds NuGet packages: add a vulnerability scan before allowing this")
    for name in json.loads((ROOT / "Packages/manifest.json").read_text())["dependencies"]:
        if not name.startswith(("com.unity.", "com.ledgefall.")): bad.append(f"third-party Unity package {name} needs review")
    for w in (ROOT / ".github/workflows").glob("*.yml"):
        for use in re.findall(r"uses:\s*(\S+)", w.read_text()):
            if not use.startswith("./") and not re.search(r"@[0-9a-f]{40}$", use): bad.append(f"{w.name}: {use} is not pinned to a commit")
    add("FAILED" if bad else "PASSED", "Dependency policy", "; ".join(bad[:5]))

def check_findings():
    rows = re.findall(r"^\| (SEC-\d+|QA-\d+) \| (CRITICAL|HIGH|MEDIUM|LOW|INFORMATIONAL) \| ([^|]+) \| ([^|]+) \|", FINDINGS.read_text(encoding="utf-8"), re.M)
    if not rows: return add("FAILED", "Findings register", "no findings could be read")
    left = [r for r in rows if not r[3].strip().startswith("Fixed")]
    block = [r[0] for r in left if r[1] in ("CRITICAL", "HIGH")]
    other = [f"{r[0]} {r[1].lower()}" for r in left if r[1] in ("MEDIUM", "LOW")]
    add("FAILED" if block else "PASSED", "No open critical or high findings", ("open: " + ", ".join(block)) if block else ("documented and open: " + ", ".join(other) if other else ""))

def check_evidence():
    """Checks that only Unity on a real PC can do, recorded with the source hash they were made against."""
    now, e = source_hash(), json.loads(EVIDENCE.read_text()) if EVIDENCE.exists() else {}
    for key, name in (("unity_build", "Windows build in Unity"), ("mac_build", "Mac build in Unity"), ("update_handover", "Update hand-over between real programs"), ("built_game_match", "Built game plays a match")):
        r = e.get("checks", {}).get(key)
        if not r: add("BLOCKED", name, "not recorded")
        elif e.get("source") != now: add("BLOCKED", name, f"recorded for source {e.get('source')}, but this is {now}: repeat it")
        else: add(r["status"], name, r.get("detail", ""))

def rsa_verify(data, sig, modulus, exponent):
    n, k = int.from_bytes(modulus, "big"), len(modulus)
    if len(sig) != k: return False
    m = pow(int.from_bytes(sig, "big"), int.from_bytes(exponent, "big"), n).to_bytes(k, "big")
    t = bytes.fromhex("3031300d060960864801650304020105000420") + hashlib.sha256(data).digest()
    return m == b"\x00\x01" + b"\xff" * (k - len(t) - 3) + b"\x00" + t

def check_package(folder):
    if not folder: return add("BLOCKED", "Signed release package", "none given")
    folder = pathlib.Path(folder)
    version = (ROOT / "VERSION").read_text().strip()
    name = f"Ledgefall-Windows-x64-v{version}.zip"
    try:
        key = (ROOT / "Assets/Ledgefall/Client/Updates/ReleaseKey.cs").read_text()
        modulus, exponent = (base64.b64decode(re.search(k + r' = "([^"]*)"', key).group(1)) for k in ("Modulus", "Exponent"))
        sums = (folder / "SHA256SUMS.txt").read_bytes()
        zipped = (folder / name).read_bytes()
        if len(modulus) < 256: raise ValueError("the game has no public signing key")
        if not rsa_verify(sums, base64.b64decode((folder / "SHA256SUMS.txt.sig").read_text()), modulus, exponent): raise ValueError("signature does not match the key in the game")
        if f"{hashlib.sha256(zipped).hexdigest()}  {name}" not in sums.decode().splitlines(): raise ValueError("checksum does not match the zip")
        with zipfile.ZipFile(io.BytesIO(zipped)) as z:
            names = {n.replace("\\", "/") for n in z.namelist() if not n.endswith(("/", "\\"))}
            files = {n.replace("\\", "/"): n for n in z.namelist()}
            listed = dict(reversed(l.split("  ", 1)) for l in z.read(files["ledgefall-files.txt"]).decode("utf-8-sig").splitlines() if "  " in l)
            if names != set(listed) | {"ledgefall-files.txt"}: raise ValueError("zip and file list differ")
            for f, h in listed.items():
                if hashlib.sha256(z.read(files[f])).hexdigest() != h: raise ValueError(f"{f} does not match its hash")
            if any(re.search(r"\.pdb$|private-key|DoNotShip", f) for f in names): raise ValueError("debug or private files are included")
        add("PASSED", "Signed release package", f"{name}, {len(zipped) // 1048576} MB, {len(listed)} files, signature valid")
    except (OSError, KeyError, ValueError, AttributeError) as e: add("FAILED", "Signed release package", str(e))

def check_mac(folder):
    """Every release carries a Mac download next to the Windows one, listed in the same signed checksums."""
    if not folder: return add("BLOCKED", "Mac download", "none given")
    import mac_app
    folder, version = pathlib.Path(folder), (ROOT / "VERSION").read_text().strip()
    name = f"Ledgefall-macOS-v{version}.zip"
    try:
        zipped = (folder / name).read_bytes()
        if f"{hashlib.sha256(zipped).hexdigest()}  {name}" not in (folder / "SHA256SUMS.txt").read_bytes().decode().splitlines(): raise ValueError("checksum does not match the zip")
        count = mac_app.check(folder / name, version)
        add("PASSED", "Mac download", f"{name}, {len(zipped) // 1048576} MB, {count} files, Apple silicon and Intel, code signature intact")
    except (OSError, KeyError, ValueError, AttributeError, IndexError) as e: add("FAILED", "Mac download", str(e) or type(e).__name__)
    except Exception as e: add("FAILED", "Mac download", f"{type(e).__name__}: {e}")

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base"); ap.add_argument("--full", action="store_true"); ap.add_argument("--release", action="store_true")
    ap.add_argument("--package"); ap.add_argument("--source-hash", action="store_true")
    a = ap.parse_args()
    if a.source_hash: return print(source_hash())
    files = changed(a.base) if a.base and not (a.full or a.release) else None
    full = files is None
    systems, tests = (set(SYSTEMS), ["*"]) if full else pick(files)
    scope = "release" if a.release else "full" if full else f"update: {len(files)} changed files; systems: {', '.join(sorted(systems)) or 'documentation only'}"
    print("Scope:", scope)
    check_findings()
    scan_secrets(full)
    check_dependencies()
    if tests:
        run_tests(tests)
        build("Security analyzers", "Tools/Core", "--no-incremental", "-p:EnableNETAnalyzers=true", "-p:AnalysisLevel=latest", "-p:AnalysisModeSecurity=All", "-p:NoWarn=CA5394")  # CA5394: only cosmetic randomness uses Random.
        build("Unity scripts type-check", "Tools/UnityStubs")
        build("Server builds", "Server")
    if a.release: check_evidence(); check_package(a.package); check_mac(a.package)
    failed, blocked = [r for r in results if r[0] == "FAILED"], [r for r in results if r[0] == "BLOCKED"]
    what = "RELEASE" if a.release else "UPDATE"
    decision = f"REJECTED: DO NOT PUBLISH" if failed else "BLOCKED: ADDITIONAL TESTING REQUIRED" if blocked else f"{what} APPROVED"
    text = "\n".join(["# Latest QA report", "", f"**{decision}**", "", f"- Version {(ROOT / 'VERSION').read_text().strip()}, source `{source_hash()}`, {datetime.date.today()}", f"- Scope: {scope}", "", "| Result | Check | Detail |", "|---|---|---|"] + [f"| {s} | {n} | {d.replace('|', '/')} |" for s, n, d in results]
        + ["", "Not covered by any automated check: see the manual section of [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md)."]) + "\n"
    if a.release: REPORT.write_text(text, encoding="utf-8")
    if os.environ.get("GITHUB_STEP_SUMMARY"): open(os.environ["GITHUB_STEP_SUMMARY"], "a").write(text)
    print("\n" + decision)
    sys.exit(1 if failed or blocked else 0)

main()
