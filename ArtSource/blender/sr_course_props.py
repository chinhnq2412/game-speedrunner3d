"""Script 9 of UNITY_PLAN.md section 7: the props of the road that the first milestone needs.

    blender -b --factory-startup -t 5 --python sr_course_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Arch (one body for Gate 1, the Go gate and the cleared arch) with its signs, Bank column, Medal, undersides of the islands and the plaza, road rail, fence
with goal posts, closed fence of U1, warn tab. The props of zone 3 are in sr_hill_props.py.
Shapes, measures and colours are those of the design scripts (world.py: gate, medal, bolt, rail, warn_tab; s_way.py: island bodies, bank_column;
s_yard.py: fence), typed again for few triangles; what the area files say wins over them. Space, materials by file name and all helpers: see
sr_hall_props.py.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_hall_props as H  # noqa: E402

R, TAU = math.radians, 2 * math.pi

# ---------------------------------------------------------------- measures from the area files

HALL, ZONE1, PLAZA, ZONE2 = (C.read_json(C.AREAS / f"{n}.json") for n in ("hall", "zone1", "plaza", "zone2"))

# The one number for the height of every gate: "header" of the area files, 6.2 on 2026-12-24. As in gate() of world.py it is the height of the posts:
# the header sits round their upper end and hangs EDGE_BELOW lower, so a runner passes under HEADER - EDGE_BELOW = 5.05 m. WorldLabelPlacer.HeaderEdge
# holds the same 5.05. If the area files are to name the clear height instead, set EDGE_BELOW to 0 and nothing else.
HEADER = HALL["gate"]["header"]
EDGE_BELOW = 1.15
OPENING, POST = HALL["gate"]["opening"], HALL["gate"]["post"]
if (PLAZA["go"]["header"], PLAZA["go"]["opening"]) != (HEADER, OPENING):
    raise ValueError("Gate 1 and the Go gate have different measures: one body no longer fits both")
MIDDLE = HEADER - EDGE_BELOW + 0.80                              # of the header, which is 1.6 m high
SIDE = OPENING / 2 + POST / 2                                   # middle of a post


# ---------------------------------------------------------------- arch

def gate():
    m = H.Prop()
    top = MIDDLE + 0.35                                         # end of the posts, inside the header
    for sx in (1, -1):
        H.posts(m, POST - 0.16, POST, -0.12, top, (sx * SIDE, 0, 0), "violet", 0.34)
        # the foot spreads outwards only, so the opening stays as wide as the area file says; the post stands back behind the cut corner of its foot
        m.box((POST + 0.35, 0.62, POST + 0.5), (sx * (SIDE + 0.175), 0.19, 0), "ink", bevel=0.14, bottom=False)
        mid, half = 0.50 * HEADER - 0.20, 0.33 * HEADER         # the strip of light
        H.board(m, 0.21, 2 * half, 0.08, (sx * SIDE, mid, POST / 2 + 0.01), "aqua", front=False)
        with m.faceted():
            m.quad(*[m.point(sx * SIDE + x, mid + y, POST / 2 + 0.05) for x, y in ((-0.105, -half), (0.105, -half), (0.105, half), (-0.105, half))], "aqua", 1.0)
        at = (sx * SIDE, MIDDLE + 0.77, 0)
        m.ball(0.62, at, "jacket", 8, 2, low=-38, high=30)
        H.cap_dome(m, 0.62, 0.13, at, 3 + sx, segs=8, reach=64, lobes=10)
    wide = 2 * SIDE + 2.2
    H.board(m, wide, 1.6, 1.0, (0, MIDDLE, 0.12), "ink", cut=0.34, bevel=0.10, back=True)
    H.board(m, wide - 0.8, 1.15, 0.2, (0, MIDDLE, 0.62), "violet", cut=0.10)
    H.hexagon(m, [(0.86, 0.0), (0.92, 0.09), (0.86, 0.19)], (NUMBER_X, MIDDLE, 0.66), "jacket", cover="jacket")
    H.cap_slab(m, 2 * SIDE - 1.0, 1.06, 0.27, (0, MIDDLE + 0.775, 0.10), 41, nx=7, nz=2, drip=0.3)
    return [m.object("gate")]


NUMBER_X, NAME_X = 0.6 - OPENING / 2, 0.75
NAME_WIDE = 6.8                                                 # between the badge with the number and the end of the board


def picture(m, cell, size, at, colour):
    """One square cell of the key atlas, size: side of the whole cell in metres."""
    number, columns = H.cells()
    c, q = number[cell], []
    for x, y in ((0, 0), (1, 0), (1, 1), (0, 1)):
        m.data = ((c % columns + 0.02 + 0.96 * x) / columns, (c // columns + 0.02 + 0.96 * y) / columns)
        q.append(m.point(at[0] + (x - 0.5) * 0.96 * size, at[1] + (y - 0.5) * 0.96 * size, at[2]))
    m.quad(*q, colour)
    m.data = (0.0, 0.0)


SIGNS = {"1": "WARM-UP WAY", "2": "KLONK'S YARD", "3": "TUMBLE HILL", "4": "GUST ALLEY", "5": "PRESS HALL", "6": "BELT TOWN", "7": "FADE BRIDGE",
         "8": "SWING YARD", "9": "GRAND SPARKWAY"}


def sign_gate(number):
    """Number and name as two objects, so the interface can put a name with Vietnamese accents in the place of ours."""
    a, b = H.Prop(), H.Prop()
    H.letters(a, number, 0.78, (NUMBER_X, MIDDLE, 0.862), "ink")
    high = 0.62
    high *= min(1.0, NAME_WIDE / H.letters(H.Prop(), SIGNS[number], high, (0, 0, 0), "white"))
    H.letters(b, SIGNS[number], high, (NAME_X, MIDDLE, 0.728), "white")
    if high < 0.5:
        raise ValueError(f"the name {SIGNS[number]} is too long: its letters would be {high:.2f} m high")
    return [a.object(f"sign-gate-{number}-number"), b.object(f"sign-gate-{number}-name")]


def sign_clear():
    """The cleared arch at the end of a zone: no number, no name, chevrons that point on."""
    m = H.Prop()
    picture(m, "chevron2", 1.35, (NUMBER_X, MIDDLE, 0.862), "ink")
    for i in range(3):
        picture(m, "chevron", 1.15, (NAME_X + 1.9 * (i - 1), MIDDLE, 0.728), "aqua")
    return [m.object("sign-gate-clear")]


# ---------------------------------------------------------------- Bank column and Medal

def bank_column():
    """Light over the Bank key: 15% at the foot, nothing at the top, seen from outside and from inside."""
    r, top, foot = PLAZA["bank"]["diameter"] / 2, PLAZA["bank"]["column"], 0.5
    m, n = H.Prop(), 12
    for inside in (False, True):
        low, high = ([m.point(q * math.sin(TAU * i / n), y, q * math.cos(TAU * i / n)) for i in range(n)] for q, y in ((0.70 * r, foot), (0.84 * r, top)))
        m._band(*((high, low) if inside else (low, high)), "#FFC94A", 0.0)
        m.brush(low, "#FFC94A", 0.15); m.brush(high, "#FFC94A", 0.0)
    return [m.object("mark-bank-column")]


def medal():
    """Amber hexagon with a cream rim, a white bolt and one small wing on the right (ART_DIRECTION.md section 3). Pivot in its middle, both faces the same."""
    m = H.Prop()
    H.hexagon(m, [(0.50, -0.07), (0.56, 0.0), (0.50, 0.07)], (0, 0, 0), "gold")
    for turn in (90, -90):
        H.hexagon(m, [(0.50, 0.07), (0.41, 0.088)], (0, 0, 0), "cream", turn=(turn, 0, 0))
        H.hexagon(m, [(0.41, 0.088), (0.395, 0.055)], (0, 0, 0), "orange", turn=(turn, 0, 0), cover="jacket")
    s = 0.62
    bolt = [(-0.1, 0.5), (-0.22, -0.06), (-0.02, -0.06), (-0.12, -0.5), (0.24, 0.12), (0.06, 0.12), (0.2, 0.5)]
    with m.faceted():
        m.plate([(x * s, y * s) for x, y in bolt], 0.21, "white", side="cream")
    for i in range(3):
        long, tilt = 0.42 - 0.08 * i, R(24 - 6 * i)
        x, y = 0.66 - 0.05 * i, 0.18 - 0.14 * i
        spot = lambda t: (x + t * long * math.cos(tilt), y + t * long * math.sin(tilt), 0)
        m.tube([spot(-0.6), spot(0.28), spot(0.47), spot(0.53)], [0.052, 0.070, 0.050, 0], "white", 5, caps=False, flat=0.6, up=(0, 0, 1))
    return [m.object("medal")]


# ---------------------------------------------------------------- undersides

def underside(name, wide, long, deep=None):
    """Body below the keys, from 0.30 m under their tops. An island has a bowl below it and hangs over the powder; deep: a plain block instead."""
    m = H.Prop()
    if deep:
        m.box((wide - 0.04, deep, long - 0.04), (0, -0.30 - deep / 2, 0), "indigo", bevel=0.25, bottom=False)
    else:
        m.box((wide - 0.04, 1.5, long - 0.04), (0, -1.05, 0), "indigo", bevel=0.2)
        m.lathe([(0, -5.6), (0.9, -4.6), (2.2, -2.6), (3.2, -1.6)], 12, "violet", scale=(wide / 7, 1, long / 7))
    return [m.object(name)]


# ---------------------------------------------------------------- road rail

RAIL_LONG, RAIL_TOP, RAIL_LINE = 3.0, 0.85, 0.42                # world.rail with z = -0.2


def road_rail(kind):
    """3 m of rail along X, its front (+Z) towards the road. The post stands at the -X end of the file (+X in Unity); road-rail-end closes the other
    end of a row."""
    x = RAIL_LONG / 2
    m = H.Prop()
    m.tube([(-x, RAIL_TOP, 0), (x, RAIL_TOP, 0)], 0.13, "white", 5, caps=False)
    m.tube([(-x, RAIL_LINE, 0), (x, RAIL_LINE, 0)], 0.055, "aqua", 4, caps=False, glow=1.0)
    H.rail_post(m, (-x, 0, 0), 0.135, -0.35, RAIL_TOP)
    for path, joins in H.mantle_plan(kind):
        H.mantle(m, [(t * x, RAIL_TOP, 0) for t in path], 0.13, 0.11, ord(kind) + 2 * len(path), joins=joins)
    return [m.object(f"road-rail-{kind}")]


def road_rail_end():
    """The post at the open end of a row, with snow that covers the end of the rail."""
    m = H.Prop()
    H.rail_post(m, (0, 0, 0), 0.135, -0.35, RAIL_TOP)
    H.cap_dome(m, 0.145, 0.115, (0, RAIL_TOP - 0.02, 0), 5, segs=4, mid=())
    return [m.object("road-rail-end")]


# ---------------------------------------------------------------- yard fence

FENCE = ZONE2["fence"]["height"]
PANEL = 4.0


def fence_panel():
    """4 m of fence along X. Posts at the -X end of the file (+X in Unity) and in the middle; the next panel or a goal post closes the other end, so on
    the right of a mouth a panel is turned round."""
    m = H.Prop()
    low, high, wire = 0.33, FENCE - 0.05, 0.019
    pitch = PANEL / 7
    lean = 3 * pitch                                            # the wires cross on the borders, so panels join without a break
    for way, z in ((1, 0.014), (-1, -0.014)):
        for k in range(1, 10):
            x0 = way * (-PANEL / 2 - lean + pitch * k)
            a, b = (x0, low), (x0 + way * lean, high)
            cut = lambda p, q, x: (x, p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0]))
            for border in (-2.0, 2.0):
                if (a[0] - border) * (b[0] - border) < -1e-6:
                    if abs(a[0]) > 2:
                        a = cut(a, b, border)
                    else:
                        b = cut(a, b, border)
            dx, dy = b[0] - a[0], b[1] - a[1]
            n = math.hypot(dx, dy)
            ox, oy = dy / n * wire, -dx / n * wire
            for front in (1, -1):
                q = [m.point(x, y, z + front * 0.004) for x, y in ((a[0] + ox, a[1] + oy), (b[0] + ox, b[1] + oy), (b[0] - ox, b[1] - oy), (a[0] - ox, a[1] - oy))]
                m.quad(*(q if front > 0 else q[::-1]), "#DCE6FF")
    x = PANEL / 2
    m.tube([(-x, FENCE, 0), (x, FENCE, 0)], 0.095, "white", 4, caps=False)
    with m.faceted():
        for a, b in (((0.40, 0.07), (0.40, -0.07)), ((-0.12, 0.09), (0.40, 0.07)), ((0.40, -0.07), (-0.12, -0.09))):
            m.quad(m.point(-x, a[0], a[1]), m.point(x, a[0], a[1]), m.point(x, b[0], b[1]), m.point(-x, b[0], b[1]), "indigo")
    for px in (-x, 0.0):
        m.lathe([(0.105, -0.14), (0.105, FENCE)], 5, "indigo", (px, 0, 0), start=0.5)      # its top lies in the rail, under the snow
    # no ends: the next panel, the goal post or the side rail stands there
    H.cap_bar(m, [(t * x, FENCE, 0) for t in (-1, -0.36, 0.30, 1)], 0.10, 0.12, 9, spread=82, joins=(True, True), ends=False)
    return [m.object("fence-panel")]


def goal_post():
    m = H.Prop()
    top = FENCE + 1.1
    m.lathe([(0.17, 0.1), (0.17, top - 0.1)], 6, "white")
    m.box((0.70, 0.42, 0.70), (0, 0.09, 0), "ink", bottom=False)
    knob(m, 0.27, (0, top, 0))
    return [m.object("goal-post")]


def knob(m, r, at):
    """Amber ball on a post with a cap of snow; open where the post stands in it. 30 triangles."""
    with m.push(at):
        m.lathe([(r * math.cos(R(a)), r * math.sin(R(a))) for a in (-52, -2, 34)], 6, "jacket")
        ring = [m.point(0.90 * r * math.sin(TAU * i / 6), 0.52 * r, 0.90 * r * math.cos(TAU * i / 6)) for i in range(6)]
        m._band(ring, [m.point(0, 1.14 * r, 0)] * 6, "snow", 0.0)
        m.brush(ring, H.snow(0.7))


BOARD = (6.3, 1.5, 1.62)                                        # closed fence: width, height, middle of the board
TEXT = (0.62, 1.62, 0.292, 4.55, 1.12)                          # room for the interface's sentence: x, y, z of the middle, width, height


def closed_gate():
    """What stands in the mouth of the fence at closedAt: a shut gate of planks with a cream board. The board shows a padlock and leaves room for the
    sentence fence.closed of text.json, which the interface writes in the player's language."""
    m = H.Prop()
    wide = ZONE2["boxes"][0]["mouth"][1] - ZONE2["boxes"][0]["mouth"][0]
    with m.faceted():
        for y, colour in ((0.42, "violet"), (1.45, "violet"), (2.40, "violet")):
            section = ((0.15, 0.065), (0.15, -0.065), (-0.15, -0.065), (-0.15, 0.065))      # without ends: those lie in the posts
            for (a, b), (c, d) in zip(section, section[1:] + section[:1]):
                m.quad(m.point(-wide / 2, y + a, b), m.point(-wide / 2, y + c, d), m.point(wide / 2, y + c, d), m.point(wide / 2, y + a, b), colour)
    for x in (-4.55, -3.35, 3.35, 4.55):                        # the planks end in the goal posts on both sides of the mouth
        H.board(m, 0.26, 2.75, 0.24, (x, 1.25, 0), "indigo")
    w, h, y = BOARD
    H.board(m, w, h, 0.18, (0, y, 0.18), "cream", cut=0.14, bevel=0.04)
    x = -w / 2 + 0.80
    H.hexagon(m, [(0.62, 0.0), (0.57, 0.10)], (x, y, 0.27), "jacket", cover="jacket")
    z = 0.375                                                   # the padlock: body, bow, keyhole
    with m.faceted():
        m.fan([m.point(x + a, y - 0.13 + b, z) for a, b in H.face(0.50, 0.38, 0.06)], "ink", own=False)
        m.fan([m.point(x + 0.055 * math.sin(TAU * i / 6), y - 0.12 - 0.055 * math.cos(TAU * i / 6), z + 0.004) for i in range(6)], "jacket", own=False)
    H.strip(m, [(x + 0.155 * math.cos(R(a)), y + 0.06 + 0.20 * math.sin(R(a))) for a in (180, 135, 90, 45, 0)], 0.045, z, "ink")
    H.cap_slab(m, w + 0.04, 0.36, 0.25, (0, y + h / 2 - 0.03, 0.17), 23, nx=5, nz=1, drip=0.6)
    for i, (a, b) in enumerate(((-4.74, -3.18), (3.18, 4.74))):
        H.cap_bar(m, [(q, 2.50, 0) for q in H.along(a, b, 3)], 0.075, 0.14, 60 + i, spread=80)
    return [m.object("closed-gate")]


