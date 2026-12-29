"""Script 5 of UNITY_PLAN.md section 7: Tavi, the eight of the Relay Crew, and one loose shoe for the stands.

    blender -b --factory-startup -t 5 --python sr_runner_body.py -- --out <staging folder> [--install] [look ...]

Rebuilt with few triangles from the measures, colours and poses of docs/designs/speed-runner/source/blender/cast.py (runner, headgear, _helmet, shoe).

One skeleton for all nine: the 21 bones of the kit's gk-humanoid-22 under "Armature", T-pose, every bone unturned, our toy proportions times 0.91.
The clips fit every model because the skeleton never changes: a crew member's height is a scale on the root of the prefab (characters.json, "scale").

Objects in a file: Armature; Body (near) and BodyFar (Tavi has no BodyFar); for Tavi also Shoes, Pack and Scarf. One material, "sr-vertex".
Shape keys: Body "dizzy" (spiral eyes) and "open" (open mouth), 0 to 100; Scarf "stream" (0 hangs, 100 flies straight back).
UV0.x: colour slot of a shoe (0 upper, 1 toe, 2 heel, 3 sole) and of the pack's light bars (4, 5, 6 from below), -1 elsewhere; on the scarf 0 at the neck to 1 at the tip.
characters.json: id, file, crewId, scale, height without pom or fin, top of everything, tagAnchor (0.25 m above it), chest height; metres from the soles.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

sys.path.insert(0, str(C.DESIGN_BLENDER))
import glyphs as G  # noqa: E402
import kit  # noqa: E402
import gk_humanoid as H  # noqa: E402

K = 0.91                                                        # cast.py builds Tavi 1.81 m high; the text says 1.65 m to the top of the helmet
HIP, SPINE, KNEE, ANKLE, SHOULDER, HEAD, HAT = 0.60, 0.62, 0.40, 0.22, 1.00, 1.14, 1.41      # heights of the joints in cast.py
ARM_X, LEG_X, UPPER, LOWER = 0.265, 0.125, 0.17, 0.145
SPEC = {k: v * K for k, v in {"hips_y": HIP, "hip_y": HIP, "hip_x": LEG_X, "knee_y": KNEE, "ankle_y": ANKLE, "toe_y": 0.06, "toe_z": 0.15, "spine_y": SPINE, "chest_y": 0.80,
                              "neck_y": 1.10, "head_y": HEAD, "shoulder_y": SHOULDER, "clavicle_x": 0.10, "arm_x": ARM_X, "upper_arm": UPPER, "lower_arm": LOWER}.items()}
LIMITS = {"tavi": {"Body": 3000, "Scarf": 160, "Pack": 180, "Shoes": 500}, "crew": {"Body": 2250, "BodyFar": 800}}
CAST = C.design_constants("cast", "CREW", "FIN")
CREW, FIN = CAST
BROW = {"helmet": (0.34, 0.55, 2.2, 0.12), "hood": (0.40, 0.60, 2.4, 0.10), "hair": (0.52, 0.35, 2.0, 0.02), "back": (0.62, 0.05, 2.0, -0.12)}   # face openings of cast.py: up = a - b |x|^p, cut at forward = f
STEEL_SOFT, EYE, LENS = "#6C6AA8", "#1C1845", "#17BFE0"


# ---------------------------------------------------------------- shapes that only runners need

def soft(m, size, loc, colour, roundness=0.3, level=1, taper=None, rot=(0, 0, 0), glow=0.0):
    """kit.soft with fewer points. size and loc in F order: width, height, depth. level 0 keeps the 24 corners of the cut box, laid on the final surface."""
    bm = kit._cube((size[0], size[2], size[1]), taper)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(max(roundness, 0.02), 0.49) * min(size), offset_type="OFFSET", segments=1, profile=0.5, affect="EDGES", clamp_overlap=True)
    me = bpy.data.meshes.new("tmp")
    bm.to_mesh(me)
    n = len(bm.verts)
    cage = [tuple(q.vertices) for q in me.polygons]
    bm.free()
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    sub = ob.modifiers.new("s", "SUBSURF")
    sub.levels = sub.render_levels = 1
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    pts = [v.co.copy() for v in ev.vertices]
    faces = [tuple(q.vertices) for q in ev.polygons] if level else cage
    pts = pts if level else pts[:n]
    ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
    first = len(m.t)
    with m.push(loc, rot):
        ids = [m.point(p.x, p.z, -p.y) for p in pts]
        for f in faces:
            for k in range(1, len(f) - 1):
                m.tri(ids[f[0]], ids[f[k]], ids[f[k + 1]], colour, glow)
    return first, len(m.t)


def outward(m, first, centre):
    """Turn the triangles added since `first` so that they look away from a point (for shapes that are round about it)."""
    c = m.stack[-1] @ Vector(centre)
    for i in range(first, len(m.t)):
        a, b, d = (Vector(m.p[k]) for k in m.t[i])
        if (b - a).cross(d - a).dot((a + b + d) / 3 - c) < 0:
            m.t[i] = (m.t[i][0], m.t[i][2], m.t[i][1])


class Skin:
    """The surface of a part, to lay other parts on it. Coordinates of the space that is open on the mesh's stack."""

    def __init__(self, m, first, last):
        used = sorted({i for t in m.t[first:last] for i in t})
        at = {i: k for k, i in enumerate(used)}
        self.inv = m.stack[-1].inverted()
        self.tree = BVHTree.FromPolygons([self.inv @ Vector(m.p[i]) for i in used], [tuple(at[i] for i in t) for t in m.t[first:last]])

    def hit(self, x, y, out=0.0, side=1):
        """Point straight behind (x, y) seen from the front (side 1) or the back (-1), moved out along the normal."""
        p, n, *_ = self.tree.ray_cast(Vector((x, y, 3 * side)), Vector((0, 0, -side)))
        if p is None:
            p, n, *_ = self.tree.find_nearest(Vector((x, y, 0.2 * side)))
        return p + n * out

    def around(self, angle, y, out=0.0):
        """Point on the surface at this height in a direction round the y axis."""
        d = Vector((math.sin(angle), 0, math.cos(angle)))
        p, n, *_ = self.tree.ray_cast(Vector((0, y, 0)) + d * 3, -d)
        return p + d * out


def spot(m, skin, x, y, rx, ry, colour, n=10, dome=0.0, out=0.006, glow=0.0, shape=None):
    """Oval on a surface. dome: height of its middle. shape: (key, "hide" or "show"): it sinks when the key is on, or comes up only then."""
    rings = [(1.0, 0.0), (0.55, 0.8)] if dome > 0.004 else [(1.0, 0.0)]
    ids = []
    deep = -0.05

    def put(px, py, o):
        up, down = skin.hit(px, py, o), skin.hit(px, py, deep)
        a, b = (up, down) if not shape or shape[1] == "hide" else (down, up)
        i = m.point(*a)
        if shape:
            m.key(shape[0], i, *b)
        return i
    for q, h in rings:
        ids.append([put(x + rx * q * math.cos(2 * math.pi * k / n), y + ry * q * math.sin(2 * math.pi * k / n), out + dome * h) for k in range(n)])
    if len(ids) > 1:
        m._band(ids[0], ids[1], colour, glow)
    c = put(x, y, out + dome)
    m._band(ids[-1], [c] * n, colour, glow)


