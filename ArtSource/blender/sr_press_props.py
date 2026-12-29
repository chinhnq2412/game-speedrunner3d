"""Script 9d of UNITY_PLAN.md section 7: the props of Press Hall (zone 5).

    blender -b --factory-startup -t 5 --python sr_press_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Padded head of a press with its piston, gantry, tab beside the floor, shutter, the hall in two modules (dark bay with windows, rest with a skylight), gears on
its walls, the light that falls through a skylight, the portal, sign of Gate 6. Shapes and colours are those of picture 29 (zones-4-9/source/s_press.py), typed
again for few triangles; PressPlan.cs and PressMeshes.cs hold the places and what moves. Space, materials by file name and all helpers: see sr_hall_props.py.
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
ZONE5 = C.read_json(C.AREAS / "zone5.json")
PRESS = ZONE5["press"]
HALF = ZONE5["width"] / 2
BAY = PRESS["length"]
HEAD = BAY / PRESS["heads"]
REST = PRESS["every"] - BAY
WALL = HALF + 1.2                                               # inner face of the walls
CEILING, OPEN = 11.2, 5.3                                       # PressPlan.Ceiling; half of the width of a skylight
PISTON, ROD_STAYS = 3.0, 6.0                                    # PressPlan.PistonOut, PressPlan.RodStays

# The hall in the evening: s_press.py names these beside the colours of the kit.
PANEL, SHADE, ROOF, DUSK, PANE = "#5A50B4", "#453C98", "#3F3793", "#FFB25E", "#FFDFA6"


def layers(m, levels, nx, nz, colours, cap=True, foot=None):
    """Cushion: rounded rectangles over one another. levels: (height, inset, size of the cut corner) of a rectangle w x d."""
    rings = [[m.point(x, y, z) for x, z in H.rim(w, d, nx, nz, cut)] for y, w, d, cut in levels]
    m.loops(rings, colours)
    if cap:
        m.fan(rings[-1], colours if isinstance(colours, str) else colours[-1], own=False)
    if foot:
        m.fan(rings[0], foot, flip=True, own=False)
    return rings


def zigzag(m, wide, high, n, half, at, colour, glow=0.0):
    """White zigzag of n strokes in the x-y plane that looks to +Z: 2 triangles a stroke."""
    with m.push(at), m.faceted():
        lift = half / math.cos(math.atan2(high, wide / n))
        row = [[m.point(wide * (i / n - 0.5), high * (0.5 if i % 2 else -0.5) + s * lift, 0.0) for s in (-1, 1)] for i in range(n + 1)]
        for a, b in zip(row, row[1:]):
            m.quad(a[0], b[0], b[1], a[1], colour, glow)


# ---------------------------------------------------------------- press

def head():
    """Padded coral head on a cream cushion, as it lies on the floor. Its front looks to +Z and carries the white zigzag of a danger."""
    m, w, d = H.Prop(), 11.2, HEAD - 0.25
    pad = layers(m, [(0.0, w - 1.3, d - 1.3, 0.8), (0.20, w - 0.7, d - 0.7, 0.8), (0.50, w - 1.0, d - 1.0, 0.8)], 3, 2, ["cream", "cream"], cap=False, foot="cream")
    m.brush(pad[0], "#FFF4DE", 0.55); m.brush(pad[1], "#FFF4DE", 0.75)     # no light reaches it from below: without some of its own the pad looks like concrete
    rings = layers(m, [(0.42, w - 1.5, d - 1.3, 1.0), (0.72, w - 0.4, d - 0.35, 0.9), (1.15, w, d, 0.8), (2.10, w, d, 0.8), (2.62, w - 0.45, d - 0.4, 0.9), (2.95, w - 1.7, d - 1.5, 1.0)],
                   4, 3, "coral")
    m.brush(rings[0], "#C93340"); m.brush(rings[1], "#E64447")
    for turn in (0, 180):
        with m.push(rot=(0, turn, 0)):
            H.board(m, w - 0.5, 0.98, 0.16, (0, 1.62, d / 2 + 0.05), "ink")
            if not turn:
                zigzag(m, w - 1.1, 0.52, 14, 0.075, (0, 1.62, d / 2 + 0.14), "white", 0.35)
    return [m.object("press-head")]


def piston():
    """Steel rod of a head. Everything above PressPlan.RodStays belongs to the gantry and stays where it is, so the rod grows as the head falls."""
    m = H.Prop()
    rings = m.lathe([(0.56, 2.80), (0.56, 10.3)], 12, "steel")
    m.brush([q for ring in rings for i, q in enumerate(ring) if i % 6 in (4, 5)], "white")
    m.lathe([(0.92, 2.78), (0.92, 3.14), (0.60, 3.32)], 12, "jacket")
    return [m.object("press-piston")]


def tab():
    """Low tab with the zigzag that stands up along both walls while a pair shakes: the warn tab of Klonk's yard with fewer triangles."""
    m = H.Prop()
    line = [(0.10, -0.10), (0.24, 0.20), (-0.14, 0.36), (0.16, 0.60), (-0.10, 0.80)]
    for half, z, colour, glow in ((0.17, 0.0, "ink", 0.0), (0.10, 0.02, "coral", 0.55), (0.035, 0.04, "white", 0.55)):
        with m.faceted():
            row = [[m.point(x + s * half * 1.12, y + (0.5 * half if i == 4 else -0.5 * half if i == 0 and z else 0) , z) for s in (-1, 1)] for i, (x, y) in enumerate(line)]
            for a, b in zip(row, row[1:]):
                m.quad(a[0], a[1], b[1], b[0], colour, glow)
    return [m.object("press-tab")]