# ---------------------------------------------------------------- warn tab

ZIGZAG = [(-0.10, 0.0), (0.13, 0.14), (-0.13, 0.30), (0.13, 0.46), (-0.10, 0.62)]


def warn_tab():
    """Coral zigzag blade with a white core and an ink edge, 0.8 m high, one-sided. The foot lies 0.12 m under the pivot, in the seam."""
    m = H.Prop()
    for half, z, colour, glow, ends in ((0.175, 0.0, "ink", 0.0, True), (0.10, 0.018, "coral", 0.55, True), (0.034, 0.034, "white", 0.55, False)):
        pairs = []
        for i, (x, y) in enumerate(ZIGZAG):
            if i == 0:                                          # a level foot: the zigzag grows out of the seam
                pairs.append((m.point(x + half, -0.12, z), m.point(x - half, -0.12, z)))
                continue
            a, b = ZIGZAG[i - 1], ZIGZAG[min(i + 1, 4)]
            d1 = S.Vector((x - a[0], y - a[1])).normalized()
            d2 = S.Vector((b[0] - x, b[1] - y)).normalized() if i < 4 else d1
            way = (d1 + d2).normalized()
            side = S.Vector((way.y, -way.x))                    # right of the way up
            sharp = half / max(side.dot(S.Vector((d1.y, -d1.x))), 0.3)      # length of the mitre on the inner side of a bend
            turn = d1.x * d2.y - d1.y * d2.x                    # above 0: the line bends to the left, so its outer side is on the right
            right, left = (half * 1.06, sharp) if turn > 1e-6 else (sharp, half * 1.06) if turn < -1e-6 else (half, half)
            pairs.append((m.point(x + side.x * right, y + side.y * right + 0.02, z), m.point(x - side.x * left, y - side.y * left + 0.02, z)))
        for (a, b), (c, d) in zip(pairs, pairs[1:]):
            m.quad(a, c, d, b, colour, glow)
        if ends:                                                # a round top
            on, side = d1 * 0.62 * half, side * 0.58 * half
            x, y = ZIGZAG[-1]
            m.quad(pairs[-1][0], m.point(x + on.x + side.x, y + on.y + side.y + 0.02, z), m.point(x + on.x - side.x, y + on.y - side.y + 0.02, z), pairs[-1][1], colour, glow)
    return [m.object("warn-tab")]


