"""Script 9c of UNITY_PLAN.md section 7: the props of Gust Alley (zone 4).

    blender -b --factory-startup -t 5 --python sr_alley_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Low wind wall, bar of the open edge, masts under the deck, fan with its blades, timing lamp, streamer pole with its bands, snow hut with its balcony, sign of
Gate 5. Shapes and colours are those of picture 28 (zones-4-9/source: s_alley.py and later.py), typed again for few triangles; AlleyPlan.cs and WindMeshes.cs
hold the places and the measures at which the moving parts meet the standing ones. Space, materials by file name and all helpers: see sr_hall_props.py.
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
ZONE4 = C.read_json(C.AREAS / "zone4.json")
HALF = ZONE4["width"] / 2
PIECE = 2.0                                                     # AlleyPlan.Piece: length of a wall and of a bar

# AlleyPlan.cs: hub of a fan from the foot of its mast, radius of its ring and of the tube; middle of the lit face of a lamp and its radius.
HUB, RING, TUBE = (0.0, 3.1, 0.55), 1.75, 0.2
FACE, FACE_R = (0.0, 3.0, 0.17), 0.425
TIED = (2.95, 2.61)                                             # WindMeshes.TiedAt: heights at which the two bands hang on the pole
BAND = 2.4
UNDER = -0.95                                                   # underside of the deck


def bank(m, stops, seed, seg=3):
    """Pillow of snow along X on a flat top. stops: (x, half width, middle z, foot, height); 2 * seg triangles for each piece between two stops."""
    rnd = random.Random(seed)
    rings = []
    for i, (x, half, z, foot, high) in enumerate(stops):
        end = i in (0, len(stops) - 1)
        q = 0.0 if end else rnd.uniform(-1, 1)
        line = [(1.0, 0.0), (0.62, 0.86 + 0.06 * q), (-0.62, 0.86 - 0.06 * q), (-1.0, 0.0)]
        ring = [m.point(x, foot + high * y + (0.0 if y else -0.03 * q), z + half * w) for w, y in line]
        m.brush((ring[0], ring[-1]), H.snow(0.8)); m.brush(ring[1:-1], H.snow(0.4 if end else 0.0))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(seg):
            m.quad(a[k + 1], a[k], b[k], b[k + 1], "snow")


# ---------------------------------------------------------------- low wall, bar of the open edge

def wall(kind):
    """Low rounded wall with a line of aqua light towards the deck: aqua means safe. Both ends are round and closed, so a gap needs no other piece."""
    m, half = H.Prop(), PIECE / 2
    line = [(-0.05, -0.30), (-0.03, 0.62), (-0.15, 0.93), (-0.45, 0.93), (-0.57, 0.62), (-0.55, -0.30)]          # (z, y), front first
    rings = []
    for x, s in ((half, 0.80), (half - 0.13, 1.0), (0.13 - half, 1.0), (-half, 0.80)):
        rings.append([m.point(x, 0.35 + (y - 0.35) * (s if y > 0 else 1.0), -0.30 + (z + 0.30) * s) for z, y in line])
    for a, b in zip(rings, rings[1:]):
        for k in range(len(line) - 1):
            m.quad(a[k], a[k + 1], b[k + 1], b[k], "violet")
    m.fan(rings[0], "violet", flip=True, own=False)
    m.fan(rings[-1], "violet", own=False)
    for ring in rings:
        m.brush((ring[0], ring[-1]), "indigo")
    with m.faceted():                                           # the light lies flat, 2 cm in front of the wall
        a, y, h, z = half - 0.32, 0.50, 0.055, -0.012
        m.quad(*[m.point(sx * a, y + sy * h, z) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "aqua", 1.0)
    if kind == "a":
        stops = [(-1.0, 0.24, -0.30, 0.74, 0.15), (-0.80, 0.32, -0.29, 0.79, 0.34), (-0.10, 0.30, -0.31, 0.82, 0.27), (0.66, 0.34, -0.28, 0.78, 0.38), (1.0, 0.24, -0.30, 0.74, 0.15)]
    else:
        stops = [(-1.0, 0.24, -0.30, 0.74, 0.15), (-0.72, 0.31, -0.31, 0.81, 0.29), (0.06, 0.34, -0.28, 0.78, 0.40), (0.78, 0.31, -0.30, 0.80, 0.27), (1.0, 0.24, -0.30, 0.74, 0.15)]
    bank(m, stops, 11 if kind == "a" else 23)
    return [m.object(f"alley-wall-{kind}")]


def edge():
    """Coral and white bar on the edge that has no wall: the side to which the wind pushes. Four fields, so pieces follow one another without a seam."""
    m, half = H.Prop(), PIECE / 2
    line = [(-0.02, -0.22), (-0.02, -0.10), (-0.06, -0.06), (-0.28, -0.06), (-0.28, -0.22)]                       # (z, y), front first
    with m.faceted():
        for i in range(4):
            x0, colour = i * PIECE / 4 - half, ("white", "coral")[i % 2]
            a, b = ([m.point(x, y, z) for z, y in line] for x in (x0, x0 + PIECE / 4))
            for k in range(4):
                m.quad(b[k], b[k + 1], a[k + 1], a[k], colour, 0.25 if i % 2 else 0.0)
        m.fan([m.point(half, y, z) for z, y in line], "coral", flip=True, own=False)
    return [m.object("alley-edge")]


# ---------------------------------------------------------------- masts under the deck

def pylon():
    """Two masts and a beam under the deck. They stand in the clouds, so their lower ends are open."""
    m = H.Prop()
    for sx in (1, -1):
        m.lathe([(0.52, -14.0), (0.52, UNDER - 0.95)], 6, "violet", (sx * 2.0, 0, 0), start=0.5)
        foot = [q for q in range(len(m.p)) if m.p[q][1] < -13.9]
        m.brush(foot, "indigo")
        m.lathe([(0.54, UNDER - 1.05), (0.88, UNDER)], 6, "ink", (sx * 2.0, 0, 0), start=0.5)
    with m.faceted():
        y, h, d, a = UNDER - 1.55, 0.30, 0.26, 1.6
        for p, q in (((h, d), (-h, d)), ((-h, d), (-h, -d)), ((-h, -d), (h, -d)), ((h, -d), (h, d))):
            m.quad(m.point(-a, y + q[0], q[1]), m.point(a, y + q[0], q[1]), m.point(a, y + p[0], p[1]), m.point(-a, y + p[0], p[1]), "violet")
    return [m.object("alley-pylon")]


# ---------------------------------------------------------------- fan

def fan():
    """Toy fan on a mast that looks to +Z: white ring, a guard of thin bars, amber hub, a heap of snow. Its blades are a file of their own."""
    m, (hx, hy, hz) = H.Prop(), HUB
    m.lathe([(0.26, -9.0), (0.26, hy - 0.06), (0.0, hy + 0.16)], 6, "indigo")
    m.torus(RING, TUBE + 0.03, "white", HUB, (90, 0, 0), 16, 4)
    guard = hz + 0.25
    with m.faceted():                                           # the guard lies before the blades; only its front is ever seen
        n, inner, wide = 12, 0.62 * RING, 0.045
        spot = lambda i, r: m.point(hx + r * math.sin(TAU * i / n), hy + r * math.cos(TAU * i / n), guard)
        for i in range(n):
            m.quad(spot(i, inner - wide), spot(i + 1, inner - wide), spot(i + 1, inner + wide), spot(i, inner + wide), "white", 0.15)
    with m.faceted():
        for k in range(6):
            with m.push(HUB, (0, 0, 60 * k + 15)):
                m.quad(*[m.point(x, y, 0.255) for x, y in ((0.035, 0.24), (0.035, RING - 0.12), (-0.035, RING - 0.12), (-0.035, 0.24))], "white", 0.15)
    m.lathe([(0.34, 0.12), (0.30, 0.30), (0.0, 0.42)], 6, "jacket", HUB, (90, 0, 0))
    top = [(hx + RING * math.sin(R(a)), hy + RING * math.cos(R(a)), hz) for a in (-30, -21, -7, 9, 21, 31)]
    H.cap_bar(m, top, TUBE + 0.03, 0.26, 31, 74)
    return [m.object("wind-fan")]


def blades():
    """Four petals round the axle, which is Z. They reach to the ring and carry the pitch of a fan."""
    m = H.Prop()
    tip, wide = RING - TUBE - 0.07, 0.31
    outline = [(-0.16, 0.10), (0.16, 0.10), (wide, 0.62), (wide, tip - 0.26), (0.16, tip), (-0.16, tip), (-wide, tip - 0.26), (-wide, 0.62)]
    for k in range(4):
        with m.push(rot=(0, 0, 90 * k)), m.push(rot=(0, 14, 0)):
            low, high = m.point(0, 0.55, 0.055), m.point(0, tip - 0.32, 0.055)
            front = [m.point(x, y, 0.0) for x, y in outline]
            for i in range(8):
                j = (i + 1) % 8
                a, b = (low if q in (0, 1, 2, 7) else high for q in (i, j))
                m.tri(front[i], front[j], a, "aqua", 0.18)
                if a != b:
                    m.tri(front[j], b, a, "aqua", 0.18)
            m.fan([m.point(x, y, 0.0) for x, y in outline], "aqua", flip=True, glow=0.10, own=False)
    return [m.object("wind-fan-blades")]


# ---------------------------------------------------------------- lamp, streamer

def lamp():
    """Post with a round dark casing. The lit face, which WindMeshes.cs draws, lies on its front."""
    m, (x, y, z) = H.Prop(), FACE
    m.lathe([(0.105, -0.25), (0.09, y - 0.3)], 4, "white", start=0.5)
    r = FACE_R + 0.085
    rings = m.lathe([(r, -0.10), (r, z - 0.012)], 12, "ink", (x, y, 0), (90, 0, 0), start=0.5)
    m.fan(rings[-1], "ink", own=True)
    arc = [(x + r * math.sin(R(a)), y + r * math.cos(R(a)), 0.04) for a in (-62, -26, 20, 60)]
    H.cap_bar(m, arc, 0.0, 0.20, 7, 80)
    return [m.object("beat-lamp")]


def streamer():
    m = H.Prop()
    m.lathe([(0.07, 0.0), (0.06, 3.06)], 5, "white")
    m.ball(0.15, (0, 3.16, 0), "jacket", 6, 3)
    return [m.object("wind-streamer")]


def bands():
    """Two bands that fly straight out along +X, thin at the end, with both sides. The shader lets them hang and wave."""
    m, n = H.Prop(), 7
    for tied, colour in zip(TIED, ("white", "aqua")):
        for side in (1, -1):
            rows = []
            for i in range(n + 1):
                t = i / n
                half = 0.125 * (1 - 0.62 * t)
                rows.append([m.point(BAND * t, tied + s * half, 0.004 * side) for s in (-1, 1)])
            for a, b in zip(rows, rows[1:]):
                q = (a[0], b[0], b[1], a[1])
                m.quad(*(q if side > 0 else q[::-1]), colour, 0.12)
    return [m.object("wind-streamer-band")]


# ---------------------------------------------------------------- snow hut

ARCH = [(0.5, -0.02), (0.5, 1.35), (0.42, 1.70), (0.18, 1.90), (-0.18, 1.90), (-0.42, 1.70), (-0.5, 1.35), (-0.5, -0.02)]    # clear opening, right to left


def hut():
    """Round hut of snow, 2.4 m high, for one runner. The doorway looks to +Z; behind it is one dark room."""
    m, rnd, n = H.Prop(), random.Random(9), 12
    shape = [(1.13, -0.02), (1.03, 0.35), (1.00, 1.10), (0.91, 1.58), (0.72, 1.95), (0.40, 2.28)]
    lump = [0.0 if i in (n - 1, 0, 1) else rnd.uniform(-1, 1) for i in range(n)]
    spot = lambda i, r, y: m.point(r * math.sin(TAU * i / n), y, r * math.cos(TAU * i / n))
    rings = [[spot(i, r * (1 + 0.025 * lump[i]), y + (0.03 * lump[n - 1 - i] if 0 < k < 4 else 0)) for i in range(n)] for k, (r, y) in enumerate(shape)]
    for k, (a, b) in enumerate(zip(rings, rings[1:])):
        for i in range(n):
            j = (i + 1) % n
            if k < 4 and i in (n - 1, 0):                       # the two fields of the doorway
                continue
            m.quad(a[i], a[j], b[j], b[i], "snow")
    top = m.point(0.02, 2.42, -0.03)
    for i in range(n):
        m.tri(rings[-1][i], rings[-1][(i + 1) % n], top, "snow")
    for ring, low in zip(rings, (0.95, 0.60, 0.35, 0.15, 0.0, 0.0)):
        m.brush(ring, H.snow(low))
    grow = lambda q, e: (q[0] * (1 + e / 0.5), max(q[1], -0.02) + (e if q[1] > 1 else 0))
    deep, front = 0.28, 1.06                                    # the passage ends inside the room, so no light shows between the two
    back_out, front_out = ([m.point(*grow(q, 0.17), z) for q in ARCH] for z in (deep, front))
    front_in, back_in = ([m.point(*q, z) for q in ARCH] for z in (front, deep))
    lip_out, lip_in = ([m.point(*(grow(q, 0.17) if wide else q), front) for q in ARCH] for wide in (True, False))
    for i in range(len(ARCH) - 1):
        m.quad(back_out[i], back_out[i + 1], front_out[i + 1], front_out[i], "violet")
        m.quad(lip_out[i], lip_out[i + 1], lip_in[i + 1], lip_in[i], "violet")
        m.quad(front_in[i], front_in[i + 1], back_in[i + 1], back_in[i], "ink")
    m.brush(lip_in, "lilac")
    room = lambda r, y: [m.point(r * math.sin(TAU * i / n), y, r * math.cos(TAU * i / n)) for i in range(1, n)]
    low, high = room(0.92, 0.0), room(0.60, 1.96)               # narrower at the top, inside the dome
    for i in range(n - 2):
        m.quad(low[i + 1], low[i], high[i], high[i + 1], "ink")
    m.fan(high, "ink", flip=True, own=False)
    m.brush(low, "indigo")
    path = [(1.26 * x, y + 0.13, 0.86) for x, y in ((0.47, 1.52), (0.38, 1.76), (0.05, 1.90), (-0.36, 1.78), (-0.48, 1.46))]
    H.cap_bar(m, path, 0.03, 0.21, 17, 84)
    return [m.object("snow-hut")]


def balcony():
    """Floor of a hut beside the deck: its front meets the edge of the deck. Two bars carry it from the side of the deck."""
    m, wide = H.Prop(), 2.6
    m.box((wide, 0.30, wide), (0, -0.15, 0), "violet", bevel=0.20, top="snow", bottom=False, edge=0.07)
    with m.faceted():
        for sx in (1, -1):
            m.tube([(sx * 0.80, -0.26, -0.80), (sx * 0.80, UNDER + 0.12, wide / 2 + 0.05)], 0.12, "indigo", 4, caps=False)
    return [m.object("hut-balcony")]


# ---------------------------------------------------------------- plain copies for far away (SceneryBatches.cs): the same outline and colours, no small parts

def far_wall():
    m, half = H.Prop(), PIECE / 2
    with m.faceted():
        m.quad(m.point(-half, -0.30, -0.04), m.point(half, -0.30, -0.04), m.point(half, 0.68, -0.04), m.point(-half, 0.68, -0.04), "violet")
        m.brush(range(2), "indigo")
        m.quad(*[m.point(sx * (half - 0.32), 0.50 + sy * 0.055, -0.015) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "aqua", 1.0)
        m.quad(m.point(-half, 0.66, 0.02), m.point(half, 0.66, 0.02), m.point(half, 1.04, -0.52), m.point(-half, 1.04, -0.52), "snow")
        for sx in (1, -1):
            q = [m.point(sx * half, y, z) for y, z in ((-0.30, -0.04), (-0.30, -0.56), (1.00, -0.52), (0.66, -0.04))]
            m.quad(*(q if sx > 0 else q[::-1]), "violet")
    return [m.object("alley-wall-a-far")]


def far_edge():
    m, half = H.Prop(), PIECE / 2
    with m.faceted():
        for i in range(4):
            a, b = i * PIECE / 4 - half, (i + 1) * PIECE / 4 - half
            m.quad(*[m.point(x, -0.06, z) for x, z in ((a, -0.03), (b, -0.03), (b, -0.28), (a, -0.28))], ("white", "coral")[i % 2], 0.25 if i % 2 else 0.0)
    return [m.object("alley-edge-far")]


def far_pylon():
    m, y = H.Prop(), UNDER - 1.55
    for sx in (1, -1):
        m.lathe([(0.52, -14.0), (0.52, UNDER)], 3, "violet", (sx * 2.0, 0, 0))
    m.brush([q for q in range(len(m.p)) if m.p[q][1] < -13.9], "indigo")
    with m.faceted():
        for sz in (1, -1):
            q = [m.point(x, y + h, 0.26 * sz) for x, h in ((-1.6, -0.30), (1.6, -0.30), (1.6, 0.30), (-1.6, 0.30))]
            m.quad(*(q if sz > 0 else q[::-1]), "violet")
    return [m.object("alley-pylon-far")]


def far_fan():
    m, (hx, hy, hz) = H.Prop(), HUB
    m.lathe([(0.25, -9.0), (0.25, hy)], 4, "indigo")
    m.torus(RING, TUBE + 0.03, "white", HUB, (90, 0, 0), 10, 3)
    with m.faceted():
        for k in range(3):
            with m.push(HUB, (0, 0, 60 * k + 15)):
                m.quad(*[m.point(x, y, 0.255) for x, y in ((0.045, 0.12 - RING), (0.045, RING - 0.12), (-0.045, RING - 0.12), (-0.045, 0.12 - RING))], "white", 0.15)
        heap = [[(hx + r * math.sin(R(a)), hy + r * math.cos(R(a)), hz + z) for a in (28, 0, -28)] for r, z in ((RING + 0.10, 0.20), (RING + 0.42, 0.0))]
        for i in (0, 1):
            m.quad(*[m.point(*q) for q in (heap[0][i + 1], heap[0][i], heap[1][i], heap[1][i + 1])], "snow")
    m.lathe([(0.34, 0.24), (0.0, 0.42)], 4, "jacket", HUB, (90, 0, 0))
    return [m.object("wind-fan-far")]


def far_lamp():
    m, (x, y, z), r = H.Prop(), FACE, FACE_R + 0.085
    m.lathe([(0.10, -0.25), (0.10, y - 0.3)], 3, "white")
    m.fan([m.point(x - r * math.sin(TAU * (i + 0.5) / 10), y + r * math.cos(TAU * (i + 0.5) / 10), z - 0.012) for i in range(10)], "ink", own=False)
    with m.faceted():
        m.quad(m.point(x - 0.34, y + r * 0.72, z), m.point(x + 0.34, y + r * 0.72, z), m.point(x + 0.22, y + r + 0.14, z - 0.1), m.point(x - 0.22, y + r + 0.14, z - 0.1), "snow")
    return [m.object("beat-lamp-far")]


def far_streamer():
    m = H.Prop()
    m.lathe([(0.07, 0.0), (0.07, 3.06)], 3, "white")
    m.lathe([(0.0, 3.0), (0.16, 3.16), (0.0, 3.32)], 4, "jacket")
    return [m.object("wind-streamer-far")]


def far_hut():
    m = H.Prop()
    rings = m.lathe([(1.10, -0.02), (1.01, 1.10), (0.74, 1.95), (0.0, 2.42)], 9, "snow", start=0.5)
    m.brush(rings[0], H.snow(0.8))
    with m.faceted():
        for wide, high, z, colour in ((0.66, 2.06, 1.09, "violet"), (0.48, 1.88, 1.11, "ink")):
            m.fan([m.point(x, y, z) for x, y in ((-wide, 0.0), (wide, 0.0), (wide, 0.68 * high), (0.36 * wide, high), (-0.36 * wide, high), (-wide, 0.68 * high))], colour, own=False)
    return [m.object("snow-hut-far")]


# ---------------------------------------------------------------- previews: the game's places on the game's keys, the camera of picture 28

def alley_scene(out, runner):
    """Everything that AlleyPlan.cs puts on the road, 20 m behind to 70 m before the runner."""
    mats = H.scene(out, "zone4", (runner, -0.6))
    wind, parts, near = ZONE4["wind"], ZONE4["parts"], lambda m: runner - 20 < m < runner + 70
    for ob in [o for o in S.bpy.data.objects if o.name.startswith("plane")]:
        S.bpy.data.objects.remove(ob)
    for part in parts:
        a, b = part["m"]
        for i in range(round((b - a) / PIECE)):
            m = a + (i + 0.5) * PIECE
            if not near(m):
                continue
            for u in (1, -1):
                if part["open"]:
                    if u == wind["push"][round((a - wind["from"]) / wind["every"])]:
                        H.put(out, mats, "alley-edge", (-u * HALF, m, 0), 90 * u)
                elif not any(h["u"] * u > 0 and abs(h["m"] - m) < 1 for h in ZONE4["huts"]):
                    H.put(out, mats, f"alley-wall-{'ab'[i % 2]}", (-u * HALF, m, 0), 90 * u)
    for i, push in enumerate(wind["push"]):
        start = wind["from"] + i * wind["every"]
        if not near(start + 5):
            continue
        for k, on in enumerate((2.4, 5.0)):
            at, yaw = (push * (HALF + 2.05), start + on, 0), -push * 50
            H.put(out, mats, "wind-fan", at, yaw)
            place = H.put(out, mats, "wind-fan-blades", (0, 0, 0))
            ob = max((o for o in S.bpy.data.objects if o.name.startswith("wind-fan-blades")), key=lambda o: o.name)
            turn = H.Matrix.Translation(at) @ H.Matrix.Rotation(R(yaw), 4, "Z")
            ob.matrix_world = turn @ H.Matrix.Translation((HUB[0], -HUB[2], HUB[1])) @ H.Matrix.Rotation(R(25 * i + 60 * k), 4, "Y") @ place.inverted() @ ob.matrix_world
        H.put(out, mats, "beat-lamp", (-(HALF + 0.95), start - 0.8, 0))
        for m in (start - 0.1, start + wind["length"] + 0.2):
            H.put(out, mats, "wind-streamer", (push * (HALF + 0.45), m, 0))
            H.put(out, mats, "wind-streamer-band", (push * (HALF + 0.45), m, 0), 180 if push > 0 else 0)
    for h in ZONE4["huts"]:
        if near(h["m"]):
            for name in ("snow-hut", "hut-balcony"):
                H.put(out, mats, name, (-h["u"], h["m"], 0), 90)
    for m in range(18, 180, 18):
        if near(m):
            H.put(out, mats, "alley-pylon", (0, m, 0))
    if (out / "gate.fbx").exists():
        for name in ("gate", "sign-gate-5"):
            H.put(out, mats, name, (0, runner + 62, 0))
    return mats


PIECE_VIEW = {                                                  # single pieces on an empty stage: eye, aim (x right, y away, z up; the front looks to -y), field of view
    "wall": (("alley-wall-a", (-1.0, 0, 0), 0), ("alley-wall-b", (1.0, 0, 0), 0), ("alley-edge", (3.0, 0, 0), 0)), "fan": (("wind-fan", (0, 0, 0), 0),),
    "lamp": (("beat-lamp", (-0.8, 0, 0), 0), ("wind-streamer", (0.4, 0, 0), 0), ("wind-streamer-band", (0.4, 0, 0), 0)),
    "hut": (("snow-hut", (0, 0, 0), 0), ("hut-balcony", (0, 0, 0), 0)), "pylon": (("alley-pylon", (0, 0, 0), 0),),
    "far": (("alley-wall-a", (-4.4, 0, 0), 0), ("alley-wall-a-far", (-2.3, 0, 0), 0), ("alley-edge", (-4.4, -1.5, 0), 0), ("alley-edge-far", (-2.3, -1.5, 0), 0),
            ("wind-fan-far", (0.6, 1.5, 0), 0), ("beat-lamp-far", (3.0, 0, 0), 0), ("wind-streamer-far", (3.8, 0, 0), 0), ("snow-hut-far", (5.6, 0, 0), 0)),
}
PIECE_EYE = {"wall": ((-1.2, -4.6, 2.6), (0.9, 0, 0.3), 42), "fan": ((-3.4, -6.4, 3.4), (0.1, -0.3, 2.9), 40), "lamp": ((-1.4, -5.6, 3.0), (0.6, 0, 2.6), 40),
             "far": ((0.4, -13.0, 4.0), (0.5, 0, 1.8), 44), "hut": ((-2.6, -5.2, 2.4), (0, 0, 0.7), 40), "pylon": ((-9.0, -14.0, 2.0), (0, 0, -6.0), 50)}


def previews(out, wanted):
    for name, things in PIECE_VIEW.items():
        if wanted and name not in wanted:
            continue
        S.gk.reset_scene()
        mats = H.materials(out)
        S.stage("zone4", ZONE4["light"]["height"], 40.0, ground=False)
        for piece, at, yaw in things:
            H.put(out, mats, piece, at, yaw)
            if piece == "wind-fan":
                H.put(out, mats, "wind-fan-blades", (HUB[0], -HUB[2], HUB[1]))
        H.view(None, *PIECE_EYE[name])
        P.alone(out, name, 1200, 800)
    if not wanted or "alley" in wanted:
        alley_scene(out, 35.6)
        H.view(None, (-0.7, 27.1, 5.1), (0.35, 42.4, 1.35), 24)
        P.alone(out, "alley", 1600, 720)
    if not wanted or "hut-close" in wanted:
        alley_scene(out, 48.0)
        H.view(None, (1.4, 45.2, 3.6), (-3.2, 53.4, 0.9), 42)
        P.alone(out, "hut-close")


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles, as in PropList.cs
    "sign-gate-5": (lambda: P.sign_gate("5"), 40), "alley-wall-a": (lambda: wall("a"), 70), "alley-wall-b": (lambda: wall("b"), 70), "alley-edge": (edge, 40),
    "alley-pylon": (pylon, 60), "wind-fan": (fan, 230), "wind-fan-blades": (blades, 70), "beat-lamp": (lamp, 60), "wind-streamer": (streamer, 40),
    "wind-streamer-band": (bands, 60), "snow-hut": (hut, 250), "hut-balcony": (balcony, 60),
    "alley-wall-a-far": (far_wall, 10), "alley-edge-far": (far_edge, 8), "alley-pylon-far": (far_pylon, 16), "wind-fan-far": (far_fan, 84),
    "beat-lamp-far": (far_lamp, 16), "wind-streamer-far": (far_streamer, 14), "snow-hut-far": (far_hut, 56),
}
NOTES = {
    "sign-gate-5": "number and name, material SR_Sign", "alley-wall-a": "pivot on the edge of the deck in the middle of the piece; the wall stands outside",
    "alley-wall-b": "the second cap of snow", "alley-edge": "pivot on the edge of the deck; top 0.06 m under the keys",
    "wind-fan": f"hub at {HUB} from the foot of the mast, ring of {2 * RING} m; the blades are a file of their own", "wind-fan-blades": "axle along Z through the pivot; turned by SR/Wind",
    "beat-lamp": f"the lit face at {FACE}, radius {FACE_R}, is drawn by WindMeshes.cs", "wind-streamer-band": f"two bands along +X, tied at {TIED[0]} and {TIED[1]} m; moved by SR/Wind",
    "snow-hut": "doorway 1.0 x 1.9 m to the front", "hut-balcony": "its front edge meets the edge of the deck",
}
SOURCES = [C.DESIGN_LATER / "source" / n for n in ("s_alley.py", "later.py")] + [C.DESIGN_BLENDER / n for n in ("world.py", "kit.py", "glyphs.py")] \
    + [C.AREAS / f"{n}.json" for n in ("zone4", "hall", "plaza")] + [C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest = C.options()
    if rest[:1] == ["preview"]:
        previews(out, rest[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    if not bad and put_in:
        H.take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_alley_props")


if __name__ == "__main__":
    main()
