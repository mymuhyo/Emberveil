"""Draws every icon in the game as SVG and renders it with rsvg-convert.
Run: uv run Tools/make_icons.py"""
import math, pathlib, subprocess
from concurrent.futures import ThreadPoolExecutor

OUT = pathlib.Path(__file__).resolve().parent.parent / "Assets/_Game/Resources/Icons"
OUT.mkdir(parents=True, exist_ok=True)

def pt(cx, cy, r, deg):
    a = math.radians(deg - 90)
    return cx + r * math.cos(a), cy + r * math.sin(a)

def poly(points, **k): return f'<polygon points="{" ".join(f"{x:.1f},{y:.1f}" for x, y in points)}"{attrs(k)}/>'
def path(d, **k): return f'<path d="{d}"{attrs(k)}/>'
def circ(x, y, r, **k): return f'<circle cx="{x}" cy="{y}" r="{r}"{attrs(k)}/>'
def rect(x, y, w, h, rx=0, **k): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}"{attrs(k)}/>'
def group(inner, t): return f'<g transform="{t}">{inner}</g>'
def attrs(k): return "".join(f' {n.replace("_", "-")}="{v}"' for n, v in k.items())
def star(cx, cy, r, inner, n, turn=0, **k):
    return poly([pt(cx, cy, r if i % 2 == 0 else inner, turn + i * 180 / n) for i in range(n * 2)], **k)
def line(d, w=7, **k): return path(d, fill="none", stroke="url(#g)", stroke_width=w, stroke_linecap="round", stroke_linejoin="round", **k)
def dim(s): return f'<g opacity="0.55">{s}</g>'

SWORD = poly([(50, 8), (58, 20), (56, 62), (44, 62), (42, 20)]) + rect(30, 62, 40, 8, 4) + rect(45, 70, 10, 16, 3) + circ(50, 89, 6)
DAGGER = poly([(50, 14), (59, 34), (55, 60), (45, 60), (41, 34)]) + rect(34, 60, 32, 7, 3) + rect(46, 67, 8, 18, 3)
ARROW = poly([(50, 6), (66, 32), (54, 28), (54, 74), (46, 74), (46, 28), (34, 32)]) + poly([(46, 66), (32, 82), (32, 92), (46, 82)]) + poly([(54, 66), (68, 82), (68, 92), (54, 82)])
FLAME = path("M50 8 C58 28 80 36 76 62 C74 80 62 92 50 92 C36 92 24 80 25 62 C26 50 34 46 36 34 C42 38 44 44 44 50 C52 40 54 24 50 8 Z")
BELL = path("M50 12 C54 12 57 15 57 19 C72 24 74 40 75 56 C76 64 80 68 84 74 L16 74 C20 68 24 64 25 56 C26 40 28 24 43 19 C43 15 46 12 50 12 Z") + circ(50, 83, 8)
SHIELD = path("M50 8 L84 20 C84 52 76 78 50 94 C24 78 16 52 16 20 Z")
FEATHER = path("M78 12 C44 14 24 36 24 66 L16 90 L22 92 L32 74 C62 72 80 50 78 12 Z")
BOOT = path("M34 10 L62 10 L62 48 C70 56 88 58 88 74 L88 84 L28 84 L28 60 C34 50 34 34 34 10 Z")
def flake(cx=50, cy=50, r=40):
    s = ""
    for i in range(6):
        arm = f"M{cx} {cy} L{cx} {cy-r} M{cx} {cy-r*.62} L{cx-r*.24} {cy-r*.86} M{cx} {cy-r*.62} L{cx+r*.24} {cy-r*.86}"
        s += group(line(arm, 6.5), f"rotate({i*60} {cx} {cy})")
    return s
def ring(cx, cy, r, w=7): return f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="none" stroke="url(#g)" stroke-width="{w}"/>'
def wave(r, a0=-50, a1=50, cx=50, cy=84, w=7):
    (x0, y0), (x1, y1) = pt(cx, cy, r, a0), pt(cx, cy, r, a1)
    return line(f"M{x0:.1f} {y0:.1f} A{r} {r} 0 0 1 {x1:.1f} {y1:.1f}", w)
