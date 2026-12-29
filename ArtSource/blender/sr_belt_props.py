"""Script 9e of UNITY_PLAN.md section 7: the props of Belt Town (zone 6).

    blender -b --factory-startup -t 5 --python sr_belt_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Frame with the cases of three lamps, roller, lips of a slot, comb plate under which the keys of a belt come and go, five shops with their plain copies, sign of
Gate 7. Shapes and colours are those of picture 30 (zones-4-9/source/s_belt.py), typed again for few triangles; BeltPlan.cs and BeltMeshes.cs hold the places
and what moves. Space, materials by file name and all helpers: see sr_hall_props.py.
"""
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_hall_props as H  # noqa: E402
import sr_course_props as P  # noqa: E402

R, TAU = math.radians, 2 * math.pi
ZONE6 = C.read_json(C.AREAS / "zone6.json")
BELTS = ZONE6["belts"]
HALF = ZONE6["width"] / 2
LANES, LANE = 3, ZONE6["width"] / 3
LAMP_Y, LAMP_OUT = 5.65, 0.55                                   # BeltPlan.LampHeight, BeltPlan.LampOut: middle and front of a lit face
RADIUS = 0.62                                                   # BeltPlan.RollerRadius
SHOP_OUT = 4.2                                                  # BeltPlan.ShopOut: from the edge of the floor to the fronts of the shops

# The town at dusk: s_belt.py names these beside the colours of the kit.
WARM, COOL, CREAM = "#FFD27A", "#8FA6D8", "#FFF3DE"


# ---------------------------------------------------------------- belts

def frame():
    """Two posts and a dark beam over the road, with a round white case for each of the three lamps. The front looks to +Z; SR/Lamp draws the faces."""
    m = H.Prop()
    for sx in (1, -1):
        m.lathe([(0.50, -0.3), (0.24, 0.40), (0.24, LAMP_Y)], 7, ["ink", "violet"], (sx * (HALF + 0.75), 0, 0))
    H.board(m, 2 * HALF + 2.6, 0.9, 0.7, (0, 5.95, 0), "ink", cut=0.18, bevel=0.10)
    H.cap_slab(m, 2 * HALF + 2.3, 0.62, 0.30, (0, 6.39, 0), 24, nx=5, nz=1, drip=0.5)
    n, ring = 8, lambda x, r, z: [m.point(x - r * math.sin(TAU * i / n), LAMP_Y + r * math.cos(TAU * i / n), z) for i in range(n)]
    for k in range(LANES):
        x = LANE * (k - 1)
        m.loops([ring(x, 0.64, 0.30), ring(x, 0.64, LAMP_OUT - 0.02), ring(x, 0.50, LAMP_OUT + 0.02)], "white")
        m.fan(ring(x, 0.52, LAMP_OUT - 0.02), "ink", own=False)
    return [m.object("belt-frame")]


def roller():
    """Three coral barrels on one axle, one for each belt, with white ribs. The pivot is the middle of the axle, which lies along X."""
    m, wide = H.Prop(), LANE - 0.42
    for k in range(LANES):
        with m.push((LANE * (k - 1), 0, 0), (0, 0, 90)):
            b = wide / 2
            rings = m.lathe([(0.36, -b), (RADIUS - 0.04, 0.16 - b), (RADIUS - 0.04, b - 0.16), (0.36, b)], 10, "coral")
            m.fan(rings[0], "ink", flip=True, own=False)
            m.fan(rings[-1], "ink", own=False)
            with m.faceted():
                for i in range(5):
                    a, w, r = TAU * (i + 0.5) / 5, 0.17, RADIUS
                    q = [m.point(r * math.sin(a + s * w), y, r * math.cos(a + s * w)) for s, y in ((-1, 0.3 - b), (1, 0.3 - b), (1, b - 0.3), (-1, b - 0.3))]
                    m.quad(*q, "white", 0.25)
    with m.push(rot=(0, 0, 90)):
        m.lathe([(0.17, -5.8), (0.17, 5.8)], 6, "jacket")
    return [m.object("belt-roller")]


def lip():
    """Edge of a slot in coral and white stripes, as wide as the floor. The slot lies on its side +Z."""
    m, n = H.Prop(), 12
    with m.faceted():
        for i in range(n):
            a, b = (2 * HALF * (j / n - 0.5) for j in (i, i + 1))
            shift = 0.22
            q = [m.point(min(HALF, max(-HALF, x)), 0.02, z) for x, z in ((a + shift, 0.2), (b + shift, 0.2), (b - shift, -0.2), (a - shift, -0.2))]
            m.quad(*q, "coral" if i % 2 else "white", 0.25)
        m.quad(m.point(-HALF, -0.30, 0.2), m.point(HALF, -0.30, 0.2), m.point(HALF, 0.02, 0.2), m.point(-HALF, 0.02, 0.2), "indigo")
    return [m.object("belt-lip")]