def ribbon_on(m, skin, pts, width, colour, out=0.008, shape=None, side=1, glow=0.0):
    """Flat band on a surface along points (x, y)."""
    row = []
    for i, (x, y) in enumerate(pts):
        a, b = pts[max(i - 1, 0)], pts[min(i + 1, len(pts) - 1)]
        d = Vector((b[0] - a[0], b[1] - a[1])).normalized()
        w = width / 2
        pair = []
        for s in (1, -1):
            px, py = x - d.y * w * s, y + d.x * w * s
            up, down = skin.hit(px, py, out, side), skin.hit(px, py, -0.05, side)
            q, r = (up, down) if not shape or shape[1] == "hide" else (down, up)
            k = m.point(*q)
            if shape:
                m.key(shape[0], k, *r)
            pair.append(k)
        row.append(pair)
    for a, b in zip(row, row[1:]):
        m.quad(*((a[1], b[1], b[0], a[0]) if side > 0 else (a[0], b[0], b[1], a[1])), colour, glow)


def rim(kind, brow, low):
    """Edge of a face opening on the unit sphere (F axes), once round: the brow from the right to the left side, then down under the chin and back."""
    a, b, p, f = BROW[kind]
    up = lambda x: a - b * abs(x) ** p
    xm = 0.0
    while xm < 1 and xm * xm + up(xm) ** 2 + f * f < 1:
        xm += 0.002
    out = []
    for i in range(brow + 1):
        x = -xm + 2 * xm * i / brow
        out.append(Vector((x, up(x), max(math.sqrt(max(0.0, 1 - x * x - up(x) ** 2)), f))).normalized())
    a0, r = math.atan2(up(xm), xm), math.sqrt(1 - f * f)
    for k in range(1, low):
        t = a0 + (-math.pi - 2 * a0) * k / low
        out.append(Vector((r * math.cos(t), r * math.sin(t), f)))
    return out


def shell(m, edge, radius, centre, scale, colour, rings=5, lining=None):
    """Round cover from a rim to the back of the head. lining: colour of the band that closes the gap to the face."""
    first = len(m.t)
    pole = Vector((0, 0.25, -1)).normalized()
    sc = Vector(scale) * radius
    ring = lambda t: [m.point(*(Vector(centre) + Vector([v * q for v, q in zip(d.slerp(pole, t), sc)]))) for d in edge]
    rows = [ring(k / rings) for k in range(rings)]
    for a, b in zip(rows, rows[1:]):
        m._band(a, b, colour, 0.0)
    c = m.point(*(Vector(centre) + Vector([v * q for v, q in zip(pole, sc)])))
    m._band(rows[-1], [c] * len(edge), colour, 0.0)
    outward(m, first, centre)
    if lining:
        first = len(m.t)
        o = [m.point(*(Vector(centre) + Vector([v * q for v, q in zip(d, sc)]))) for d in edge]
        i = [m.point(*(Vector(centre) + Vector([v * q * 0.80 for v, q in zip(d, sc)]) - Vector((0, 0, 0.02)))) for d in edge]
        m._band(o, i, lining, 0.0)
        for k in range(first, len(m.t)):                                         # it looks forwards
            a, b, d = (Vector(m.p[q]) for q in m.t[k])
            if (b - a).cross(d - a).z < 0:
                m.t[k] = (m.t[k][0], m.t[k][2], m.t[k][1])


def rim_line(edge, radius, centre, scale, out=1.0):
    return [tuple(c + v * q * radius * out for c, v, q in zip(centre, d, scale)) for d in edge]


def fluff(m, r, loc, colour, scale=(1, 1, 1), segs=7, rings=4, seed=0):
    """Lumpy ball: poms, muffs, fur."""
    with m.push(loc, (0, 40 * seed, 0), scale):
        prev = [m.point(0, -r, 0)] * segs
        for k in range(1, rings):
            a = -math.pi / 2 + math.pi * k / rings
            bump = lambda i: r * (1.04 if (i + k) % 2 else 0.93)
            now = [m.point(bump(i) * math.cos(a) * math.sin(2 * math.pi * (i + 0.5 * (k % 2)) / segs), bump(i) * math.sin(a), bump(i) * math.cos(a) * math.cos(2 * math.pi * (i + 0.5 * (k % 2)) / segs)) for i in range(segs)]
            m._band(prev, now, colour, 0.0)
            prev = now
        m._band(prev, [m.point(0, r, 0)] * segs, colour, 0.0)


def limb(m, start, axis, up, profile, sides, end_colour=None):
    """Round limb along an axis. profile: [(distance, radius, colour of the band that starts here)]; radius 0 closes it."""
    first = len(m.t)
    axis, up = Vector(axis), Vector(up)
    side = axis.cross(up)
    rows = []
    for d, r, _ in profile:
        c = Vector(start) + axis * d
        rows.append([m.point(*c)] * sides if r == 0 else [m.point(*(c + up * (r * math.cos(2 * math.pi * k / sides)) + side * (r * math.sin(2 * math.pi * k / sides)))) for k in range(sides)])
    for (_, _, col), a, b in zip(profile, rows, rows[1:]):
        m._band(a, b, col, 0.0)
    # outwards: away from the axis, or along it at the ends
    inv = m.stack[-1].inverted()
    for i in range(first, len(m.t)):
        a, b, c = (inv @ Vector(m.p[k]) for k in m.t[i])
        mid = (a + b + c) / 3 - Vector(start)
        t = mid.dot(axis)
        away = (mid - axis * t).normalized() + axis * (0.8 if t > profile[-1][0] - 0.03 else -0.8 if t < profile[0][0] + 0.03 else 0)
        if (b - a).cross(c - a).dot(away) < 0:
            m.t[i] = (m.t[i][0], m.t[i][2], m.t[i][1])


def goggle(m, x, y, z, r, tilt, frame, segs, lens=LENS):
    """One round glass on a band, looking forwards and a little up."""
    with m.push((x, y, z), (90 - tilt, 0, 0)):
        b = m.lathe([(r * 0.96, -0.035), (r, 0.018), (r * 0.80, 0.036)], segs, frame)
        m.fan([m.point(r * 0.80 * math.sin(2 * math.pi * i / segs), 0.031, r * 0.80 * math.cos(2 * math.pi * i / segs)) for i in range(segs)], lens, own=False)
        return b