def crescent(cx, cy, r): return path(f"M{cx+r*.35} {cy-r*.94} A{r} {r} 0 1 0 {cx+r*.94} {cy+r*.35} A{r*.78} {r*.78} 0 1 1 {cx+r*.35} {cy-r*.94} Z")

ABILITIES = {
  # hue: dark, mid, light
  "orrin": (("#5a3a10", "#c98a28", "#ffe39a"), [
      group(BELL, "translate(27 34) scale(0.46)") + "".join(wave(r, -46, 46, 50, 74) for r in (48, 62)),
      SHIELD + f'<g fill="#7a4f16">{group(BELL, "translate(28 24) scale(0.44)")}</g>',
      group(BELL, "translate(18 4) scale(0.64)") + dim("".join(poly([pt(50, 78, 14, a-5), pt(50, 78, 44, a), pt(50, 78, 14, a+5)]) for a in (-100, -75, 75, 100))) + line("M14 88 L36 80 L50 90 L64 80 L86 88", 6)]),
  "brakka": (("#5a1410", "#d1492a", "#ffc074"), [
      group(FLAME, "translate(44 -2) scale(0.5) rotate(30)") + line("M14 78 C24 40 44 26 62 34", 8) + poly([(56, 60), (92, 64), (70, 92)]) + line("M66 52 L78 74", 8),
      "".join(group(path("M50 10 C70 10 86 24 88 44 L74 40 C72 30 62 22 50 22 Z") , f"rotate({a} 50 50)") for a in (0, 120, 240)) + circ(50, 50, 11),
      path("M50 88 C14 62 10 40 24 26 C36 16 48 24 50 34 C52 24 64 16 76 26 C90 40 86 62 50 88 Z") + f'<g fill="#7a1a12">{group(FLAME, "translate(30 28) scale(0.4)")}</g>']),
  "sable": (("#25124d", "#6d43c9", "#d9c4ff"), [
      group(DAGGER, "rotate(45 50 50) translate(6 -6)") + dim(line("M12 50 L34 28 M22 72 L40 54 M44 88 L60 72", 6)),
      "".join(group(FEATHER, f"rotate({a} 50 96) translate(30 4) scale(0.44) rotate(-45 50 50)") for a in (-44, 0, 44)),
      crescent(48, 46, 38) + group(DAGGER, "translate(34 26) scale(0.64) rotate(20 50 50)")]),
  "ilyra": (("#5c1a2e", "#e0683a", "#ffe0a0"), [
      group(FLAME, "rotate(45 50 50) translate(14 4) scale(0.72)") + dim(line("M12 88 L34 66 M10 66 L24 52 M34 90 L48 76", 6)),
      flake(),
      circ(50, 34, 17) + "".join(poly([pt(50, 34, 21, a-7), pt(50, 34, 31, a), pt(50, 34, 21, a+7)]) for a in range(0, 360, 45)) + star(24, 78, 13, 5, 4) + star(52, 84, 11, 4, 4) + star(78, 76, 13, 5, 4)]),
  "tamsin": (("#0f4238", "#2f9e78", "#d2ffdf"), [
      group(ARROW, "rotate(45 50 50)") + dim(ring(50, 50, 30, 4)),
      line("M12 34 L58 34 C76 34 76 12 60 14 M10 52 L76 52 C94 52 94 76 76 74 M22 70 L52 70 C66 70 66 90 52 88", 8),
      group(ARROW, "translate(14 -2) scale(0.72)") + path("M6 72 A44 44 0 0 1 94 72 L84 72 A34 34 0 0 0 16 72 Z") + line("M4 84 L96 84", 6)]),
}