def comb():
    """Plate at the end of the belts: the keys come out from under its side +Z, where its teeth are."""
    m, d = H.Prop(), 0.5
    with m.faceted():
        for z0, y0, z1, y1, colour in ((d, -0.04, d - 0.12, 0.03, "white"), (d - 0.12, 0.03, 0.12 - d, 0.03, "violet"), (0.12 - d, 0.03, -d, -0.04, "white")):
            m.quad(m.point(-HALF, y0, z0), m.point(HALF, y0, z0), m.point(HALF, y1, z1), m.point(-HALF, y1, z1), colour)
        n = 18
        for i in range(n):
            x = 2 * HALF * ((i + 0.5) / n - 0.5)
            m.quad(*[m.point(x + a * 0.09, 0.034, z) for a, z in ((-1, 0.34), (1, 0.34), (1, -0.30), (-1, -0.30))], "indigo")
    return [m.object("belt-comb")]


def hatch():
    """Frame of a hatch in a rest, 1.7 m square: a dark opening with a white rim, flat on the keys. A co-player comes up through it."""
    m, out, rim, high = H.Prop(), 0.85, 0.68, 0.035
    ring = lambda r, y: [m.point(x * r, y, z * r) for x, z in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
    with m.faceted():
        m.loops([ring(out, -0.03), ring(out - 0.03, high), ring(rim, high), ring(rim - 0.04, high - 0.02)], ["violet", "white", "white"])
        m.fan(ring(rim - 0.04, high - 0.02), "ink", own=False)
    return [m.object("belt-hatch")]


def lid():
    """Lid of a hatch. The hinge lies along X through the pivot, the lid reaches to +Z; BeltView lifts it."""
    m, half, long = H.Prop(), 0.64, 1.28
    ring = lambda e, y: [m.point(x, y, z) for x, z in ((e - half, e), (e - half, long - e), (half - e, long - e), (half - e, e))]
    with m.faceted():
        m.loops([ring(0, 0.03), ring(0, 0.048), ring(0.05, 0.056)], ["white", "white"])
        m.fan(ring(0.05, 0.056), "violet", own=False)
        m.fan(ring(0, 0.03), "indigo", flip=True, own=False)
        for z in (0.40, 0.64, 0.88):
            m.quad(*[m.point(x, 0.059, z + dz) for x, dz in ((-0.40, -0.05), (-0.40, 0.05), (0.40, 0.05), (0.40, -0.05))], "white", 0.2)
    return [m.object("belt-lid")]


# ---------------------------------------------------------------- town

SHOPS = {                                                       # width, height, wall, stripes of the awning, seed
    "a": (7.0, 7.2, "#86B4F2", "aqua", 3), "b": (6.0, 10.4, "#EF8C84", "violet", 5), "c": (8.0, 8.4, "#F0B266", "coral", 7),
    "d": (6.4, 12.2, "#A58AE8", "amber", 9), "e": (7.4, 9.4, "#82CBB0", "pink", 11),
}
FOOT, DEEP = -2.4, 3.2                                          # the walls reach into the snow; how much of the sides is there


def mixed(a, b, share):
    """Colour between two others."""
    p, q = ([int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in (a, b))
    return "#%02X%02X%02X" % tuple(round(x + (y - x) * share) for x, y in zip(p, q))


def windows(w, h, seed):
    """Places of the windows of the upper floors: (x, y, lit)."""
    rnd = random.Random(seed)
    cols, rows = (3 if w > 6.8 else 2), max(1, int((h - 3.7) / 2.0))
    gap = (h - 3.7) / rows
    return [(w * 0.64 * ((i + 0.5) / cols - 0.5), 3.7 + gap * (r + 0.44), rnd.random() < 0.72) for r in range(rows) for i in range(cols)]


def shop(kind):
    """House with a lit window, a striped awning and snow on it. The front looks to +Z and lies in the plane z = 0; there is no back."""
    w, h, wall, stripe, seed = SHOPS[kind]
    m, a, cut = H.Prop(), w / 2, 0.55
    line = [(a, -DEEP), (a, -cut), (a - 0.38 * cut, -0.38 * cut), (a - cut, 0.0), (cut - a, 0.0), (0.38 * cut - a, -0.38 * cut), (-a, -cut), (-a, -DEEP)][::-1]
    rings = [[m.point(x * s, y, z) for x, z in line] for y, s in ((FOOT, 1.0), (0.6, 1.0), (h, 0.985))]
    for p, q in zip(rings, rings[1:]):
        for i in range(len(line) - 1):
            m.quad(p[i], p[i + 1], q[i + 1], q[i], wall)
    m.brush(rings[0], mixed(wall, "#3A2F7A", 0.45))
    H.cap_slab(m, w + 0.15, DEEP + 0.5, 0.55, (0, h - 0.05, -DEEP / 2 + 0.12), seed, nx=4, nz=1, drip=0.7)
    front = lambda x, y, half, high, z, colour, glow=0.0: m.quad(*[m.point(x + p * half, y + q * high, z) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))], colour, glow)
    with m.faceted():
        front(0, 0.98, 0.33 * w, 0.92, 0.02, CREAM)
        front(0, 0.98, 0.31 * w, 0.80, 0.04, WARM, 0.9)
        for x, y, lit in windows(w, h, seed):
            front(x, y, 0.50, 0.66, 0.02, CREAM)
            front(x, y, 0.40, 0.55, 0.04, WARM if lit else COOL, 0.85 if lit else 0.0)
        n, half = 7, 0.40 * w                                   # awning: stripes that slope down to the street, with a short edge
        for i in range(n):
            x0, x1 = (half * (2 * j / n - 1) for j in (i, i + 1))
            colour = "white" if i % 2 else stripe
            m.quad(m.point(x0, 2.10, 1.15), m.point(x1, 2.10, 1.15), m.point(x1, 2.72, 0.02), m.point(x0, 2.72, 0.02), colour)
            m.quad(m.point(x0, 1.86, 1.15), m.point(x1, 1.86, 1.15), m.point(x1, 2.10, 1.15), m.point(x0, 2.10, 1.15), colour)
    H.cap_bar(m, [(x, 2.62, 0.12) for x in H.along(half, -half, 3)], 0.06, 0.16, seed + 40)
    return [m.object(f"town-shop-{kind}")]


