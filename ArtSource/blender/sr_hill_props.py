"""Script 9b of UNITY_PLAN.md section 7: the props of Tumble Hill (zone 3).

    blender -b --factory-startup -t 5 --python sr_hill_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Tyre, roofed shelter, launcher gantry (also the grabber), sign of Gate 4. Shapes and colours are those of the design scripts (s_hill.py: shelter;
world.py: tyre), typed again for few triangles; the area file and HillShelter.cs say the measures. Space, materials by file name and all helpers: see
sr_hall_props.py. The road falls towards the front (+Z) of a file by the angle of the ramp; everything that stands is upright in the world.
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
ZONE3 = C.read_json(C.AREAS / "zone3.json")
SLOPE = ZONE3["ramp"]["degrees"]
SN, CS = math.sin(R(SLOPE)), math.cos(R(SLOPE))
TYRE_R, TYRE_W = ZONE3["tyres"]["diameter"] / 2, ZONE3["tyres"]["width"]
LANE = ZONE3["lanes"]["width"]

# HillShelter.cs holds the same numbers: height of the roof above the ramp at its open and at its low end, and its thickness.
ROOF_FRONT, ROOF_BACK, ROOF_THICK = 3.2, 0.65, 0.3
# TyreClock.HangHeight: how high above the ramp a tyre hangs before it falls.
HANG = 4.6


def ramp(along, high):
    """Place on the ramp, `along` metres uphill of the pivot and `high` above the road, as (y, z) of a file."""
    return along * SN + high * CS, high * SN - along * CS


# ---------------------------------------------------------------- tyre

BARS = 14


def tyre():
    """Lies on its axle along X, pivot in its middle. The white bars reach the full radius, so the body is a little smaller."""
    m, r, half = H.Prop(), TYRE_R, TYRE_W / 2
    side = [(0.84, half - 0.48, "jacket"), (1.04, half - 0.18, "coral"), (1.38, half, "coral"), (1.66, half - 0.14, "coral"), (r - 0.07, half - 0.70, "coral")]
    profile = [(q, -x) for q, x, _ in side] + [(q, x) for q, x, _ in side[::-1]] + [(side[0][0], -side[0][1])]
    colours = [c for _, _, c in side] + [c for _, _, c in side[-2::-1]] + ["orange"]
    m.lathe(profile, BARS, colours, rot=(0, 0, 90), start=0.5)
    for i in range(BARS):                                       # one bar on every corner of the body
        with m.push(rot=(360 * i / BARS, 0, 0)):
            low = [m.point(x, r - 0.30, z) for x, z in H.rim(0.86 * TYRE_W, 0.52, 2, 2, 0.15)]
            top = [m.point(x, r, z) for x, z in H.rim(0.86 * TYRE_W - 0.14, 0.38, 2, 2, 0.12)]
            m.loops([low, top], "white")
            m.fan(top, "white", own=False)
    return [m.object("tumble-tyre")]


# ---------------------------------------------------------------- shelter

def prism(m, x0, x1, outline, colours, ends=(None, None)):
    """Bar along X with the outline [(uphill, high)] on the ramp, counter-clockwise seen from +X. A colour of None leaves a side open."""
    with m.faceted():
        spot = lambda x, q: m.point(x, *ramp(*q))
        for p, q, colour in zip(outline, outline[1:] + outline[:1], colours):
            if colour:
                m.quad(spot(x1, p), spot(x0, p), spot(x0, q), spot(x1, q), colour)
        for x, colour, back in ((x0, ends[0], True), (x1, ends[1], False)):
            if colour:
                m.fan([spot(x, q) for q in outline], colour, flip=back, own=False)


def shelter():
    """Wedge over one lane. Pivot on the ramp at the open end; the roof hangs out over it, because its end stands square to the ramp."""
    m = H.Prop()
    long = ZONE3["shelters"][0]["length"]
    under = lambda a: ROOF_FRONT - ROOF_THICK - (ROOF_FRONT - ROOF_BACK) * a / long
    prism(m, -2.74, 2.74, [(0, under(0)), (long, under(long)), (long, ROOF_BACK), (0, ROOF_FRONT)], ["violet", None, "violet", None], ("violet", "violet"))
    prism(m, -2.74, 2.74, [(long, -0.1), (long + 0.4, -0.1), (long, ROOF_BACK)], [None, "ink", None], ("ink", "ink"))
    y, z = ramp(0, ROOF_FRONT - 0.16)
    m.box((5.74, 0.50, 0.40), (0, y, z), "cream", bevel=0.12)
    glow(m, 0, y, z + 0.202, 2.35, 0.07)
    # the walls stand straight up at the pivot and end inside the roof; the seam of the lane is in their middle
    head = 2.80
    wall = [(0, -0.3), (long, -0.3), (long, under(long) + 0.1), (head * SN, head * CS)]
    for sx in (1, -1):
        x = sx * LANE / 2
        prism(m, x - 0.17, x + 0.17, wall, [None] * 4, ("cream", "cream"))
        H.posts(m, 0.46, 0.46, -0.25, head, (x, 0, 0), "violet", 0.12)
        glow(m, x, 1.50, 0.232, 0.06, 0.95)
        m.box((0.74, 0.36, 0.74), (x, 0.0, 0), "ink", bevel=0.13, bottom=False)
    lamp = [m.point(x, *ramp(a, under(a) - 0.02)) for x, a in ((-0.9, 1.5), (0.9, 1.5), (0.9, 0.7), (-0.9, 0.7))]
    m.quad(*lamp, "ice", 1.0)
    (y0, z0), (y1, z1) = ramp(0.1, ROOF_FRONT), ramp(long - 0.1, ROOF_BACK)
    lean = math.degrees(math.atan2(y0 - y1, z0 - z1))
    H.cap_slab(m, 5.5, math.hypot(y0 - y1, z0 - z1) + 0.3, 0.20, (0, (y0 + y1) / 2 - 0.02, (z0 + z1) / 2), 6, nx=4, nz=3, turn=(-lean, 0, 0), drip=0.5)
    return [m.object("hill-shelter")]


def glow(m, x, y, z, half, high):
    """Strip of aqua light that looks to the front."""
    with m.faceted():
        m.quad(*[m.point(x + a * half, y + b * high, z) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "aqua", 1.0)


# ---------------------------------------------------------------- launcher gantry

def launcher():
    """Beam over the whole road that holds one tyre over each lane by its axle. Pivot on the road in the middle of the line where the tyres land."""
    m = H.Prop()
    y, z = ramp(0, HANG + TYRE_R)                               # the axles
    road = LANE * ZONE3["lanes"]["count"] / 2
    beam, leg = y + TYRE_R + 1.05, road + 1.55
    H.board(m, 2 * leg + 1.9, 1.30, 1.50, (0, beam, z), "violet", cut=0.30, bevel=0.10, back=True)
    H.board(m, 2 * leg - 1.6, 0.42, 0.10, (0, beam, z + 0.77), "cream")
    for sx in (1, -1):
        H.posts(m, 1.0, 1.0, -2.6, beam, (sx * leg, 0, z), "violet", 0.22, foot="indigo")
        P.knob(m, 0.62, (sx * leg, beam + 1.0, z))
    for i in range(ZONE3["lanes"]["count"] + 1):                # the arms stand over the seams, where no tyre is
        x = i * LANE - road
        m.box((0.30, beam - y + 0.35, 0.70), (x, (beam + y - 0.35) / 2 - 0.2, z), "cream")
        for sx in (1, -1):
            if abs(x + sx * LANE / 2) < road:
                m.lathe([(0.52, 0.0), (0.34, 0.24), (0.0, 0.26)], 6, "indigo", (x + sx * 0.15, y, z), (0, 0, -90 * sx))
    H.cap_slab(m, 2 * leg + 0.9, 1.30, 0.30, (0, beam + 0.62, z), 52, nx=8, nz=2, drip=0.35)
    return [m.object("tyre-launcher")]


# ---------------------------------------------------------------- previews: a plain ramp, for our eyes only

def hill_scene(out):
    S.gk.reset_scene()
    m = H.Prop()
    road, low, high = LANE * 2.5, -20.0, 60.0
    prism(m, -road, road, [(high, -1.0), (high, 0.0), (low, 0.0), (low, -1.0)], [None, "#9A4FCB", None, None])
    for i in range(1, 5):
        x = i * LANE - road
        prism(m, x - 0.2, x + 0.2, [(high, 0.0), (high, 0.02), (low, 0.02), (low, 0.0)], [None, "indigo", None, None])
    m.object("preview-road")
    S.export(out / "preview-road.fbx")
    S.gk.reset_scene()
    mats = H.materials(out)
    lamp = ZONE3["light"]
    S.stage("zone3", lamp["height"], lamp["turn"])
    H.put(out, mats, "preview-road")
    for along, lane, lift in ((13.0, -5.0, 0), (29.0, 0.0, 0), (42.0, 10.0, 0), (45.0, -10.0, HANG), (45.0, 0.0, HANG)):
        y, z = ramp(along, TYRE_R + lift)
        H.put(out, mats, "tumble-tyre", (lane, -z, y), tilt=17 * along)
    y, z = ramp(18.0, 0)
    H.put(out, mats, "hill-shelter", (5.0, -z, y))
    y, z = ramp(45.0, 0)
    H.put(out, mats, "tyre-launcher", (0, -z, y))
    y, z = ramp(58.0, 0)
    for name in ("gate", "sign-gate-4"):
        if (out / f"{name}.fbx").exists():
            H.put(out, mats, name, (2.0, -z, y))
    return mats


VIEWS = {                                                       # name: eye, aim (x right, y along, z up; the ramp starts at 0), field of view
    "hill": ((0.5, -3.0, 3.4), (0.0, 11.0, 4.6), 50), "tyre-close": ((-8.5, 5.5, 6.2), (-5.0, 12.2, 5.6), 40), "shelter-close": ((1.5, 9.5, 7.0), (5.0, 18.0, 7.1), 45),
    "shelter-back": ((10.5, 28.5, 14.5), (5.0, 19.0, 7.0), 45), "launcher-close": ((-6.0, 24.0, 12.0), (0.0, 43.0, 20.0), 50),
}


def previews(out, wanted):
    hill_scene(out)
    for name, (eye, aim, fov) in VIEWS.items():
        if not wanted or name in wanted:
            H.view(None, eye, aim, fov)
            P.alone(out, name)


# ---------------------------------------------------------------- main

PIECES = {"tumble-tyre": (tyre, 600), "hill-shelter": (shelter, 250), "tyre-launcher": (launcher, 500), "sign-gate-4": (lambda: P.sign_gate("4"), 40)}
NOTES = {
    "tumble-tyre": f"radius {TYRE_R}, width {TYRE_W}, axle along X, pivot in the middle; material SR_VertexLitFade in the game",
    "hill-shelter": f"stands on a ramp of {SLOPE} degrees, open end downhill (front); roof {ROOF_FRONT} and {ROOF_BACK} m above the ramp, as HillShelter.cs",
    "tyre-launcher": f"launcher and grabber; stands on a ramp of {SLOPE} degrees, axles {HANG + TYRE_R} m above it", "sign-gate-4": "number and name, material SR_Sign",
}
SOURCES = [C.DESIGN_BLENDER / n for n in ("s_hill.py", "world.py", "kit.py", "glyphs.py")] + [C.AREAS / f"{n}.json" for n in ("zone3", "hall", "plaza")] + [C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest = C.options()
    if rest[:1] == ["preview"]:
        previews(out, rest[1:])
        return
    bad, counts = H.build(out, __file__, PIECES, SOURCES, NOTES)
    if not bad and put_in:
        H.take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_hill_props")


if __name__ == "__main__":
    main()
