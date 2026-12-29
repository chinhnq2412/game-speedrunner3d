"""Script 9f of UNITY_PLAN.md section 7: the props of Swing Yard (zone 8).

    blender -b --factory-startup -t 3 --python sr_swing_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Portal with its lamps, bolster on its two arms, case of a floor lamp, signs of Gates 8 and 9. Shapes and colours are those of picture 32 (zones-4-9/source:
s_swing.py and later.py), typed again for few triangles. Low walls, bars of the open edges and masts are those of Gust Alley (sr_alley_props.py). SwingPlan.cs
holds the places, SwingClock.cs the swing. Space, materials by file name and all helpers: see sr_hall_props.py.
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
ZONE8 = C.read_json(C.AREAS / "zone8.json")
SWING = ZONE8["swing"]
ARM, PIVOT, LONG = SWING["arm"], SWING["pivot"], SWING["length"]
LEG_X, LEG_Y, LEG_R, LEAN = 9.4, 0.6, 0.42, 7.0                 # middle of a leg, its radius, degrees that it leans outwards; SwingRoom.cs has the same
CAP = 0.05                                                      # an end cap stands out by this much: with twice as much it would graze a leg at the turn
BEAM = PIVOT + 0.35                                             # middle of the beam
ROPE = 1.5                                                      # from the middle of a bolster to its arms and rings
LAMP_R, LAMP_HIGH = 0.52, 0.10                                  # case of a floor lamp; SwingPlan.LampHigh lies 1 cm above it
ARM_TO, ARM_HALF, ARM_TOP, ARM_LOW = 0.66, 0.15, -0.045, -0.20  # its arm: SwingPlan.LampOut less 4 cm, so it ends over the bar on the edge of the deck (sr_alley_props.edge)


# ---------------------------------------------------------------- portal

def side_x(y):
    """Middle of a leg at a height."""
    return LEG_X + (y - LEG_Y) * math.tan(R(LEAN))


def field(m, w, h, z, colour, glow=0.0):
    """Flat field that looks to +z."""
    m.quad(*[m.point(x * w / 2, y * h / 2, z) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))], colour, glow)


def floodlight(m, w, h, deep, at, turn):
    """Dark case with a white face that shines."""
    H.board(m, w, h, deep, at, "ink", cut=0.18 * min(w, h), turn=turn)
    with m.push(at, turn), m.faceted():
        field(m, w - 0.22, h - 0.22, deep / 2 + 0.015, "white", 1.0)


def portal():
    """Two leaning legs beside the deck, a dark beam with an amber box for the axle, four floodlights, snow on the beam. The front looks to +Z."""
    m = H.Prop()
    for sx in (1, -1):
        with m.push((sx * LEG_X, LEG_Y, 0), (0, 0, -sx * LEAN)):
            rings = m.lathe([(LEG_R, -17.0), (LEG_R, 13.0), (0.30, 13.38), (0.0, 13.52)], 8, "violet")
            m.brush(rings[0], "indigo")
            with m.push((-sx * 0.30, 5.4, 0.30), (0, -sx * 45, 0)), m.faceted():
                a, h, z = 0.08, 4.5, 0.09
                field(m, 2 * a, 2 * h, z, "aqua", 1.0)
                for s in (1, -1):
                    q = [m.point(s * a, y, d) for y, d in ((-h, z), (-h, 0), (h, 0), (h, z))]
                    m.quad(*(q if s > 0 else q[::-1]), "aqua", 1.0)
        floodlight(m, 1.5, 0.7, 0.8, (sx * 4.6, BEAM - 0.62, 0.42), (30, 0, 0))
        lamp = side_x(6.6) - 1.25
        floodlight(m, 0.62, 1.3, 0.7, (sx * lamp, 6.6, 0), (0, -sx * 90, sx * 20))
        m.tube([(sx * (lamp + 0.2), 6.6, 0), (sx * (lamp + 1.0), 6.6, 0)], 0.13, "ink", 4, caps=False)
    end = side_x(BEAM)
    m.tube([(x, BEAM, 0) for x in (-end - 0.25, 0.15 - end, end - 0.15, end + 0.25)], [0.30, 0.58, 0.58, 0.30], "ink", 8)
    H.cap_slab(m, 2 * end - 0.5, 0.90, 0.32, (0, BEAM + 0.48, 0), 32, nx=6, nz=1, drip=0.5)
    box = m.lathe([(0.42, -0.86), (0.60, -0.74), (0.60, 0.74), (0.42, 0.86)], 8, "jacket", (0, PIVOT, 0), (90, 0, 0))
    with m.push((0, PIVOT, 0), (90, 0, 0)):
        m.fan(box[-1], "jacket", own=False)
        m.fan(box[0], "jacket", flip=True, own=False)
    return [m.object("swing-portal")]


def far_portal():
    """The same from 40 m on: outline, lines of light, white faces."""
    m = H.Prop()
    end = side_x(BEAM)
    for sx in (1, -1):
        with m.push((sx * LEG_X, LEG_Y, 0), (0, 0, -sx * LEAN)):
            rings = m.lathe([(LEG_R, -17.0), (LEG_R, 13.4)], 3, "violet")
            m.brush(rings[0], "indigo")
            with m.push((-sx * 0.30, 5.4, 0.42), (0, -sx * 30, 0)), m.faceted():
                field(m, 0.2, 9.0, 0.0, "aqua", 1.0)
        with m.faceted():
            with m.push((sx * 4.6, BEAM - 0.62, 0.86), (30, 0, 0)):
                field(m, 1.3, 0.5, 0.0, "white", 1.0)
            with m.push((sx * (side_x(6.6) - 1.62), 6.45, 0), (0, -sx * 90, sx * 20)):
                field(m, 0.42, 1.1, 0.0, "white", 1.0)
    m.tube([(-end, BEAM, 0), (end, BEAM, 0)], 0.56, "ink", 4, caps=False)
    with m.faceted():
        for z0, y0, z1, y1 in ((0.46, 0.38, 0.30, 0.78), (0.30, 0.78, -0.40, 0.78)):
            m.quad(*[m.point(x, BEAM + y, z) for x, y, z in ((-end, y0, z0), (end, y0, z0), (end, y1, z1), (-end, y1, z1))], "snow")
        with m.push((0, PIVOT, 0.86)):
            field(m, 1.0, 1.0, 0.0, "jacket")
    return [m.object("swing-portal-far")]


# ---------------------------------------------------------------- bolster

def bolster():
    """The pad with rings and caps on two white arms, and 6 m of the shaft from which it hangs. The axle lies along Z through the pivot."""
    m, half = H.Prop(), LONG / 2
    turn = (90, 0, 0)                                           # Y of a lathe becomes the way of the road
    m.lathe([(0.15, -3.0), (0.15, 3.0)], 6, "steel", rot=turn)
    hub = m.lathe([(0.42, -1.9), (0.42, 1.9)], 8, "jacket", rot=turn)
    with m.push(rot=turn):
        m.fan(hub[0], "jacket", flip=True); m.fan(hub[-1], "jacket")
    for s in (1, -1):
        m.tube([(0, -0.25, s * ROPE), (0, 0.85 - ARM, s * ROPE)], 0.13, "white", 5, caps=False, glow=0.15)
    with m.push((0, -ARM, 0), turn):
        b, r = half - 0.16, SWING["thick"] / 2
        m.lathe([(0.44, -b), (r - 0.03, 0.26 - b), (r, 0.6 - b), (r, b - 0.6), (r - 0.03, b - 0.26), (0.44, b)], 10, "coral", glow=0.30)
        for s in (1, -1):
            m.lathe([(r - 0.02, s * ROPE - 0.13), (r + 0.13, s * ROPE), (r - 0.02, s * ROPE + 0.13)], 10, "white", glow=0.25)
            cap = m.lathe([(0.50, s * b - (0.02 if s > 0 else CAP)), (0.50, s * b + (CAP if s > 0 else 0.02))], 8, "jacket", glow=0.35)
            with m.faceted():
                m.fan(cap[-1] if s > 0 else cap[0], "jacket", flip=s < 0, glow=0.35)
    return [m.object("swing-bolster")]


# ---------------------------------------------------------------- floor lamp

def floor_lamp():
    """Low dark disc. SR/Lamp draws its face. In zone 8 it lies in the keys of a rest, and its arm lies hidden in the key. Beside the deck of beat 4 in zone 9, where
    the keys fall, the arm holds it: from its middle along +X (-X in Unity) to the bar on the edge of the deck."""
    m = H.Prop()
    rings = m.lathe([(LAMP_R + 0.03, -0.03), (LAMP_R, 0.06), (LAMP_R - 0.06, LAMP_HIGH)], 12, "ink", start=0.5)
    m.fan(rings[-1], "ink")
    with m.faceted():
        a, b = ([m.point(x, y, z) for z, y in ((ARM_HALF, ARM_LOW), (ARM_HALF, ARM_TOP), (-ARM_HALF, ARM_TOP), (-ARM_HALF, ARM_LOW))] for x in (0.0, ARM_TO))
        for k in range(4):
            m.quad(a[k], b[k], b[(k + 1) % 4], a[(k + 1) % 4], "white")
        m.quad(*b[::-1], "white")
    return [m.object("floor-lamp")]


def far_floor_lamp():
    m = H.Prop()
    with m.faceted():
        m.fan([m.point(LAMP_R * math.sin(TAU * i / 8), LAMP_HIGH, LAMP_R * math.cos(TAU * i / 8)) for i in range(8)], "ink", own=False)
        m.quad(*[m.point(x, ARM_TOP, z) for x, z in ((0.0, ARM_HALF), (ARM_TO, ARM_HALF), (ARM_TO, -ARM_HALF), (0.0, -ARM_HALF))], "white")
    return [m.object("floor-lamp-far")]


# ---------------------------------------------------------------- previews: the game's places on the game's keys, the camera of picture 32

def phase(time, group):
    """What SwingClock.PhaseOf says: degrees to the left (+u), place across the road, height of the middle of the pad."""
    reach = ARM * math.sin(R(SWING["degrees"]))
    blocked = round(SWING["period"] / math.pi * math.asin(SWING["half"] / reach), 3)
    u = -reach * math.sin(TAU * (time - SWING["first"] - SWING["lag"] * group + blocked / 2) / SWING["period"])
    return math.degrees(math.asin(u / ARM)), u, PIVOT - math.sqrt(ARM ** 2 - u ** 2)


def lay(m, name, mats, kind=""):
    """Something of this script straight into the preview, without a file."""
    ob = m.object(name)
    ob.matrix_world = H.Matrix.Rotation(R(90), 4, "X") @ ob.matrix_world
    ob.data.materials.clear()
    ob.data.materials.append(mats[kind])
    ob.visible_shadow = False
    return ob


def shadow(m, along, across, half_along, half_across, strength):
    """Soft dark patch on the keys as SR/Shade draws it, here in rings. The way of the road is -Z of this space."""
    n, rings = 20, []
    for share in (1.0, 0.8, 0.6, 0.4, 0.2):
        ring = []
        for i in range(n):
            s, c = math.sin(TAU * i / n), math.cos(TAU * i / n)
            power = lambda v: math.copysign(abs(v) ** 0.6, v)
            ring.append(m.point(min(3.0, max(-3.0, across + share * half_across * power(s))), 0.03, -along + share * half_along * power(c)))
        m.brush(ring, "ink", strength * (1 - share ** 2) ** 1.2)
        rings.append(ring)
    m.loops(rings, "ink")
    m.fan(rings[-1], "ink", own=False)


def swing_scene(out, runner, time, u=-0.4):
    """What SwingPlan.cs puts on the road, 20 m behind to 150 m before the runner."""
    mats = H.scene(out, "zone8", (runner, u))
    for ob in [o for o in S.bpy.data.objects if o.name.startswith("plane") or o.name.startswith("keys")]:
        S.bpy.data.objects.remove(ob)
    import sr_preview_floor as F
    keys = C.read_json(C.DATA_KEYS / "keys-zone8.json")
    marked = [m for g in SWING["groups"] for m in (g["from"] + 1, g["to"] - 1)]
    hot = {i for i in range(keys["count"]) if any(abs(keys["m"][i] - m) < 0.5 for m in marked)}
    foot = min(range(keys["count"]), key=lambda i: math.hypot(keys["m"][i] - runner, keys["u"][i] - u))
    F.floor(H.floor_input(out), "zone8", (runner, u), press=(foot,), threat=hot, far=170)
    near = lambda m: runner - 20 < m < runner + 150
    far = lambda m: "-far" if m - runner > 60 else ""
    shades, faces = H.Prop(), H.Prop()
    for g, group in enumerate(SWING["groups"]):
        angle, across, height = phase(time, g)
        for m in (0, 12, 24):
            if near(group["from"] + m):
                H.put(out, mats, "swing-portal" + far(group["from"] + m), (0, group["from"] + m, 0))
        for m in group["bolsters"]:
            if near(m):
                place = H.put(out, mats, "swing-bolster", (0, 0, 0))
                ob = max((o for o in S.bpy.data.objects if o.name.startswith("swing-bolster")), key=lambda o: o.name)
                # Plus is to the left, which is -x here: from below the axle a turn round +y carries the pad there.
                ob.matrix_world = H.Matrix.Translation((0, m, PIVOT)) @ H.Matrix.Rotation(R(angle), 4, "Y") @ place.inverted() @ ob.matrix_world
                if abs(across) < 4:
                    wide = 1.0 + 0.10 * (height - 1.2)
                    shadow(shades, m, -across, LONG / 2 + 0.5, 1.15 * wide, 0.62 / wide)
        for m in range(round(group["from"]) + 1, round(group["to"]), 2):
            for side in (1, -1):
                if near(m):
                    H.put(out, mats, "alley-edge" + far(m), (-side * 3, m, 0), 90 * side)
    group = 0
    for part in ZONE8["parts"]:
        (a, b), half = part["m"], part["width"] / 2
        for m in ((a + 8, a + 16) if part["open"] else ((a + b) / 2,)):
            if near(m):
                H.put(out, mats, "alley-pylon" + far(m), (0, m, 0))
        if part["open"]:
            continue
        for i in range(round((b - a) / 2)):
            for side in (1, -1):
                if near(a + 2 * i + 1):
                    H.put(out, mats, "alley-wall-a-far" if far(a + 2 * i + 1) else f"alley-wall-{'ab'[i % 2]}", (-side * half, a + 2 * i + 1, 0), 90 * side)
        for side in (1, -1):
            if half > 3 and near(a):
                H.put(out, mats, "alley-wall-a", (side * 4, a, 0), 180)
                H.put(out, mats, "alley-wall-b", (side * 4, b, 0), 0)
            if group < len(SWING["groups"]) and near(b):
                at = (side * (half - 0.53), b - 0.53)
                H.put(out, mats, "floor-lamp", (*at, 0))
                faces.fan([faces.point(at[0] + 0.4 * math.sin(TAU * i / 20), LAMP_HIGH + 0.01, -at[1] + 0.4 * math.cos(TAU * i / 20)) for i in range(20)], "aqua", glow=1.0, own=False)
        group += 1
    lay(shades, "mark-shades", mats, "mark")
    lay(faces, "faces", mats)
    if near(ZONE8["length"] + 22):
        for name in ("gate", "sign-gate-9"):
            H.put(out, mats, name, (0, ZONE8["length"] + 22, 0))
    return mats


def surroundings(out, mats, eye):
    """The scenery round the yard, with the sky and the fog of the game, from a camera at m. The files of its models have to lie in the staging folder."""
    import sr_backdrop_layout as L
    import sr_preview_town as T
    start = ZONE8["originZ"]
    road, light = L.COURSE.road(start), L.COURSE.lights["zone8"]
    for r in C.read_json(C.DATA_ART / "backdrop.json")["objects"]:
        if r["area"] not in ("zone8", "plaza8", "far"):
            continue
        along, up = (eye, L.FAR_RISES * road - road) if r["follow"] else (-start, -road)
        H.put(out, mats, r["model"], (r["x"], r["z"] + along, r["y"] + up), 180 - r["turn"], r["scale"])
    T.sky(light, ZONE8["light"]["sky"])
    T.fog(light)


SINGLE = {                                                      # single pieces on an empty stage
    "portal": ((("swing-portal", (0, 0, 0), 0),), ((-5.0, -26.0, 5.5), (0, 0, 6.6), 46)),
    "portal-close": ((("swing-portal", (0, 0, 0), 0),), ((-2.5, -9.0, 9.5), (4.4, 0, 11.0), 50)),
    "bolster": ((("swing-bolster", (0, 0, 0), 0),), ((-7.0, -9.5, -8.5), (0, 0, -9.6), 46)),
    "lamp": ((("floor-lamp", (-0.8, 0, 0), 0), ("floor-lamp-far", (0.8, 0, 0), 0)), ((-0.6, -3.4, 2.2), (0, 0, 0), 40)),
    "far": ((("swing-portal-far", (0, 0, 0), 0),), ((-5.0, -26.0, 5.5), (0, 0, 6.6), 46)),
    "signs": ((("gate", (0, 0, 0), 0), ("sign-gate-8", (0, 0, 0), 0), ("gate", (0, 0, 3.0), 0), ("sign-gate-9", (0, 0, 3.0), 0)), ((0.0, -14.0, 7.6), (0, 0, 7.4), 32)),
}
AS_32 = 0.5 + 0.1 + 0.043                                       # seconds: group 2 has just left the road to the right, 23 degrees out


def previews(out, wanted):
    for name, (things, eye) in SINGLE.items():
        if wanted and name not in wanted:
            continue
        S.gk.reset_scene()
        mats = H.materials(out)
        S.stage("zone8", 60.0, 30.0, ground=False)
        for piece, at, yaw in things:
            H.put(out, mats, piece, at, yaw)
        H.view(None, *eye)
        P.alone(out, name, 1200, 800)
    if not wanted or "yard" in wanted:                          # picture 32: its y + 32 is m, its x the other way round is u
        swing_scene(out, 42.4, AS_32)
        H.view(None, (-1.7, 33.0, 5.2), (1.2, 49.5, 2.6), 54)
        P.alone(out, "yard", 1600, 720)
    if "town" in wanted:                                        # the same with everything round it
        surroundings(out, swing_scene(out, 42.4, AS_32), 33.0)
        H.view(None, (-1.7, 33.0, 5.2), (1.2, 49.5, 2.6), 54).data.clip_end = 201
        P.alone(out, "town", 1600, 720)
    if not wanted or "chase" in wanted:                         # the camera of the game as the bolsters cross before the runner
        swing_scene(out, 45.0, AS_32 + 1.86)
        H.view(None, (0.4, 38.0, 3.7), (0.4, 52.0, 0.6), 54)
        P.alone(out, "chase", 1600, 720)


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles, as in PropList.cs
    "sign-gate-9": (lambda: P.sign_gate("9"), 40), "swing-portal": (portal, 400), "swing-portal-far": (far_portal, 40),
    "swing-bolster": (bolster, 300), "floor-lamp": (floor_lamp, 70), "floor-lamp-far": (far_floor_lamp, 8),
}
NOTES = {
    "sign-gate-9": "number and name, material SR_Sign",
    "swing-portal": f"front to +Z; axle at {PIVOT} m; the legs end 16 m below the road", "swing-portal-far": "plain copy for far away",
    "swing-bolster": f"axle along Z through the pivot, middle of the pad {ARM} m below it; turned by SwingView", "floor-lamp": "arm along -X in Unity; the lit face is drawn by SR/Lamp",
    "floor-lamp-far": "plain copy for far away",
}
SOURCES = [C.DESIGN_LATER / "source" / n for n in ("s_swing.py", "later.py")] + [C.DESIGN_BLENDER / n for n in ("world.py", "kit.py", "glyphs.py")] \
    + [C.AREAS / f"{n}.json" for n in ("zone8", "hall", "plaza")] + [C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest = C.options()
    if rest[:1] == ["preview"]:
        previews(out, rest[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    if not bad and put_in:
        H.take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_swing_props")


if __name__ == "__main__":
    main()
