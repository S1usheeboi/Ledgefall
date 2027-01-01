#!/usr/bin/env python3
"""Rasterises draw lists written by the headless preview, so screens can be checked without Unity.

Usage: dotnet run --project Tools/HeadlessTests -- --preview out && python3 Tools/render_preview.py out
Needs Pillow and a Liberation Sans or Arial font.
"""
import math, sys, glob, os
from concurrent.futures import ProcessPoolExecutor
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H, SS = 1920, 1080, 2
FONT = "/usr/share/fonts/truetype/liberation/LiberationSans-%s.ttf"
_fonts = {}

def font(size, bold):
    key = (size, bold)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(FONT % ("Bold" if bold else "Regular"), size)
    return _fonts[key]

def render(path, scale=1.0):
    k = SS * scale
    img = Image.new("RGB", (int(W * k), int(H * k)))
    dr = ImageDraw.Draw(img)
    tx = lambda x, y: ((x + W / 2) * k, (H / 2 - y) * k)
    for line in open(path, encoding="utf-8"):
        if line.startswith("Mesh\t"):
            x0, y0, w, h, name = line.rstrip("\n").split("\t")[1:]
            raw = os.path.join(os.path.dirname(path), name); size = (int(w), int(h))
            if size[0]:
                m = Image.frombytes("RGBA", size, open(raw, "rb").read()); img.paste(m, (int(x0), int(y0)), m); dr = ImageDraw.Draw(img)
                os.remove(raw)
            continue
        shape, x, y, w, h, rot, r, g, b, a, align, bold, text = line.rstrip("\n").split("\t", 12)
        x, y, w, h, rot, r, g, b, a = map(float, (x, y, w, h, rot, r, g, b, a))
        if a <= 0.003: continue
        rgb = tuple(max(0, min(255, round(c * 255))) for c in (r, g, b))
        if shape == "Text":
            f = font(max(4, round(h * k * 0.9)), bold == "1")
            anchor = {"Left": "lm", "Center": "mm", "Right": "rm"}[align]
            if a > 0.99: dr.text(tx(x, y), text, font=f, fill=rgb, anchor=anchor)
            else:
                m = Image.new("L", img.size); ImageDraw.Draw(m).text(tx(x, y), text, font=f, fill=round(255 * min(1, a)), anchor=anchor); img.paste(rgb, (0, 0), m)
            continue
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        P = lambda px, py: tx(x + px * c - py * s, y + px * s + py * c)
        if shape == "Rect": pts = [P(-w/2, -h/2), P(w/2, -h/2), P(w/2, h/2), P(-w/2, h/2)]
        elif shape == "Triangle": pts = [P(-w/2, -h/2), P(w/2, -h/2), P(0, h/2)]
        else: pts = [P(w/2 * math.cos(t * math.pi / 24), h/2 * math.sin(t * math.pi / 24)) for t in range(48)]
        if shape in ("Rect", "Triangle", "Circle") and a > 0.99: dr.polygon(pts, fill=rgb); continue
        x0, y0 = max(0, int(min(p[0] for p in pts)) - 2), max(0, int(min(p[1] for p in pts)) - 2)
        x1, y1 = min(img.size[0], int(max(p[0] for p in pts)) + 3), min(img.size[1], int(max(p[1] for p in pts)) + 3)
        if x1 <= x0 or y1 <= y0: continue
        a = min(1, a)
        if shape == "Glow":
            n = 128
            g1 = Image.radial_gradient("L").point(lambda v: round(255 * a * max(0, 1 - v / 181 * 1.41421) ** 2))
            cx, cy = tx(x, y); dw = max(1, int(w * k)); dh = max(1, int(h * k))
            img.paste(rgb, (int(cx - dw/2), int(cy - dh/2), int(cx - dw/2) + dw, int(cy - dh/2) + dh), g1.resize((dw, dh)))
            continue
        if shape == "Fade":
            g1 = Image.linear_gradient("L")  # black top, white bottom
            if abs(rot) > 90: g1 = g1.transpose(Image.FLIP_TOP_BOTTOM)
            fx0, fy0 = tx(x - w/2, y + h/2); dw, dh = int(w * k), int(h * k)
            img.paste(rgb, (int(fx0), int(fy0), int(fx0) + dw, int(fy0) + dh), g1.point(lambda v: round(v * a)).resize((dw, dh)))
            continue
        m = Image.new("L", (x1 - x0, y1 - y0)); md = ImageDraw.Draw(m)
        md.polygon([(p[0] - x0, p[1] - y0) for p in pts], fill=round(255 * a))
        if shape == "Ring":
            inner = [P(w * .43 * math.cos(t * math.pi / 24), h * .43 * math.sin(t * math.pi / 24)) for t in range(48)]
            md.polygon([(p[0] - x0, p[1] - y0) for p in inner], fill=0)
        img.paste(rgb, (x0, y0), m)
    out = path[:-4] + ".png"
    img.resize((int(W * scale), int(H * scale)), Image.LANCZOS).save(out)
    return out

if __name__ == "__main__":
    files = sorted(glob.glob(os.path.join(sys.argv[1], "*.tsv")))
    sc = float(sys.argv[2]) if len(sys.argv) > 2 else 1.0
    with ProcessPoolExecutor() as ex:
        for o in ex.map(render, files, [sc] * len(files)): pass
    print(len(files), "images")