GEM = poly([(50, 10), (80, 36), (50, 92), (20, 36)])
CLOAK = path("M50 10 C62 10 68 20 68 28 C84 44 86 70 88 90 C76 82 66 92 50 84 C34 92 24 82 12 90 C14 70 16 44 32 28 C32 20 38 10 50 10 Z")
ARMOR = path("M30 12 L42 20 L58 20 L70 12 L90 28 L80 46 L76 44 L76 88 L24 88 L24 44 L20 46 L10 28 Z")
BOOK = path("M10 22 C24 14 40 16 50 26 C60 16 76 14 90 22 L90 82 C76 76 60 76 50 86 C40 76 24 76 10 82 Z")
STEEL, FIRE, LEAF, SEA, NIGHT, GOLD = ("#2a2f4a", "#6d7ba8", "#e4ecff"), ("#4d1a14", "#c4552e", "#ffd08a"), ("#1c3a22", "#4f9a4c", "#d8ffb8"), ("#12304f", "#3a86c8", "#c9f1ff"), ("#2a1650", "#7b52cf", "#e4d2ff"), ("#4a3210", "#c2902c", "#fff0b0")
ITEMS = {
  "drift_boots": (SEA, BOOT + dim(line("M8 40 L22 40 M4 56 L18 56 M10 72 L20 72", 6))),
  "whetstone": (STEEL, group(SWORD, "rotate(45 50 50) scale(0.94)")),
  "reed_charm": (NIGHT, ring(50, 34, 20) + line("M50 54 L50 90 M38 58 L34 84 M62 58 L66 84", 6)),
  "oak_buckler": (LEAF, circ(50, 50, 40) + '<g fill="#2c5a30">' + circ(50, 50, 30) + "</g>" + circ(50, 50, 11)),
  "moss_shawl": (LEAF, CLOAK),
  "splitting_maul": (FIRE, rect(46, 24, 8, 68, 3) + path("M50 12 C30 4 14 16 10 36 C24 32 36 36 44 44 L56 44 C64 36 76 32 90 36 C86 16 70 4 50 12 Z")),
  "sunforged_blade": (GOLD, dim(star(50, 40, 44, 22, 8)) + group(SWORD, "scale(0.96) translate(2 2)")),
  "quillknife": (NIGHT, FEATHER),
  "galeband": (LEAF, ring(50, 54, 30, 11) + star(50, 22, 19, 8, 4)),
  "bloodvine": (FIRE, path("M50 8 C66 32 80 46 80 64 C80 82 66 94 50 94 C34 94 20 82 20 64 C20 46 34 32 50 8 Z") + '<g fill="#7a1a12">' + path("M36 60 C36 74 44 82 54 82 C42 88 28 78 30 62 Z") + "</g>"),
  "ember_codex": (FIRE, BOOK + '<g fill="#7a2a18">' + group(FLAME, "translate(31 28) scale(0.38)") + "</g>"),
  "starglass_rod": (NIGHT, group(rect(46, 40, 8, 56, 3) + star(50, 24, 23, 9, 5), "rotate(30 50 50)")),
  "tidestone": (SEA, circ(50, 50, 40) + '<g fill="none" stroke="#1c4f80" stroke-width="7" stroke-linecap="round"><path d="M18 46 C30 32 38 60 50 46 C62 32 70 60 82 46"/><path d="M24 66 C34 54 42 78 52 66 C62 54 68 76 78 64"/></g>'),
  "veilpiercer": (NIGHT, GEM + '<g fill="#4a2a96">' + poly([(50, 28), (64, 40), (50, 68), (36, 40)]) + "</g>"),
  "warden_plate": (STEEL, ARMOR),
  "mistcloak": (SEA, CLOAK + dim(line("M8 60 L20 60 M80 40 L94 40", 6))),
  "heartwood": (LEAF, path("M50 90 C14 64 8 42 22 26 C34 14 48 22 50 34 C52 22 66 14 78 26 C92 42 86 64 50 90 Z") + '<g fill="none" stroke="#2c5a30" stroke-width="5" stroke-linecap="round"><path d="M50 80 L50 46 M50 62 L38 50 M50 68 L62 54"/></g>'),
  "ashen_mail": (FIRE, ARMOR + '<g fill="#7a2a18">' + group(FLAME, "translate(33 34) scale(0.34)") + "</g>"),
  "bulwark_sigil": (GOLD, SHIELD + '<g fill="#7a5a16">' + star(50, 48, 24, 10, 6) + "</g>"),
}

