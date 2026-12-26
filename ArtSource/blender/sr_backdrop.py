"""Script 10 of UNITY_PLAN.md section 7: the surroundings of the road. Snow pines, pastel city blocks with lit windows, clouds, road lamp, banners, low
snow hills and Beacon Hill with the Crown.

    blender -b --factory-startup -t 5 --python sr_backdrop.py -- --out <staging folder> [--install]

Measures and colours come from world.py (pine, tower, puff_cloud, lamp, banner) and s_map.py (the Crown), rebuilt with few triangles. The front of every
model looks along +Z of Unity (F z); its pivot is the middle of its foot at the height of the snow. Walls, masts and trunks reach below the pivot, so that
nothing floats on a slope. Where the pieces stand is written by sr_backdrop_layout.py.

Signals stay signals (LEVEL_DESIGN.md 6): no coral on anything here, no lit-key amber; lamps are cream; aqua only on the banners beside the road.
"""
import json
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402

CITY = C.design_constants("world", "CITY")[0]
SKY, PEACH, LILAC, SUN, MINT, PINK, BLUE = (C.mix(c, "#FFFFFF", t) for c, t in zip(CITY, (0.15, 0.45, 0.2, 0.35, 0.2, 0.45, 0.15)))   # a warm wall in the shade turns brown: those get more white
GREEN, UNDER, TRUNK = "#3F9E96", "#2F7F7C", "#7A5A6A"            # skirts of a pine, their shaded lower side, its trunk
LIT, GLASS, LAMP = "#FFE09A", "#CBEBFF", "#FFF6E0"             # window with light, window without, lamp
SNOW, SHADE = "snow", "snowShade"
HAZE, HAZE2, HAZE3 = "#A9B4EE", "#8F9BE6", "#7F78D8"            # the far things are painted deeper than they look: the fog takes two thirds away
FORBIDDEN = ("coral", "amber")
LAMP_HEAD, BANNER_TOP = 7.0, 4.8                                # metres above the pivot
ROOT = 6.0                                                      # how far masts reach below it: zone 1 lies five metres above its basin


# ---------------------------------------------------------------- pines

def tier(m, n, y0, y1, r, turn, rnd, under):
    """One skirt: a wavy green hem and the snow that lies on it up to the tip."""
    hem, edge = [], []
    for i in range(n):
        a = 2 * math.pi * (i + turn) / n
        out = i % 2 == 0
        q = r * (1.04 if out else 0.84) * rnd.uniform(0.95, 1.05)
        y = y0 + (y1 - y0) * ((-0.05 if out else 0.055) + rnd.uniform(-0.015, 0.015))
        hem.append(m.point(q * math.sin(a), y, q * math.cos(a)))
        q *= 0.955
        edge.append(m.point(q * math.sin(a), y + (y1 - y0) * (0.13 if out else 0.085), q * math.cos(a)))
    tip = m.point(0, y1, 0)
    m.loops([hem, edge, [tip] * n], [GREEN, SNOW], caps=(UNDER if under else None, None))


def pine(m, h, seed, tiers=3, lean=0.0):
    rnd = random.Random(seed)
    rows = {3: ((10, 0.13, 0.62, 0.315, True), (8, 0.37, 0.82, 0.25, True), (6, 0.61, 1.0, 0.18, False)), 2: ((10, 0.15, 0.72, 0.40, True), (8, 0.45, 1.0, 0.29, True))}[tiers]
    with m.push(rot=(lean, 360 * rnd.random(), 0), scale=h):
        m.tube([(0, -0.16, 0), (0, 0.2, 0)], 0.05, TRUNK, segs=3, caps=False)
        for n, y0, y1, r, under in rows:
            tier(m, n, y0, y1, r, rnd.random(), rnd, under)


PINES = {"s": (3.2, 5, 2), "m": (5.0, 11, 3), "l": (7.4, 23, 3)}
GROVES = {  # x, z, height, seed, tiers
    "a": ((-2.3, 0.4, 7.0, 31, 3), (1.3, -0.9, 5.4, 32, 3), (3.5, 1.3, 4.2, 33, 3), (-0.2, 2.2, 2.7, 34, 2)),
    "b": ((0.5, 0.2, 6.2, 41, 3), (-2.7, 1.1, 4.4, 42, 3), (2.7, 1.8, 2.9, 43, 2)),
}