# ---------------------------------------------------------------- previews

SHOTS = {                                                       # name: (scene, concept picture, part of it, enlargement)
    "gate-2": ("plaza", "09-choice", (1200, 80, 780, 500), 1.6), "medal": ("plaza", "09-choice", (500, 430, 380, 230), 3.0),
    "road-rail": ("plaza", "09-choice", (0, 440, 1000, 380), 1.2), "plaza": ("plaza", "09-choice", (0, 0, 2400, 1080), 1.0),
    "bank": ("plaza", "10-bank", (0, 0, 2400, 1080), 1.0),
    "fence": ("yard", "06-yard", (460, 350, 460, 230), 2.4), "yard": ("yard", "06-yard", (0, 0, 2400, 1080), 1.0), "warn-tab": ("yard", "06-yard", (1100, 740, 360, 260), 3.0),
    "islands": ("way", "05-way", (700, 300, 800, 420), 1.5), "way": ("way", "05-way", (0, 0, 2400, 1080), 1.0),
}


def plaza_scene(out):
    mats = H.scene(out, "plaza", (2.0, 0.0))
    go, bank = PLAZA["go"], PLAZA["bank"]
    H.put(out, mats, "gate", (-go["u"], go["lineM"], 0))
    H.put(out, mats, "sign-gate-2", (-go["u"], go["lineM"], 0))
    H.put(out, mats, "medal", (-bank["u"], bank["m"], 2.2), 14, 1.6)
    H.put(out, mats, "mark-bank-column", (-bank["u"], bank["m"], 0))
    rails(out, mats, 9.5, -3.0, 9)
    H.put(out, mats, "plaza-body", (0, PLAZA["length"] / 2, 0))
    return mats