# ---------------------------------------------------------------- weights

def chain(axis, start, sign, bones, joints, half):
    """Weights along one axis of the T-pose: bones[k + 1] takes over from bones[k] at joints[k] (design metres from start)."""
    def rule(p):
        return H.clean_weights(H.chain_weights((p[axis] / K - start) * sign, bones, joints, half))
    return rule


def torso_rule(p):
    return H.clean_weights(H.chain_weights(p.y / K, ("Hips", "Spine", "Chest"), (0.585, 0.80), (0.02, 0.10)))


HEAD_ONLY = {"Head": 1.0}


# ---------------------------------------------------------------- parts

def shoe(m, side, colours, detail=0, loose=False):
    """Big sneaker, sole on the ground, toe forwards. colours: upper, toe, heel, sole, light of the sole. Origin: the ankle, moved to the middle of the leg."""
    upper, toe, heel, sole, glow = colours                                       # detail: 0 Tavi, 1 crew near, 2 crew far
    slot = lambda n: setattr(m, "slot", float(n))
    slot(3)
    if detail == 2:
        m.box((0.24, 0.09, 0.44), (0, 0.045, 0.065), sole, 0.0, glow=glow)
    elif detail == 1:
        m.box((0.245, 0.10, 0.445), (0, 0.05, 0.065), sole, 0.05, edge=0.012)
    else:
        m.box((0.245, 0.055, 0.445), (0, 0.0275, 0.065), sole, 0.05, glow=glow, edge=0.010)
        slot(-1)
        m.box((0.232, 0.05, 0.430), (0, 0.078, 0.065), "white", 0.05, bottom=False, edge=0.012)
    # upper: rings that shrink from the welt to the ankle. Points at the same angle everywhere, so the colours end at clean lines.
    n = (12, 8, 8)[detail]
    levels = ([(0.092, 0.112, 0.285, -0.132), (0.132, 0.117, 0.290, -0.145), (0.176, 0.104, 0.225, -0.142), (0.208, 0.092, 0.120, -0.134), (0.224, 0.108, 0.094, -0.136), (0.264, 0.106, 0.086, -0.131)],
              [(0.090, 0.112, 0.280, -0.132), (0.140, 0.116, 0.284, -0.145), (0.196, 0.094, 0.140, -0.138), (0.226, 0.110, 0.092, -0.138), (0.266, 0.106, 0.084, -0.130)],
              [(0.088, 0.113, 0.270, -0.128), (0.150, 0.106, 0.235, -0.134), (0.205, 0.092, 0.110, -0.130), (0.255, 0.100, 0.080, -0.124)])[detail]
    first = len(m.t)
    rows = []
    for y, w, f, b in levels:
        mid, half = (f + b) / 2, (f - b) / 2
        ring = []
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            s, c = math.sin(a), math.cos(a)
            e = 0.78                                                             # squarer than an oval
            ring.append(m.point(math.copysign(abs(s) ** e, s) * w, y, mid + math.copysign(abs(c) ** e, c) * half))
        rows.append(ring)
    for lv, (a, b) in enumerate(zip(rows, rows[1:])):
        for k in range(n):
            j, ang = (k + 1) % n, 360 * (k + 1) / n % 360
            front, back = ang < 62 or ang > 298, 118 < ang < 242
            collar = lv >= (3, 2, 2)[detail]
            kind = 1 if collar or (front and lv <= 1) else 2 if back else 0
            if collar and back:
                kind = 2
            slot(kind)
            m.quad(a[k], a[j], b[j], b[k], (upper, toe, heel)[kind])
    slot(1)
    m.fan(rows[-1], "ink" if loose else toe, own=True)
    outward(m, first, (0, 0.14, 0.03))
    slot(-1)
    if detail == 0:
        for i in range(3):                                                       # laces on the instep
            y, z = 0.182 + 0.017 * i, 0.196 - 0.040 * i
            with m.push((0, y, z), (28, 0, 0)):
                p = [m.point(x, h, d) for x, h, d in ((-0.066, 0.0, 0.011), (0.066, 0.0, 0.011), (0.058, 0.022, 0.0), (-0.058, 0.022, 0.0), (0.066, 0.0, -0.011), (-0.066, 0.0, -0.011))]
                m.quad(p[0], p[1], p[2], p[3], "ink"); m.quad(p[3], p[2], p[4], p[5], "ink")
    if detail < 2:
        for i in range(3):                                                       # chevrons under the sole: the chase camera sees them on every step
            z = -0.045 + 0.11 * i
            pts = [m.point(x, -0.002, d) for x, d in ((-0.088, z), (-0.088, z - 0.036), (0, z + 0.052), (0, z + 0.016), (0.088, z), (0.088, z - 0.036))]
            for a, b, c, d in ((0, 1, 3, 2), (2, 3, 5, 4)):
                m.quad(pts[a], pts[b], pts[c], pts[d], "orange")
            if (Vector(m.p[m.t[-1][1]]) - Vector(m.p[m.t[-1][0]])).cross(Vector(m.p[m.t[-1][2]]) - Vector(m.p[m.t[-1][0]])).y > 0:
                for q in range(len(m.t) - 4, len(m.t)):
                    m.t[q] = (m.t[q][0], m.t[q][2], m.t[q][1])


def shoes(m, wide, colours, detail=0):
    for side, s in (("Left", 1), ("Right", -1)):
        m.bones = chain(2, 0.0, 1, (side + "Foot", side + "Toes"), (0.15,), (0.03,))
        with m.push((LEG_X * (0.5 + 0.5 * wide) * s, 0, 0)):
            shoe(m, side, colours, detail)