def grove(which):
    m = S.Mesh()
    for x, z, h, seed, tiers in GROVES[which]:
        with m.push((x, 0, z)):
            pine(m, h, seed, tiers)
    return m


def single(size):
    m = S.Mesh()
    pine(m, *PINES[size])
    return m


# ---------------------------------------------------------------- city blocks

def flat(m, q, colour, glow=0.0):
    """A quad with points of its own, so its edges stay sharp."""
    m.quad(*(m.point(*v) for v in q), colour, glow)


def walls(m, w, d, y0, y1, colour, cut):
    """Four walls, with a cut corner between them when cut > 0. The cut corners take a lighter tone: from far they look like a rounded edge in the light."""
    x, z = w / 2, d / 2
    light, own = C.mix(S.hexa(colour), "#FFFFFF", 0.28), 0.3 if colour != SNOW else 0.0          # own: share of its own light, so a wall in the shade stays a pastel
    run = [((-x + cut, z), (x - cut, z)), ((x, z - cut), (x, -z + cut)), ((x - cut, -z), (-x + cut, -z)), ((-x, -z + cut), (-x, z - cut))]
    for k, (a, b) in enumerate(run):
        flat(m, ((a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])), colour, own)
        c = run[(k + 1) % 4][0]
        if cut > 0:
            flat(m, ((b[0], y0, b[1]), (c[0], y0, c[1]), (c[0], y1, c[1]), (b[0], y1, b[1])), light, own)


def slab(m, w, d, y0, y1, cut, inset):
    """Snow on a roof: its rim hangs a little over the wall."""
    ring = lambda q, y: [m.point(*v) for v in [(sx * (w / 2 + q - (cut if k else 0)), y, sz * (d / 2 + q - (0 if k else cut))) for sx, sz, k in
                                               ((-1, 1, 1), (1, 1, 1), (1, 1, 0), (1, -1, 0), (1, -1, 1), (-1, -1, 1), (-1, -1, 0), (-1, 1, 0))]]
    low, high = ring(0.16, y0), ring(-inset, y1)
    m.loops([low, high], SNOW)
    m.fan(high, SNOW, own=False)


def lid(m, w, d, y0, y1):
    """The same for the far detail: a plain flat block without a lower side."""
    x, z, i = w / 2 + 0.16, d / 2 + 0.16, 0.35
    p, q = [(-x, y0, z), (x, y0, z), (x, y0, -z), (-x, y0, -z)], [(-x + i, y1, z - i), (x - i, y1, z - i), (x - i, y1, -z + i), (-x + i, y1, -z + i)]
    low, high = [m.point(*v) for v in p], [m.point(*v) for v in q]
    m.loops([low, high], SNOW)
    m.fan(high, SNOW, own=False)


def roof(m, kind, w, y, near):
    """The four winter roofs of the design: dome, block, spire, stacked discs."""
    n = 8 if near else 6
    if kind == "dome":
        m.lathe([(0.44 * w, 0), (0.34 * w, 0.2 * w), (0, 0.33 * w)], n, SNOW, (0, y, 0))
    elif kind == "block":
        b, h = 0.62 * w, 0.4 * w
        walls(m, b, b, y, y + h, SNOW, 0.0)
        x = b / 2
        flat(m, ((-x, y + h, x), (x, y + h, x), (x, y + h, -x), (-x, y + h, -x)), SNOW)
    elif kind == "spire":
        turn = 0.5
        ring = [(0.5 * w * math.sin(2 * math.pi * (i + turn) / 6), 0.5 * w * math.cos(2 * math.pi * (i + turn) / 6)) for i in range(6)]
        for a, b in zip(ring, ring[1:] + ring[:1]):
            m.tri(m.point(a[0], y, a[1]), m.point(b[0], y, b[1]), m.point(0, y + 0.85 * w, 0), SNOW)
    elif kind == "steps":
        for r, y0, y1 in ((0.42, 0, 0.17), (0.27, 0.17, 0.34)) if near else ((0.4, 0, 0.2),):
            m.lathe([(r * w, y0 * w), (r * w * 0.92, y1 * w), (0, y1 * w)], n if near else 5, SNOW, (0, y, 0))