def rails(out, mats, x, start, count):
    """Both sides of a straight deck, as Sides() of WorldScenery.cs lays them. The front of a piece looks to the road."""
    for side, yaw in ((-1, 90), (1, -90)):
        for i in range(count):
            H.put(out, mats, f"road-rail-{'ab'[i % 2]}", (side * x, start + RAIL_LONG * (i + 0.5), 0), yaw)
        # the end without a post: with yaw 90 the file's +X points up the road, with -90 down the road
        H.put(out, mats, "road-rail-end", (side * x, start + (RAIL_LONG * count if side < 0 else 0), 0), yaw)


def fence(out, mats, m, mouth, half, shut=False):
    """A fence of the yard across the road, as Fence() of WorldScenery.cs lays it: panels with their posts outwards, a goal post on each side of the
    mouth. mouth: from u to u (u: plus to the left)."""
    a, b = -mouth[1], -mouth[0]
    for side, long in ((-1, a + half), (1, half - b)):
        for i in range(round(long / PANEL)):
            H.put(out, mats, "fence-panel", (side * (half - PANEL * (i + 0.5)), m, 0), 0 if side < 0 else 180)
    for x in (a, b):
        H.put(out, mats, "goal-post", (x, m, 0))
    if shut:
        H.put(out, mats, "closed-gate", ((a + b) / 2, m, 0))


