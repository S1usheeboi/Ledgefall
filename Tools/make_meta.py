#!/usr/bin/env python3
"""Writes missing Unity .meta files with stable ids, so a file added outside the editor keeps its identity."""
import hashlib, os, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
def meta(path, folder):
    m = path + ".meta"
    if os.path.exists(m): return 0
    rel = os.path.relpath(path, root).replace("\\", "/")
    guid = hashlib.md5(("ledgefall:" + rel).encode()).hexdigest()
    open(m, "w", newline="\n").write("fileFormatVersion: 2\nguid: " + guid + "\n" + ("folderAsset: yes\n" if folder else ""))
    return 1
n = 0
for base in ("Assets", "Server/Runtime"):
    for d, dirs, files in os.walk(os.path.join(root, base)):
        for x in dirs: n += meta(os.path.join(d, x), True)
        for x in files:
            if not x.endswith(".meta"): n += meta(os.path.join(d, x), False)
print(n, "meta files written")