def body(m, jacket, trousers, cuff, wide, far, skin_colour, slim=False):
    """Trunk, arms, legs and head without anything worn on it. Returns the surfaces of the trunk and the head."""
    deep = 0.4 + 0.6 * wide
    m.bones = torso_rule
    with m.push((0, SPINE, 0)):
        a, b = soft(m, (0.5 * wide, 0.5, 0.4 * deep), (0, 0.22, 0), jacket, 0.42, 0 if far else 1, (0.92, 0.9))
        trunk = Skin(m, a, b)
        soft(m, (0.50 * wide, 0.105, 0.405 * deep), (0, 0.01, 0), trousers, 0.45, 0)
    n = 6 if far else 7 if slim else 8
    for side, s in (("Left", 1), ("Right", -1)):
        m.bones = chain(0, ARM_X * wide * s, s, (side + "UpperArm", side + "LowerArm", side + "Hand"), (UPPER, UPPER + LOWER - 0.01), (0.045, 0.02))
        full = [(-0.066, 0, jacket), (-0.045, 0.060, jacket), (0.0, 0.087, jacket), (0.10, 0.089, jacket), (0.17, 0.083, jacket), (0.292, 0.080, jacket),
                (0.296, 0.098, "white"), (0.334, 0.098, "white"), (0.340, 0.070, "ink"), (0.372, 0.092, "ink"), (0.418, 0.084, "ink"), (0.456, 0.046, "ink"), (0.472, 0, "ink")]
        few = [(-0.05, 0, jacket), (0.0, 0.085, jacket), (0.17, 0.083, jacket), (0.30, 0.088, "white"), (0.335, 0.090, "ink"), (0.41, 0.090, "ink"), (0.472, 0, "ink")]
        limb(m, (ARM_X * wide * s, SHOULDER, 0), (s, 0, 0), (0, 1, 0), few if far else full, n)
        m.bones = chain(1, HIP, -1, (side + "UpperLeg", side + "LowerLeg"), (HIP - KNEE,), (0.05,))
        full = [(-0.04, 0.080, trousers), (0.03, 0.111, trousers), (0.13, 0.112, trousers), (0.20, 0.103, trousers), (0.27, 0.099, trousers), (0.338, 0.098, trousers),
                (0.342, 0.119, cuff), (0.386, 0.119, cuff), (0.392, 0.080, cuff)]
        few = [(-0.03, 0.10, trousers), (0.20, 0.104, trousers), (0.34, 0.110, cuff), (0.39, 0.105, cuff)]
        limb(m, (LEG_X * (0.5 + 0.5 * wide) * s, HIP, 0), (0, -1, 0), (0, 0, 1), few if far else full, n)
    m.bones = HEAD_ONLY
    with m.push((0, HEAD, 0)):
        a, b = soft(m, (0.66, 0.56, 0.60), (0, 0.26, 0), skin_colour, 0.44, 0 if far else 1)
        head = Skin(m, a, b)
        face(m, head, skin_colour, far)
    return trunk, head


def face(m, skin, colour, far):
    if far:
        for s in (1, -1):
            spot(m, skin, 0.122 * s, 0.235, 0.052, 0.072, EYE, 6, 0, 0.012)
        return
    nose = "#7A4A32" if colour == "#8F5B3E" else C.mix(C.colour_table()["skin2"], colour, 0.25)
    for s in (1, -1):
        spot(m, skin, 0.122 * s, 0.235, 0.052, 0.077, EYE, 10, 0.014, 0.004, shape=("dizzy", "hide"))
        spot(m, skin, 0.122 * s + 0.017, 0.268, 0.019, 0.021, "white", 6, 0, 0.023, 0.5, shape=("dizzy", "hide"))
        spot(m, skin, 0.205 * s, 0.135, 0.045, 0.033, "rose", 8, 0, 0.007)
        ribbon_on(m, skin, [(0.122 * s + 0.0095 * a * math.cos(a), 0.235 + 0.0095 * a * math.sin(a)) for a in (0.6, 1.6, 2.6, 3.6, 4.6, 5.6, 6.6, 7.6)], 0.024, EYE, 0.010, ("dizzy", "show"))
    spot(m, skin, 0, 0.175, 0.028, 0.027, nose, 6, 0.024, 0.0)
    ribbon_on(m, skin, [(0.075 * u, 0.085 + 0.033 * u * u) for u in (-1, -0.6, -0.2, 0.2, 0.6, 1)], 0.024, "brown", 0.007, ("open", "hide"))
    spot(m, skin, 0, 0.095, 0.074, 0.050, "brown", 10, 0, 0.007, shape=("open", "show"))
    spot(m, skin, 0, 0.076, 0.040, 0.021, "coral", 8, 0, 0.012, shape=("open", "show"))


def tavi():
    """{object: mesh}. Yellow jacket, white helmet with the pink fin, goggles, scarf and the light pack: only he wears these."""
    out = {}
    m = out["Body"] = S.Mesh()
    m.push(scale=K)
    trunk, _ = body(m, "jacket", "indigo", "jacket", 1.0, False, C.colour_table()["skin"])
    m.bones = torso_rule
    with m.push((0, SPINE, 0)):
        ribbon_on(m, trunk, [(0, 0.075 + 0.0725 * i) for i in range(5)], 0.030, "white", 0.011)
        for s in (1, -1):
            ribbon_on(m, trunk, [(s * (0.095 + 0.07 * i / 4), 0.078 + 0.071 * i) for i in range(5)], 0.046, "white", 0.011)
        m.torus(0.175, 0.075, "pink", (0, 0.47, 0), segs=14, sides=6, scale=(1, 0.85, 0.95))
        m.ball(0.085, (0, 0.46, -0.2), "pink", 8, 5, (1.1, 0.9, 0.8))
    m.bones = HEAD_ONLY
    with m.push((0, HAT, 0)):
        edge, sc, centre = rim("helmet", 12, 10), (0.98, 0.93, 0.97), (0, 0.045, -0.035)
        shell(m, edge, 0.385, centre, sc, "white", 5, "white")
        m.tube(rim_line(edge, 0.385, centre, sc), 0.027, "ink", 4, closed=True)
        for s in (1, -1):
            with m.push((0.362 * s, -0.02, -0.03), (0, 0, -90 * s)):
                m.lathe([(0.112, -0.03), (0.115, 0.022), (0.090, 0.046), (0.045, 0.048), (0.045, 0.056), (0, 0.058)], 12, ["aqua", "aqua", "aqua", "jacket", "jacket"])
            goggle(m, 0.135 * s, 0.200, 0.318, 0.115, 18, "ink", 12)
        m.torus(0.372, 0.030, "ink", (0, 0.17, -0.03), (12, 0, 0), 18, 5, (1.02, 1, 1.0), flat=1.6)
        pts = [(y, z if z < 0.35 else 0.35 + (z - 0.35) * 1.13) for y, z in FIN]
        with m.push((0, 0, 0), (0, 90, 0)):                                      # outline in the plane of height and depth; design y (back) = local +x after the turn
            t = 0.06
            ring = lambda inset, z: [m.point(x, y, z) for x, y in shrink(pts, inset)]
            f0, f1, b1, b0 = ring(0.030, t), ring(0.0, t - 0.028), ring(0.0, -t + 0.028), ring(0.030, -t)
            start = len(m.t)
            m.loops([f0, f1, b1, b0], "pink")
            m._poly(f0, "pink", False, 0.0) if area(pts) > 0 else m._poly(f0[::-1], "pink", False, 0.0)
            m._poly(b0, "pink", True, 0.0) if area(pts) > 0 else m._poly(b0[::-1], "pink", True, 0.0)
            if area(pts) > 0:                                                    # the bands run the other way round for this outline
                for i in range(start, start + 6 * len(pts)):
                    m.t[i] = (m.t[i][0], m.t[i][2], m.t[i][1])
    m = out["Pack"] = S.Mesh()
    m.push(scale=K)
    m.bones = torso_rule
    with m.push((0, SPINE, 0)):
        with m.push((0, 0.18, -0.225), (-90, 0, 0)):
            m.box((0.30, 0.15, 0.32), (0, 0, 0), "ink", 0.05, top="ink", bottom=False)
        for i in range(3):
            m.slot = 4.0 + i
            m.box((0.20, 0.048, 0.026), (0, 0.085 + 0.09 * i, -0.306), "aqua", 0.0, glow=0.65)
            m.slot = -1.0
    m = out["Scarf"] = S.Mesh()
    m.push(scale=K)
    m.bones = {"Chest": 1.0}
    with m.push((0, SPINE, 0)):
        for k, s in enumerate((1, -1)):
            rest, fly = scarf(s, k, 0.05), scarf(s, k, 1.0)
            rows = []
            for i, (a, b) in enumerate(zip(rest, fly)):
                m.data = (i / (len(rest) - 1), 0.0)
                row = []
                for p, q in zip(a, b):
                    v = m.point(*p); m.key("stream", v, *q); row.append(v)
                rows.append(row)
            m.loops(rows, "pink", caps=(None, "pink"))
    m = out["Shoes"] = S.Mesh()
    m.data = (-1.0, 0.0)                                                         # welt, laces and chevrons keep their colour in every pair
    m.push(scale=K)
    shoes(m, 1.0, ("white", "aqua", "aqua", "amber", 0.45))
    return out