def windows(m, w, d, h, nx, nz, side, rnd, share=0.55, size=(0.56, 0.50)):
    """Front: nx by nz. side: (columns, on the left?, on the right?). At least one window in every row of the front is lit, so a wall never looks empty."""
    top, foot = h - 1.1, 1.4
    step = (top - foot) / nz
    for k in range(nz):
        y = foot + (k + 0.5) * step
        lucky = rnd.randrange(nx)
        for i in range(nx):
            on = i == lucky or rnd.random() < share
            pane(m, ((i + 0.5) / nx - 0.5) * w * 0.86, y, d / 2 + 0.04, w / nx * size[0], step * size[1], on, 0)
        for s, wanted in ((1, side[1]), (-1, side[2])):
            for i in range(side[0] if wanted else 0):
                pane(m, ((i + 0.5) / side[0] - 0.5) * d * 0.86, y, w / 2 + 0.04, d / side[0] * size[0], step * size[1], rnd.random() < share, s)


def pane(m, a, y, out, w, h, on, side):
    c, g = (LIT, 1.0) if on else (GLASS, 0.0)
    p = [(a - w / 2, y - h / 2), (a + w / 2, y - h / 2), (a + w / 2, y + h / 2), (a - w / 2, y + h / 2)]
    if side == 0:
        flat(m, [(x, q, out) for x, q in p], c, g)
    else:                                                       # +1: F x, the left side; the row runs the other way so the pane looks outwards
        flat(m, [(side * out, q, -side * x) for x, q in p], c, g)


#         x, z of the middle, width, depth, height, colour, roof, windows across the front and up, windows (columns, left, right) of the sides
BLOCKS = {
    "a": ((-6.0, 0.0, 5.4, 5.2, 11.0, LILAC, "dome", 3, 5, (1, 0, 1)), (0.0, 1.4, 5.0, 4.8, 7.4, SUN, "block", 3, 3, (1, 0, 0)), (6.0, -0.6, 5.0, 4.8, 14.5, SKY, "spire", 3, 6, (1, 1, 0))),
    "b": ((-4.4, 0.6, 6.2, 5.6, 8.6, MINT, "steps", 3, 4, (1, 0, 1)), (3.4, -0.8, 6.0, 5.6, 13.4, PEACH, "block", 3, 6, (2, 1, 1))),
    "c": ((-5.8, -0.6, 4.8, 4.8, 15.5, BLUE, "spire", 3, 6, (1, 0, 1)), (0.0, 1.0, 5.4, 5.0, 9.6, PINK, "dome", 3, 4, (1, 0, 0)), (6.0, 0.0, 5.2, 5.0, 6.8, SUN, "spire", 3, 3, (1, 1, 0))),
    "d": ((-3.6, 0.0, 5.4, 5.4, 17.0, LILAC, "steps", 3, 7, (1, 1, 1)), (3.4, 1.2, 5.6, 5.0, 8.4, SKY, "dome", 3, 4, (1, 1, 0))),
    "e": ((-5.8, 0.8, 5.2, 5.0, 7.4, PEACH, "spire", 3, 3, (1, 0, 1)), (0.2, -0.4, 5.4, 5.2, 12.2, MINT, "dome", 3, 5, (1, 0, 1)), (6.2, 0.6, 5.0, 4.8, 9.2, LILAC, "block", 3, 4, (1, 1, 0))),
    "f": ((-3.8, 0.6, 6.0, 5.4, 9.8, SUN, "block", 3, 4, (2, 0, 1)), (3.4, -0.6, 5.6, 5.4, 18.0, BLUE, "dome", 3, 7, (2, 1, 1))),
}


def block(which, near=True):
    m, rnd = S.Mesh(), random.Random("block " + which)
    for x, z, w, d, h, colour, kind, nx, nz, side in BLOCKS[which]:
        with m.push((x, 0, z)):
            if near:
                walls(m, w, d, -3.0, h, colour, 0.1 * min(w, d))
                slab(m, w, d, h - 0.12, h + 0.5, 0.1 * min(w, d), 0.55)
                roof(m, kind, w, h + 0.5, True)
                windows(m, w, d, h, nx, nz, side, rnd)
            else:
                walls(m, w, d, -3.0, h, colour, 0.0)
                lid(m, w, d, h - 0.12, h + 0.5)
                roof(m, kind, w, h + 0.5, False)
                windows(m, w, d, h, 2, 3, (0, 0, 0), rnd, 0.6, (0.6, 0.5))
    return m