SKULL = path("M50 10 C26 10 14 26 14 46 C14 60 22 66 28 70 L30 86 L70 86 L72 70 C78 66 86 60 86 46 C86 26 74 10 50 10 Z M34 40 A9 9 0 1 1 34 58 A9 9 0 1 1 34 40 Z M66 40 A9 9 0 1 1 66 58 A9 9 0 1 1 66 40 Z M50 60 L56 70 L44 70 Z", fill_rule="evenodd")
gear = "".join(group(rect(42, 6, 16, 20, 4), f"rotate({a} 50 50)") for a in range(0, 360, 45)) + path("M50 20 A30 30 0 1 0 50.1 20 Z M50 38 A12 12 0 1 1 49.9 38 Z", fill_rule="evenodd")
SYMBOLS = {
  "attack": group(SWORD, "rotate(45 50 50)") + group(SWORD, "rotate(-45 50 50)"),
  "minion": SKULL,
  "tower": path("M24 10 L36 10 L36 20 L44 20 L44 10 L56 10 L56 20 L64 20 L64 10 L76 10 L76 34 L68 40 L72 80 L82 90 L18 90 L28 80 L32 40 L24 34 Z"),
  "recall": path("M50 10 L90 46 L78 46 L78 88 L58 88 L58 62 L42 62 L42 88 L22 88 L22 46 L10 46 Z"),
  "shop": path("M14 26 L86 26 L78 66 L22 66 Z") + line("M4 14 L14 14 L24 66", 7) + circ(34, 82, 9) + circ(68, 82, 9),
  "coin": path("M50 8 A42 42 0 1 0 50.1 8 Z M50 20 A30 30 0 1 1 49.9 20 Z", fill_rule="evenodd") + star(50, 50, 22, 10, 4),
  "pause": rect(24, 16, 18, 68, 6) + rect(58, 16, 18, 68, 6),
  "play": path("M28 12 L84 50 L28 88 Z"),
  "gear": gear,
  "back": path("M58 14 L70 26 L46 50 L70 74 L58 86 L22 50 Z"),
  "close": group(rect(42, 6, 16, 88, 6), "rotate(45 50 50)") + group(rect(42, 6, 16, 88, 6), "rotate(-45 50 50)"),
  "check": path("M12 52 L26 38 L42 54 L76 18 L90 32 L42 82 Z"),
  "star": star(50, 53, 44, 19, 5),
  "skull": SKULL,
  "clock": path("M50 8 A42 42 0 1 0 50.1 8 Z M50 20 A30 30 0 1 1 49.9 20 Z", fill_rule="evenodd") + rect(46, 28, 8, 26, 4) + group(rect(46, 48, 8, 22, 4), "rotate(-60 50 52)"),
  "bridge": path("M6 70 L6 56 C30 34 70 34 94 56 L94 70 L80 70 L80 62 C62 50 38 50 20 62 L20 70 Z") + line("M30 60 L30 34 M50 52 L50 26 M70 60 L70 34", 6),
  "swords": group(SWORD, "rotate(45 50 50)") + group(SWORD, "rotate(-45 50 50)"),
  "blessing": group(FLAME, "translate(8 14) scale(0.84)") + line("M30 40 C16 34 10 22 12 8 M14 26 L4 20 M70 40 C84 34 90 22 88 8 M86 26 L96 20", 6),
  "fury": group(SWORD, "rotate(45 50 50)") + line("M12 40 L30 22 M8 58 L18 48 M46 14 L54 8", 6),
  "swift": line("M12 32 L58 32 C76 32 76 10 60 12 M8 52 L76 52 C94 52 94 76 76 74 M20 72 L50 72 C64 72 64 92 50 90", 8),
  "ward": SHIELD,
}

def svg(body, colors=None, shape="none"):
    d, m, l = colors or ("#ffffff", "#ffffff", "#ffffff")
    glyph = f'<linearGradient id="g" gradientUnits="userSpaceOnUse" x1="0" y1="8" x2="0" y2="92"><stop offset="0" stop-color="#ffffff"/><stop offset="1" stop-color="{l}"/></linearGradient>'
    back = f'<radialGradient id="b" cx="0.4" cy="0.28" r="0.95"><stop offset="0" stop-color="{m}"/><stop offset="1" stop-color="{d}"/></radialGradient><filter id="s" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx="0" dy="2.5" stdDeviation="2" flood-color="{d}" flood-opacity="0.9"/></filter>'
    head = f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="256" height="256"><defs>{glyph}{back}</defs>'
    if shape == "circle":
        return head + f'<circle cx="50" cy="50" r="50" fill="url(#b)"/><ellipse cx="50" cy="24" rx="36" ry="20" fill="#fff" opacity="0.10"/><g fill="url(#g)" filter="url(#s)" transform="translate(16 16) scale(0.68)">{body}</g></svg>'
    if shape == "square":
        return head + f'<rect width="100" height="100" rx="18" fill="url(#b)"/><rect x="3" y="3" width="94" height="94" rx="16" fill="none" stroke="{l}" stroke-opacity="0.35" stroke-width="3"/><g fill="url(#g)" filter="url(#s)" transform="translate(16 16) scale(0.68)">{body}</g></svg>'
    return head + f'<g fill="url(#g)" transform="translate(4 4) scale(0.92)">{body}</g></svg>'