def scarf(s, k, t):
    """Sections of one scarf tail (cast.scarf_tails) at t 0 hanging .. 1 streaming: four corners each. F axes, trunk space."""
    out, n, phase = [], 9, 0.1
    length = 0.55 + 0.95 * t
    mids = []
    for i in range(n):
        u = i / (n - 1)
        wave = math.sin(u * 5.2 + phase * 2 * math.pi + k * 1.7) * 0.09 * u * (0.4 + t)
        mids.append(Vector((0.07 * s + s * 0.16 * u * (0.4 + t), 0.47 - length * u * (1 - 0.8 * t) + wave + 0.05 * math.sin(u * 3), -(0.2 + length * u * (0.18 + 0.82 * t)))))
    for i, q in enumerate(mids):
        d = (mids[min(i + 1, n - 1)] - mids[max(i - 1, 0)]).normalized()
        w, across = (0.15 + 0.10 * i / (n - 1)) / 2, Vector((1, 0, 0))
        up = across.cross(d).normalized() * 0.014
        out.append([q + across * w + up, q - across * w + up, q - across * w - up, q + across * w - up])
    return out


def area(pts):
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(pts, pts[1:] + pts[:1])) / 2


def shrink(pts, inset):
    """Outline moved inwards."""
    if inset == 0:
        return pts
    out, sign = [], 1 if area(pts) > 0 else -1
    for i, p in enumerate(pts):
        a, b = Vector(pts[i - 1]), Vector(pts[(i + 1) % len(pts)])
        q = Vector(p)
        u, v = (q - a).normalized(), (b - q).normalized()
        n = (Vector((-u.y, u.x)) + Vector((-v.y, v.x))) * sign
        n = n / max(n.length_squared / 2, 0.35)
        out.append(tuple(q + n * inset))
    return out


def emblem(m, look, far):
    """The crew sign in a cream key frame on the back. Shapes of glyphs.py, drawn as strokes. The space is the trunk's, turned to the back."""
    cut = lambda w, h, c: [(x * (w - i), y * (w - j)) for x, y, i, j in ((1, -1, 0, c), (1, 1, 0, c), (1, 1, c, 0), (-1, 1, c, 0), (-1, 1, 0, c), (-1, -1, 0, c), (-1, -1, c, 0), (1, -1, c, 0))]
    if far:
        for size, z, col in ((0.175, 0.030, "ink"), (0.145, 0.040, "cream")):
            p = [m.point(x * size, y * size, z) for x, y in ((1, -1), (1, 1), (-1, 1), (-1, -1))]
            m.quad(*p, col)
    else:
        with m.push((0, 0, 0.012)):
            f, b = [m.point(*q, 0.026) for q in cut(0.170, 0.170, 0.06)], [m.point(*q, -0.02) for q in cut(0.178, 0.178, 0.06)]
            m.loops([b, f], "ink"); m.fan(f, "ink", own=True)
            f, b = [m.point(*q, 0.040) for q in cut(0.142, 0.142, 0.045)], [m.point(*q, 0.020) for q in cut(0.148, 0.148, 0.045)]
            m.loops([b, f], "cream"); m.fan(f, "cream", own=True)
    s, z = 0.29 / 8, 0.046 if far else 0.0555
    at = lambda q, h: m.point((q[0] - 4) * s, (q[1] - 4) * s, z + h)

    def draw(e, colour, h):
        if e[0] == "-":
            return draw(e[1], "cream", h + 0.002)
        if e[0] == "d":
            n = 6 if far else 8
            m.fan([at((e[1] + e[3] * math.cos(2 * math.pi * i / n), e[2] + e[3] * math.sin(2 * math.pi * i / n)), h) for i in range(n)], colour, own=False)
        elif e[0] == "f":
            pts = e[2] if area(e[2]) > 0 else e[2][::-1]
            m._poly([at(q, h) for q in shrink(pts, -e[1] * 0.8)], colour, False, 0.0)
        else:
            pts, w = e[2], e[1] / 2
            most = 4 if far else 7
            if len(pts) > most:
                pts = [pts[round(i * (len(pts) - 1) / (most - 1))] for i in range(most)]
            rows = []
            for i, p in enumerate(pts):
                a, b = Vector(pts[max(i - 1, 0)]), Vector(pts[min(i + 1, len(pts) - 1)])
                d = (b - a).normalized()
                q = Vector(p) + d * (w * 0.7 if i == len(pts) - 1 else -w * 0.7 if i == 0 else 0)
                fat = w
                if 0 < i < len(pts) - 1:
                    fat = w / max(d.dot((b - Vector(p)).normalized()), 0.5)
                rows.append((at((q.x + d.y * fat, q.y - d.x * fat), h), at((q.x - d.y * fat, q.y + d.x * fat), h)))
            for a, b in zip(rows, rows[1:]):
                m.quad(a[0], b[0], b[1], a[1], colour)
    signs = next(v for v in vars(G).values() if isinstance(v, dict) and "bax" in v and isinstance(v["bax"], list))
    for k, e in enumerate(signs[look]):
        draw(e, "ink", 0.0004 * k)