# ---------------------------------------------------------------- clouds, lamp, banners

def cloud(seed, balls):
    m, rnd = S.Mesh(), random.Random(seed)
    for i in range(balls):
        r = (1.25 - 0.42 * abs(i - (balls - 1) / 2) / ((balls - 1) / 2)) * rnd.uniform(0.92, 1.1)
        with m.push(((i - (balls - 1) / 2) * 1.12, 0, rnd.uniform(-0.45, 0.45)), scale=(1.2, 0.95, 1.0)):
            m.ball(r, segs=8, rings=4, colour="white", glow=0.5)                  # half of its light is its own: from below a cloud is no grey lump
    m.p = [(x, y if y > 0 else 0.35 * y, z) for x, y, z in m.p]                 # flat below
    m.pc = [C.mix("#D5DDF8", "#FFFFFF", min(max((y + 0.35) / 1.0, 0), 1)) for _, y, _ in m.p]
    m.p = [(3.2 * x, 3.2 * y, 3.2 * z) for x, y, z in m.p]
    return m


def lamp():
    """Leaning head with 3 x 2 round lamps, seen from the front (+z); 7 m above the road, with a mast that reaches down into the basin."""
    m = S.Mesh()
    m.tube([(0, -ROOT, -0.1), (0, LAMP_HEAD, -0.1)], [0.2, 0.15], "white", segs=5, caps=False)
    with m.push((0, LAMP_HEAD + 0.1, 0.0), (18, 0, 0)):
        x, y, c = 1.35, 0.68, 0.22
        edge = [(-x + c, -y), (x - c, -y), (x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c)]
        front, back = [m.point(a, b, 0.2) for a, b in edge], [m.point(a, b, -0.2) for a, b in edge]
        m.loops([back, front], "indigo")
        m.fan([m.point(a, b, 0.2) for a, b in edge], "indigo", own=False)
        m.quad(back[7], back[6], back[3], back[2], "indigo")
        for i in range(3):
            for k in range(2):
                ring = [m.point(0.8 * (i - 1) + 0.33 * math.sin(math.pi / 4 * (q + 0.5)), 0.31 * (2 * k - 1) + 0.29 * math.cos(math.pi / 4 * (q + 0.5)), 0.23) for q in range(8)][::-1]
                m.fan(ring, LAMP, glow=1.0, own=False)
        with m.push((0, y - 0.03, 0)):
            p = [(-x + 0.05, 0, 0.3), (x - 0.05, 0, 0.3), (x - 0.05, 0, -0.3), (-x + 0.05, 0, -0.3)]
            q = [(-x + 0.3, 0.24, 0.12), (x - 0.3, 0.24, 0.12), (x - 0.3, 0.24, -0.12), (-x + 0.3, 0.24, -0.12)]
            low, high = [m.point(*v) for v in p], [m.point(*v) for v in q]
            m.loops([low, high], SNOW)
            m.fan(high, SNOW, own=False)
    return m


def banner(cloth, stripe):
    """One cloth on a pole, to the left of it (F x); the snow of the roofs is left out here."""
    m = S.Mesh()
    m.tube([(0, -ROOT, 0), (0, BANNER_TOP, 0)], 0.09, "white", segs=4, caps=False)
    m.ball(0.21, (0, BANNER_TOP + 0.05, 0), "gold", segs=5, rings=3)
    y0, y1, z = 1.5, 4.3, 0.035
    cuts = (0.1, 0.62, 0.78, 1.3)
    for a, b, col in zip(cuts, cuts[1:], (cloth, stripe, cloth)):
        flat(m, ((a, y0, z), (b, y0, z), (b, y1, z), (a, y1, z)), col)
        flat(m, ((b, y0, -z), (a, y0, -z), (a, y1, -z), (b, y1, -z)), col)
    return m