def yard_scene(out):
    mats = H.scene(out, "zone2", (0.0, 0.0))
    box = ZONE2["boxes"][0]
    fence(out, mats, box["fence"], box["mouth"], ZONE2["width"] / 2)
    rails(out, mats, ZONE2["width"] / 2 + 1.0, -13.0, 14)
    for k in range(8):
        a = TAU * k / 8
        x, y = -1.0 + 3.04 * math.sin(a), 7.8 + 3.04 * math.cos(a)
        H.put(out, mats, "warn-tab", (x, y, -0.07), math.degrees(math.atan2(0.7 - x, y + 3.4)))
    return mats


def way_scene(out):
    mats = H.scene(out, "zone1", (20.0, 0.0), keep=lambda m, u: m > 18)
    for island in ZONE1["islands"][:3]:
        H.put(out, mats, f"island-{island['id']}", (-island["u"], sum(island["m"]) / 2, 0))
    for ob in list(S.bpy.data.objects):                         # the powder lies 5 m below the islands
        if ob.name.startswith("plane"):
            ob.location.z -= 5.0
    return mats


def previews(out, wanted):
    now = None
    for name, (stage, picture, crop, zoom) in SHOTS.items():
        if wanted and name not in wanted:
            continue
        if stage != now:
            {"plaza": plaza_scene, "yard": yard_scene, "way": way_scene}[stage](out)
            now = stage
        if stage == "way":                                      # the picture shows the end of island 1 with its own numbers: 21.5 m further along our road
            eye, aim, fov = H.CAMERAS[picture]
            H.view(None, (eye[0], eye[1] + 21.5, eye[2]), (aim[0], aim[1] + 21.5, aim[2]), fov)
        else:
            H.view(picture)
        H.beside(out, name, picture, crop, zoom)
    own = {"closed-fence": closed_view, "island-side": island_view, "warn-tab-close": tab_view, "medal-close": medal_view, "gate-front": gate_view}
    for name, draw in own.items():
        if not wanted or name in wanted:
            draw(out, name)


