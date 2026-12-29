"""Script 8 of UNITY_PLAN.md section 7: the props of the Charge Hall, and the helpers that sr_course_props.py shares with it.

    blender -b --factory-startup -t 5 --python sr_hall_props.py -- --out <staging folder> [--install] [preview [name of a picture ...]]

Spin Ring, shoe stand, zone board, round rail, trail kiosk, dynamo, head-start gate. Shapes, measures and colours are those of the design scripts
(s_hub.py: wheel, stand, rail; world.py: zone_board, trail_kiosk, dynamo, head_start_gate), typed again for few triangles. Snow lies on every prop.

Space of the files: F space of sr_mesh.py, metres, front = +Z, pivot on the ground (key tops = 0). What Unity makes of it: x changes its sign.
Material by the start of the file name (one material name in every file, as before): sign-* letters from the key atlas, mark-* see-through colour, all
others vertex colours. A file may hold several objects: states of the same thing, or a part that moves.
"""
import json
import math
import random
import sys
from contextlib import contextmanager
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Matrix  # noqa: E402

sys.path.insert(0, str(C.DESIGN_BLENDER))
import glyphs as G  # noqa: E402

LIMIT_KB = 64
R = math.radians
TAU = 2 * math.pi


# ---------------------------------------------------------------- a prop: mesh with painted points and hard-edged parts

class Prop(S.Mesh):
    """sr_mesh.Mesh with two more ways to colour and shade: single points can be painted over the colour of their triangles (snow, fading light), and
    triangles made inside `with m.faceted()` keep hard edges."""

    def __init__(self):
        super().__init__()
        self.paint, self.hard, self.facets = {}, set(), False

    def tri(self, a, b, c, colour, glow=0.0):
        super().tri(a, b, c, colour, glow)
        if self.facets:
            self.hard.add(len(self.t) - 1)

    @contextmanager
    def faceted(self):
        before, self.facets = self.facets, True
        try:
            yield self
        finally:
            self.facets = before

    def brush(self, points, colour, alpha=1.0):
        """Give points a colour of their own. alpha as in SR/VertexLit, or the opacity in a mark-* file."""
        for q in points:
            self.paint[q] = (S.hexa(colour), alpha)

    def object(self, name, at=(0, 0, 0)):
        ob = super().object(name)
        me = ob.data
        if self.paint:
            col = me.color_attributes["Col"].data
            v = np.zeros(len(self.t) * 12)
            col.foreach_get("color_srgb", v)
            v = v.reshape(-1, 4)
            for i, t in enumerate(self.t):
                for k, q in enumerate(t):
                    if q in self.paint:
                        h, a = self.paint[q]
                        v[3 * i + k] = (*(c / 255 for c in C.rgb(h)), a)
            col.foreach_set("color_srgb", v.ravel())
        me.polygons.foreach_set("use_smooth", [i not in self.hard for i in range(len(self.t))])
        ob.location = at
        return ob


# ---------------------------------------------------------------- snow on props

def snow(low):
    """Colour of snow: 0 lit crest, 1 the shaded edge."""
    return C.mix(C.COLOURS["snow"], C.COLOURS["snowShade"], min(max(low, 0), 1))


def rim(w, d, nx, nz, cut):
    """Rounded rectangle in the x-z plane, counter-clockwise from above: nx points on each long side, nz on each short one."""
    a, b = w / 2, d / 2
    line = lambda n, s: [s - 2 * s * i / (n - 1) for i in range(n)] if n > 1 else [0.0]
    return ([(a, z) for z in line(nz, b - cut)] + [(x, -b) for x in line(nx, a - cut)] + [(-a, -z) for z in line(nz, b - cut)] + [(-x, b) for x in line(nx, a - cut)])


def cap_slab(m, w, d, thick, at, seed, nx=4, nz=2, turn=(0, 0, 0), drip=0.45):
    """Pillow of snow on a flat top: a lower edge that hangs over unevenly, a fat shoulder, a flat crest. 4 (nx + nz) * 2 + 2 (nx + nz) - 2 triangles."""
    rnd = random.Random(seed)
    with m.push(at, turn):
        base = rim(w, d, nx, nz, 0.26 * min(w, d))
        lob = [rnd.uniform(-1, 1) for _ in base]
        grow = lambda x, z, e: (x * (1 + 2 * e / w), z * (1 + 2 * e / d))
        low, mid, top = [], [], []
        for (x, z), q in zip(base, lob):
            a, b = grow(x, z, 0.10 * thick + 0.03 * q)
            low.append(m.point(a, -drip * thick * max(0.0, 0.3 + q), b))
            a, b = grow(x, z, 0.22 * thick + 0.03 * q)
            mid.append(m.point(a, thick * (0.52 + 0.10 * q), b))
            a, b = grow(x, z, -0.17 * min(w, d) - 0.02 * q)
            top.append(m.point(a, thick * (1.0 + 0.13 * q), b))
        m.loops([low, mid, top], "snow")
        m.fan(top, "snow", own=False)
        m.brush(low, snow(0.95)); m.brush(mid, snow(0.30)); m.brush(top, snow(0.0))


def along(a, b, n, tip=0.07):
    """n + 1 places from a to b. The first and the last piece are short, so that a cap of snow ends round and not in a point."""
    return [a] + [a + (b - a) * (tip + (1 - 2 * tip) * k / (n - 2)) for k in range(n - 1)] + [b]


def mantle(m, path, r, thick, seed, spread=70.0, joins=(True, True)):
    """Snow along a rail that goes on in the next piece: every joined end has the same section, so pieces meet without a step. 6 triangles a piece
    of the path and 2 for each joined end."""
    cap_bar(m, path, r, thick, seed, spread, joins)


def cap_bar(m, path, r, thick, seed, spread=64.0, joins=(False, False), ends=True):
    """Snow along a round rail; path: points on its middle line. 6 triangles a piece of the path. ends: close the joined ends."""
    rnd = random.Random(seed)
    P = [S.Vector(q) for q in path]
    n, rings = len(P), []
    for i, q in enumerate(P):
        way = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        side = way.cross(S.Vector((0, 1, 0))).normalized()
        up = side.cross(way).normalized()
        joined = (i == 0 and joins[0]) or (i == n - 1 and joins[1])
        end = i in (0, n - 1) and not joined
        th = thick * (0.92 if joined else 0.10 if end else rnd.uniform(0.72, 1.30))
        span = R(spread * (1.0 if joined else 0.72 if end else rnd.uniform(0.90, 1.20)))
        ring = []
        for k, (a, share) in enumerate(((-1.0, 0.22), (-0.50, 1.0), (0.50, 1.0), (1.0, 0.22))):
            rr = r + 0.004 + th * share
            ring.append(m.point(*(q + side * (rr * math.sin(a * span)) + up * (rr * math.cos(a * span)))))
        m.brush((ring[0], ring[3]), snow(0.75)); m.brush(ring[1:3], snow(0.35 if end else 0.0))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(3):
            m.quad(a[k], a[k + 1], b[k + 1], b[k], "snow")
    for ring, joined, back in ((rings[0], joins[0], True), (rings[-1], joins[1], False)):
        if joined and ends:
            m.fan(ring, "snow", flip=back)