def bannerline():
    """Pennants on a slack line between two poles, 8 m wide."""
    m, half, n = S.Mesh(), 4.0, 7
    high = lambda x: 3.55 - 0.65 * (1 - (x / half) ** 2)
    for s in (-1, 1):
        m.tube([(s * half, -ROOT, 0), (s * half, 3.75, 0)], 0.075, "white", segs=4, caps=False)
        m.ball(0.17, (s * half, 3.8, 0), "gold", segs=4, rings=2)
    for i in range(n):
        a, b = -half + 2 * half * i / n, -half + 2 * half * (i + 1) / n
        for z, flip in ((0.02, False), (-0.02, True)):
            rope = [(a, high(a) - 0.05, z), (b, high(b) - 0.05, z), (b, high(b), z), (a, high(a), z)]
            flag = [(a + 0.17, high(a + 0.17) - 0.04, z), ((a + b) / 2, high((a + b) / 2) - 0.95, z), (b - 0.17, high(b - 0.17) - 0.04, z)]
            flat(m, rope[::-1] if flip else rope, "cream")
            m.tri(*(m.point(*q) for q in (flag[::-1] if flip else flag)), ("violet", "cream", "aqua")[i % 3])
    return m


# ---------------------------------------------------------------- the horizon

HILL, WIDE = 19.0, 30.0


def crownhill():
    """Beacon Hill: soft shoulders, two terraces of the spiral road, on top the white tower with its violet ring and the light of the Crown."""
    m, n = S.Mesh(), 18
    wide = lambda a: 1 + 0.10 * math.sin(2 * a + 0.6) + 0.07 * math.sin(3 * a + 2.1) + 0.04 * math.sin(5 * a)
    tall = lambda a: 1 + 0.07 * math.sin(a + 0.9) + 0.05 * math.sin(3 * a + 0.4)
    rows = ((1.0, -0.16), (0.80, 0.14), (0.61, 0.40), (0.54, 0.43), (0.38, 0.70), (0.32, 0.73), (0.17, 0.95))
    rings = []
    for share, up in rows:
        bend = min(1.0, max(0.0, (share - 0.17) / 0.3))                          # the top is round, but not even
        rings.append([m.point(WIDE * share * (1 + (wide(a) - 1) * (0.4 + 0.6 * bend)) * math.sin(a), HILL * up * (tall(a) if up > 0 else 1), WIDE * share * (1 + (wide(a) - 1) * (0.4 + 0.6 * bend)) * math.cos(a))
                      for a in (2 * math.pi * i / n for i in range(n))])
    tip = m.point(0.8, HILL * 1.0, 0)
    m.loops(rings + [[tip] * n], [HAZE, HAZE, HAZE3, HAZE, HAZE3, HAZE, HAZE])
    top = HILL * 0.98
    m.lathe([(1.5, -1.0), (1.05, 4.0)], 8, "white", (0, top, 0))
    m.lathe([(1.0, 3.9), (2.3, 4.2), (2.2, 4.7), (0.8, 4.9)], 8, HAZE3, (0, top, 0))
    m.ball(1.45, (0, top + 6.0, 0), "#FFDF8A", segs=8, rings=5, glow=1.0)
    return m


def snowhill(seed, humps, high, colour):
    """A ridge 90 m long that shows its front (+z) only."""
    m, cols = S.Mesh(), 17
    rnd = random.Random(seed)
    wave = [(x, w, h * rnd.uniform(0.9, 1.1)) for x, w, h in humps]
    top = lambda x: high * max(sum(h * math.exp(-((x - c) / w) ** 2) for c, w, h in wave), 0.0) * (1 - (2 * abs(x) / 92) ** 6)
    rows = []
    for z, share, low in ((13, 0.0, -5.0), (7, 0.55, -1.0), (2.5, 0.9, 0.0), (-1.5, 1.0, 0.0), (-9, 0.5, -2.0)):
        rows.append([m.point(-45 + 90 * i / (cols - 1), low + share * top(-45 + 90 * i / (cols - 1)), z) for i in range(cols)])
    light = C.mix(colour, "#FFFFFF", 0.35)
    m.loops(rows, [colour, colour, light, light], closed=False)
    return m


HILLS = {"a": (7, ((-24, 15, 0.8), (4, 17, 1.0), (30, 12, 0.6)), 9.0, HAZE), "b": (9, ((-30, 10, 0.55), (-8, 13, 0.85), (22, 18, 1.0)), 12.0, HAZE2)}

# ---------------------------------------------------------------- the stands beside the yard

STAND, LONG, DEEP, RISE, TIER, FOOT = "prop-yard-stand", 34.0, 9.6, 1.25, 2.2, -1.2
CROWD = [c for c in C.design_constants("s_yard", "CROWD")[0] if c != "aqua"]                      # aqua stays beside the road (LEVEL_DESIGN.md 4.2)
HEADS, TIERS = ("skin", "skin2", "cream", "#8F5B3E"), ("#C9B5FC", "cream", "#9BD4F5", "cream")      # s_yard.py, stands


