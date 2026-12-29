"""Script 9g of UNITY_PLAN.md section 7: the props of Grand Sparkway (zone 9) and of the Crown.

    blender -b --factory-startup -t 3 --python sr_grand_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Beacon, lamp of the chase road, packed snowball, banner over the finish, the Crown with its steps and its beam. Shapes and colours are those of pictures 33,
34 and 12 (zones-4-9/source: s_grand.py, s_chase.py and later.py), typed again for few triangles. Low walls, bars, masts, portals and bolsters are those of
zones 4 and 8. GrandPlan.cs holds the places. Space, materials by file name and all helpers: see sr_hall_props.py.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_hall_props as H  # noqa: E402
import sr_course_props as P  # noqa: E402

R, TAU = math.radians, 2 * math.pi
ZONE9 = C.read_json(C.AREAS / "zone9.json")
GLOW = "#FFDF8A"                                                # a lit lamp of the Crown, as on the hill of the horizon (sr_backdrop.py)
WARM = "#FFE09A"                                                # lamp of the road and lit window

# GrandPlan.cs: middle and radius of the lit face of a beacon from its foot, which lies at the height of the road.
FACE, FACE_R = (0.0, 3.6, 0.30), 0.62
POST = 2.35                                                     # middle of the ball of a road lamp
BALL = 1.3                                                      # radius of a snowball, s_chase.py
SPAN, HANGS, CROWN_UP = 6.7, 4.7, 1.3                           # half width of the banner, height of its lower edge at both ends, and how much higher it is in the middle

# The Crown in metres: later.crown at 1.6 of its size. The pivot lies in the middle of the foot of its steps, the tower behind it.
K = 1.6
TREAD, RISE, STEPS = 1.3, 0.35, 3
ROUND = 9.1                                                     # radius of the platform round the tower
AXIS = -(ROUND + (STEPS - 1) * TREAD)                           # z of the middle of the tower
FLOOR = STEPS * RISE


# ---------------------------------------------------------------- beacon

def beacon():
    """White pillar with an amber ring and a big round lamp under a cap of snow. It stands beside the road on a mast. SR/Lamp draws the lit face."""
    m = H.Prop()
    foot = m.lathe([(0.34, -10.0), (0.34, -0.5)], 6, "violet")
    m.brush(foot[0], "indigo")
    m.lathe([(0.80, -0.62), (0.95, -0.40), (0.95, 0.30), (0.56, 0.58), (0.43, 2.55), (0.62, 2.86)], 12, ["indigo", "white", "white", "white", "white"])
    m.torus(0.60, 0.13, "jacket", (0, 2.93, 0), segs=12, sides=3, glow=0.25)
    x, y, z = FACE
    with m.push((x, y, 0), (90, 0, 0)):
        m.lathe([(0.0, -0.34), (0.50, -0.30), (0.78, -0.04), (0.78, z - 0.09), (FACE_R, z - 0.01)], 12, ["ink", "ink", "ink", "white"], glow=0.0)
    with m.faceted():
        m.fan([m.point(FACE_R * math.sin(-TAU * i / 12), y + FACE_R * math.cos(-TAU * i / 12), z - 0.01) for i in range(12)], "ink", own=False)
    with m.push((0, y, -0.02), scale=(1, 1, 0.5)):
        H.cap_dome(m, 0.78, 0.17, (0, 0, 0), 9, segs=8, reach=44, mid=(), lobes=6)
    return [m.object("beacon")]


def far_beacon():
    m = H.Prop()
    m.lathe([(0.34, -10.0), (0.34, 0.0)], 3, "violet")
    m.lathe([(0.95, -0.4), (0.48, 0.6), (0.52, 2.9)], 4, "white", start=0.5)
    with m.faceted():
        m.fan([m.point(0.78 * math.sin(-TAU * i / 8), FACE[1] + 0.78 * math.cos(TAU * i / 8), FACE[2] - 0.04) for i in range(8)], "ink", own=False)
        m.quad(*[m.point(x, y, FACE[2] - 0.02) for x, y in ((-0.62, 2.84), (0.62, 2.84), (0.62, 3.04), (-0.62, 3.04))], "jacket")
        m.quad(*[m.point(x, y, FACE[2] - 0.06) for x, y in ((-0.66, 4.02), (0.66, 4.02), (0.42, 4.52), (-0.42, 4.52))], "snow")
    return [m.object("beacon-far")]


# ---------------------------------------------------------------- lamp of the chase road

def road_lamp():
    """Low post with a ball of warm light under a cap of snow."""
    m = H.Prop()
    post = m.lathe([(0.10, -0.9), (0.075, POST - 0.3)], 4, "white")
    m.brush(post[0], "violet")
    m.ball(0.36, (0, POST, 0), WARM, segs=6, rings=4, glow=1.0)
    H.cap_dome(m, 0.37, 0.11, (0, POST + 0.02, 0), 5, segs=5, reach=58, mid=(), lobes=7)
    return [m.object("grand-lamp")]


def far_road_lamp():
    m = H.Prop()
    m.lathe([(0.10, -0.9), (0.10, POST)], 3, "white")
    with m.faceted():
        m.fan([m.point(0.38 * math.sin(-TAU * i / 6), POST + 0.38 * math.cos(TAU * i / 6), 0.12) for i in range(6)], WARM, glow=1.0, own=False)
        m.quad(*[m.point(x, POST + y, 0.14) for x, y in ((-0.42, 0.18), (0.42, 0.18), (0.10, 0.50), (-0.10, 0.50))], "snow")
    return [m.object("grand-lamp-far")]


# ---------------------------------------------------------------- snowball

def snowball():
    """Packed by a mitt: a lumpy ball with two clods that have not come off yet. Pivot in its middle, so that it can turn as it flies."""
    m = H.Prop()
    bump = lambda i, k: 1.0 + 0.055 * math.sin(2.3 * i + 1.7 * k) + 0.035 * math.sin(4.1 * i - 2.9 * k)
    rings, segs, bands = [], 8, 5
    for k in range(bands + 1):
        a = math.pi * (k / bands - 0.5)
        if k in (0, bands):
            rings.append([m.point(0, BALL * math.sin(a), 0)] * segs)
        else:
            rings.append([m.point(BALL * bump(i, k) * math.cos(a) * math.sin(TAU * (i + 0.5 * (k % 2)) / segs), BALL * bump(i + 1, k) * math.sin(a),
                                  BALL * bump(i, k) * math.cos(a) * math.cos(TAU * (i + 0.5 * (k % 2)) / segs)) for i in range(segs)])
    m.loops(rings, "snow")
    for k, ring in enumerate(rings):
        m.brush([q for i, q in enumerate(ring) if (3 * i + 5 * k) % 7 == 0], H.snow(1.0))
    for spot, r, turn in (((0.86, 0.72, 0.62), 0.36, (20, 35, 0)), ((-0.92, -0.30, 0.86), 0.28, (50, 10, 25))):
        with m.push(spot, turn), m.faceted():
            m.ball(r, (0, 0, 0), H.snow(0.35), segs=4, rings=2)
    return [m.object("snowball")]


# ---------------------------------------------------------------- banner over the finish

def banner():
    """Cream and ink checks on an arc between two beacons, snow on its upper edge: the finish is told from far away, and the keys below it stay free."""
    m, n, high = H.Prop(), 14, 1.1
    low = lambda x: HANGS + CROWN_UP * (1 - (x / SPAN) ** 2)
    xs = [SPAN * (2 * i / n - 1) for i in range(n + 1)]
    with m.faceted():
        for i, (a, b) in enumerate(zip(xs, xs[1:])):
            for k in range(2):
                y0, y1 = high * k / 2, high * (k + 1) / 2
                m.quad(*[m.point(x, low(x) + y, 0.05) for x, y in ((a, y0), (b, y0), (b, y1), (a, y1))], "cream" if (i + k) % 2 else "ink", 0.35 if (i + k) % 2 else 0.0)
    wide = xs[::2]
    for a, b in zip(wide, wide[1:]):
        m.quad(*[m.point(x, low(x) + y, -0.05) for x, y in ((b, 0), (a, 0), (a, high), (b, high))], "violet")
    rings = [[m.point(x, low(x) + high + y, z) for y, z in ((-0.10, 0.12), (0.17 + 0.05 * math.sin(3.0 * x), 0.0), (-0.10, -0.12))] for x in wide]
    for a, b in zip(rings, rings[1:]):
        for k in range(2):
            m.quad(a[k], b[k], b[k + 1], a[k + 1], "snow")
        m.brush((a[0], a[2], b[0], b[2]), H.snow(0.7))
    for s in (1, -1):                                           # ropes to the beacons
        m.tube([(s * SPAN, HANGS + 0.55, 0), (s * (SPAN + 1.0), HANGS + 0.75, 0)], 0.06, "jacket", 3, caps=False)
    return [m.object("finish-banner")]


# ---------------------------------------------------------------- the Crown

def arc(m, r, y, n, half=115.0):
    """Points round the axis of the tower, the front in the middle."""
    return [m.point(r * math.sin(R(half * (2 * i / n - 1))), y, AXIS + r * math.cos(R(half * (2 * i / n - 1)))) for i in range(n + 1)]


def skirt(m, a, b, colour, glow=0.0):
    """Surface between two arcs, the first one below or outside."""
    for i in range(len(a) - 1):
        m.quad(a[i], a[i + 1], b[i + 1], b[i], colour, glow)


def crown():
    """Round steps, white tower, violet ring with a crown of amber points. Everything that lights up at the finish is an object of its own, so that the game can
    turn its light up from dark: rings, edges of the steps, balls and the great lamp."""
    m, n = H.Prop(), 14
    for k in range(STEPS):
        r, y = ROUND + (STEPS - 1 - k) * TREAD, k * RISE
        skirt(m, arc(m, r, -7.0 if k == 0 else y, n), arc(m, r, y + RISE, n), "violet")
        skirt(m, arc(m, r, y + RISE, n), arc(m, r - TREAD if k < STEPS - 1 else 3.2 * K, y + RISE, n), "snow")
    m.lathe([(3.9 * K, FLOOR), (3.62 * K, FLOOR + 0.5), (3.4 * K, FLOOR + 1.4), (2.3 * K, 13.0 * K)], 18, "white", (0, 0, AXIS))
    m.lathe([(2.3 * K, 12.65 * K), (4.6 * K, 12.85 * K), (4.6 * K, 13.65 * K), (4.2 * K, 13.75 * K)], 20, "violet", (0, 0, AXIS))
    m.lathe([(4.2 * K, 13.75 * K), (1.2 * K, 13.9 * K)], 20, "indigo", (0, 0, AXIS))
    m.torus(4.6 * K, 0.30 * K, "jacket", (0, 13.8 * K, AXIS), segs=20, sides=4, glow=0.2)
    light = H.Prop()
    for k in range(8):
        a = R(45.0 * k + 22.5)
        x, z = 4.5 * K * math.sin(a), AXIS + 4.5 * K * math.cos(a)
        m.lathe([(0.75 * K, 13.85 * K), (0.0, 16.55 * K)], 6, "jacket", (x, 0, z), glow=0.2)
        light.ball(0.42 * K, (x, 16.8 * K, z), GLOW, segs=6, rings=3, glow=1.0)
    for k in range(3):
        light.torus((3.26 - 0.31 * k) * K, 0.23 * K, "aqua", (0, (2.6 + 3.6 * k) * K, AXIS), segs=18, sides=3, glow=1.0)
    light.ball(2.7 * K, (0, 16.4 * K, AXIS), GLOW, segs=14, rings=7, low=-50.0, glow=1.0)
    for k in range(STEPS):                                      # a line of light under the edge of every step
        r, y = ROUND + (STEPS - 1 - k) * TREAD + 0.02, (k + 1) * RISE
        skirt(light, arc(light, r, y - 0.13, n), arc(light, r, y - 0.03, n), WARM, 1.0)
    return [m.object("crown-near"), light.object("crown-near-lights")]


def beam():
    """Light that rises from the great lamp and fades out: seen from outside only, a MarkFlat like the evening light of Press Hall."""
    m, n = H.Prop(), 16
    foot, middle, top = ([m.point(r * math.sin(TAU * i / n), y, AXIS + r * math.cos(TAU * i / n)) for i in range(n)] for r, y in ((2.3 * K, 17.6 * K), (3.6 * K, 32 * K), (6.0 * K, 58 * K)))
    m._band(foot, middle, GLOW, 0.0); m._band(middle, top, GLOW, 0.0)
    m.brush(foot, GLOW, 0.34); m.brush(middle, GLOW, 0.17); m.brush(top, GLOW, 0.0)
    return [m.object("mark-crown-beam")]


# ---------------------------------------------------------------- previews: the game's places on the game's keys, the cameras of pictures 33 and 34

PARTS, BENDS, CLIMB, RAMP = ZONE9["parts"], ZONE9["bends"], ZONE9["climb"], ZONE9["ramp"]
END, STEPS_AT = ZONE9["length"], ZONE9["length"] + 18           # the finish, and the foot of the steps of the Crown: "steps" of crown.json
SWINGS = ((314, 326), (358, 370))                               # README of zones 4 to 9, beat 4
BEACONS, BESIDE = (0, 100, 200, 300, 400), 1.25                 # and how far a beacon stands from the edge of the road
LAMP_EVERY, LAMP_OUT = 8, 0.85
NIGHT = {"prop-cloud": "cloudNight", "prop-city": "townNight", "prop-pine": "woodNight", "prop-grove": "woodNight", "prop-snow": "snowNight", "snow": "snowNight"}      # the hour on the models of the town


def at(line, m):
    """Value of a line of points of the zone at m metres."""
    q = list(zip(line["m"], line["value"]))
    for (a, c), (b, d) in zip(q, q[1:]):
        if m <= b:
            return c + (d - c) * max(0.0, m - a) / (b - a)
    return q[-1][1]


def rise(m):
    """Height of the road over the start of the zone."""
    return at(CLIMB, m) + RAMP["rise"] * min(max((m - RAMP["from"]) / (RAMP["to"] - RAMP["from"]), 0), 1)


def half_at(m):
    return next(p["width"] for p in PARTS if m < p["m"][1]) / 2 if m < END else 8.0


def walls():
    """(model, m, u, yaw) of the pieces of low wall, as GrandPlan puts them."""
    out = []
    for a, b, half in ((0, 100, 12.5), (100, 306, 6.0), (372, END, 6.0)):
        cuts = [a] + [m for m in BENDS["m"] if a < m < b] + [b]
        for lo, hi in zip(cuts, cuts[1:]):
            s = (at(BENDS, hi) - at(BENDS, lo)) / (hi - lo)
            n = round((hi - lo) * math.hypot(1, s) / 2)
            for i in range(n):
                m = lo + (hi - lo) * (i + 0.5) / n
                for side in (1, -1):
                    out.append((f"alley-wall-{'ab'[i % 2]}", m, at(BENDS, m) + side * half, 90 * side + math.degrees(math.atan(s))))
    for m, wide, narrow, yaw in ((100, 12.5, 6.0, 0), (306, 6.0, 3.0, 0), (372, 6.0, 3.0, 180)):
        for side in (1, -1):
            u = wide
            while u > narrow + 0.01:
                out.append(("alley-wall-a", m, side * max(u - 1.0, narrow + 1.0), yaw))
                u -= 2.0
    return out


def lamps():
    """Places of the lamps of the chase road, on both sides."""
    return [(m, at(BENDS, m) + side * (6.0 + LAMP_OUT)) for m in range(404, END - 3, LAMP_EVERY) for side in (1, -1)]


def lift(objects):
    """Brings what stands on a level road up to the climbing one, as RoadSlope.Lean does."""
    for ob in objects:
        if ob.type != "MESH":
            continue
        place, back = ob.matrix_world.copy(), ob.matrix_world.inverted()
        for v in ob.data.vertices:
            q = place @ v.co
            q.z += rise(q.y)
            v.co = back @ q


def night(ob, model):
    """Night on a model of the town: its lit surfaces take the colour of the hour, its windows keep their light."""
    tint = next((c for k, c in NIGHT.items() if model.startswith(k)), None)
    if tint is None:
        return
    t = [v / 255 for v in C.rgb(C.COLOURS[tint])]
    for q in ob.data.color_attributes["Col"].data:
        r, g, b, a = q.color_srgb
        if a > 0.5:
            q.color_srgb = (r * t[0], g * t[1], b * t[2], a)


def new_objects(make):
    have = set(S.bpy.data.objects)
    make()
    return sorted(set(S.bpy.data.objects) - have, key=lambda o: o.name)


def lay(m, name, mats, at=(0, 0, 0)):
    """Something of this script straight into the preview, without a file."""
    ob = m.object(name)
    ob.matrix_world = H.Matrix.Translation(at) @ H.Matrix.Rotation(R(90), 4, "X") @ ob.matrix_world
    ob.data.materials.clear()
    ob.data.materials.append(mats[""])
    return ob


def face(mats, m, u, lit, size=1.0):
    """The lit face of a beacon, which SR/Lamp draws in the game."""
    q, r = H.Prop(), size * FACE_R * 0.97
    x, y, z = FACE
    q.fan([q.point(r * math.sin(-TAU * i / 24), size * y + r * math.cos(TAU * i / 24), size * z + 0.012) for i in range(24)], GLOW if lit else "#3A2F78", glow=1.0, own=False)
    lay(q, "face", mats, (-u, m, 0))


def grand_scene(out, near_m, hero, lit=0, town=True, crown_lit=False, swing=(27.0, 36.0), ring=None):
    """What GrandPlan.cs puts along the road from 20 m behind to 190 m before a place. lit: beacons that shine."""
    import sr_preview_floor as F
    S.gk.reset_scene()
    mats = H.materials(out)
    light = ZONE9["light"]
    S.stage("zone9", light["height"], light["turn"], ground=False)
    near = lambda m: near_m - 20 < m < near_m + 190
    plain = lambda m: "-far" if m - near_m > 60 else ""
    put = lambda name, m, u, yaw=0.0, scale=1.0: H.put(out, mats, name, (-u, m, 0), yaw, scale)
    keys = C.read_json(C.DATA_KEYS / "keys-zone9.json")
    down = min(range(keys["count"]), key=lambda i: math.hypot(keys["m"][i] - hero[0], keys["u"][i] - hero[1]))
    hot = {i for i in range(keys["count"]) if any(abs(keys["m"][i] - m) < 0.5 for a, b in SWINGS for m in (a + 1, b - 1))
           or (ring and math.hypot(keys["m"][i] - ring[0], keys["u"][i] - ring[1]) < 3.0)}

    def build():
        F.floor(H.floor_input(out), "zone9", hero, press=(down,), threat=hot, far=190)
        for name, m, u, yaw in walls():
            if near(m):
                put("alley-wall-a-far" if plain(m) else name, m, u, yaw)
        for a, b in SWINGS:
            for m in range(a + 1, b, 2):
                for side in (1, -1):
                    if near(m):
                        put("alley-edge" + plain(m), m, 3.0 * side, 90 * side)
        for m, u in lamps():
            if near(m):
                put("grand-lamp" + plain(m), m, u)
        for k, line in enumerate(BEACONS):
            m = line + (1.4 if line and half_at(line) < half_at(line - 1) else 0)
            for side in (1, -1):
                if near(m):
                    u = side * (half_at(line) + BESIDE)
                    put("beacon" + plain(m), m, u)
                    face(mats, m, u, k < lit)
        if near(END):
            for side in (1, -1):
                put("beacon" + plain(END), END + 1, side * 7.7, scale=1.35)
                face(mats, END + 1, side * 7.7, crown_lit, 1.35)
            put("finish-banner", END + 1, 0)
            tiles = H.Prop()                                    # stands for the keys of the Crown, which another file will hold
            for k in range(9):
                for i in range(8 if k else 6):
                    tiles.box((1.9, 0.25, 1.9), ((-7 if k else -5) + 2 * i, -0.12, -(END + 1 + 2 * k)), "amber" if k == 0 else "hall.top", bevel=0.2)
            lay(tiles, "tiles", mats)

    lift(new_objects(build))
    for g, (a, _) in enumerate(SWINGS):                         # portals and bolsters stand upright
        for m in (a, a + 12):
            if near(m):
                H.put(out, mats, "swing-portal" + plain(m), (0, m, rise(m)), 0)
        for m in (a + 3, a + 9):
            if near(m):
                place = []
                for ob in new_objects(lambda: place.append(H.put(out, mats, "swing-bolster", (0, 0, 0)))):
                    ob.matrix_world = H.Matrix.Translation((0, m, rise(m) + 13.2)) @ H.Matrix.Rotation(R(-swing[g]), 4, "Y") @ place[0].inverted() @ ob.matrix_world
    for m in (317, 328, 339, 350, 361):
        if near(m):
            H.put(out, mats, "alley-pylon" + plain(m), (0, m, rise(m)), 0)
    if near_m + 200 > STEPS_AT:
        the_crown(out, mats, (0, STEPS_AT, rise(END)), crown_lit)
    if town:
        surroundings(out, mats, near_m)
    return mats


def the_crown(out, mats, place, lit, dark=(0.16, 0.13, 0.30)):
    """The Crown with its Medal, dark or lit. Dark is SR/VertexLit with a low _Glow and a violet _Tint: the colour of the lights times that."""
    H.put(out, mats, "crown-near", place, 0)
    if lit:
        H.put(out, mats, "mark-crown-beam", place, 0)
    else:
        for ob in S.bpy.data.objects:
            if ob.name.startswith("crown-near-lights"):
                for q in ob.data.color_attributes["Col"].data:
                    r, g, b, a = q.color
                    q.color = (r * dark[0], g * dark[1], b * dark[2], a)
    H.put(out, mats, "medal", (place[0], place[1] - AXIS - 2.62 * K - 0.35, place[2] + 9.0 * K), 0, 4.6)


def surroundings(out, mats, eye):
    """The scenery round the road and the snow of the mountain under it, with the sky and the fog of the game, from a camera at m. The staging folder has to hold the
    files of its models and backdrop.json of sr_backdrop_layout.py with zone 9."""
    if "--whole" not in sys.argv:
        sys.argv.append("--whole")                               # sr_backdrop_layout.py then knows zone 9
    import sr_backdrop_layout as L
    import sr_preview_town as T
    start = ZONE9["originZ"]
    slip = RAMP["to"] - RAMP["from"] - RAMP["run"]              # behind the ramp m runs ahead of the map by this much
    base, z = L.COURSE.road(start), eye - slip + start
    for r in C.read_json(out / "backdrop.json")["objects"]:
        if r["area"] not in ("zone9", "crown", "plaza8", "far"):
            continue
        y = r["z"] + z if r["follow"] else r["z"]
        if not -30 < y - z < 215:
            continue
        up = L.FAR_RISES * L.COURSE.road(z) if r["follow"] else 0
        for ob in new_objects(lambda: H.put(out, mats, r["model"], (r["x"], y - start + slip, r["y"] + up - base), 180 - r["turn"], r["scale"])):
            night(ob, r["model"])
    ground, step, n = H.Prop(), 5.0, 60
    lines = [[ground.point((i - n / 2) * step, L.height((i - n / 2) * step, z + 5.0 * k - 25) - base, start - slip - (z + 5.0 * k - 25)) for i in range(n + 1)] for k in range(48)]
    for a, b in zip(lines, lines[1:]):
        for i in range(n):
            ground.quad(a[i], a[i + 1], b[i + 1], b[i], "snow")
    night(lay(ground, "snow-ground-near", mats), "snow")
    lamp = L.COURSE.lights["zone9"]
    T.sky(lamp, ZONE9["light"]["sky"])
    T.fog(lamp)


SINGLE = {                                                      # single pieces on an empty stage
    "beacon": ((("beacon", (-1.6, 0, 0), 0), ("beacon-far", (1.6, 0, 0), 0)), ((-1.8, -10.5, 3.6), (0, 0, 2.1), 34)),
    "lamp": ((("grand-lamp", (-0.8, 0, 0), 0), ("grand-lamp-far", (0.8, 0, 0), 0)), ((-0.6, -6.4, 2.6), (0, 0, 1.4), 34)),
    "ball": ((("snowball", (0, 0, 0), 0),), ((-1.5, -6.5, 1.6), (0, 0, 0), 34)),
    "banner": ((("finish-banner", (0, 0, 0), 0), ("beacon", (-7.7, 0, 0), 0, 1.35), ("beacon", (7.7, 0, 0), 0, 1.35)), ((-3.0, -21.0, 3.4), (0, 0, 3.6), 34)),
}


def previews(out, wanted):
    for name, (things, eye) in SINGLE.items():
        if wanted and name not in wanted:
            continue
        S.gk.reset_scene()
        mats = H.materials(out)
        S.stage("zone9", 40.0, 150.0, ground=False)
        for piece, place, yaw, *scale in things:
            H.put(out, mats, piece, place, yaw, *scale)
            if piece == "beacon":
                face(mats, place[1], -place[0], True, *scale)
        H.view(None, *eye)
        P.alone(out, name, 1200, 800)
    for name, lit in (("crown", True), ("crown-dark", False)):
        if wanted and name not in wanted:
            continue
        S.gk.reset_scene()
        mats = H.materials(out)
        S.stage("zone9", 40.0, 150.0, ground=False)
        the_crown(out, mats, (0, 0, 0), lit)
        H.view(None, (-6.0, -34.0, 7.0), (0, 11.0, 15.0), 56)
        P.alone(out, name, 1200, 1000)
    # Picture 33: its y + 292 is m. Picture 34: its y + 436 is m. The road lies below them as high as it does in the game.
    if "as33" in wanted:
        grand_scene(out, 293.0, (301.6, -0.3), lit=4)
        z = rise(293.0)
        H.view(None, (1.2, 293.0, z + 5.2), (-0.6, 309.5, z + 5.9), 56).data.clip_end = 201
        P.alone(out, "as33", 1600, 720)
    if "as34" in wanted:
        grand_scene(out, 430.0, (451.6, 4.7), lit=5, crown_lit=True, ring=(461.4, 1.5))
        z = rise(429.8)
        H.view(None, (1.0, 429.8, z + 8.4), (0.6, 453.0, z + 7.6), 52).data.clip_end = 201
        P.alone(out, "as34", 1600, 720)
    if "finish" in wanted:                                      # the camera of the game 24 m before the line, at 20 m/s
        grand_scene(out, 528.0, (536.0, -4.4), lit=5, crown_lit=True)
        z = rise(536.0)
        H.view(None, (4.0, 528.0, z + 3.9), (3.6, 547.0, z + 1.4), 58).data.clip_end = 201
        P.alone(out, "finish", 1600, 720)
    if "start" in wanted:                                       # the ramp from the gate
        grand_scene(out, 2.0, (8.0, 0.0), lit=1)
        H.view(None, (0.0, -1.0, 3.8), (0.0, 18.0, 3.4), 58).data.clip_end = 201
        P.alone(out, "start", 1600, 720)


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles, as in PropList.cs
    "beacon": (beacon, 350), "beacon-far": (far_beacon, 40), "grand-lamp": (road_lamp, 60), "grand-lamp-far": (far_road_lamp, 14), "snowball": (snowball, 80),
    "finish-banner": (banner, 160), "crown-near": (crown, 1500), "mark-crown-beam": (beam, 64),
}
NOTES = {
    "beacon": f"foot at the height of the road, mast down to 10 m below it; the lit face at {FACE}, radius {FACE_R}, is drawn by SR/Lamp", "beacon-far": "plain copy for far away",
    "grand-lamp": "stands beside the low wall of the road", "grand-lamp-far": "plain copy for far away", "snowball": f"pivot in its middle, radius {BALL} m",
    "finish-banner": f"hangs between two beacons {2 * SPAN + 2:.1f} m apart; lower edge at {HANGS} m, {HANGS + CROWN_UP} m in the middle",
    "crown-near": f"pivot at the foot of its steps, axis of the tower {-AXIS:.1f} m behind it; crown-near-lights is what lights up", "mark-crown-beam": "pivot as crown-near; shown when the Crown is lit",
}
SOURCES = [C.DESIGN_LATER / "source" / n for n in ("s_grand.py", "s_chase.py", "later.py")] + [C.DESIGN_BLENDER / n for n in ("world.py", "kit.py")] + [C.AREAS / "zone9.json"]


def main():
    S.start(__file__)
    out, put_in, rest = C.options()
    if rest[:1] == ["preview"]:
        previews(out, rest[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    if not bad and put_in:
        H.take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_grand_props")


if __name__ == "__main__":
    main()