def cap_dome(m, r, thick, at, seed, segs=8, reach=62.0, flat=1.0, mid=(0.55,), lobes=9.0):
    """Snow on a ball: crest, shoulders (mid: how far down, as shares of the reach), a lobed lower edge and its underside. 5 triangles a segment and
    2 more for every shoulder."""
    rnd = random.Random(seed)
    lob = [rnd.uniform(-1, 1) for _ in range(segs)]
    with m.push(at, scale=(1, flat, 1)):
        spot = lambda i, b, rr: m.point(rr * math.sin(b) * math.sin(TAU * i / segs), rr * math.cos(b), rr * math.sin(b) * math.cos(TAU * i / segs))
        under = [spot(i, R(reach + lobes * lob[i] + 2), r * 0.985) for i in range(segs)]
        edge = [spot(i, R(reach + lobes * lob[i]), r + thick * 0.72) for i in range(segs)]
        rings = [under, edge]
        for share in sorted(mid, reverse=True):
            rings.append([spot(i, R(share * (reach + 0.5 * lobes * lob[i])), r + thick * (1.0 + 0.08 * lob[i])) for i in range(segs)])
        rings.append([m.point(0, r + thick, 0)] * segs)
        for a, b in zip(rings, rings[1:]):
            m._band(a, b, "snow", 0.0)
        m.brush(under, snow(1.0)); m.brush(edge, snow(0.55))
        for q in rings[2:]:
            m.brush(q, snow(0.0))


def loaf(m, w, d, high, at, seed, sag=0.0):
    """Long heap of snow, round from every side: outline, shoulder, a ridge of three points along X. sag: how far the outline hangs down. 28 triangles."""
    rnd = random.Random(seed)
    with m.push(at):
        base = rim(w, d, 2, 2, 0.30 * min(w, d))
        low = [m.point(x * rnd.uniform(0.95, 1.06), -sag * rnd.random(), z * rnd.uniform(0.95, 1.08)) for x, z in base]
        mid = [m.point(0.88 * x * rnd.uniform(0.96, 1.04), high * rnd.uniform(0.60, 0.78), 0.80 * z) for x, z in base]
        right, middle, left = (m.point(s * 0.29 * w, high * h, rnd.uniform(-0.05, 0.05) * d) for s, h in ((1, 0.95), (0.1, 1.08), (-1, 0.90)))
        m.loops([low, mid], "snow")
        ridge = [right, right, right, left, left, left, left, right]
        for i in range(8):
            j = (i + 1) % 8
            if ridge[i] == ridge[j]:
                m.tri(mid[i], mid[j], ridge[i], "snow")
            else:
                m.tri(mid[i], mid[j], middle, "snow"); m.tri(mid[i], middle, ridge[i], "snow"); m.tri(mid[j], ridge[j], middle, "snow")
        m.brush(low, snow(0.75)); m.brush(mid, snow(0.12))


# ---------------------------------------------------------------- boards, bars and letters

def face(w, h, cut):
    """Outline of a board in the x-y plane, counter-clockwise from the front; cut: corners cut off."""
    a, b = w / 2, h / 2
    if cut <= 0:
        return [(a, -b), (a, b), (-a, b), (-a, -b)]
    return [(a - cut, -b), (a, -b + cut), (a, b - cut), (a - cut, b), (-a + cut, b), (-a, b - cut), (-a, -b + cut), (-a + cut, -b)]


def board(m, w, h, deep, at, colour, cut=0.0, bevel=0.0, side=None, front=True, back=False, turn=(0, 0, 0)):
    """Board that looks to +z; at: its middle. front: colour, or False where something covers it."""
    with m.push(at, turn):
        ring = lambda e, z: [m.point(x * (1 - 2 * e / w), y * (1 - 2 * e / h), z) for x, y in face(w, h, cut)]
        z = deep / 2
        if cut <= 0 and bevel <= 0:
            with m.faceted():
                m.loops([ring(0, -z), ring(0, z)], side or colour)
            last = ring(0, z) if front else None
        else:
            rings = [ring(0, -z), ring(0, z - bevel)] + ([ring(bevel, z)] if bevel > 0 else [])
            m.loops(rings, [side or colour] + [colour] * (len(rings) - 2))
            last = rings[-1]
        if front:
            m.fan(last, colour if front is True else front, own=True)
        if back:
            m.fan(ring(0, -z), side or colour, flip=True, own=False)


def posts(m, w, d, low, high, at, colour, cut, foot=None):
    """Upright bar with cut corners and without ends (they stand in the snow and in what lies on top): 16 triangles. foot: colour of the lower end."""
    with m.push(at):
        a, b = w / 2, d / 2
        line = [(a - cut, b), (a, b - cut), (a, -b + cut), (a - cut, -b), (-a + cut, -b), (-a, -b + cut), (-a, b - cut), (-a + cut, b)]
        rings = [[m.point(x, y, z) for x, z in line] for y in (low, high)]
        m.loops(rings, colour)
        if foot:
            m.brush(rings[0], foot)


def hexagon(m, profile, at, colours, glow=0.0, turn=(90, 0, 0), cover=None, scale=(1, 1, 1)):
    """Six-sided plate that looks to +z, corners left and right; profile [(radius, forward)]. cover: colour of its front."""
    with m.faceted():
        rings = m.lathe(profile, 6, colours, at, turn, scale, glow, start=0.5)
        if cover:
            with m.push(at, turn, scale):
                m.fan(rings[-1], cover, glow=glow, own=True)
    return rings


def cells():
    d = C.read_json(C.DATA_ART / "legend-cells.json")
    return {n: i for i, n in enumerate(d["name"])}, d["columns"]