def peg(m, x, y, z, turn, body, head, bobble, row):
    """A spectator: a round body and a head, without a face, a limb or a name. It is scenery, not crew. The back is left open: only the high wall is behind it.
    The front row is the roundest, for the camera comes near it; the last one is far away and the plainest."""
    def ring(r, h, angles):
        return [m.point(r * math.sin(math.radians(a)), h, r * math.cos(math.radians(a))) for a in angles]
    with m.push((x, y, z), (0, turn, 0)):
        m.loops([ring(r, h, range(-120, 121, 60)) for r, h in ((0.345, -0.03), (0.265, 1.02))], body, closed=False)
        shape = ((0.2, 0.98), (0.345, 1.18), (0.30, 1.49)) if row < 3 else ((0.2, 0.98), (0.36, 1.29))
        turns = [-144 + 288 * i / (6 if row == 0 else 4) for i in range(7 if row == 0 else 5)]
        m.loops([ring(r, h, turns) for r, h in shape] + [[m.point(0, 1.64, 0)] * len(turns)], head, closed=False)
        if bobble:
            m.ball(0.15, (0, 1.72, 0), bobble, segs=6 if row == 0 else 4, rings=3 if row == 0 else 2)


def stand():
    """Four tiers between a low wall in front and a high one behind, 88 pegs on them, snow on both walls. The front looks along +z."""
    m, rnd, x, front = S.Mesh(), random.Random("peg stand"), LONG / 2, DEEP / 2

    def ends(y1, za, zb, c):
        for s, p, q in ((x, za, zb), (-x, zb, za)):
            flat(m, ((s, FOOT, p), (s, FOOT, q), (s, y1, q), (s, y1, p)), c)

    def across(y0, z0, y1, z1, c):
        flat(m, ((-x, y0, z0), (x, y0, z0), (x, y1, z1), (-x, y1, z1)), c)
    for r, c in enumerate(TIERS):
        top, za = RISE * (r + 1), front - 0.4 - TIER * r
        if r:
            across(top - RISE, za, top - 0.12, za, c)
            across(top - 0.12, za, top, za - 0.12, C.mix(S.hexa(c), "#FFFFFF", 0.4))
        across(top, za - (0.12 if r else 0), top, za - TIER, c)
        ends(top, za, za - TIER, c)
    for y1, za, zb, c in ((1.5, front - 0.06, front - 0.4, "indigo"), (7.4, front - 9.2, front - 9.55, "violet")):
        across(FOOT, za, y1, za, c)
        flat(m, ((x, FOOT, zb), (-x, FOOT, zb), (-x, y1, zb), (x, y1, zb)), c)
        ends(y1, za, zb, c)
    for y, h, za, zb in ((1.5, 0.2, front, front - 0.46), (7.4, 0.26, front - 9.14, -front)):
        rows = [[], [], [], []]
        for i in range(12):
            q = h * rnd.uniform(0.75, 1.15)
            for row, (up, z) in zip(rows, ((-0.05, za), (q, za - 0.09), (q, zb + 0.09), (-0.05, zb))):
                row.append(m.point(-x + LONG * i / 11, y + up, z))
        m.loops(rows, SNOW, closed=False)
        m.fan([w[0] for w in rows], SNOW, own=False)
        m.fan([w[-1] for w in rows], SNOW, flip=True, own=False)
    for r in range(4):
        for i in range(22):
            peg(m, -x + (0.95, 1.55)[r % 2] + 1.5 * i + rnd.uniform(-0.07, 0.07), RISE * (r + 1), front - 0.4 - TIER * (r + 0.55), rnd.uniform(-14, 14),
                CROWD[(5 * i + 3 * r) % len(CROWD)], HEADS[(i + r) % 4], CROWD[(i + 2 * r) % len(CROWD)] if (7 * i + 3 * r) % 10 < 3 else None, r)
    return m