def alone(out, name, w=1600, h=900):
    S.render(out / "previews" / f"{name}.png", w, h, 32)
    print(f"picture {name}: {w} x {h}")


def closed_view(out, name):
    """The end of the first milestone: camera of the game, runner at m 46."""
    import sr_preview_floor as F
    mats = H.scene(out, "zone2", (46.0, 0.0), keep=lambda m, u: m < ZONE2["closedAt"] + 1)
    b = ZONE2["boxes"][1]
    fence(out, mats, b["fence"], b["mouth"], ZONE2["width"] / 2)
    fence(out, mats, ZONE2["closedAt"], (-5, 5), ZONE2["width"] / 2, shut=True)
    rails(out, mats, ZONE2["width"] / 2 + 1.0, 30.0, 9)
    F.chase(46.0, 0.0)
    alone(out, name)


def island_view(out, name):
    """Islands from the side, without the straight walls that DeckMeshBuilder draws today."""
    way_scene(out)
    H.view(None, (-15.0, 24.0, -0.4), (0.0, 40.0, -1.6), 45)
    alone(out, name)


def tab_view(out, name):
    mats = H.scene(out, "zone2", (4.0, 0.0))
    for x, yaw in ((-1.1, 0), (0.0, 0), (1.1, 0)):
        H.put(out, mats, "warn-tab", (x, 7.0, -0.07), yaw)
    H.view(None, (0.3, 3.9, 1.5), (0.0, 7.0, 0.35), 32)
    alone(out, name, 1200, 700)