def crew(look):
    c = CREW[look]
    jacket, wide = c["jacket"], c["wide"]
    skin = c["skin"] if c["skin"].startswith("#") else C.colour_table()[c["skin"]]
    kind, col, col2 = c["hat"]
    dark = C.colour_table()[c["trim"]] if "trim" in c else C.mix(jacket, C.COLOURS["ink"], 0.22)
    out = {}
    for name, far in (("Body", False), ("BodyFar", True)):
        m = out[name] = S.Mesh()
        m.push(scale=K)
        trunk, _ = body(m, jacket, "indigo", dark if "trim" in c else jacket, wide, far, skin, True)
        m.bones = torso_rule
        back = 0.2 * (0.4 + 0.6 * wide)
        with m.push((0, SPINE, 0)):
            collar = col2 if kind in ("earflap", "bobble") else dark
            m.torus(0.17, 0.068, collar, (0, 0.46, 0), segs=8 if far else 12, sides=4 if far else 5, scale=(1.05, 0.95, 1.16 if "hood" in kind else 1.0))   # clear of the neck piece of a hood in front
            if not far:
                ribbon_on(m, trunk, [(0, 0.075 + 0.0725 * i) for i in range(5)], 0.030, "white", 0.013)
                for y in (0.12, 0.29):                                           # quilt seams
                    a = [m.point(*trunk.around(2 * math.pi * i / 12, y - 0.009, 0.005)) for i in range(12)]
                    b = [m.point(*trunk.around(2 * math.pi * i / 12, y + 0.009, 0.005)) for i in range(12)]
                    m._band(a, b, dark, 0.0)
                if "trim" in c:
                    soft(m, (0.52 * wide, 0.08, 0.42 * (0.4 + 0.6 * wide)), (0, 0.06, 0), c["trim"], 0.45, 0)
            with m.push((0, 0.22, -back), (0, 180, 0)):
                emblem(m, look, far)
        shoes(m, wide, ("ink", "ink", STEEL_SOFT, "cream", 0.0), 2 if far else 1)
        m.slot = -1.0
        m.bones = HEAD_ONLY
        with m.push((0, HAT, 0)):
            HATS[kind](m, S.hexa(col), S.hexa(col2), c["hair"], far)
        m.slot = -1.0
    return out


# ---------------------------------------------------------------- winter headgear (cast.headgear); space: the middle of the head

def hair_shell(m, colour, far, kind="hair", rings=4):
    edge = rim(kind, 6 if far else 8, 5 if far else 7)
    shell(m, edge, 0.357, (0, 0.03, -0.03), (1.0, 0.94, 1.0), colour, 3 if far else rings, colour if kind == "hair" and not far else None)


def dome(m, r, colour, far, loc, tilt, low=0.0, high=1.0):
    prof = [(r * math.cos(math.radians(a)), r * high * math.sin(math.radians(a))) for a in ((low, 45) if far else (low, 28, 55, 76))] + [(0, r * high)]
    m.lathe(prof, 10 if far else 14, colour, loc, (tilt, 0, 0))


def hat_earmuffs(m, col, col2, hair, far):
    hair_shell(m, hair, far)
    with m.push((0, 0.02, -0.02), (90, 0, 0)):                                   # half a ring from ear to ear over the top
        n = 6 if far else 12
        m.tube([(0.40 * math.cos(math.pi * i / n), 0, -0.40 * math.sin(math.pi * i / n)) for i in range(n + 1)], 0.042, col2, 3 if far else 4, caps=False, flat=1.7)
    for s in (1, -1):
        fluff(m, 0.175, (0.40 * s, -0.04, -0.03), col, (0.72, 1.06, 1.06), 6 if far else 8, 3 if far else 4, s + 1)
        if not far:
            with m.push((0.50 * s, -0.04, -0.03), (0, 0, -90 * s)):
                m.lathe([(0.10, 0.0), (0.10, 0.03), (0.075, 0.048), (0, 0.048)], 10, col2)
    curls = ((0.0, -0.14, -0.33, 0.13), (0.14, -0.2, -0.28, 0.10), (-0.14, -0.2, -0.28, 0.10), (0.06, 0.27, 0.24, 0.10), (-0.10, 0.28, 0.22, 0.09))
    for x, y, z, r in curls[:1] if far else curls:
        m.ball(r, (x, y, z), hair, 6, 4, (1, 0.9, 0.8))


def hat_bobble(m, col, col2, hair, far):
    hair_shell(m, hair, far, "back", 3)
    ribbed(m, [(0.388, 0.02), (0.350, 0.20), (0.255, 0.335), (0.12, 0.405), (0, 0.42)], col, far, (0, 0.05, -0.03), -11)
    m.torus(0.365, 0.075, col2, (0, 0.07, -0.03), (-11, 0, 0), 10 if far else 16, 4 if far else 5, (1.02, 1, 1), flat=1.15)
    fluff(m, 0.175, (0, 0.53, -0.05), col2, (1, 1, 1), 6 if far else 8, 3 if far else 5, 1)
    if not far:
        for s in (1, -1):
            m.tube([(0.36 * s, 0.0, -0.02), (0.405 * s, -0.14, -0.03), (0.39 * s, -0.27, 0.0)], 0.022, col2, 3, caps=False)
            fluff(m, 0.062, (0.39 * s, -0.31, 0.0), col2, (1, 1, 1), 5, 3, 2)


def ribbed(m, prof, col, far, loc, tilt, lean=0.0):
    """Knitted cap: stripes of the wool as every third column in a darker tone."""
    segs = 10 if far else 18
    with m.push(loc, (tilt, 0, 0)):
        rows = []
        for r, h in (prof[::2] + ([] if prof[::2][-1] == prof[-1] else [prof[-1]]) if far else prof):
            z = -lean * max(0.0, h - 0.25) ** 2
            rows.append([m.point(0, h, z)] * segs if r == 0 else [m.point(r * math.sin(2 * math.pi * i / segs), h, z + r * math.cos(2 * math.pi * i / segs)) for i in range(segs)])
        dark = C.mix(col, C.COLOURS["ink"], 0.30)
        for a, b in zip(rows, rows[1:]):
            for i in range(segs):
                j = (i + 1) % segs
                c = dark if not far and i % 3 == 0 else col
                if b[i] == b[j]:
                    m.tri(a[i], a[j], b[i], c)
                else:
                    m.quad(a[i], a[j], b[j], b[i], c)


def hat_tallpom(m, col, col2, hair, far):
    hair_shell(m, hair, far, "back", 3)
    ribbed(m, [(0.385, 0.0), (0.355, 0.17), (0.235, 0.48), (0.12, 0.70), (0, 0.80)], col, far, (0, 0.05, -0.03), -9, 0.30)
    m.torus(0.365, 0.082, col2, (0, 0.05, -0.03), (-11, 0, 0), 10 if far else 16, 4 if far else 5, (1.02, 1, 1), flat=1.15)
    m.torus(0.285, 0.036, col2, (0, 0.40, -0.10), (-9, 0, 0), 8 if far else 12, 3 if far else 4, flat=1.5)
    fluff(m, 0.165, (0, 0.90, -0.27), col2, (1, 1, 1), 6 if far else 8, 3 if far else 5)


