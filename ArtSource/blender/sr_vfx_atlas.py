"""Script 11 of UNITY_PLAN.md section 7: small pictures for effects, and the clod of snow. (snow-tiers.json comes from sr_snow_tiers.py.)

    blender -b --factory-startup -t 5 --python sr_vfx_atlas.py -- --out <staging folder> [--install]

tex-vfx.png: 512 x 512 RGBA, 4 x 4 cells of 128 px, cell 0 at the bottom left as in the letter atlas; straight alpha. Every cell keeps 4 px clear on all sides,
and the colour runs on under the clear part, so no dark or white line shows at an edge and mips do not mix neighbours.
vfx-cells.json names the cells (schema speedrunner.vfx/1). snow-clod.fbx: 20 triangles, about 1 m across, so a particle's size is its size in metres.
The snow has its own light and shade painted in (lit #F3F7FF, shade #C9CDF5, light from above left); pictures marked "tint" are white for a vertex colour.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import numpy as np  # noqa: E402

CELL, GRID, GUTTER, FINE = 128, 4, 4, 3
NAMES = ("puff-a", "puff-b", "puff-c", "puff-thin", "pop", "crumbs", "flake", "ribbon", "spark", "spark-small", "glow", "ring", "blob", "arc", "streak", "solid")
TINT = {"spark", "spark-small", "glow", "ring", "blob", "arc", "streak", "solid"}
SNOW, SHADE = np.array(C.rgb(C.COLOURS["snow"])) / 255, np.array(C.rgb(C.COLOURS["snowShade"])) / 255


def field():
    """Pixel middles of a fine cell: x right, y up, -1 to 1 inside the gutter."""
    n = CELL * FINE
    t = ((np.arange(n) + 0.5) / FINE - CELL / 2) / (CELL / 2 - GUTTER)
    return np.meshgrid(t, t, indexing="xy")


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def puff(seed, reach=0.78, soft=0.10, lumps=17):
    """A cloud of overlapping balls: the front surface gives the light, the outline is soft. world._puff has the same cauliflower shape."""
    x, y = field()
    rnd = np.random.RandomState(seed)
    balls = [(0.0, 0.0, 0.0, reach * 0.86)]
    for k in range(lumps):
        a, q = 2 * math.pi * (k * 0.618 + 0.1 * rnd.rand()), reach * (0.35 + 0.42 * rnd.rand())
        balls.append((q * math.cos(a), q * math.sin(a) * 0.9, 0.25 * rnd.rand(), reach * (0.30 + 0.22 * rnd.rand())))
    z = np.full(x.shape, -9.0)
    near = np.full(x.shape, 9.0)
    n = np.zeros((*x.shape, 3))
    for bx, by, bz, r in balls:
        d2 = (x - bx) ** 2 + (y - by) ** 2
        h = bz + np.sqrt(np.maximum(r * r - d2, 0))
        hit = (d2 < r * r) & (h > z)
        z[hit] = h[hit]
        near = np.minimum(near, np.sqrt(d2) - r)
        for c, v in enumerate(((x - bx) / r, (y - by) / r, np.sqrt(np.maximum(1 - d2 / (r * r), 0)))):
            n[..., c][hit] = v[hit]
    light = np.clip(0.50 + 0.62 * (n @ np.array([-0.42, 0.78, 0.46])), 0, 1) * (0.78 + 0.22 * step(-0.6, 0.5, y))
    light = np.where(near < 0, light, 0.75)
    return SHADE + (SNOW - SHADE) * light[..., None], step(0.0, -soft * 2.2, near)


def crumbs(seed, many, small, large, spread=0.86):
    """Loose grains of snow."""
    x, y = field()
    rnd = np.random.RandomState(seed)
    rgb, a = np.tile(SNOW, (*x.shape, 1)), np.zeros(x.shape)
    for _ in range(many):
        q, t, r = spread * math.sqrt(rnd.rand()), 2 * math.pi * rnd.rand(), small + (large - small) * rnd.rand() ** 2
        cx, cy = q * math.cos(t) * (1 - r), q * math.sin(t) * (1 - r)
        d = np.hypot(x - cx, (y - cy) * 1.15)
        hit = d < r * 1.05
        rgb[hit] = (SHADE + (SNOW - SHADE) * np.clip(0.75 + 0.7 * ((y - cy) - (x - cx) * 0.5) / r, 0, 1)[..., None])[hit]
        a = np.maximum(a, step(r, r - 0.025, d))
    return rgb, a


def white(a):
    return np.ones((*a.shape, 3)), a


def star(points, long, waist):
    """Star with hollow sides; the spark of the interface."""
    x, y = field()
    r, t = np.hypot(x, y), np.arctan2(x, y)
    w = np.abs(((t * points / (2 * math.pi) + 0.5) % 1) - 0.5) * 2                # 0 on a ray, 1 between two
    edge = long * waist / (waist + (1 - waist) * w ** 0.55 * (long / waist) ** 0.35)
    return white(step(edge + 0.02, edge - 0.02, r))


def pictures():
    x, y = field()
    r = np.hypot(x, y)
    streak = step(1.0, 0.1, np.abs(y) / np.maximum(0.55 * (1 - (np.clip(x + 1, 0, 2) / 2) ** 1.6), 1e-3)) * step(-1.0, -0.75, x) * step(1.0, 0.7, x)
    ragged = 0.55 + 0.22 * np.sin(9 * x + 1.3) * np.sin(4 * x) + 0.1 * np.sin(23 * x)
    return {
        "puff-a": puff(3), "puff-b": puff(8, 0.76, 0.10, 21), "puff-c": puff(15, 0.78, 0.12, 14), "puff-thin": (lambda q: (q[0], 0.70 * q[1]))(puff(21, 0.80, 0.22, 12)),
        "pop": puff(29, 0.74, 0.09, 9), "crumbs": crumbs(5, 26, 0.035, 0.13), "flake": (np.tile(SNOW, (*x.shape, 1)), step(0.78, 0.30, r)),
        "ribbon": (np.tile(SNOW, (*x.shape, 1)) * (1 - 0.10 * step(0.2, -0.8, y))[..., None], step(ragged, ragged - 0.5, y) * step(-1.0, -0.9, y) * step(-1.0, -0.7, x) * step(1.0, 0.7, x)),
        "spark": star(4, 0.97, 0.30), "spark-small": star(4, 0.70, 0.42), "glow": white(np.clip(1 - r, 0, 1) ** 2.0),
        "ring": white(step(0.13, 0.04, np.abs(r - 0.80))), "blob": white(step(1.0, 0.25, r)),
        "arc": white(step(0.12, 0.03, np.abs(r - 0.80)) * step(0.0, 0.5, y - 0.2 * np.abs(x))), "streak": white(streak), "solid": white((np.maximum(np.abs(x), np.abs(y)) < 1).astype(float)),
    }


def shrink(rgb, a):
    """Average the fine pixels with weight = alpha, then let the colour run on into the clear part."""
    n = CELL
    A = a.reshape(n, FINE, n, FINE).mean((1, 3))
    W = np.maximum(a, 1e-5)[..., None]
    col = (rgb * W).reshape(n, FINE, n, FINE, 3).sum((1, 3)) / W.reshape(n, FINE, n, FINE, 1).sum((1, 3))
    known = A > 0.02
    col[~known] = 0
    for _ in range(n):
        if known.all():
            break
        s, c = np.zeros_like(col), np.zeros(A.shape)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            k = np.roll(known, (dx, dy), (0, 1))
            if dx: k[0 if dx > 0 else -1, :] = False
            if dy: k[:, 0 if dy > 0 else -1] = False
            s += np.roll(col, (dx, dy), (0, 1)) * k[..., None]; c += k
        new = (~known) & (c > 0)
        col[new] = s[new] / c[new][:, None]
        known |= new
    A[:GUTTER, :] = A[-GUTTER:, :] = 0
    A[:, :GUTTER] = A[:, -GUTTER:] = 0
    return np.dstack([np.clip(col, 0, 1), np.clip(A, 0, 1)])


def atlas():
    img = np.zeros((CELL * GRID, CELL * GRID, 4))                                # row 0 at the bottom
    pics = pictures()
    for i, name in enumerate(NAMES):
        cx, cy = i % GRID * CELL, i // GRID * CELL
        img[cy:cy + CELL, cx:cx + CELL] = shrink(*pics[name])
    return (img[::-1] * 255 + 0.5).astype(np.uint8)


def clod():
    """An icosahedron with uneven corners and hard edges: a broken piece of snow. world._lump("clod")."""
    m, g = S.Mesh(), (1 + math.sqrt(5)) / 2
    rnd = np.random.RandomState(4)
    base = [S.Vector(q).normalized() for q in ((-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1))]
    pts = [q * (0.40 + 0.16 * rnd.rand()) for q in base]
    pts = [S.Vector((q.x * 1.12, q.y * 0.86, q.z)) for q in pts]
    for a, b, c in ((0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)):
        ids = [m.point(*pts[k]) for k in (a, b, c)]                              # points of its own: flat faces
        m.tri(*ids, C.mix(C.COLOURS["snow"], C.COLOURS["snowShade"], 0.55 * max(0, -(pts[a] + pts[b] + pts[c]).normalized().y)))
    return m


def main():
    S.start(__file__)
    out, put, _ = C.options()
    img = atlas()
    path = out / "tex-vfx.png"
    C.write_png(path, img.shape[1], img.shape[0], 4, img.tobytes())
    bad = [] if atlas().tobytes() == img.tobytes() else ["the atlas differs on a second run"]
    # read the finished file: clear gutters, something in every cell, no dark colour under the clear part
    w, h, ch, raw = C.read_png(path)
    pix = np.frombuffer(bytes(raw), np.uint8).reshape(h, w, ch)[::-1].astype(int)
    if (w, h, ch) != (512, 512, 4):
        bad.append(f"atlas {w} x {h} x {ch}")
    for i, name in enumerate(NAMES):
        q = pix[i // GRID * CELL:(i // GRID + 1) * CELL, i % GRID * CELL:(i % GRID + 1) * CELL]
        rim = np.concatenate([q[:GUTTER, :, 3].ravel(), q[-GUTTER:, :, 3].ravel(), q[:, :GUTTER, 3].ravel(), q[:, -GUTTER:, 3].ravel()])
        share = (q[..., 3] > 90).mean()
        if rim.max() > 0 or share < 0.01 or q[..., :3].min() < 180:
            bad.append(f"cell {name}: gutter {rim.max()}, covered {share:.3f}, darkest colour {q[..., :3].min()}")
    cells = C.write_json(out / "vfx-cells.json", {"schema": "speedrunner.vfx/1", "columns": GRID, "rows": GRID, "cellPixels": CELL, "gutterPixels": GUTTER, "count": len(NAMES),
                                                  "name": list(NAMES), "tint": [int(n in TINT) for n in NAMES]})

    def write(p):
        S.gk.reset_scene()
        clod().object("snow-clod")
        S.export(p)
    bad += S.twice(write, out / "snow-clod.fbx")
    faults, tris = S.common_checks(out / "snow-clod.fbx", 64, want_triangles={"snow-clod": 20})
    bad += faults
    ob = S.bpy.data.objects["snow-clod"]
    outward = all((q.normal.dot(q.center)) > 0 for q in ob.data.polygons)
    if not outward:
        bad.append("snow-clod: a face looks inwards")
    print(f"atlas {w} x {h}, {len(NAMES)} cells, {path.stat().st_size / 1024:.0f} KB; clod {tris} triangles, {max(ob.dimensions):.2f} m")
    # preview: the cells over snow blue and over the four tops, and the clod
    n, tops = CELL * GRID, [np.array(C.rgb(v)) for v in C.OWNER_TOPS.values()]
    sheet = np.zeros((n, n * 2, 3))
    a = pix[..., 3:] / 255
    colour = pix[..., :3].copy()
    for i, name in enumerate(NAMES):
        if name in TINT:
            colour[i // GRID * CELL:(i // GRID + 1) * CELL, i % GRID * CELL:(i % GRID + 1) * CELL] = C.rgb(C.COLOURS["amber"])
    for half in range(2):
        for i in range(16):
            back = np.array([120, 150, 205]) if half == 0 else tops[(i + i // 4) % 4]
            s = np.s_[i // GRID * CELL:(i // GRID + 1) * CELL, i % GRID * CELL:(i % GRID + 1) * CELL]
            sheet[s[0], half * n + i % GRID * CELL:half * n + (i % GRID + 1) * CELL] = colour[s] * a[s] + back * (1 - a[s])
    C.write_png(out / "preview-vfx.png", n * 2, n, 3, sheet[::-1].astype(np.uint8).tobytes())
    if not bad and put:
        src = [C.DESIGN_BLENDER / "world.py", C.DESIGN_BLENDER / "kit.py"]
        for file, target, kind, asset in ((path, C.ART / "Textures" / "tex-vfx.png", "texture", "tex-vfx"), (cells, C.DATA_ART / "vfx-cells.json", "data", "data-vfx-cells"), (out / "snow-clod.fbx", C.ART / "Models" / "snow-clod.fbx", "mesh", "snow-clod")):
            C.install(file, target)
            C.record(asset, target, __file__, src, kind, 20 if kind == "mesh" else 0, S.BLENDER)
    C.finish(bad, "sr_vfx_atlas")


if __name__ == "__main__":
    main()