MODELS = {f"prop-pine-{k}": (lambda k=k: single(k), 96, 80, "snow pine, %.1f m" % PINES[k][0]) for k in PINES}
MODELS |= {f"prop-grove-{k}": (lambda k=k: grove(k), 384, 80, f"{len(GROVES[k])} snow pines in one model") for k in GROVES}
MODELS |= {f"prop-city-block-{k}": (lambda k=k: block(k), 300, None, "near detail, for the first row") for k in BLOCKS}
MODELS |= {f"prop-city-block-{k}-far": (lambda k=k: block(k, False), 130, None, "far detail, for more than 70 m") for k in BLOCKS}
MODELS |= {"prop-cloud-a": (lambda: cloud(3, 6), 300, None, "six balls"), "prop-cloud-b": (lambda: cloud(8, 5), 250, None, "five balls"),
           "prop-road-lamp": (lamp, 80, 40, "head 7 m above the road, mast down to 6 m below it"),
           "prop-banner-a": (lambda: banner("violet", "cream"), 40, 95, "violet cloth"), "prop-banner-b": (lambda: banner("aqua", "cream"), 40, 95, "aqua cloth: only beside the road"),
           "prop-banner-line": (bannerline, 80, 95, "seven pennants between two poles, 8 m"),
           "prop-crown-hill": (crownhill, 400, None, "silhouette for about 150 m"),
           "prop-snow-hill-a": (lambda: snowhill(*HILLS["a"]), 150, None, "horizon"), "prop-snow-hill-b": (lambda: snowhill(*HILLS["b"]), 150, None, "horizon"),
           STAND: (stand, 3100, None, "peg stand, one on each side of the yard")}
FRONTED = [n for n in MODELS if n.startswith(("prop-city", "prop-road-lamp"))]


# ---------------------------------------------------------------- records, checks

def staged_record(folder, asset, file, script, sources, kind, triangles, note):
    """A record like C.record, but in town-manifest.json of the staging folder. "file" is where the file will lie in the project."""
    staged = next(p for p in (folder / "models" / Path(file).name, folder / Path(file).name) if p.exists())
    return {
        "id": asset, "file": file, "kind": kind, "sha256": C.sha256(staged), "bytes": staged.stat().st_size, "triangles": triangles,
        "script": str(Path(script).resolve().relative_to(C.PROJECT)), "scriptSha256": C.sha256(script),
        "sources": [{"file": C.name_of(p), "sha256": C.sha256(p)} for p in sorted({Path(s).resolve() for s in sources} | C.modules_of(script))],
        "blender": S.BLENDER, "origin": "made in this project from our own scripts, no outside input", "note": note, "state": "candidate",
    }