def letters(m, text, high, at, colour, turn=(0, 0, 0), margin=0.8):
    """Text as one square of the key atlas a letter, set as sign() of world.py does: high = height of a capital, `at` = its middle. UV0 shows the cell.
    Two triangles a letter. Returns the width in metres."""
    number, columns = cells()
    s, gap = high / 0.75 * 0.1, 0.9                             # metres of a glyph unit; a capital is 7.5 units high
    x, spots = 0.0, []
    for ch in text.upper():
        if ch not in number:
            x += 3.2
            continue
        a, b, lo, hi = G.extent(ch)
        spots.append((ch, x - a, max(a - margin, -1.0), min(b + margin, 9.0), max(lo - margin, -1.0), min(hi + margin, 9.0)))
        x += b - a + gap
    wide = x - gap
    with m.push(at, turn):
        for ch, shift, a, b, lo, hi in spots:
            c = number[ch]
            q = []
            for gx, gy in ((a, lo), (b, lo), (b, hi), (a, hi)):
                m.data = ((c % columns + (gx + 1) / 10) / columns, (c // columns + (gy + 1) / 10) / columns)
                q.append(m.point((gx + shift - wide / 2) * s, (gy - 4) * s, 0))
            m.quad(*q, colour)
    m.data = (0.0, 0.0)
    return wide * s


# ---------------------------------------------------------------- Spin Ring

HOOP, AXLE, WIDE = C.design_constants("s_hub", "HOOP", "ZC", "WIDE")   # radius, height of the middle, half width
HEX = 1.66


def spin_ring():
    """2.4 m hoop on a hexagonal base; the runner in it faces +Z. The hoop is an object of its own with its pivot on the axle."""
    m = Prop()                                                  # what stands still
    with m.faceted():
        m.lathe([(HEX, -0.14), (HEX, 0.10), (1.50, 0.185)], 6, "ink", start=0.5)
        top = [m.point(1.50 * math.sin(TAU * (i + 0.5) / 6), 0.185, 1.50 * math.cos(TAU * (i + 0.5) / 6)) for i in range(6)]
        m.fan(top, "ink", own=False)
    ry, rz = AXLE - math.cos(R(40)) * (HOOP + 0.2), math.sin(R(40)) * (HOOP + 0.2)
    out = WIDE + 0.17
    for sx in (1, -1):
        m.tube([(sx * out, 0.245, -1.25), (sx * out, 0.245, 1.25)], 0.12, "violet", 4, flat=0.75)
        for sz in (1, -1):
            foot, tip = S.Vector((sx * out, 0.2, sz * 1.12)), S.Vector((sx * out, ry, sz * rz))
            way = (tip - foot).normalized()
            m.tube([foot, tip, tip + way * 0.10], [0.08, 0.10, 0], "violet", 4, caps=False, up=(1, 0, 0))
            m.lathe([(0.125, -0.10), (0.125, 0.10)], 6, "jacket", (sx * WIDE, ry, sz * rz), (0, 0, 90))
            for e in (0.10, -0.10):
                ring = [m.point(sx * WIDE + e, ry + 0.125 * math.cos(TAU * i / 6), sz * rz + 0.125 * math.sin(TAU * i / 6)) for i in range(6)]
                m.fan(ring, "jacket", flip=e < 0, own=False)
    base = m.object("spin-ring")

    h = Prop()                                                  # what turns
    a = 0.064                                                   # the rim is square with soft shading; its flat outer side carries the lamps
    for sx in (1, -1):
        h.lathe([(HOOP - a, -a), (HOOP + a, -a), (HOOP + a, a), (HOOP - a, a), (HOOP - a, -a)], 24, "cream", (sx * WIDE, 0, 0), (0, 0, 90))
        for k in range(12):
            an = R(30 * k + 15)
            h.lathe([(0.068, 0), (0, 0.040)], 5, "jacket", (sx * (WIDE + a), math.cos(an) * HOOP, math.sin(an) * HOOP), (0, 0, -90 * sx), glow=0.3)
    with h.faceted():
        for k in range(12):
            with h.push(rot=(30 * k, 0, 0)):
                rung(h, 0.17, 0.05, "indigo")
    hoop = h.object("spin-ring-hoop", (0, AXLE, 0))

    on = Prop()                                                 # shown while the runner is in it
    with on.faceted():
        on.lathe([(1.625, 0.124), (1.520, 0.180)], 6, "aqua", start=0.5, glow=1.0)
        with on.push((0, AXLE, 0)):                             # lies on the rung below the feet, like a lit key
            q = [on.point(x * (WIDE - 0.05), -HOOP + 0.031, z * 0.084) for x, z in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
            on.quad(*q, "amber", 0.35)
    lit = on.object("spin-ring-on")

    c = Prop()                                                  # shown while nobody has used it for a while
    loaf(c, 1.46, 0.72, 0.21, (0, AXLE + HOOP + 0.03, 0), 73, 0.07)
    idle = c.object("spin-ring-snow")
    return [base, hoop, lit, idle]


def rung(m, deep, thick, colour):
    """The lowest rung of the hoop: flat where the feet land, a blunt ridge outside. Without the ends, which sit in the rims."""
    x, y, z = WIDE, thick / 2, deep / 2
    ring = lambda s: [m.point(s * x, -HOOP + a, b) for a, b in ((-y, 0), (y, z), (y, -z))]
    a, b = ring(-1), ring(1)
    for i in range(3):
        j = (i + 1) % 3
        m.quad(a[i], b[i], b[j], a[j], colour)


# ---------------------------------------------------------------- shoe stand

STATES = {"worn": ("amber", 0.35, "amber"), "ready": ("aqua", 1.0, "aqua"), "locked": ("steel", 0.0, "#8A93B8")}     # ring, its glow, shelf
PLATE = ((0, 0.36, 0.95), (-14, 0, 0))                          # place and tilt of the label; the design has it at 0.92, inside our wider rim


def shoe_stand():
    m = Prop()
    with m.faceted():
        m.lathe([(1.05, -0.20), (1.05, 0.30), (0.90, 0.42), (0.90, 0.70)], 6, "ink", start=0.5)
        m.fan([m.point(0.9 * math.sin(TAU * (i + 0.5) / 6), 0.70, 0.9 * math.cos(TAU * (i + 0.5) / 6)) for i in range(6)], "ink", own=False)
    at, turn = PLATE
    board(m, 1.36, 0.50, 0.10, at, "cream", cut=0.045, bevel=0.02, turn=turn)
    with m.push(at, turn):
        cap_bar(m, [(x, 0.225, -0.01) for x in along(-0.63, 0.34, 5)], 0.045, 0.085, 5, spread=85)
    ledge = lambda a: (0.95 * math.sin(R(a)), 0.33, 0.95 * math.cos(R(a)))                             # on the sloping shoulder, behind and at the sides
    cap_bar(m, [ledge(a) for a in along(98, 238, 6)], 0.06, 0.11, 8, spread=80)
    out = [m.object("shoe-stand")]
    for state, (ring, glow, shelf) in STATES.items():
        s = Prop()
        with s.faceted():
            s.lathe([(0.895, 0.455), (0.985, 0.52), (0.895, 0.585)], 6, ring, start=0.5, glow=glow)
            s.lathe([(0.80, 0.70), (0.80, 0.77)], 6, shelf, start=0.5, glow=glow * 0.3)
            s.fan([s.point(0.80 * math.sin(TAU * (i + 0.5) / 6), 0.77, 0.80 * math.cos(TAU * (i + 0.5) / 6)) for i in range(6)], shelf, own=False, glow=glow * 0.3)
        out.append(s.object(f"shoe-stand-{state}"))
    return out


MORE_SPARKS = ("+8", "+11", "+15")                              # pairs 6 to 8 (GearTable.SneakerSparks); the design's hall shows only the first five


def sign_stand():
    pairs, = C.design_constants("s_hub", "PAIRS")
    at, turn = PLATE
    out = []
    for i, sparks in enumerate([pair[0] for pair in pairs] + list(MORE_SPARKS)):
        m = Prop()
        with m.push(at, turn):
            letters(m, sparks, 0.30, (0, 0, 0.054), "ink")
        out.append(m.object(f"sign-stand-{i + 1}"))
    return out


# ---------------------------------------------------------------- zone board

PINS = ("#3BB9E2", "#3FC59A", "#BBA4F6")                        # KEYCOL of zones 1 to 3 in world.py; compared below


def zone_board():
    tints, = C.design_constants("world", "KEYCOL")
    if PINS != tuple(tints[z] for z in ("way", "yard", "hill")):
        raise ValueError("world.KEYCOL has other colours for zones 1 to 3")
    m = Prop()
    for sx in (1, -1):
        m.tube([(sx * 1.75, -0.12, -0.05), (sx * 1.75, 3.36, -0.05)], 0.13, "violet", 5, caps=False)
        with m.faceted():
            hexfoot(m, 0.38, 0.17, (sx * 1.75, 0, -0.05), "ink")
    board(m, 4.3, 2.5, 0.26, (0, 2.05, 0), "cream", cut=0.12, front=True, back=True)
    with m.faceted():
        q = [m.point(x, 2.05 + y, 0.15) for x, y in face(3.9, 2.1, 0)]
        m.fan(q, "indigo", own=False)
    path = [(-1.6 + 3.2 * i / 24, 2.05 + 0.62 * math.sin(i / 24 * 9.4 + 0.3) * (1 - 0.15 * i / 24)) for i in range(25)]
    strip(m, path[::2], 0.055, 0.165, "hall.top")
    with m.faceted():
        for i in range(9):
            x, y = path[1 + i * 23 // 9 + 1]
            m.lathe([(0.17, 0), (0, 0.085)], 6, PINS[i] if i < 3 else "#8A93B8", (x, y, 0.17), (90, 0, 0), start=0.5)
    for i in range(3):
        x, y = path[1 + i * 23 // 9 + 1]
        m.lathe([(0.08, 0), (0, 0.03)], 5, "letterLit", (x, y, 0.245), (90, 0, 0), glow=1.0)
    m.box((4.62, 0.16, 0.72), (0, 3.42, 0.05), "violet")
    cap_slab(m, 4.72, 0.80, 0.19, (0, 3.47, 0.05), 86, nx=4, nz=2, drip=0.3)
    return [m.object("zone-board")]


def hexfoot(m, r, high, at, colour, segs=6):
    """Low round foot: side and top, 3 segs - 2 triangles."""
    with m.push(at):
        rings = [[m.point(q * math.sin(TAU * i / segs), y, q * math.cos(TAU * i / segs)) for i in range(segs)] for q, y in ((r, -0.12), (r * 0.9, high))]
        m.loops(rings, colour)
        m.fan(rings[1], colour, own=False)


def strip(m, path, half, z, colour, glow=0.0):
    """Flat line on a board that looks to +z; path [(x, y)]."""
    pairs = []
    for i, (x, y) in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dy)
        pairs.append((m.point(x + dy / n * half, y - dx / n * half, z), m.point(x - dy / n * half, y + dx / n * half, z)))
    for (a, b), (c, d) in zip(pairs, pairs[1:]):
        m.quad(a, c, d, b, colour, glow)


# ---------------------------------------------------------------- the round rail

RAIL_TOP, RAIL_LINE, OPENING = 1.02, 0.60, 13.6                 # s_hub.rail: heights, half of the opening at Gate 1 in degrees


def rail_plan():
    """Where the pieces of the round rail stand, from hall.json: {step, radius, alcove, pieces: [(bearing)], posts: [(bearing)], alcoves: [(x, y, bearing)]}.

    Bearings run clockwise from +y (from Gate 1) round the middle of the deck. A piece carries the post at its lower bearing."""
    hall = C.read_json(C.AREAS / "hall.json")
    cx, cy = hall["deck"]["centre"]
    r, small = hall["deck"]["radius"] + 0.25, hall["alcoves"][0]["radius"] + 0.3
    spots = [(*a["at"], math.degrees(math.atan2(a["at"][0] - cx, a["at"][1] - cy)), math.hypot(a["at"][0] - cx, a["at"][1] - cy)) for a in hall["alcoves"]]
    far, middle = spots[0][3], abs(spots[0][2])
    half = math.degrees(math.acos((r * r + far * far - small * small) / (2 * r * far)))
    a1 = middle + half
    long = 360 - 2 * a1
    n = round(long / 7.45)
    step = long / n
    front = round((middle - half - OPENING) / step)
    start = middle - half - front * step
    pieces = [start + (i + 0.5) * step for i in range(front)] + [a1 + (i + 0.5) * step for i in range(n)] + [360 - middle + half + (i + 0.5) * step for i in range(front)]
    return {"centre": (cx, cy), "radius": r, "step": step, "alcove": small, "far": far, "pieces": pieces, "end": 360 - start, "start": start,
            "alcoves": [(x, y, b) for x, y, b, _ in spots]}


def rail_post(m, at, r, low, high, colour="indigo"):
    """high: middle of the top rail; the post ends just under its crest."""
    m.lathe([(r, low), (r, high + 0.15 * r), (0, high + 0.35 * r)], 6, colour, at)


def hall_rail(kind):
    """3.15 m of rail on the arc of the deck; the middle of the deck lies at +Z."""
    plan = rail_plan()
    r, half = plan["radius"], R(plan["step"] / 2)
    arc = lambda t, h: (r * math.sin(t * half), h, r - r * math.cos(t * half))
    m = Prop()
    m.tube([arc(t, RAIL_TOP) for t in (-1, 0, 1)], 0.12, "white", 5, caps=False)
    m.tube([arc(t, RAIL_LINE) for t in (-1, 0, 1)], 0.045, "aqua", 3, caps=False, glow=1.0)
    rail_post(m, arc(-1, 0), 0.125, -0.22, RAIL_TOP)
    for path, joins in mantle_plan(kind):
        mantle(m, [arc(t, RAIL_TOP) for t in path], 0.12, 0.10, ord(kind) + len(path), joins=joins)
    return [m.object(f"hall-rail-{kind}")]


def mantle_plan(kind):
    """Snow on a piece of rail from -1 to 1: "a" is covered from end to end, on "b" a lump has fallen off."""
    if kind == "a":
        return [([-1 + k / 4 for k in range(9)], (True, True))]
    return [([-1.0, -0.66, -0.32, -0.02, 0.10, 0.15], (True, False)), ([0.27, 0.32, 0.55, 1.0], (False, True))]


def hall_rail_post():
    m = Prop()
    rail_post(m, (0, 0, 0), 0.125, -0.22, RAIL_TOP)
    cap_dome(m, 0.135, 0.105, (0, RAIL_TOP - 0.02, 0), 4, segs=4, mid=())
    return [m.object("hall-rail-post")]


def hall_rail_alcove():
    """The rail round an alcove. Pivot: middle of the alcove; the middle of the deck lies at +Z. Joins the pieces of the round rail on both sides."""
    plan = rail_plan()
    r, far, small = plan["radius"], plan["far"], plan["alcove"]
    d = math.acos((r * r + far * far - small * small) / (2 * r * far))
    end = math.atan2(r * math.sin(d), r * math.cos(d) - far)    # from straight outward to the point where both circles meet
    arc = lambda t, h: (small * math.sin(t * end), h, -small * math.cos(t * end))
    m = Prop()
    ts = [-1 + 2 * i / 16 for i in range(17)]
    m.tube([arc(t, RAIL_TOP) for t in ts], 0.12, "white", 5, caps=False)
    m.tube([arc(t, RAIL_LINE) for t in ts], 0.045, "aqua", 3, caps=False, glow=1.0)
    for i in range(5):
        rail_post(m, arc(-1 + 2 * i / 5, 0), 0.125, -0.22, RAIL_TOP)
    for i, (a, b, n) in enumerate(((-0.99, 0.13, 12), (0.18, 0.99, 10))):
        cap_bar(m, [arc(t, RAIL_TOP) for t in along(a, b, n, 0.03)], 0.12, 0.10, 31 + i, spread=70)
    return [m.object("hall-rail-alcove")]


# ---------------------------------------------------------------- trail kiosk

def trail_kiosk():
    trails, = C.design_constants("world", "TRAILS")
    m = Prop()
    m.lathe([(1.36, -0.14), (1.36, 0.15), (1.36, 0.15), (1.28, 0.22), (1.28, 0.22), (1.05, 0.22)], 12, "ink")
    m.lathe([(1.12, 0.20), (1.18, 0.42), (1.12, 1.03), (1.29, 1.12), (1.29, 1.12), (1.29, 1.24), (1.29, 1.24), (0.90, 1.24)], 12, "cream")
    m.lathe([(0.95, 1.22), (0.95, 2.95)], 12, "violet", (0, 0, -0.28))
    n = 14                                                      # the awning: white and violet strips with a hem
    ring = lambda r, y: [m.point(r * math.sin(TAU * (i + 0.5) / n), y, r * math.cos(TAU * (i + 0.5) / n)) for i in range(n)]
    hem, edge, top = ring(1.50, 2.42), ring(1.54, 2.57), ring(0.76, 2.95)
    for i in range(n):
        j, col = (i + 1) % n, "white" if i % 2 else "violet"
        m.quad(hem[i], hem[j], edge[j], edge[i], col)
        m.quad(edge[i], edge[j], top[j], top[i], col)
    for i, colour in enumerate(trails):
        x = -0.95 + 0.38 * i
        z = math.sqrt(max(0.0, 1.32 ** 2 - x * x)) + 0.04
        rows = []
        for k in range(6):
            half = (0.12, 0.125, 0.13, 0.125, 0.10, 0.05)[k]
            sway, y = 0.05 * math.sin(k * 1.5 + i), 2.46 - 0.2 * k
            rows.append((m.point(x + sway - half, y, z + 0.05 * math.sin(k * 1.1)), m.point(x + sway + half, y, z + 0.05 * math.sin(k * 1.1))))
        for a, b in zip(rows, rows[1:]):
            m.quad(b[0], b[1], a[1], a[0], colour)
    m.lathe([(1.12, 2.80), (1.05, 3.02), (0.70, 3.35)], n, "indigo", start=0.5)     # the roof; the snow leaves some of it bare
    cap_dome(m, 1.17, 0.14, (0, 2.50, 0), 176, segs=14, reach=60, mid=(0.36, 0.72), lobes=13)
    m.tube([(0, 3.7, 0), (0, 3.86, 0)], 0.06, "white", 5, caps=False)
    m.ball(0.2, (0, 3.98, 0), "jacket", 7, 4)
    return [m.object("trail-kiosk")]


# ---------------------------------------------------------------- Overdrive dynamo

def dynamo():
    m = Prop()
    with m.faceted():
        rings = m.lathe([(1.5, -0.14), (1.5, 0.28), (1.25, 0.5), (1.25, 0.66)], 6, "ink", start=0.5)
        m.fan(rings[-1], "ink", own=True)
    m.lathe([(0.62, 0.66), (0.44, 0.95), (0.44, 1.16)], 8, "violet")
    m.torus(1.13, 0.2, "steel", (0, 2.3, 0), (90, 0, 0), segs=12, sides=5)            # its joints lie inside the coils
    for i in range(12):
        a = TAU * i / 12
        m.lathe([(0.19, -0.10), (0.33, -0.05), (0.33, 0.05), (0.19, 0.10)], 5, "lilac", (1.12 * math.cos(a), 2.3 + 1.12 * math.sin(a), 0), (0, 0, math.degrees(a)), start=0.25)
    with m.faceted():
        m.lathe([(0, -0.62), (0.4, -0.1), (0.4, 0.12), (0, 0.66)], 6, "lilac", (0, 2.3, 0), glow=0.6)
    cap_bar(m, [(1.12 * math.cos(R(a)), 2.3 + 1.12 * math.sin(R(a)), 0) for a in along(62, 116, 4, 0.12)], 0.25, 0.14, 9, spread=70)
    cap_bar(m, [(1.32 * math.sin(R(a)), 0.36, 1.32 * math.cos(R(a))) for a in along(108, 222, 5)], 0.08, 0.14, 6, spread=80)
    k = Prop()                                                  # taken away when Overdrive is ready
    board(k, 0.62, 0.50, 0.24, (0, 1.42, 0.52), "gold", cut=0.09, bevel=0.04)
    k.tube([(0.2 * math.cos(R(a)), 1.66 + 0.24 * math.sin(R(a)), 0.52) for a in (0, 60, 120, 180)], 0.055, "steel", 4, caps=False, up=(0, 0, 1))
    k.lathe([(0.075, 0), (0, 0.004)], 6, "ink", (0, 1.44, 0.642), (90, 0, 0))
    return [m.object("dynamo"), k.object("dynamo-lock")]


# ---------------------------------------------------------------- head-start gate

ARCH = [(-1.35, -0.12), (-1.35, 1.55), (-1.25, 2.08), (-0.97, 2.54), (-0.52, 2.87), (0, 2.98), (0.52, 2.87), (0.97, 2.54), (1.25, 2.08), (1.35, 1.55), (1.35, -0.12)]


def inner(path, by):
    """The arch moved inwards by some metres."""
    out = []
    for i, (x, y) in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dy)
        out.append((x + dy / n * by, y - dx / n * by))
    return out


def head_start_gate():
    m = Prop()
    m.tube([(x, y, 0) for x, y in ARCH], 0.24, "violet", 5, caps=False, up=(0, 0, 1))
    strip(m, inner(ARCH, 0.235)[::-1], 0.05, 0.13, "aqua", glow=1.0)
    for sx in (1, -1):
        with m.faceted():
            hexfoot(m, 0.44, 0.19, (sx * 1.35, 0, 0), "ink")
    hub, n, z = (0, 3.05, 0.0), 12, 0.272                      # the disc lies in front of the arch
    rings = m.lathe([(0.62, 0.02), (0.62, z - 0.006)], n, "ink", hub, (90, 0, 0))
    m.fan(rings[-1], "ink", own=True)
    m.lathe([(0.63, z - 0.03), (0.59, z + 0.04), (0.53, z - 0.004)], n, "jacket", hub, (90, 0, 0))
    s, w = 0.1, 0.65                                            # the skip mark: two chevrons and a bar, in glyph units round (4, 4)
    spot = lambda x, y: m.point((x - 4.15) * s, 3.05 + (y - 4) * s, z)
    for x0, x1 in ((1.0, 3.2), (3.5, 5.7)):
        for lo, hi in ((1.6, 4.0), (4.0, 6.4)):
            a, b = (x0, x1) if lo < 4 else (x1, x0)
            m.quad(spot(a - w, lo), spot(a + w, lo), spot(b + w, hi), spot(b - w, hi), "white", 0.3)
    m.quad(spot(7.2 - 0.55, 1.6), spot(7.2 + 0.55, 1.6), spot(7.2 + 0.55, 6.4), spot(7.2 - 0.55, 6.4), "white", 0.3)
    for sx in (1, -1):
        cap_bar(m, [(sx * x, y, 0) for x, y in ((1.17, 2.23), (1.12, 2.31), (0.88, 2.61), (0.60, 2.82))][::sx], 0.23, 0.13, 12 + sx, spread=66)
    return [m.object("head-start-gate")]


def curtain():
    """The light in the head-start gate: aqua, 30% at the ground, 8% at the top, seen from both sides."""
    m = Prop()
    line = inner(ARCH, 0.22)
    for side in (1, -1):
        low = [m.point(x, 0.0, 0.02 * side) for x in (-1.13, 0.0, 1.13)]
        high = [m.point(x, y, 0.02 * side) for x, y in (line[1], line[3], line[5], line[7], line[9])]
        for a, b, c in ((low[0], low[1], high[0]), (high[0], low[1], high[1]), (high[1], low[1], high[2]), (high[2], low[1], high[3]), (high[3], low[1], high[4]), (high[4], low[1], low[2])):
            m.tri(*((a, b, c) if side > 0 else (a, c, b)), "aqua")
        m.brush(low, "aqua", 0.34)
        for q in high:
            m.brush((q,), "aqua", 0.26 - 0.18 * (m.p[q][1] - 1.5) / 1.4)
    return [m.object("mark-head-start-curtain")]


# ---------------------------------------------------------------- building, checking, recording

def build(out, script, pieces, sources, notes):
    """Write every piece to the staging folder and check the file. pieces: {name: (maker, most triangles)}. Returns (faults, {name: triangles})."""
    bad, counts = [], {}
    for name, (make, most) in pieces.items():
        path = out / f"{name}.fbx"
        wanted = []

        def write(p, make=make, wanted=wanted):
            S.gk.reset_scene()
            wanted[:] = [ob.name for ob in make()]
            S.export(p)
        bad += S.twice(write, path)
        faults, tris = S.common_checks(path, LIMIT_KB)
        bad += faults
        total = sum(tris.values())
        counts[name] = total
        if sorted(tris) != sorted(wanted):
            bad.append(f"{name}: objects {sorted(tris)} instead of {sorted(wanted)}")
        if total > most:
            bad.append(f"{name}: {total} triangles, allowed {most}")
        low, high = extent()
        size = [b - a for a, b in zip(low, high)]
        print(f"{name}: {total}/{most} triangles ({', '.join(f'{k} {v}' for k, v in sorted(tris.items()))}), {size[0]:.2f} x {size[1]:.2f} x {size[2]:.2f} m "
              f"(wide x high x deep), Y {low[1]:.2f} to {high[1]:.2f}, {path.stat().st_size / 1024:.0f} KB")
        note(out, name, script, total, sources, notes.get(name, ""))
    return bad, counts


def extent():
    """Bounds of the open scene in the axes of the files: x, y up, z forward."""
    pts = [ob.matrix_world @ v.co for ob in bpy.data.objects if ob.type == "MESH" for v in ob.data.vertices]
    spots = [(p.x, p.z, -p.y) for p in pts]
    return [min(q[a] for q in spots) for a in range(3)], [max(q[a] for q in spots) for a in range(3)]


def note(out, name, script, triangles, sources, text):
    """The record of C.record(), written into props-manifest.json of the staging folder: the project's manifest changes only when a person takes the files over."""
    book_path, made, script = out / "props-manifest.json", out / f"{name}.fbx", Path(script).resolve()
    book = C.read_json(book_path) if book_path.exists() else {"schema": "speedrunner.art-manifest/1", "records": []}
    new = {
        "id": name, "file": f"Assets/Game/Art/Models/{name}.fbx", "kind": "mesh", "sha256": C.sha256(made), "bytes": made.stat().st_size, "triangles": triangles,
        "script": str(script.relative_to(C.PROJECT)), "scriptSha256": C.sha256(script),
        "sources": [{"file": C.name_of(p), "sha256": C.sha256(p)} for p in sorted({Path(s).resolve() for s in sources} | C.modules_of(script))],
        "blender": S.BLENDER, "origin": "made in this project from our own scripts, no outside input", "note": text, "state": "candidate",
    }
    book["records"] = sorted([r for r in book["records"] if r["id"] != name] + [new], key=lambda r: r["id"])
    book_path.write_text(json.dumps(book, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")


def take_over(out, script, pieces, counts, sources, notes):
    """--install: copy the checked files into the project and into its manifest."""
    for name in pieces:
        target = C.ART / "Models" / f"{name}.fbx"
        C.install(out / f"{name}.fbx", target)
        C.record(name, target, script, sources, "mesh", counts[name], S.BLENDER, notes.get(name, ""))


# ---------------------------------------------------------------- previews beside the concept pictures (never shipped)

CONCEPTS = C.DESIGN / "concepts"
CAMERAS = {                                                     # picture: eye, aim, field of view of the design script that made it (x right, y along, z up)
    "03-hub": ((0, -7.0, 3.5), (0, 6.0, 1.5), 46), "04-ring": ((-4.535, 4.705, 1.9), (-6.955, 14.41, 0.495), 44),
    "05-way": ((1.7, -4.9, 4.0), (1.1, 11.6, 0.8), 46), "09-choice": ((2.5, -2.5, 4.3), (-1.25, 11.0, 1.72), 43.5),
    "10-bank": ((-3.2, -5.2, 3.35), (-2.9, 9.4, 1.31), 34), "06-yard": ((0.7, -3.4, 4.05), (1.6, 11.0, 2.05), 48),
}


def floor_input(out):
    """The files that sr_preview_floor.floor() reads, side by side in one folder."""
    folder = out / "floor-input"
    folder.mkdir(parents=True, exist_ok=True)
    for source in [*C.DATA_KEYS.glob("keys-*.json"), C.DATA_ART / "keycaps.json", C.DATA_ART / "legend-cells.json", C.ART / "Textures" / "tex-key-legends.png"]:
        (folder / source.name).write_bytes(source.read_bytes())
    return folder


def materials(out):
    """Preview materials by the start of a file name. Back faces are left out, as in the game: a triangle that is turned the wrong way shows as a hole."""
    lit = S.preview_materials()
    lit.use_backface_culling = True
    nt = lit.node_tree                                          # a glowing part shows its own colour and takes no light on top, as in SR/VertexLit
    body, col = (next(n for n in nt.nodes if n.type == t) for t in ("BSDF_PRINCIPLED", "VERTEX_COLOR"))
    dim = nt.nodes.new("ShaderNodeMix")
    dim.data_type, dim.blend_type = "RGBA", "MIX"
    dim.inputs[6].default_value = (0, 0, 0, 1)
    nt.links.new(col.outputs["Alpha"], dim.inputs["Factor"]); nt.links.new(col.outputs["Color"], dim.inputs[7]); nt.links.new(dim.outputs[2], body.inputs["Base Color"])
    made = {"": lit}
    for kind in ("sign", "mark"):
        m = bpy.data.materials.new("preview-" + kind)
        m.use_nodes = True
        m.use_backface_culling = True
        m.surface_render_method = "BLENDED"
        nt = m.node_tree
        nt.nodes.clear()
        new, link = nt.nodes.new, nt.links.new
        col, clear, mix, end = new("ShaderNodeVertexColor"), new("ShaderNodeBsdfTransparent"), new("ShaderNodeMixShader"), new("ShaderNodeOutputMaterial")
        col.layer_name = "Col"
        if kind == "sign":
            tex, ramp, body, tint = new("ShaderNodeTexImage"), new("ShaderNodeMapRange"), new("ShaderNodeBsdfPrincipled"), new("ShaderNodeMix")
            tex.image = bpy.data.images.load(str(floor_input(out) / "tex-key-legends.png"))
            tex.image.colorspace_settings.name = "Non-Color"
            ramp.inputs[1].default_value, ramp.inputs[2].default_value = 0.47, 0.53
            tint.data_type, tint.blend_type = "RGBA", "MULTIPLY"
            tint.inputs["Factor"].default_value = 1.0
            tint.inputs[7].default_value = (*C.linear(C.COLOURS["cream"]), 1)
            link(col.outputs["Color"], tint.inputs[6]); link(tint.outputs[2], body.inputs["Base Color"])
            body.inputs["Roughness"].default_value = 0.6
            link(tex.outputs[0], ramp.inputs[0]); link(ramp.outputs[0], mix.inputs[0])
        else:
            body = new("ShaderNodeEmission")
            link(col.outputs["Color"], body.inputs[0]); link(col.outputs["Alpha"], mix.inputs[0])
        link(clear.outputs[0], mix.inputs[1]); link(body.outputs[0], mix.inputs[2]); link(mix.outputs[0], end.inputs[0])
        made[kind] = m
    return made


def put(out, mats, name, at=(0, 0, 0), yaw=0.0, scale=1.0, hide=(), tilt=0.0):
    """Import a finished file and stand it in the preview scene. yaw as in the design scripts: 0 looks to -y, plus turns left."""
    have = set(bpy.data.objects)
    S.gk.import_fbx(str(out / f"{name}.fbx"))
    place = Matrix.Translation(at) @ Matrix.Rotation(R(yaw), 4, "Z") @ Matrix.Rotation(R(tilt), 4, "X") @ Matrix.Scale(scale, 4)
    for ob in sorted(set(bpy.data.objects) - have, key=lambda o: o.name):
        base = ob.name.split(".")[0]
        if base in hide:
            bpy.data.objects.remove(ob)
            continue
        ob.matrix_world = place @ ob.matrix_world
        ob.data.materials.clear()
        kind = base.split("-")[0]
        ob.data.materials.append(mats.get(kind, mats[""]))
        ob.visible_shadow = kind not in ("sign", "mark")
    return place


def spin(name, degrees):
    """Turn the part of a prop that was imported last round its own X axis."""
    ob = max((o for o in bpy.data.objects if o.name.split(".")[0] == name), key=lambda o: o.name)
    ob.matrix_world = ob.matrix_world @ Matrix.Rotation(R(degrees), 4, "X")


def beside(out, name, picture, crop, zoom=1):
    """Render the same part of the same view as a concept picture and set both side by side: left the picture, right ours. crop: x, y, width, height in
    pixels of the 2400 x 1080 picture."""
    x, y, w, h = crop
    s = bpy.context.scene.render
    s.use_border = s.use_crop_to_border = True
    s.border_min_x, s.border_max_x = x / 2400, (x + w) / 2400
    s.border_min_y, s.border_max_y = 1 - (y + h) / 1080, 1 - y / 1080
    ours = out / "renders" / f"{name}.png"
    S.render(ours, round(2400 * zoom), round(1080 * zoom), 32)
    s.use_border = s.use_crop_to_border = False
    a, b = pixels(CONCEPTS / f"{picture}.jpg"), pixels(ours)
    a = a[y:y + h, x:x + w]
    rows, cols = b.shape[:2]
    a = a[(np.arange(rows) * h // rows)][:, (np.arange(cols) * w // cols)]
    both = np.concatenate([a, np.ones((rows, 12, 3)), b], axis=1)
    data = np.clip(np.round(both * 255), 0, 255).astype(np.uint8)
    C.write_png(out / "previews" / f"{name}.png", data.shape[1], rows, 3, data.tobytes())
    print(f"picture {name}: {data.shape[1]} x {rows}")


def pixels(path):
    """Picture as an array (row from the top, column, RGB), values as they look on a screen."""
    image = bpy.data.images.load(str(path))
    w, h = image.size
    v = np.zeros(w * h * image.channels, dtype=np.float32)
    image.pixels.foreach_get(v)
    v = v.reshape(h, w, image.channels)[::-1, :, :3].copy()
    bpy.data.images.remove(image)
    return v


def scene(out, area, runner=(0.0, 0.0), press=(), keep=None, back=0.0):
    """Key floor, light and snow of an area as one empty stage. The road runs to +y."""
    import sr_preview_floor as F
    S.gk.reset_scene()
    mats = materials(out)
    folder = floor_input(out)
    F.floor(folder, area, runner, press=press, keep=keep)
    lit = "hall" if area == "plaza" else area
    lamp = C.read_json(C.AREAS / f"{lit}.json")["light"]
    S.stage(lit, lamp["height"], lamp["turn"])
    F.plane(-0.12, "snow", at=(0, runner[0]))
    return mats


def view(picture=None, eye=None, aim=None, fov=40.0):
    if picture:
        eye, aim, fov = CAMERAS[picture]
    cam = S.camera(fov)
    S.look(cam, eye, aim)
    return cam


def hall_scene(out, turning=(0, 1, 2)):
    """The hall with everything of this script and, when they are there, the gate and the shoes."""
    hall = C.read_json(C.AREAS / "hall.json")
    mats = scene(out, "hall")
    for i, bay in enumerate(hall["bays"]):
        on = i in turning
        put(out, mats, "spin-ring", (*bay["at"], 0), 85, hide=("spin-ring-snow",) if on else ("spin-ring-on",))
        spin("spin-ring-hoop", 11 * i + 4)
    for i, q in enumerate(hall["stands"]):
        state = ("worn", "ready", "locked", "locked", "locked")[i]
        put(out, mats, "shoe-stand", (*q["at"], 0), -28, hide=[f"shoe-stand-{s}" for s in STATES if s != state])
        put(out, mats, "sign-stand", (*q["at"], 0), -28, hide=[f"sign-stand-{k + 1}" for k in range(5 + len(MORE_SPARKS)) if k != i])
    where = {p["id"]: p["at"] for p in hall["props"]}
    put(out, mats, "zone-board", (*where["zone-board"], 0), 22)
    put(out, mats, "head-start-gate", (*where["head-start-gate"], 0), -22)
    put(out, mats, "mark-head-start-curtain", (*where["head-start-gate"], 0), -22)
    put(out, mats, "trail-kiosk", (*where["trail-kiosk"], 0), -44.67)
    put(out, mats, "dynamo", (*where["dynamo"], 0), 44.67)
    plan = rail_plan()
    cx, cy = plan["centre"]
    for i, b in enumerate(plan["pieces"]):
        put(out, mats, f"hall-rail-{'ab'[i % 2]}", (cx + plan["radius"] * math.sin(R(b)), cy + plan["radius"] * math.cos(R(b)), 0), -b)
    put(out, mats, "hall-rail-post", (cx + plan["radius"] * math.sin(R(plan["end"])), cy + plan["radius"] * math.cos(R(plan["end"])), 0))
    for x, y, b in plan["alcoves"]:
        put(out, mats, "hall-rail-alcove", (x, y, 0), -b)
    if (out / "gate.fbx").exists():
        put(out, mats, "gate", (*hall["gate"]["at"], 0))
        put(out, mats, "sign-gate-1", (*hall["gate"]["at"], 0))
    shoe = C.ART / "Models" / "shoe.fbx"
    if shoe.exists():
        (out / "shoe.fbx").write_bytes(shoe.read_bytes())
        for q in hall["stands"]:
            place = put(out, mats, "shoe", (0, 0, 0))
            ob = max((o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("shoe") and not o.name.startswith("shoe-")), key=lambda o: o.name)
            turn = Matrix.Rotation(R(-28), 4, "Z") @ Matrix.Translation((0.1, 0, 1.95)) @ Matrix.Rotation(R(62), 4, "Z") @ Matrix.Rotation(R(-10), 4, "Y") @ Matrix.Rotation(R(-16), 4, "X")
            # the design's shoe has its pivot at the ankle, shoe.fbx under the sole
            ob.matrix_world = Matrix.Translation((*q["at"], 0)) @ turn @ Matrix.Scale(3.6, 4) @ Matrix.Translation((0, 0, -0.25)) @ place.inverted() @ ob.matrix_world
    return mats


SHOTS = {                                                       # name: (concept picture, part of it, enlargement)
    "spin-ring": ("04-ring", (200, 50, 960, 1030), 1.0), "spin-ring-hub": ("03-hub", (430, 350, 370, 390), 2.5), "shoe-stand": ("03-hub", (1970, 470, 400, 320), 2.5),
    "zone-board": ("03-hub", (780, 320, 220, 160), 5.0), "dynamo": ("03-hub", (425, 330, 150, 175), 5.0), "head-start-gate": ("03-hub", (1440, 320, 135, 150), 5.0),
    "trail-kiosk": ("03-hub", (1825, 310, 150, 170), 5.0), "hall-rail": ("03-hub", (0, 380, 400, 200), 3.0), "gate-1": ("04-ring", (1420, 0, 860, 480), 1.2),
    "hall": ("03-hub", (0, 0, 2400, 1080), 1.0),
}


def previews(out, wanted):
    turned = None
    for name, (picture, crop, zoom) in SHOTS.items():
        if wanted and name not in wanted:
            continue
        on = (0, 1, 2) if picture == "04-ring" else (1, 2)
        if turned != on:
            hall_scene(out, on)
            turned = on
        view(picture)
        beside(out, name, picture, crop, zoom)


# ---------------------------------------------------------------- main

PIECES = {                                                      # file: maker, most triangles. Limits: plan section 7 and LEVEL_DESIGN.md section 10; the alcove rail counts as four pieces, the kiosk is ours
    "spin-ring": (spin_ring, 800), "shoe-stand": (shoe_stand, 280), "sign-stand": (sign_stand, 36), "zone-board": (zone_board, 250),
    "hall-rail-a": (lambda: hall_rail("a"), 120), "hall-rail-b": (lambda: hall_rail("b"), 120), "hall-rail-post": (hall_rail_post, 40), "hall-rail-alcove": (hall_rail_alcove, 480),
    "trail-kiosk": (trail_kiosk, 600), "dynamo": (dynamo, 700), "head-start-gate": (head_start_gate, 280), "mark-head-start-curtain": (curtain, 20),
}
NOTES = {
    "spin-ring": "base, hoop with its pivot on the axle, lit parts, snow of an idle ring", "shoe-stand": "plinth and three states", "sign-stand": "labels of pairs 1 to 8, material SR_Sign",
    "hall-rail-alcove": "stands for four rail pieces", "dynamo": "locked state only; the ready state is U3", "mark-head-start-curtain": "see-through, material SR_MarkFlat",
}
SOURCES = [C.DESIGN_BLENDER / n for n in ("s_hub.py", "world.py", "kit.py", "cast.py", "glyphs.py")] + [C.AREAS / "hall.json", C.DATA_ART / "legend-cells.json"]


def main():
    S.start(__file__)
    out, put_in, rest = C.options()
    if rest[:1] == ["preview"]:
        previews(out, rest[1:])
        return
    bad, counts = build(out, __file__, PIECES, SOURCES, NOTES)
    plan = rail_plan()
    print(f"round rail: {len(plan['pieces'])} pieces of {plan['step']:.4f} degrees on radius {plan['radius']}, from {plan['start']:.3f} to {plan['end']:.3f} degrees")
    if not bad and put_in:
        take_over(out, __file__, PIECES, counts, SOURCES, NOTES)
    C.finish(bad, "sr_hall_props")


if __name__ == "__main__":
    main()
