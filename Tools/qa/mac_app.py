"""Checks a Mac app inside a zip without needing a Mac: layout, file modes, processors, version and code signature."""
import hashlib, plistlib, stat, struct, zipfile

ARM, INTEL = 0x0100000C, 0x01000007

def slices(b):
    """(processor, bytes) for each program in a Mac executable."""
    magic = struct.unpack(">I", b[:4])[0]
    if magic in (0xCAFEBABE, 0xCAFEBABF):
        wide = magic == 0xCAFEBABF
        for i in range(struct.unpack(">I", b[4:8])[0]):
            cpu, _, at, size = struct.unpack(">IIQQ" if wide else ">IIII", b[8 + i * (32 if wide else 20):][:24 if wide else 16])
            yield cpu, b[at:at + size]
    elif magic == 0xCFFAEDFE: yield struct.unpack("<I", b[4:8])[0], b

def is_program(b): return len(b) > 32 and b[:4] in (b"\xca\xfe\xba\xbe", b"\xca\xfe\xba\xbf", b"\xcf\xfa\xed\xfe")

def check_signature(code, what, slots=None):
    """Every page must match the signature's hashes, and so must the files it vouches for. macOS kills programs that fail this."""
    at, found = 32, None
    for _ in range(struct.unpack("<I", code[16:20])[0]):
        cmd, size = struct.unpack("<II", code[at:at + 8])
        if cmd == 0x1D: found = struct.unpack("<II", code[at + 8:at + 16])
        at += size
    if not found: raise ValueError(f"{what} has no code signature")
    sig = code[found[0]:found[0] + found[1]]
    magic, _, count = struct.unpack(">III", sig[:12])
    if magic != 0xFADE0CC0: raise ValueError(f"{what} has a broken code signature")
    checked = 0
    for i in range(count):
        _, off = struct.unpack(">II", sig[12 + i * 8:20 + i * 8])
        if struct.unpack(">I", sig[off:off + 4])[0] != 0xFADE0C02: continue
        cd = sig[off:]
        hash_at, _, special, pages, limit = struct.unpack(">IIIII", cd[16:36])
        size, kind, _, shift = cd[36:40]
        algo = {1: hashlib.sha1, 2: hashlib.sha256}.get(kind)
        if not algo: continue
        page = 1 << shift
        for n in range(pages):
            if algo(code[n * page:min(limit, (n + 1) * page)]).digest()[:size] != cd[hash_at + n * size:hash_at + (n + 1) * size]: raise ValueError(f"{what}: signature does not match the program")
        for slot, data in (slots or {}).items():
            have = cd[hash_at - slot * size:hash_at - (slot - 1) * size] if slot <= special else bytes(size)
            if have != algo(data).digest()[:size]: raise ValueError(f"{what}: signature does not cover the app's {'Info.plist' if slot == 1 else 'file list'}")
        checked += 1
    if not checked: raise ValueError(f"{what} has no readable signature")

def check(path, version):
    with zipfile.ZipFile(path) as z:
        infos = {i.filename: i for i in z.infolist()}
        if z.testzip(): raise ValueError("the zip is damaged")
        if {n.split("/")[0] for n in infos} != {"Ledgefall.app"} or any(".." in n.split("/") or "\\" in n for n in infos): raise ValueError("the zip must hold Ledgefall.app and nothing else")
        files = {n[len("Ledgefall.app/"):]: z.read(n) for n in infos if not n.endswith("/")}
    bad = [n for n in files if "DoNotShip" in n or "private-key" in n or n.endswith((".pdb", ".dSYM"))]
    if bad: raise ValueError("debug or private files are included: " + bad[0])
    info = plistlib.loads(files["Contents/Info.plist"])
    if info.get("CFBundleShortVersionString") != version: raise ValueError(f"the app says version {info.get('CFBundleShortVersionString')}")
    main = "Contents/MacOS/" + info["CFBundleExecutable"]
    if {ARM, INTEL} - {cpu for cpu, _ in slices(files[main])}: raise ValueError("the app must run on both Apple silicon and Intel Macs")
    for n, b in files.items():
        mode, host = infos["Ledgefall.app/" + n].external_attr >> 16, infos["Ledgefall.app/" + n].create_system
        if host != 3 or not stat.S_ISREG(mode): raise ValueError("the zip lost its Unix file modes")
        if is_program(b):
            if not mode & 0o111: raise ValueError(f"{n} is not marked as a program")
            for cpu, code in slices(b):
                check_signature(code, n, {1: files["Contents/Info.plist"], 3: files["Contents/_CodeSignature/CodeResources"]} if n == main else None)
    sealed = plistlib.loads(files["Contents/_CodeSignature/CodeResources"])["files2"]
    for n, entry in sealed.items():
        want = entry.get("hash2") if isinstance(entry, dict) else None
        if "Contents/" + n not in files: raise ValueError(f"{n} is signed but missing")
        if want and hashlib.sha256(files["Contents/" + n]).digest() != want: raise ValueError(f"{n} changed after signing")
    loose = [n for n in files if n not in (main, "Contents/_CodeSignature/CodeResources", "Contents/Info.plist", "Contents/PkgInfo") and n[len("Contents/"):] not in sealed]
    if loose: raise ValueError(f"{loose[0]} is not covered by the signature")
    return len(files)
