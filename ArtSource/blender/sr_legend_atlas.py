"""Script 1 of UNITY_PLAN.md section 7: the letter atlas of the key floor.

    <Blender's python3> -B sr_legend_atlas.py --out <staging folder> [--install]

Writes tex-key-legends.png (512 x 512, one channel, a distance field in 8 x 8 cells) and legend-cells.json, both as formats.md section 4 says.
The shapes come from glyphs.sdf() of the design, so the letters on the keys are the drawings that the owner saw in the pictures.
Needs numpy, which Blender's own Python brings along; Blender itself is not started.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

import numpy as np  # noqa: E402

sys.path.insert(0, str(C.DESIGN_BLENDER))
import glyphs as G  # noqa: E402

# The design draws the ring as a bare circle, which reads as the letter O between real letters. SURFACE_AND_CREW.md 2.3 forbids a picture
# that reads as a letter, so the keys show a ring with a dot in the middle: a target. Two shapes, as that rule allows. glyphs.py stays frozen.
G.ALL["ring"] = [*G.ALL["ring"], ("d", 4, 4, 0.95)]

# The pictures on the timing lamps of zones 4 to 9 (SR/Lamp): go, too late to start, the danger acts. Thick, because a lamp is read from 20 m.
G.ALL["tick"] = [("s", 1.7, [(1.15, 4.0), (3.15, 1.95), (6.85, 6.2)])]
G.ALL["hourglass"] = [("s", 1.25, [(1.6, 6.95), (6.4, 6.95)]), ("s", 1.25, [(1.6, 1.05), (6.4, 1.05)]), ("f", 0.35, [(2.1, 6.6), (3.75, 4.0), (4.25, 4.0), (5.9, 6.6)]),
                      ("f", 0.35, [(2.1, 1.4), (5.9, 1.4), (4.25, 4.0), (3.75, 4.0)])]
G.ALL["cross"] = [("s", 1.8, [(1.55, 1.55), (6.45, 6.45)]), ("s", 1.8, [(1.55, 6.45), (6.45, 1.55)])]

SIZE, COLUMNS, CELL = 512, 8, 64
SPAN = 3.2                                                      # glyph units for a change of 1.0 in value
UNITS = 10.0                                                    # a cell shows 10 x 10 glyph units, the glyph lies in 0 to 8
SIGNALS = ("chevron", "chevron2", "lipbar", "arrow_left", "arrow_right", "hook", "bank", "go", "roof", "zigzag", "ring", "line")
SIGNS = "0123456789+'!-"
LAMPS = ("tick", "hourglass", "cross")                          # at the end, so every older cell keeps its number; with them the atlas is full
COUNT = 64
METRES = {"bank": 2.0, "go": 2.2, "block": 1.5}                 # side of the whole cell on the key; everything else 1.0
WINDOW = {"block": 15.0}                                        # the block is 12 units wide


def cells():
    """[(glyph name, group)] in atlas order, cell 0 first."""
    out = [(c, "letter") for c in sorted(G.LETTERS)]
    out += [(s, "signal") for s in SIGNALS] + [("block", "block")] + [(n, "emblem") for n in C.CREW_ORDER] + [(c, "sign") for c in SIGNS]
    return out + [(s, "signal") for s in LAMPS]


def field(name, pixels=CELL):
    """Distance field of one glyph, first line at the bottom, values 0 to 1."""
    w = WINDOW.get(name, UNITS)
    t = 4.0 - w / 2 + (np.arange(pixels) + 0.5) * w / pixels
    x, y = np.meshgrid(t, t, indexing="xy")
    return np.clip(0.5 - G.sdf(name, x, y) / SPAN, 0, 1)


def build():
    """(pixels with the first line at the top, wire data)"""
    names = cells()
    page = np.zeros((SIZE, SIZE))                               # first line at the bottom, as Unity's V
    for i, (name, _) in enumerate(names):
        r, c = i // COLUMNS, i % COLUMNS
        page[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] = field(name)
    pixels = np.round(page * 255).astype(np.uint8)[::-1]
    metres = [METRES.get(n, 1.0) for n, _ in names]
    spans = [SPAN / WINDOW.get(n, UNITS) * m for (n, _), m in zip(names, metres)]
    wire = {"schema": "speedrunner.legend-cells/1", "texture": "tex-key-legends", "size": SIZE, "columns": COLUMNS, "count": len(names),
            "name": [n for n, _ in names], "group": [g for _, g in names], "metres": metres, "range": spans}
    return pixels, wire


def sample(page, cell, x, z, metres):
    """What the shader reads: value at the legend coordinate (x, z) in metres, bilinear, 0 outside the cell. page: first line at the bottom."""
    u, v = x / metres + 0.5, z / metres + 0.5
    inside = (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
    px, py = (cell % COLUMNS + np.clip(u, 0, 1)) * CELL - 0.5, (cell // COLUMNS + np.clip(v, 0, 1)) * CELL - 0.5
    x0, y0 = np.floor(px).astype(int), np.floor(py).astype(int)
    fx, fy = px - x0, py - y0
    at = lambda i, j: page[np.clip(j, 0, SIZE - 1), np.clip(i, 0, SIZE - 1)]
    val = (at(x0, y0) * (1 - fx) + at(x0 + 1, y0) * fx) * (1 - fy) + (at(x0, y0 + 1) * (1 - fx) + at(x0 + 1, y0 + 1) * fx) * fy
    return np.where(inside, val, 0.0)


def check(png, wire):
    """Read the finished files back and compare every cell with the drawing."""
    bad = []
    w, h, n, raw = C.read_png(png)
    if (w, h, n) != (SIZE, SIZE, 1):
        return [f"the texture is {w} x {h} with {n} channels"]
    page = (np.frombuffer(raw, np.uint8).reshape(h, w)[::-1]).astype(float) / 255
    if wire["count"] != COUNT or any(len(wire[k]) != COUNT for k in ("name", "group", "metres", "range")):
        bad.append(f"not {COUNT} cells")
    if wire["name"][:26] != list("ABCDEFGHIJKLMNOPQRSTUVWXYZ") or wire["name"][26:38] != list(SIGNALS) or wire["name"][38] != "block" or tuple(wire["name"][39:47]) != C.CREW_ORDER \
            or "".join(wire["name"][47:61]) != SIGNS or tuple(wire["name"][61:]) != LAMPS:
        bad.append("the cells are not in the order of formats.md")
    worst = 0.0
    for i, name in enumerate(wire["name"]):
        m, unit = wire["metres"][i], wire["metres"][i] / WINDOW.get(name, UNITS)
        t = np.linspace(-m / 2, m / 2, 401)[1:-1]
        x, z = np.meshgrid(t, t, indexing="xy")
        got = (0.5 - sample(page, i, x, z, m)) * wire["range"][i] / unit            # distance in glyph units as the shader sees it
        want = G.sdf(name, x / unit + 4, z / unit + 4)
        near = np.abs(want) < 0.4                                                   # around the outline: this is what is drawn
        off = float(np.max(np.abs(got - want)[near]))
        cover = float(np.mean((got < 0) != (want < 0)))
        rim = np.ones_like(want, bool)
        rim[4:-4, 4:-4] = False
        worst = max(worst, off)
        if off > 0.10 or cover > 0.008:                                             # inner corners round off a little; 0.10 units are 10 mm
            bad.append(f"cell {i} {name}: outline off by {off:.3f} units, {100 * cover:.2f}% of the area differs")
        if name != "block" and float(np.min(want[rim])) < 0.8:
            bad.append(f"cell {i} {name}: no room for the outline of 0.8 units at the border")
    print(f"cells {wire['count']}, largest error of an outline {worst:.3f} glyph units ({worst * 100:.0f} mm on a key)")
    return bad


def sheet(png, wire, path):
    """Preview: every cell drawn the way the key shader draws it, on its key colour."""
    w, h, _, raw = C.read_png(png)
    page = (np.frombuffer(raw, np.uint8).reshape(h, w)[::-1]).astype(float) / 255
    side, gap = 168, 8
    rows = (wire["count"] + COLUMNS - 1) // COLUMNS
    img = np.zeros((rows * (side + gap) + gap, COLUMNS * (side + gap) + gap, 3))
    img[:] = np.array(C.rgb(C.COLOURS["snow"])) / 255
    col = lambda n: np.array(C.rgb(n)) / 255
    tops = [col(C.OWNER_TOPS[g]) for g in C.GROUPS]
    for i, name in enumerate(wire["name"]):
        m, rng = wire["metres"][i], wire["range"][i]
        size = 1.76 if name not in ("bank", "go", "block") else 2.6
        t = (np.arange(side) + 0.5) / side * size - size / 2
        x, z = np.meshgrid(t, t, indexing="xy")
        val = sample(page, i, x, z, m)
        aa = size / side / rng
        fill = np.clip((val - 0.5) / aa + 0.5, 0, 1)[..., None]
        line = np.clip((val - (0.5 - 0.08 / rng)) / aa + 0.5, 0, 1)[..., None]
        base = np.broadcast_to(tops[(i // 8 + i) % 4], (side, side, 3)).copy()
        grp = wire["group"][i]
        if grp == "letter":
            out = base + (col(C.COLOURS["cream"]) - base) * fill * 0.85
        elif name in ("chevron", "hook", "go", "roof", "arrow_left", "arrow_right"):
            out = base + (col(C.COLOURS["cream"]) - base) * line
            out = out + (col(C.COLOURS["aqua"]) - out) * fill
        elif name in ("bank", "chevron2", "lipbar"):
            base[:] = col(C.COLOURS["amber"])
            out = base + (col(C.COLOURS["ink"]) - base) * fill
        elif name == "zigzag":
            base[:] = col(C.COLOURS["coral"])
            out = base + (col(C.COLOURS["white"]) - base) * fill
        elif grp in ("emblem", "sign"):
            base[:] = col(C.COLOURS["cream"])
            out = base + (col(C.COLOURS["ink"]) - base) * fill
        else:
            out = base + (col(C.COLOURS["white"]) - base) * fill
        y0, x0 = gap + (i // COLUMNS) * (side + gap), gap + (i % COLUMNS) * (side + gap)
        img[y0:y0 + side, x0:x0 + side] = out[::-1]
    data = np.round(np.clip(img, 0, 1) * 255).astype(np.uint8)
    C.write_png(path, img.shape[1], img.shape[0], 3, data.tobytes())


def main():
    out, put, _ = C.options()
    png, js = out / "tex-key-legends.png", out / "legend-cells.json"
    first = None
    for _ in range(2):
        pixels, wire = build()
        C.write_png(png, SIZE, SIZE, 1, pixels.tobytes())
        C.write_json(js, wire)
        now = png.read_bytes() + js.read_bytes()
        same = first is None or first == now
        first = now
    bad = check(png, C.read_json(js))
    if not same:
        bad.append("a second run gives other bytes")
    sheet(png, C.read_json(js), out / "preview-legends.png")
    if not bad and put:
        src = [C.DESIGN_BLENDER / "glyphs.py"]
        C.install(png, C.ART / "Textures" / "tex-key-legends.png")
        C.install(js, C.DATA_ART / "legend-cells.json")
        C.record("tex-key-legends", C.ART / "Textures" / "tex-key-legends.png", __file__, src, "texture", note="512 x 512, one channel, linear, distance field, no compression")
        C.record("data-legend-cells", C.DATA_ART / "legend-cells.json", __file__, src, "data")
    C.finish(bad, "sr_legend_atlas")


if __name__ == "__main__":
    main()