def far_shop(kind):
    """The same house from 40 m on: walls, snow as a lid, windows and awning as plain fields."""
    w, h, wall, stripe, seed = SHOPS[kind]
    m, a = H.Prop(), w / 2
    with m.faceted():
        line = [(-a, -DEEP), (-a, 0.0), (a, 0.0), (a, -DEEP)]
        for (x0, z0), (x1, z1) in zip(line, line[1:]):
            m.quad(m.point(x0, FOOT, z0), m.point(x1, FOOT, z1), m.point(x1, h, z1), m.point(x0, h, z0), wall)
        e, y = 0.12, h + 0.42
        m.quad(m.point(-a - e, h - 0.1, e), m.point(a + e, h - 0.1, e), m.point(a - 0.3, y, -0.5), m.point(0.3 - a, y, -0.5), "snow")
        m.quad(m.point(0.3 - a, y, -0.5), m.point(a - 0.3, y, -0.5), m.point(a - 0.3, y, -DEEP), m.point(0.3 - a, y, -DEEP), "snow")
        front = lambda x, yy, half, high, z, colour, glow=0.0: m.quad(*[m.point(x + p * half, yy + q * high, z) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))], colour, glow)
        front(0, 0.98, 0.31 * w, 0.80, 0.05, WARM, 0.9)
        for x, yy, lit in windows(w, h, seed):
            front(x, yy, 0.44, 0.60, 0.05, WARM if lit else COOL, 0.85 if lit else 0.0)
        half = 0.40 * w
        m.quad(m.point(-half, 1.95, 1.1), m.point(half, 1.95, 1.1), m.point(half, 2.72, 0.02), m.point(-half, 2.72, 0.02), stripe)
        m.quad(m.point(-half, 2.62, 0.30), m.point(half, 2.62, 0.30), m.point(half, 2.80, 0.02), m.point(-half, 2.80, 0.02), "snow")
    return [m.object(f"town-shop-{kind}-far")]


# ---------------------------------------------------------------- previews: the game's places on the game's keys, the camera of picture 30

def row_of(side):
    """The shops of one side as BeltPlan.cs sets them: [(kind, m of the middle)]."""
    order, m, row = ("acebd" if side > 0 else "bdaec"), 2.0, []
    i = 0
    while True:
        kind = order[i % 5]
        w = SHOPS[kind][0]
        if m + w > ZONE6["length"] - 2.0:
            return row
        row.append((kind, m + w / 2))
        m, i = m + w + 0.5, i + 1


def belt_scene(out, runner):
    """What BeltPlan.cs puts beside and on the road, 20 m behind to 120 m before the runner."""
    mats = H.scene(out, "zone6", (runner, -0.6))
    for ob in [o for o in S.bpy.data.objects if o.name.startswith("plane")]:
        S.bpy.data.objects.remove(ob)
    near = lambda m: runner - 24 < m < runner + 120
    for block in BELTS["blocks"]:
        start, end, slot = block["m"], block["m"] + block["length"], BELTS["slot"]
        if near(start):
            H.put(out, mats, "belt-roller", (0, start + slot / 2, BELTS["roller"] - RADIUS))
            H.put(out, mats, "belt-lip", (0, start - 0.2, 0), 180)
            H.put(out, mats, "belt-lip", (0, start + slot + 0.2, 0), 0)
            H.put(out, mats, "belt-comb", (0, start + slot + 0.9, 0), 180)
        if near(end):
            H.put(out, mats, "belt-comb", (0, end - 0.5, 0), 0)
        for m in (start - 0.6, start + 24.0):
            if near(m):
                H.put(out, mats, "belt-frame", (0, m, 0), 0)
    for side in (1, -1):
        for kind, m in row_of(side):
            if near(m):
                far = "-far" if m - runner > 40 else ""
                H.put(out, mats, f"town-shop-{kind}{far}", (-side * (HALF + SHOP_OUT), m, 0), 90 * side)
    return mats