def medal_view(out, name):
    mats = H.scene(out, "plaza", (2.0, 0.0))
    H.put(out, mats, "medal", (-1.0, 6.0, 1.2), 14)
    H.put(out, mats, "medal", (1.0, 6.0, 1.2), 194)
    H.view(None, (0.0, 2.6, 1.7), (0.0, 6.0, 1.15), 34)
    alone(out, name, 1200, 700)


def gate_view(out, name):
    mats = H.scene(out, "hall", (16.0, 0.0))
    H.put(out, mats, "gate", (*HALL["gate"]["at"], 0))
    H.put(out, mats, "sign-gate-1", (*HALL["gate"]["at"], 0))
    H.view(None, (-3.2, 16.0, 2.2), (0.4, 31.0, 3.5), 40)
    alone(out, name)


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles. A whole fence is 4 panels and 2 goal posts: 600. The closed gate has no number in the plan
    "gate": (gate, 500), "sign-gate-1": (lambda: sign_gate("1"), 40), "sign-gate-2": (lambda: sign_gate("2"), 40), "sign-gate-3": (lambda: sign_gate("3"), 40),
    "sign-gate-clear": (sign_clear, 8), "mark-bank-column": (bank_column, 48), "medal": (medal, 220),
    **{f"island-{q['id']}": (lambda q=q: underside(f"island-{q['id']}", q["width"], q["m"][1] - q["m"][0]), 120) for q in ZONE1["islands"]},
    "plaza-body": (lambda: underside("plaza-body", PLAZA["width"], PLAZA["length"], 5.4), 120),
    "road-rail-a": (lambda: road_rail("a"), 120), "road-rail-b": (lambda: road_rail("b"), 120), "road-rail-end": (road_rail_end, 40),
    "fence-panel": (fence_panel, 124), "goal-post": (goal_post, 52), "closed-gate": (closed_gate, 300), "warn-tab": (warn_tab, 28),
}
NOTES = {
    "gate": f"header {HEADER}: lower edge {HEADER - EDGE_BELOW:.2f} m, upper edge {HEADER - EDGE_BELOW + 1.6:.2f} m; one body for Gate 1, the Go gate and the cleared arch",
    **{f"sign-gate-{n}": "number and name, material SR_Sign" for n in SIGNS}, "sign-gate-clear": "chevrons for the cleared arch, material SR_Sign",
    "mark-bank-column": "see-through, material SR_MarkFlat", "medal": "one wing on the right, as ART_DIRECTION.md says; the pictures show two",
    "closed-gate": "blank board for the text fence.closed: middle ({}, {}, {}) in the space of the file, {} x {} m".format(*TEXT), "warn-tab": "one-sided",
}
SOURCES = [C.DESIGN_BLENDER / n for n in ("s_way.py", "s_yard.py", "world.py", "kit.py", "glyphs.py")] + [C.AREAS / f"{n}.json" for n in ("hall", "zone1", "plaza", "zone2")] + [C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest = C.options()
    if rest[:1] == ["preview"]:
        previews(out, rest[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    whole = 4 * counts["fence-panel"] + 2 * counts["goal-post"]
    print(f"a fence: {whole} triangles; header value {HEADER}, lower edge built at {HEADER - EDGE_BELOW:.2f} m")
    if whole > 600:
        bad.append(f"a fence has {whole} triangles, allowed 600")
    if not bad and put_in:
        # KeyFloor draws the walls of islands and plaza itself and would hide these bodies: they stay in the staging folder.
        shipped = [n for n in PIECES if not n.startswith("island-") and n != "plaza-body"]
        H.take_over(out, __file__, shipped, counts, SOURCES, NOTES)
    C.finish(bad, "sr_course_props")


if __name__ == "__main__":
    main()