def shutter():
    """Aqua bar with white stripes over the whole road before the first pair. It goes up after one full cycle of the presses."""
    m, wide = H.Prop(), 2 * HALF
    H.board(m, wide - 0.3, 0.62, 0.20, (0, 0.80, 0), "ink")
    n, lean = 12, 0.22
    with m.faceted():
        for i in range(n):
            x = (wide - 0.9) * ((i + 0.5) / n - 0.5)
            half = 0.27 if i % 2 else 0.16
            m.quad(*[m.point(x + a * half + b * lean / 2, 0.80 + b * 0.22, 0.112) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "aqua" if i % 2 else "white", 0.3)
    for sx in (1, -1):
        H.posts(m, 0.30, 0.30, -0.2, 1.12, (sx * (HALF - 0.16), 0, 0), "violet", 0.09)
    H.cap_bar(m, [(x, 1.08, 0) for x in H.along(wide / 2 - 0.1, 0.1 - wide / 2, 4)], 0.05, 0.15, 5, 88)
    return [m.object("press-shutter")]


def gantry():
    """Four posts and a dark block under the ceiling, out of which the two rods of a head come."""
    m, d = H.Prop(), HEAD - 0.4
    for sx in (1, -1):
        for sz in (1, -1):
            m.lathe([(0.30, -0.1), (0.30, 9.9)], 7, "violet", (sx * (HALF + 0.62), 0, sz * (HEAD / 2 - 0.45)))
        m.lathe([(0.60, 9.52), (0.98, 9.52), (0.98, 9.95)], 10, "jacket", (sx * PISTON, 0, 0))
    with m.faceted():
        a, low, high, cut, b = HALF + 1.0, 9.8, 10.8, 0.25, d / 2
        line = [(b, high), (b, low + cut), (b - cut, low), (cut - b, low), (-b, low + cut), (-b, high)]
        for p, q in zip(line, line[1:]):
            m.quad(m.point(a, p[1], p[0]), m.point(-a, p[1], p[0]), m.point(-a, q[1], q[0]), m.point(a, q[1], q[0]), "ink")
    return [m.object("press-gantry")]


# ---------------------------------------------------------------- hall

def sides(m, long, seed):
    """Both walls of a module: panel, rounded foot with a line of light, a heap of snow before it, amber frieze, two pipes. Open at the ends: modules join."""
    b = long / 2
    for sx in (1, -1):
        rnd = random.Random(seed + sx)
        rows = lambda line, colours, glow=0.0: strip(m, sx, b, line, colours, glow)
        wall = rows([(WALL, 0.60), (WALL, 4.2), (WALL, 8.2), (WALL, CEILING)], PANEL)
        m.brush(wall[0], SHADE); m.brush(wall[3], ROOF)
        foot = HALF + 0.24
        rows([(foot, -0.40), (foot, 0.24)], "ink")
        with m.faceted():
            rows([(foot, 0.24), (foot + 0.07, 0.38)], "aqua", 1.0)
        rows([(foot + 0.07, 0.38), (foot + 0.30, 0.64), (WALL, 0.70)], "ink")
        with m.faceted():
            rows([(WALL, 7.85), (WALL - 0.40, 7.95), (WALL - 0.40, 8.45), (WALL, 8.55)], ["orange", "jacket", "jacket"])
        for y, colour in ((9.35, "aqua"), (9.90, "pink")):
            rows([(WALL - 0.20, y - 0.2), (WALL - 0.60, y - 0.2), (WALL - 0.60, y + 0.2)], colour)
        # snow that the runners kick against the foot
        n, inner, crest, back = 5, [], [], []
        for i in range(n + 1):
            z, q = b - long * i / n, 0.0 if i in (0, n) else rnd.uniform(-1, 1)
            inner.append(m.point(sx * (HALF - 0.05 + 0.08 * q), 0.0, z)); crest.append(m.point(sx * (HALF + 0.12), 0.15 + 0.06 * q, z)); back.append(m.point(sx * (foot + 0.02), 0.17 + 0.05 * q, z))
        m.brush(inner, H.snow(0.5))
        for p, q in ((inner, crest), (crest, back)):
            for i in range(n):
                c = (p[i], p[i + 1], q[i + 1], q[i])
                m.quad(*(c[::-1] if sx > 0 else c), "snow")


def strip(m, sx, b, line, colours, glow=0.0):
    """Faces along Z over an outline [(x, y)] on the side sx that look towards the road."""
    rings = [[m.point(sx * x, y, z) for z in (b, -b)] for x, y in line]
    for k, (p, q) in enumerate(zip(rings, rings[1:])):
        c = (p[0], p[1], q[1], q[0])
        m.quad(*(c[::-1] if sx > 0 else c), colours if isinstance(colours, str) else colours[k], glow)
    return rings


def window(m, sx, z):
    """Round window with the evening behind it."""
    with m.push((sx * (WALL - 0.01), 4.6, z), (0, -90 * sx, 0)):
        n, disc = 12, 1.14
        ring = lambda r, d: [m.point(r * math.sin(TAU * i / n), r * math.cos(TAU * i / n), d) for i in range(n)][::-1]
        m.fan(ring(disc, 0.15), PANE, glow=1.0, own=False)
        m.loops([ring(1.44, 0.0), ring(disc, 0.19)], "white")
        with m.faceted():
            for w, h in ((0.07, disc), (disc, 0.07)):
                m.quad(*[m.point(a * w, c * h, 0.17) for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "white", 0.2)


def bay():
    """Dark part of the hall over one pair: closed ceiling, two windows in each wall."""
    m = H.Prop()
    sides(m, BAY, 3)
    b = BAY / 2
    m.quad(m.point(WALL, CEILING, b), m.point(-WALL, CEILING, b), m.point(-WALL, CEILING, -b), m.point(WALL, CEILING, -b), ROOF)
    for sx in (1, -1):
        for z in (-3.5, 3.5):
            window(m, sx, z)
    return [m.object("hall-bay")]


def rest():
    """Lit part of the hall between two pairs: a skylight with four bars, the evening above it, two ribs on each wall."""
    m = H.Prop()
    sides(m, REST, 8)
    b, up = REST / 2, 0.6
    with m.faceted():
        for sx in (1, -1):
            q = [m.point(sx * x, CEILING, z) for x, z in ((WALL, b), (OPEN, b), (OPEN, -b), (WALL, -b))]
            m.quad(*(q if sx > 0 else q[::-1]), ROOF)
            q = [m.point(sx * OPEN, y, z) for y, z in ((CEILING, b), (CEILING + up, b), (CEILING + up, -b), (CEILING, -b))]
            m.quad(*(q if sx > 0 else q[::-1]), DUSK, 0.6)
            for sz in (1, -1):
                with m.push((sx * WALL, 0, sz * (b - 0.75))):
                    line = [(0.0, 0.65), (-0.62, 0.40), (-0.62, -0.40), (0.0, -0.65)]
                    for (x0, z0), (x1, z1) in zip(line, line[1:]):
                        q = [m.point(sx * x, y, z) for x, y, z in ((x0, 0.6, z0), (x1, 0.6, z1), (x1, CEILING, z1), (x0, CEILING, z0))]
                        m.quad(*(q[::-1] if sx > 0 else q), SHADE)
        for i in range(4):
            z = REST * ((i + 0.5) / 4 - 0.5)
            line = [(0.12, CEILING + 0.45), (0.12, CEILING + 0.08), (-0.12, CEILING + 0.08), (-0.12, CEILING + 0.45)]
            for (z0, y0), (z1, y1) in zip(line, line[1:]):
                m.quad(m.point(OPEN, y0, z + z0), m.point(-OPEN, y0, z + z0), m.point(-OPEN, y1, z + z1), m.point(OPEN, y1, z + z1), "ink")
    sky = [m.point(x, CEILING + 1.1, z) for x, z in ((OPEN + 0.6, b), (-OPEN - 0.6, b), (-OPEN - 0.6, -b), (OPEN + 0.6, -b))]
    m.quad(*sky, DUSK, 1.0)
    return [m.object("hall-rest")]


def gear(m, at, r, teeth, colour, dark, turn=0.0, holes=True):
    """Toy gear on a wall, front to +Z."""
    with m.push(at, (0, 0, turn)):
        line = []
        for i in range(teeth):
            for part, q in ((-0.29, 0.98), (-0.20, 1.27), (0.20, 1.27), (0.29, 0.98)):
                a = TAU * (i + part) / teeth
                line.append((-r * q * math.sin(a), r * q * math.cos(a)))
        low, high = ([m.point(x * s, y * s, z) for x, y in line] for z, s in ((0.02, 1.0), (0.46, 0.97)))
        m.loops([low, high], dark)
        m._poly([m.point(x * 0.97, y * 0.97, 0.46) for x, y in line], colour, False, 0.0)
        spot = lambda q, n, z, cx=0.0, cy=0.0: [m.point(cx - q * math.sin(TAU * i / n), cy + q * math.cos(TAU * i / n), z) for i in range(n)]
        edge, top = spot(0.36 * r, 8, 0.44), spot(0.33 * r, 8, 0.62)
        m.loops([edge, top], "cream")
        m.fan(top, "cream", own=True)
        if holes:
            for i in range(5):
                a = TAU * (i + 0.5) / 5
                m.fan(spot(0.17 * r, 6, 0.475, -0.66 * r * math.sin(a), 0.66 * r * math.cos(a)), "ink", own=False)


def gears():
    """Three gears on one wall of a rest. Pivot on the floor in the middle of the wall."""
    m = H.Prop()
    gear(m, (0.35, 4.30, 0.0), 1.75, 9, "jacket", "orange")
    gear(m, (-2.75, 6.15, 0.0), 1.10, 7, "violet", "indigo", 14, holes=False)
    gear(m, (3.35, 6.45, 0.0), 1.15, 7, "aqua", "sea", 6, holes=False)
    return [m.object("hall-gears")]


def shaft():
    """Evening light that falls through a skylight: see-through sheets one behind the other, brightest under the ceiling."""
    m = H.Prop()
    for z, a in ((-4.6, 0.16), (0.0, 0.13), (4.6, 0.10)):
        rows = [[m.point(x + lean, y, z) for x in (-w, 0.0, w)] for y, w, lean in ((0.05, 3.9, -1.5), (CEILING + 0.2, 4.7, 0.0))]
        for i in (0, 1):
            m.quad(rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i], "#FFD79A")
        m.brush(rows[0], "#FFD79A", 0.0)
        m.brush((rows[1][0], rows[1][2]), "#FFD79A", 0.0); m.brush((rows[1][1],), "#FFE2B0", a)
        m.brush((rows[0][1],), "#FFD79A", 0.25 * a)
    return [m.object("mark-hall-shaft")]


def front():
    """Wall with the portal at both ends of the hall. The front looks to +Z; the hall begins at its back."""
    m, deep = H.Prop(), 0.8
    H.board(m, 17.0, 4.4, deep, (0, 9.8, -deep / 2), "violet", cut=0.6, bevel=0.14, back=True)
    for sx in (1, -1):
        H.posts(m, 2.3, deep, -3.0, 8.4, (sx * (HALF + 1.35), 0, -deep / 2), "violet", 0.16, foot="indigo")
        H.hexagon(m, [(0.62, 0.0), (0.52, 0.16)], (sx * 7.2, 9.75, 0.0), "jacket", cover="jacket")
    with m.faceted():                                           # the line of light round the portal
        a, y, w = HALF + 0.42, 7.72, 0.13
        for q in (((a, 0.0), (a + w, 0.0), (a + w, y + w), (a, y)), ((-a, y), (a, y), (a + w, y + w), (-a - w, y + w)), ((-a - w, 0.0), (-a, 0.0), (-a, y), (-a - w, y + w))):
            m.quad(*[m.point(px, py, 0.03) for px, py in q], "aqua", 1.0)
    H.board(m, 11.6, 1.5, 0.2, (0, 9.75, 0.08), "ink", cut=0.2)
    zigzag(m, 10.6, 0.74, 14, 0.11, (0, 9.75, 0.19), "white", 0.3)
    H.cap_slab(m, 16.2, 1.0, 0.42, (0, 11.96, -deep / 2), 77, nx=6, nz=2, drip=0.6)
    return [m.object("hall-front")]


# ---------------------------------------------------------------- previews: the game's places on the game's keys, the camera of picture 29

def press_scene(out, runner, up=(4.6, 0.12, 5.2)):
    """What PressPlan.cs puts on the road, 20 m behind to 110 m before the runner. up: heights of the heads of the first pairs."""
    mats = H.scene(out, "zone5", (runner, -0.6))
    for ob in [o for o in S.bpy.data.objects if o.name.startswith("plane")]:
        S.bpy.data.objects.remove(ob)
    near = lambda m: runner - 24 < m < runner + 110
    seen = 0
    for i in range(PRESS["count"]):
        start = PRESS["from"] + i * PRESS["every"]
        if near(start + BAY / 2):
            H.put(out, mats, "hall-bay", (0, start + BAY / 2, 0), 180)
            here, seen = up[min(seen, len(up) - 1)] if start > runner else 5.2, seen + (start > runner)
            for k in range(PRESS["heads"]):
                y = start + (k + 0.5) * HEAD
                H.put(out, mats, "press-gantry", (0, y, 0))
                H.put(out, mats, "press-head", (0, y, here))
                for sx in (1, -1):
                    place = H.put(out, mats, "press-piston", (sx * PISTON, y, 0))
                    ob = max((o for o in S.bpy.data.objects if o.name.startswith("press-piston")), key=lambda o: o.name)
                    for v in ob.data.vertices:
                        w = ob.matrix_world @ v.co
                        if w.z < ROD_STAYS:
                            v.co = ob.matrix_world.inverted() @ (w + S.Vector((0, 0, here)))
            for sx in (1, -1):
                H.put(out, mats, "beat-lamp", (sx * (HALF + 0.55), start - 0.8, 0))
                for m in range(2, int(BAY), 4):
                    H.put(out, mats, "press-tab", (sx * HALF, start + m, 0))
        if near(start + BAY + REST / 2) and i + 1 < PRESS["count"]:
            y = start + BAY + REST / 2
            H.put(out, mats, "hall-rest", (0, y, 0), 180)
            H.put(out, mats, "mark-hall-shaft", (0, y, 0))
            for sx in (1, -1):
                H.put(out, mats, "hall-gears", (sx * WALL, y, 0), -90 * sx)
    return mats


SINGLE = {                                                      # single pieces on an empty stage
    "head": ((("press-head", (0, 0, 0), 0), ("press-piston", (3, 0, 0), 0), ("press-piston", (-3, 0, 0), 0)), ((-7.5, -15.0, 6.5), (0, 0, 2.6), 42)),
    "small": ((("press-shutter", (0, 0, 0), 0), ("press-tab", (-1.0, -3.0, 0), 0)), ((-1.0, -9.5, 3.0), (0.3, 0, 0.5), 45)),
    "gantry": ((("press-gantry", (0, 0, 0), 0),), ((-3.0, -16.0, 3.0), (0, 0, 6.5), 50)),
    "gears": ((("hall-gears", (0, 0, 0), 0),), ((-2.0, -9.5, 4.0), (0.2, 0, 5.2), 48)), "front": ((("hall-front", (0, 0, 0), 0),), ((-6.0, -22.0, 4.0), (0, 0, 6.0), 45)),
}


def previews(out, wanted):
    for name, (things, eye) in SINGLE.items():
        if wanted and name not in wanted:
            continue
        S.gk.reset_scene()
        mats = H.materials(out)
        S.stage("zone5", 40.0, 40.0, ground=False)
        for piece, at, yaw in things:
            H.put(out, mats, piece, at, yaw)
        H.view(None, *eye)
        P.alone(out, name, 1200, 800)
    if not wanted or "hall" in wanted:                          # picture 29: a rest behind Tavi, the pair ahead shakes, the next one is down
        press_scene(out, 29.6)
        H.view(None, (-0.5, 21.4, 4.6), (0.2, 37.0, 2.2), 24)
        P.alone(out, "hall", 1600, 720)
    if not wanted or "rest" in wanted:
        press_scene(out, 48.0, up=(5.2, 5.2))
        H.view(None, (0.0, 41.5, 3.4), (0.0, 53.5, 3.0), 60)
        P.alone(out, "rest", 1600, 720)


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles, as in PropList.cs
    "sign-gate-6": (lambda: P.sign_gate("6"), 40), "press-head": (head, 300), "press-piston": (piston, 80), "press-tab": (tab, 24), "press-shutter": (shutter, 100),
    "press-gantry": (gantry, 200), "hall-bay": (bay, 300), "hall-rest": (rest, 300), "hall-gears": (gears, 360), "hall-front": (front, 260), "mark-hall-shaft": (shaft, 12),
}
NOTES = {
    "sign-gate-6": "number and name, material SR_Sign", "press-head": "as it lies on the floor, front to +Z; moved by SR/Press", "press-piston": f"two for each head at x {PISTON} m",
    "press-tab": "one-sided; stands up by SR/Press", "press-shutter": "goes up after the first cycle of the presses", "press-gantry": "one for each head",
    "hall-bay": f"{BAY} m of the hall over one pair, open at both ends", "hall-rest": f"{REST} m of the hall with a skylight, open at both ends",
    "hall-gears": "front to +Z, pivot on the floor at the wall", "hall-front": "front to +Z, both ends of the hall", "mark-hall-shaft": "see-through, material SR_MarkFlat",
}
SOURCES = [C.DESIGN_LATER / "source" / n for n in ("s_press.py", "later.py")] + [C.DESIGN_BLENDER / n for n in ("world.py", "kit.py", "glyphs.py")] \
    + [C.AREAS / f"{n}.json" for n in ("zone5", "hall", "plaza")] + [C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest_words = C.options()
    if rest_words[:1] == ["preview"]:
        previews(out, rest_words[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    if not bad and put_in:
        H.take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_press_props")


if __name__ == "__main__":
    main()