def hat_earflap(m, col, col2, hair, far):
    hair_shell(m, hair, far)
    dome(m, 0.392, col, far, (0, 0.05, -0.03), -4, 6, 0.95)
    n = 9 if far else 18                                                         # fur: a thick lumpy ring, higher at the front
    pts = [(0.375 * math.sin(2 * math.pi * i / n), 0.105 + 0.045 * math.cos(2 * math.pi * i / n), -0.03 + 0.37 * math.cos(2 * math.pi * i / n)) for i in range(n)]
    m.tube(pts, [0.118 if i % 2 else 0.080 for i in range(n)] if not far else 0.095, col2, 3 if far else 5, closed=True)
    for s in (1, -1):
        soft(m, (0.13, 0.52, 0.36), (0.42 * s, -0.12, -0.05), col, 0.45, 0, rot=(0, 0, 9 * s))
        if far:
            m.box((0.12, 0.16, 0.38), (0.45 * s, -0.33, -0.05), col2)
        else:
            m.tube([(0.445 * s, 0.03, 0.115), (0.455 * s, -0.12, 0.135), (0.455 * s, -0.28, 0.095), (0.455 * s, -0.37, -0.05), (0.455 * s, -0.28, -0.195), (0.445 * s, -0.12, -0.22)],
                   [0.062, 0.074, 0.064, 0.082, 0.064, 0.060], col2, 5)


def hat_headband(m, col, col2, hair, far):
    hair_shell(m, hair, far)
    m.torus(0.365, 0.055, col, (0, 0.125, -0.03), (-8, 0, 0), 10 if far else 16, 4, (1.01, 1, 1), flat=1.7)
    locks = ((0.02, -0.08, 0.27, 0.175, 0.31, 14, 6, 0.12), (-0.15, -0.01, 0.23, 0.155, 0.23, 4, -22, 0.09), (0.17, 0.02, 0.22, 0.155, 0.25, 0, 28, 0.10),
             (0.03, 0.13, 0.26, 0.175, 0.26, -22, 6, 0.10), (-0.13, 0.19, 0.16, 0.150, 0.20, -44, -18, 0.07), (0.14, 0.21, 0.14, 0.150, 0.20, -48, 24, 0.08))
    for x, y, z, r, h, ax, ay, bend in locks[:4] if far else locks:              # windswept tuft; x, y, z in the axes of the design kit
        segs = 5
        prof = [(r, 0.05 * h), (0.86 * r, 0.6 * h), (0, 1.01 * h)] if far else [(0.9 * r, 0.0), (r, 0.28 * h), (0.80 * r, 0.70 * h), (0.42 * r, 0.96 * h), (0, 1.01 * h)]
        with m.push((x, z, -y), (ax, 0, -ay)):
            rows = [[m.point(bend * (q / h) ** 2, q, 0)] * segs if w == 0 else [m.point(bend * (q / h) ** 2 + w * math.sin(2 * math.pi * i / segs), q, w * math.cos(2 * math.pi * i / segs)) for i in range(segs)] for w, q in prof]
            for a, b in zip(rows, rows[1:]):
                m._band(a, b, hair, 0.0)
    for s in (1, -1):
        goggle(m, 0.132 * s, 0.200, 0.342, 0.112, 22, col2, 6 if far else 10)
        if not far:
            m.box((0.085, 0.20, 0.032), (0.07 * s, -0.09, -0.435), col, 0.0, rot=(-8, 0, 16 * s))
    if not far:
        m.box((0.16, 0.12, 0.09), (0, 0.02, -0.425), col, 0.03)


def hat_hood(m, col, col2, hair, far, muffs=False):
    edge, sc, centre = rim("hood", 8 if far else 12, 5 if far else 8), (1.0, 0.98, 1.0), (0, 0.03, -0.04)
    shell(m, edge, 0.405, centre, sc, col, 3 if far else 5, None if far else C.mix(col, C.COLOURS["ink"], 0.5))
    soft(m, (0.60, 0.24, 0.50), (0, -0.33, -0.05), col, 0.45, 0)
    line = rim_line(edge, 0.405, centre, sc)
    brow = line[:9 if far else 13]
    if muffs:
        m.tube(brow, [0.062 if i % 2 else 0.078 for i in range(len(brow))], col2, 3 if far else 5)
        for s in (1, -1):
            fluff(m, 0.17, (0.31 * s, 0.31, -0.06), col2, (1, 1, 0.72), 6 if far else 7, 3 if far else 4, s + 1)
            with m.push((0.31 * s, 0.31, 0.02), (90, 0, 0)):
                m.lathe([(0.085, 0.0), (0.085, 0.055), (0, 0.062)], 6 if far else 10, "#8E97F2")
        if not far:
            with m.push((0, 0.03, -0.06), (90, 0, 0)):
                m.tube([(0.412 * math.cos(math.radians(20 + 140 * i / 10)), 0, -0.412 * math.sin(math.radians(20 + 140 * i / 10))) for i in range(11)], 0.034, col2, 3, caps=False, flat=1.7)
        return
    m.tube(brow if far else line, 0.045, col2, 3 if far else 4, closed=not far)
    prof = [(0.27, 0.0), (0.12, 0.25), (0, 0.36)] if far else [(0.27, 0.0), (0.21, 0.12), (0.12, 0.25), (0.05, 0.34), (0, 0.36)]
    m.lathe(prof, 7 if far else 12, col, (0, 0.22, -0.20), (-58, 0, 0), (0.95, 1, 1))
    if not far:
        m.box((0.05, 0.46, 0.03), (0, 0.0, -0.442), col2, 0.0)


def hat_muffhood(m, col, col2, hair, far):
    hat_hood(m, col, col2, hair, far, True)


def hat_beret(m, col, col2, hair, far):
    hair_shell(m, hair, far)
    for x, y, z, r, sc in ((0.0, -0.18, -0.26, 0.20, (1.5, 1.0, 0.75)), (0.26, -0.2, -0.10, 0.15, (0.8, 1.3, 1.1)), (-0.26, -0.2, -0.10, 0.15, (0.8, 1.3, 1.1))):
        m.ball(r, (x, y, z), hair, 6 if far else 8, 3 if far else 5, sc)
    with m.push((0.05, 0.25, -0.05), (-12, 0, -17)):
        prof = [(0.33, -0.10), (0.525, 0.07), (0.38, 0.19), (0, 0.225)] if far else [(0.33, -0.10), (0.43, -0.01), (0.515, 0.055), (0.515, 0.105), (0.42, 0.178), (0.24, 0.215), (0.0, 0.225)]
        m.lathe(prof, 10 if far else 17, col)
        m.torus(0.335, 0.055, col2, (0, -0.10, 0), (0, 0, 0), 10 if far else 14, 4, flat=1.25)
        if not far:
            m.tube([(0, 0.20, 0), (0.005, 0.30, 0), (0.02, 0.325, 0)], [0.032, 0.026, 0], col, 4, caps=False)