jobs = {}
for hero, (colors, glyphs) in ABILITIES.items():
    for i, g in enumerate(glyphs): jobs[f"{hero}_{i+1}"] = svg(g, colors, "circle")
for name, (colors, g) in ITEMS.items(): jobs["item_" + name] = svg(g, colors, "square")
for name, g in SYMBOLS.items(): jobs["ui_" + name] = svg(g)

# Plain white shapes the interface tints and stretches.
def shape(size, body, defs=""): return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="{size}" height="{size}"><defs>{defs}</defs>{body}</svg>'
fall = '<linearGradient id="v" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff"/><stop offset="0.86" stop-color="#c9c9c9"/><stop offset="0.87" stop-color="#858585"/><stop offset="1" stop-color="#747474"/></linearGradient>'
soft = '<radialGradient id="r"><stop offset="0" stop-color="#fff"/><stop offset="0.5" stop-color="#fff" stop-opacity="0.45"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient>'
dish = '<radialGradient id="d"><stop offset="0" stop-color="#fff" stop-opacity="0.35"/><stop offset="0.8" stop-color="#fff" stop-opacity="0.6"/><stop offset="1" stop-color="#fff" stop-opacity="1"/></radialGradient>'
shade = '<linearGradient id="h" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient>'
jobs.update({
  "shape_round": shape(192, '<rect x="1" y="1" width="98" height="98" rx="28" fill="#fff"/>'),
  "shape_outline": shape(192, '<rect x="3" y="3" width="94" height="94" rx="27" fill="none" stroke="#fff" stroke-width="4"/>'),
  "shape_button": shape(192, '<rect x="1" y="1" width="98" height="98" rx="28" fill="url(#v)"/>', fall),
  "shape_circle": shape(192, '<circle cx="50" cy="50" r="49" fill="#fff"/>'),
  "shape_ring": shape(192, '<circle cx="50" cy="50" r="46.5" fill="none" stroke="#fff" stroke-width="5"/>'),
  "shape_dish": shape(192, '<circle cx="50" cy="50" r="49" fill="url(#d)"/>', dish),
  "shape_glow": shape(192, '<circle cx="50" cy="50" r="50" fill="url(#r)"/>', soft),
  "shape_shade": shape(192, '<rect width="100" height="100" fill="url(#h)"/>', shade),
  "shape_edge": shape(192, '<rect width="100" height="100" fill="url(#e)"/>', '<radialGradient id="e" cx="0.5" cy="0.5" r="0.72"><stop offset="0.62" stop-color="#fff" stop-opacity="0"/><stop offset="0.85" stop-color="#fff" stop-opacity="0.35"/><stop offset="1" stop-color="#fff"/></radialGradient>'),
  "shape_side": shape(192, '<rect width="100" height="100" fill="url(#w)"/>', '<linearGradient id="w"><stop offset="0" stop-color="#fff"/><stop offset="0.45" stop-color="#fff" stop-opacity="0.8"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient>'),
  "shape_badge": shape(192, '<path d="M50 3 L92 26 L92 74 L50 97 L8 74 L8 26 Z" fill="#fff"/>'),
})

def render(job):
    name, text = job
    subprocess.run(["rsvg-convert", "-w", "192", "-h", "192", "-o", str(OUT / f"{name}.png")], input=text.encode(), check=True)
with ThreadPoolExecutor(4) as pool: list(pool.map(render, jobs.items()))
print(len(jobs), "icons")