def staged_manifest(folder, records):
    """Put records into town-manifest.json; the records of the other script stay."""
    path = folder / "town-manifest.json"
    book = C.read_json(path) if path.exists() else {"schema": "speedrunner.art-manifest/1", "records": []}
    ids = {r["id"] for r in records}
    book["records"] = sorted([r for r in book["records"] if r["id"] not in ids] + records, key=lambda r: r["id"])
    path.write_text(json.dumps(book, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")


def look_at(name, table):
    """Faults of the open, re-imported model, and its measures in Unity's axes: {low, high of x, y, z}."""
    ob, bad = S.bpy.data.objects[name], []
    pts = [ob.matrix_world @ v.co for v in ob.data.vertices]                     # Blender: x, y = Unity's z, z = Unity's y, but mirrored in x
    box = [(min(p[a] for p in pts), max(p[a] for p in pts)) for a in (0, 2, 1)]
    layer = ob.data.color_attributes[0].data
    used = {tuple(round(255 * v) for v in c.color_srgb) for c in layer}
    for danger in (*FORBIDDEN, "aqua") if name == STAND else FORBIDDEN:
        if any(sum(abs(a - b) for a, b in zip(c, C.rgb(table[danger]))) < 24 for c in used):
            bad.append(f"{name}: wears the signal colour {danger}")
    if name in FRONTED:                                                          # what glows looks to the front: Unity's +z is -y of the imported scene
        glow = [q for q in ob.data.polygons if layer[q.loop_start].color_srgb[3] < 0.5]
        ahead = sum(1 for q in glow if (ob.matrix_world.to_3x3() @ q.normal).y < -0.7)
        if not glow or ahead < 0.5 * len(glow) or any((ob.matrix_world.to_3x3() @ q.normal).y > 0.7 for q in glow):
            bad.append(f"{name}: {ahead} of {len(glow)} lights look to the front")
    if name.startswith("prop-cloud"):
        if any(not 100 < c[3] < 155 for c in used):
            bad.append(f"{name}: a cloud gives half of its light itself")
    elif not -12 < box[1][0] < -0.3:
        bad.append(f"{name}: its foot ends at {box[1][0]:.2f} m, it would float on a slope")
    if name == STAND and max(p[2] for p in pts if p[1] < 0.5 - DEEP / 2) > 2:
        bad.append(f"{name}: the high wall stands in front")
    return bad, box


def sheet(folder, picture):
    """All models side by side in the light of the hall, as the player sees them: from the front."""
    S.gk.reset_scene()
    mat = S.preview_materials()
    rows = [([f"prop-city-block-{k}" for k in BLOCKS], 23, 0.0), ([f"prop-city-block-{k}-far" for k in BLOCKS], 23, 27.0),
            (["prop-pine-s", "prop-pine-m", "prop-pine-l", "prop-grove-a", "prop-grove-b", "prop-road-lamp", "prop-banner-a", "prop-banner-b", "prop-banner-line", "prop-cloud-a", "prop-cloud-b"], 12.4, -18.0),
            (["prop-snow-hill-a", "prop-crown-hill", "prop-snow-hill-b"], 82, 58.0), ([STAND], 40, -32.0)]
    for names, step, up in rows:
        for i, name in enumerate(names):
            have = set(S.bpy.data.objects)
            S.gk.import_fbx(str(folder / f"{name}.fbx"))
            for ob in set(S.bpy.data.objects) - have:
                ob.location = ((i - (len(names) - 1) / 2) * step, 0, up)
                ob.data.materials.clear(); ob.data.materials.append(mat)
    S.stage("hall", 50, 210, ground=False)                                       # the front of an imported model looks to -y: the sun stands behind the camera
    cam = S.bpy.data.objects.new("cam", S.bpy.data.cameras.new("cam"))
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = "ORTHO", 164, 900
    S.bpy.context.scene.collection.objects.link(cam)
    S.bpy.context.scene.camera = cam
    S.look(cam, (0, -200, 41), (0, 0, 21))
    S.render(picture, 2400, 1750, 32)


def main():
    S.start(__file__)
    out, put, rest = C.options()
    folder = out / "models"
    folder.mkdir(exist_ok=True)
    table, bad, counts, rows = C.colour_table(), [], {}, []
    wanted = [n for n in MODELS if not rest or any(w in n for w in rest if not w.startswith("--"))]
    for name in wanted:
        make, limit, sharp, note = MODELS[name]
        path = folder / f"{name}.fbx"

        def write(p, name=name, make=make, sharp=sharp):
            S.gk.reset_scene()
            make().object(name, sharp=sharp)
            S.export(p)
        bad += S.twice(write, path)
        faults, tris = S.common_checks(path, 160 if name == STAND else 64, want_triangles={name: limit})
        wrong, box = look_at(name, table)
        bad += faults + wrong
        counts[name] = tris.get(name, 0)
        rows.append({"id": name, "triangles": counts[name], "width": box[0][1] - box[0][0], "height": box[1][1], "foot": box[1][0], "depth": box[2][1] - box[2][0]})
        print(f"{name}: {counts[name]} triangles, {rows[-1]['width']:.1f} x {rows[-1]['depth']:.1f} m, top {box[1][1]:.1f} m, foot {box[1][0]:.1f} m, {path.stat().st_size / 1024:.0f} KB")
    if len(wanted) == len(MODELS):
        C.write_json(out / "models.json", {"schema": "speedrunner.town-models/1", "models": rows})
        sources = [C.DESIGN_BLENDER / "world.py", C.DESIGN_BLENDER / "kit.py", C.DESIGN_BLENDER / "s_map.py", C.DESIGN_BLENDER / "s_yard.py"]
        staged_manifest(out, [staged_record(out, n, f"Assets/Game/Art/Models/{n}.fbx", __file__, sources, "mesh", counts[n], MODELS[n][3]) for n in MODELS])
        if not bad and put:
            for n in MODELS:
                target = C.ART / "Models" / f"{n}.fbx"
                C.install(folder / f"{n}.fbx", target)
                C.record(n, target, __file__, sources, "mesh", counts[n], S.BLENDER, MODELS[n][3])
    sheet(folder, out / "previews" / "sheet-models.png")
    C.finish(bad, "sr_backdrop")


if __name__ == "__main__":
    main()