HATS = {"earmuffs": hat_earmuffs, "bobble": hat_bobble, "tallpom": hat_tallpom, "earflap": hat_earflap, "headband": hat_headband, "hood": hat_hood, "muffhood": hat_muffhood, "beret": hat_beret}


# ---------------------------------------------------------------- files

def scale_of(look):
    """Size of the prefab against the skeleton: h of cast.CREW is the top of the head, which lies at 1.68 m x 0.91 in the file."""
    return 1.0 if look == "tavi" else CREW[look]["h"] / 1.68 / K


def build(look, path):
    S.gk.reset_scene()
    rig = H.build_rig(SPEC)
    for name, m in (tavi() if look == "tavi" else crew(look)).items():
        m.object(name, rig=rig)
    S.gk.export_fbx(str(path), {"ARMATURE", "MESH"})


def build_shoe(path):
    S.gk.reset_scene()
    m = S.Mesh()
    m.push(scale=K)
    shoe(m, "Left", ("white", "aqua", "aqua", "amber", 0.45), loose=True)
    m.w = [None] * len(m.p)
    m.object("shoe")
    S.export(path)


def yellow(h):
    r, g, b = C.rgb(h)
    return r > 200 and 120 < g < 215 and b < 90 and h != C.colour_table()["orange"]   # orange: the marks under every sole


def check(look, path):
    """Read the file again. Returns (faults, triangles, row for characters.json)."""
    name = Path(path).name
    bad, tris = S.common_checks(path, None, want_triangles=LIMITS["tavi" if look == "tavi" else "crew"])
    rig = bpy.data.objects["Armature"]
    if sorted(b.name for b in rig.data.bones) != sorted(H.BONES):
        bad.append(f"{name}: the bones differ from gk-humanoid-22")
    size = scale_of(look)
    lows, tops, colours = [], [], set()
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        me = ob.data
        groups = {g.index: g.name for g in ob.vertex_groups}
        for v in me.vertices:
            w = [(groups[g.group], g.weight) for g in v.groups if g.weight > 1e-4]
            if not 1 <= len(w) <= 4 or abs(sum(q for _, q in w) - 1) > 1e-3 or any(b not in H.BONES for b, _ in w):
                bad.append(f"{name}: {ob.name} point {v.index} has weights {w}"); break
        z = [(ob.matrix_world @ v.co).z for v in me.vertices]
        if ob.name in ("Body", "Shoes"):
            lows.append(min(z)); tops.append(max(z))
        if len(me.materials) != 1:
            bad.append(f"{name}: {ob.name} has {len(me.materials)} materials")
        for q in me.color_attributes[0].data:
            colours.add(C.hexed(q.color_srgb[:3]))
        wound = [q for q in me.polygons if q.normal.length < 0.5]
        if wound:
            bad.append(f"{name}: {ob.name} has faces without a direction")
    keys = {ob.name: sorted(k.name for k in ob.data.shape_keys.key_blocks if k.name != "Basis") for ob in bpy.data.objects if ob.type == "MESH" and ob.data.shape_keys}
    want = {"Body": ["dizzy", "open"], "Scarf": ["stream"]} if look == "tavi" else {"Body": ["dizzy", "open"]}
    if keys != want:
        bad.append(f"{name}: shape keys {keys}")
    if min(lows) < -0.0035 or min(lows) > 0.0015:
        bad.append(f"{name}: the soles are at {min(lows):.4f} m")
    if look == "tavi":
        helmet, top = 0.0, max(tops)
        for v in bpy.data.objects["Body"].data.vertices:                         # the helmet without the fin: beside the middle plane
            p = bpy.data.objects["Body"].matrix_world @ v.co
            if abs(p.x) > 0.075:
                helmet = max(helmet, p.z)
        height = (HAT + 0.045 + 0.385 * 0.93) * K
        if abs(height - 1.65) > 0.01 or abs(top - 1.83) > 0.02 or helmet > height + 0.02:
            bad.append(f"{name}: helmet {height:.3f} m, fin {top:.3f} m")
    else:
        height, top = 1.68 * K * size, max(tops) * size
        if abs(height - CREW[look]["h"]) > 0.01:
            bad.append(f"{name}: {height:.3f} m, wanted {CREW[look]['h']}")
        if any(yellow(h) for h in colours) or C.colour_table()["pink"] in colours:
            bad.append(f"{name}: a crew member wears yellow or pink: {[h for h in colours if yellow(h)]}")
    row = {"id": look, "file": Path(path).stem, "crewId": -1 if look == "tavi" else C.CREW_ORDER.index(look), "scale": size, "height": height, "top": top, "tagAnchor": top + 0.25,
           "chest": SPEC["chest_y"] * size, "far": 0 if look == "tavi" else 1}
    return bad, tris, row


def main():
    S.start(__file__)
    out, put, rest = C.options()
    looks = rest or ["tavi", *C.CREW_ORDER]
    bad, rows, total = [], [], {}
    for look in looks:
        path = out / ("char-tavi.fbx" if look == "tavi" else f"char-crew-{look}.fbx")
        bad += S.twice(lambda p, look=look: build(look, p), path)
        faults, tris, row = check(look, path)
        bad += faults
        rows.append(row)
        total[look] = tris
        print(f"{path.name}: {tris}, {row['height']:.2f} m, top {row['top']:.2f} m, scale {row['scale']:.4f}, {path.stat().st_size / 1024:.0f} KB")
    bad += S.twice(build_shoe, out / "shoe.fbx")
    faults, tris = S.common_checks(out / "shoe.fbx", 64, want_triangles={"shoe": 250})
    bad += faults
    print(f"shoe.fbx: {tris}")
    if not rest:
        table = C.write_json(out / "characters.json", {"schema": "speedrunner.characters/1", "skeleton": "gk-humanoid-22", "count": len(rows), "characters": rows})
        if not bad and put:
            src = [C.DESIGN_BLENDER / n for n in ("cast.py", "kit.py", "glyphs.py")] + [S.GK / "gk_humanoid.py"]
            for look in looks:
                f = out / ("char-tavi.fbx" if look == "tavi" else f"char-crew-{look}.fbx")
                C.install(f, C.ART / "Characters" / f.name)
                C.record(f.stem, C.ART / "Characters" / f.name, __file__, src, "mesh", sum(total[look].values()), S.BLENDER)
            C.install(out / "shoe.fbx", C.ART / "Models" / "shoe.fbx")
            C.record("shoe", C.ART / "Models" / "shoe.fbx", __file__, src, "mesh", tris["shoe"], S.BLENDER)
            C.install(table, C.DATA_ART / "characters.json")
            C.record("data-characters", C.DATA_ART / "characters.json", __file__, src, "data")
    C.finish(bad, "sr_runner_body")


if __name__ == "__main__":
    main()