SINGLE = {                                                      # single pieces on an empty stage
    "frame": ((("belt-frame", (0, 0, 0), 0),), ((-4.0, -14.0, 4.0), (0, 0, 3.6), 50)),
    "roller": ((("belt-roller", (0, 0, 0.7), 0), ("belt-lip", (0, -1.6, 0), 180), ("belt-comb", (0, -2.8, 0), 0)), ((-4.5, -10.0, 4.0), (0, -0.8, 0.3), 42)),
    "hatch": ((("belt-hatch", (-1.2, 0, 0), 0), ("belt-lid", (-1.2, 0.64, 0), 0), ("belt-hatch", (1.2, 0, 0), 0)), ((-2.0, -5.5, 3.6), (0, 0, 0.1), 40)),
    "shops": (tuple((f"town-shop-{k}", (x, 0, 0), 0) for k, x in (("a", -15.5), ("b", -8.4), ("c", -0.8), ("d", 7.0), ("e", 14.5))), ((-4.0, -27.0, 6.0), (0, 0, 4.6), 60)),
    "far": (tuple((f"town-shop-{k}-far", (x, 0, 0), 0) for k, x in (("a", -15.5), ("b", -8.4), ("c", -0.8), ("d", 7.0), ("e", 14.5))), ((-4.0, -27.0, 6.0), (0, 0, 4.6), 60)),
}


def previews(out, wanted):
    for name, (things, eye) in SINGLE.items():
        if wanted and name not in wanted:
            continue
        S.gk.reset_scene()
        mats = H.materials(out)
        S.stage("zone6", 60.0, 60.0, ground=False)
        for piece, at, yaw in things:
            H.put(out, mats, piece, at, yaw)
        H.view(None, *eye)
        P.alone(out, name, 1400, 760)
    if not wanted or "street" in wanted:                        # picture 30: Tavi 8 m behind the first frame within a block, the next slot ahead
        belt_scene(out, 24.0)
        H.view(None, (-0.3, 15.6, 5.0), (0.1, 31.2, 1.7), 24)
        P.alone(out, "street", 1600, 720)


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles, as in PropList.cs
    "sign-gate-7": (lambda: P.sign_gate("7"), 40), "sign-gate-8": (lambda: P.sign_gate("8"), 40),
    "belt-frame": (frame, 270), "belt-roller": (roller, 300), "belt-lip": (lip, 60), "belt-comb": (comb, 60),
    "belt-hatch": (hatch, 40), "belt-lid": (lid, 40),
}
NOTES = {
    "sign-gate-7": "number and name, material SR_Sign", "sign-gate-8": "number and name, material SR_Sign: zone 7 needs no other model",
    "belt-frame": "front to +Z; the lit faces are drawn by SR/Lamp", "belt-roller": "axle along X through the pivot; turned by BeltView",
    "belt-lip": "the slot lies on its side +Z", "belt-comb": "the keys come out on its side +Z",
    "belt-hatch": "flat on the keys of a rest, a co-player comes up through it", "belt-lid": "hinge along X through the pivot; lifted by BeltView",
}
for _kind, (_w, _h, _, _, _) in SHOPS.items():
    PIECES[f"town-shop-{_kind}"] = (lambda kind=_kind: shop(kind), 170)
    PIECES[f"town-shop-{_kind}-far"] = (lambda kind=_kind: far_shop(kind), 40)
    NOTES[f"town-shop-{_kind}"] = f"front to +Z in the plane of the pivot, {_w} m wide, {_h} m high, no back"
    NOTES[f"town-shop-{_kind}-far"] = "plain copy for 40 m and more"
SOURCES = [C.DESIGN_LATER / "source" / n for n in ("s_belt.py", "later.py")] + [C.DESIGN_BLENDER / n for n in ("world.py", "kit.py", "glyphs.py")] \
    + [C.AREAS / f"{n}.json" for n in ("zone6", "hall", "plaza")] + [C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest_words = C.options()
    if rest_words[:1] == ["preview"]:
        previews(out, rest_words[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    if not bad and put_in:
        H.take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_belt_props")


if __name__ == "__main__":
    main()
