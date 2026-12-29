"""Script 7 of UNITY_PLAN.md section 7: Klonk, the wind-up goalkeeper of zone 2, and his eleven clips.

    blender -b --factory-startup -t 5 --python sr_klonk.py -- --out <staging folder> [--install]

Rebuilt with few triangles from the measures, colours and poses of docs/designs/speed-runner/source/blender/cast.py (klonk, KLONK_POSES). Two things differ:
the boots wear the one danger colour of the game (coral), and they are 1.6 m long as GDD.md and LEVEL_DESIGN.md 4.2 say, because that is what hits.

models/char-klonk.fbx: 13 bones under "Armature", every bone unturned in the rest pose, and two meshes whose points belong to one bone each (rigid parts):
"KlonkBoot", the stamping right boot, and "Klonk", everything else.
models/anim-klonk.fbx: one take, 30 frames a second, cut by clips-klonk.json (rows as in clips.json).

Everything is made in place, as KlonkClock.cs moves him: the clock gives the way over the ground and the height of a jump. It puts the body on the middle of the
ring, so in lift, stomp, stuck and spring the stamping boot (the right one) stands on the origin whenever it is down. In stand and walk his feet lie round the origin.
    lift 0.6 s + the first 0.3 s of stomp = the 0.9 s from the lock to the landing; the rest of stomp (0.2 s) + two rounds of stuck (1.6 s) = the 1.8 s that he is stuck;
    spring 1.4 s = the way to the next keeper spot, where he lands on both feet.
Zone 9 (zones-4-9/README.md, the last chase): sit has the origin on the beam of the portal under him, his boots hang before it; in drop the origin falls from there to
the road within FALL and he comes down running; run is made for 19 m/s; throw is two rounds of run with the right arm over it, and lets go of the snowball in frame RELEASE.
After that he is a good loser: cheer stands round the origin like stand (picture 12).
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_backdrop as T  # noqa: E402
import sr_runner_body as B  # noqa: E402
import sr_runner_clips as R  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

DESIGN = C.design_constants("cast", "KLONK_POSES")[0]
FPS, GAP = 30, 5
LIMIT, CLIPS = 4500, 11
HIP, LEG_X, THIGH, SHIN, ANKLE = 2.18, 0.82, 0.85, 0.62, 0.71   # heights and lengths of cast.py; the sole lies ANKLE below the pivot of a boot
SOLE = Vector((0, -ANKLE, 0.18))                                # the middle of the sole, seen from that pivot
LONG, WIDE = 1.6, 1.3                                           # the sole
SUNK = -0.05                                                    # how deep the stuck boot stands: a pressed key lies lower
SIDES = (("Left", "L", 1), ("Right", "R", -1))                  # F x points to the left of him who looks along z
BONES = {  # bone: (parent, place)
    "Root": (None, (0, 0, 0)), "Hips": ("Root", (0, HIP, 0)), "Torso": ("Hips", (0, HIP + 0.05, 0)), "Head": ("Torso", (0, HIP + 2.40, 0)), "Key": ("Torso", (0, HIP + 1.45, -0.95)),
}
for _side, _, _s in SIDES:
    BONES[_side + "Arm"] = ("Torso", (1.5 * _s, HIP + 1.85, 0))
    BONES[_side + "Leg"] = ("Hips", (LEG_X * _s, HIP, 0))
    BONES[_side + "Shin"] = (_side + "Leg", (LEG_X * _s, HIP - THIGH, 0))
    BONES[_side + "Boot"] = (_side + "Shin", (LEG_X * _s, HIP - THIGH - SHIN, 0))
STEEL, EYE = "steel", "#FFF1BE"


# ---------------------------------------------------------------- model

def rounded(m, w, d, y, n=14, power=4.0):
    """Ring of points round a rounded rectangle at height y."""
    out = []
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        s, c = math.sin(a), math.cos(a)
        r = (abs(s) ** power + abs(c) ** power) ** (-1 / power)
        out.append(m.point(w / 2 * r * s, y, d / 2 * r * c))
    return out


def pebble(m, size, loc, colour, segs=10, rings=6, power=3.0, taper=1.0):
    """A puffed-up box: half the triangles of sr_runner_body.soft. taper: width of the upper end against the lower one."""
    bend = lambda v: math.copysign(abs(v) ** (2 / power), v)
    with m.push(loc):
        skin = []
        for k in range(rings + 1):
            a = math.pi * (k / rings - 0.5)
            y, r = bend(math.sin(a)), bend(math.cos(a))
            r *= 1 + (taper - 1) * (y + 1) / 2
            skin.append([m.point(0, size[1] / 2 * y, 0)] * segs if k in (0, rings) else rounded(m, size[0] * r, size[2] * r, size[1] / 2 * y, segs, power))
        m.loops(skin, colour)


def disc(m, r, deep, loc, colour, segs, glow=0.0, face=None):
    """A flat cylinder that looks along z; loc is the middle of its front."""
    m.lathe([(r, -deep), (r, 0), (r, 0), (0, 0)], segs, [colour, colour, face or colour], loc, (90, 0, 0), glow=glow)


def legs(m):
    for side, _, s in SIDES:
        m.bones = {side + "Leg": 1.0}
        with m.push(BONES[side + "Leg"][1]):
            m.lathe([(0.27, -THIGH), (0.27, 0.12)], 8, STEEL)
        m.bones = {side + "Shin": 1.0}
        with m.push(BONES[side + "Shin"][1]):
            m.ball(0.36, (0, 0, 0), "jacket", 10, 5)
            m.lathe([(0.29, -SHIN - 0.1), (0.29, -0.2)], 8, "cream")
        m.bones = {side + "Boot": 1.0}
        with m.push(BONES[side + "Boot"][1]):
            z = SOLE.z
            with m.push((0, 0, z)):
                low, side_low, side_high = (rounded(m, WIDE * k, LONG * k, y) for k, y in ((0.93, -ANKLE), (1.0, -ANKLE + 0.06), (1.0, -ANKLE + 0.30)))
                m.loops([low, side_low, side_high], "ink", caps=("ink", "ink"))
            pebble(m, (WIDE * 0.96, 1.16, LONG * 0.86), (0, -0.04, z - 0.09), "coral", 12, 6, taper=0.62)
            pebble(m, (WIDE * 1.02, 0.60, 0.62), (0, -0.20, z + LONG / 2 - 0.30), "white", 12, 5, 2.6)
            m.torus(0.40, 0.11, "white", (0, 0.40, -0.02), segs=10, sides=5)


def body(m):
    m.bones = {"Hips": 1.0}
    with m.push(BONES["Torso"][1]):
        # The upper end is a dome inside the body. When he leans forward a gap opens at his back, and an open end would let the eye through him.
        m.lathe([(0, -0.16), (0.78, -0.16), (0.90, -0.05), (0.90, 0.30), (0.66, 0.60), (0, 0.74)], 16, "ink", scale=(1.06, 1, 0.84))
    m.bones = {"Torso": 1.0}
    with m.push(BONES["Torso"][1]):
        m.lathe([(0.86, 0.2), (1.0, 0.3), (1.18, 0.7), (1.27, 1.2), (1.24, 1.7), (1.1, 2.1), (0.95, 2.24), (0, 2.27)], 20, "violet", scale=(1.08, 1, 0.86))
        for y, r in ((0.62, 1.17), (1.86, 1.21)):
            m.torus(r, 0.085, "gold", (0, y, 0), segs=20, sides=4, scale=(1.08, 1, 0.86))
        disc(m, 0.62, 0.22, (0, 1.26, 1.14), "gold", 16)
        disc(m, 0.51, 0.06, (0, 1.26, 1.19), "cream", 16)
        m.box((0.075, 0.46, 0.05), (0.10, 1.36, 1.21), "coral", rot=(0, 0, -32))
        m.box((0.13, 0.13, 0.05), (0, 1.22, 1.21), "ink", rot=(0, 0, 45))
        for _, _, s in SIDES:
            m.ball(0.5, (1.42 * s, 1.85, 0), "jacket", 10, 6)
    m.bones = {"Key": 1.0}
    with m.push(BONES["Key"][1], (90, 0, 0)):                                         # turned so that y looks along z: the rod goes backwards, to -y
        m.lathe([(0.12, -0.66), (0.12, 0.1)], 8, "gold")
        for s in (-1, 1):
            m.torus(0.40, 0.125, "gold", (0.41 * s, -0.70, 0), segs=12, sides=4)


def arms(m):
    for side, _, s in SIDES:
        m.bones = {side + "Arm": 1.0}
        with m.push(BONES[side + "Arm"][1]):
            m.lathe([(0.23, -1.25), (0.23, -0.1)], 8, STEEL)
            for i in range(3):
                m.torus(0.28, 0.07, "cream", (0, -0.45 - 0.22 * i, 0), segs=9, sides=4)
            m.ball(0.42, (0, -1.13, 0), "white", 10, 4, scale=(1.0, 0.34, 0.72))
            pebble(m, (0.98, 1.0, 0.62), (0, -1.66, 0), "aqua")
            for i in range(4):
                finger(m, (-0.36 + 0.24 * i, -2.17, 0.02), 9 - 6 * i, 0.165)
            finger(m, (-0.56 * s, -1.72, 0.04), -46 * s, 0.175)


def finger(m, loc, turn, r):
    """A stub with a round tip; its root lies inside the palm."""
    m.lathe([(0, -0.35), (0.75 * r, -0.30), (r, -0.17), (r, 0.16), (0.7 * r, 0.30)], 7, "aqua", loc, (0, 0, turn))


def head(m):
    m.bones = {"Head": 1.0}
    with m.push(BONES["Head"][1]):
        m.lathe([(0.4, -0.2), (0.4, 0.2)], 10, "ink")
        m.lathe([(0, 0.14), (0.78, 0.14), (0.78, 0.14), (1.0, 1.29), (0.9, 1.29), (0.9, 1.29), (0.84, 0.90), (0, 0.90)], 20, ["cream", "cream", "cream", "coral", "ink", "ink", "ink"])
        m.torus(0.985, 0.105, "coral", (0, 1.28, 0), segs=20, sides=5)
        m.torus(0.80, 0.08, "coral", (0, 0.2, 0), segs=18, sides=4)
        with m.push((0, 1.30, -0.10), (-26, 0, 0)):                                   # the handle, standing up and a little back
            pts = [(0.98 * math.cos(math.pi * i / 10), 0.98 * math.sin(math.pi * i / 10), 0) for i in range(11)]
            m.tube(pts, 0.06, STEEL, 4, caps=False, up=(0, 0, 1))
        for s in (1, -1):
            with m.push((0.37 * s, 0.82, 0.86), (-6, 12 * s, 0)):
                disc(m, 0.30, 0.20, (0, 0, 0.06), "ink", 14)
                disc(m, 0.235, 0.03, (0, 0, 0.085), EYE, 14, glow=1.0)
                disc(m, 0.095, 0.03, (-0.03 * s, -0.05, 0.110), "ink", 8)
            m.box((0.64, 0.15, 0.17), (0.36 * s, 1.13, 0.99), "ink", 0.05, rot=(0, 12 * s, 17 * s))
        with m.push((0, 0.42, 0.86), (-9, 0, 0)):
            m.box((0.70, 0.24, 0.12), (0, 0, 0), "ink", 0.0)
            for i in range(4):
                m.box((0.12, 0.14, 0.05), (-0.24 + 0.16 * i, 0, 0.055), "white")


def klonk():
    """{object: mesh}. The stamping boot is an object of its own: it stays solid while the rest of him fades behind Tavi (KlonkView.cs)."""
    whole, body_, boot = S.Mesh(), S.Mesh(), S.Mesh()
    legs(whole); body(whole); arms(whole); head(whole)
    for m, wanted in ((body_, False), (boot, True)):
        new = {}
        for t, c, s in zip(whole.t, whole.c, whole.s):
            if ("RightBoot" in whole.w[t[0]]) == wanted:
                for i in t:
                    if i not in new:
                        new[i] = len(m.p)
                        m.p.append(whole.p[i]); m.uv.append(whole.uv[i]); m.w.append(whole.w[i])
                m.t.append(tuple(new[i] for i in t)); m.c.append(c); m.s.append(s)
    return {"Klonk": body_, "KlonkBoot": boot}


def rig():
    """The 13 bones, all unturned: the axes of a bone are the axes of the file, as in the kit's humanoid."""
    data = bpy.data.armatures.new("Armature")
    ob = bpy.data.objects.new("Armature", data)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (up, at) in BONES.items():
        bone = data.edit_bones.new(name)
        bone.head, bone.tail, bone.roll = at, Vector(at) + Vector((0, 0.3, 0)), 0.0
        if up:
            bone.parent = data.edit_bones[up]
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.select_set(False)
    for bone in ob.pose.bones:
        bone.rotation_mode = "QUATERNION"
        if any(abs(bone.bone.matrix_local[i][j] - (i == j)) > 1e-6 for i in range(3) for j in range(3)):
            raise ValueError(f"bone {bone.name} is turned in the rest pose")
    return ob


def build(path):
    S.gk.reset_scene()
    skeleton = rig()
    for name, m in klonk().items():
        m.object(name, rig=skeleton)
    S.gk.export_fbx(str(path), {"ARMATURE", "MESH"})


# ---------------------------------------------------------------- poses
# hips: place of the hips. bootL, bootR: place of the middle of the sole. Both in metres from the origin, F axes. Everything else: degrees round x, y, z of cast.py
# (z up, he looks along -y); footL, footR in the world, the others in the space of the bone above. key: turns of the key in degrees.

FORWARD = 0.10                                                  # the soles of the standing body lie this far before the origin, his back this far behind it
STAND = {"hips": (0, 2.11, FORWARD - SOLE.z), "turn": (0, 0, 0), "torso": (0, 0, 0), "head": (0, 0, 0), "armL": DESIGN["stand"]["armL"], "armR": DESIGN["stand"]["armR"],
         "bootL": (LEG_X, 0, FORWARD), "bootR": (-LEG_X, 0, FORWARD), "footL": (0, 0, 0), "footR": (0, 0, 0), "key": (0,)}


def pose(base=STAND, **over):
    p = dict(base)
    for k in over:
        if k not in p:
            raise KeyError(k)
    return p | over


def add(p, **more):
    return p | {k: tuple(a + b for a, b in zip(p[k], v)) for k, v in more.items()}


def mirror(make):
    """The jumps are written for the left boot, as in cast.py; he stamps with the right one, as in picture 06 and in KlonkView.cs."""
    def other(f):
        p = make(f)
        place, angle = (lambda v: (-v[0], v[1], v[2])), (lambda v: (v[0], -v[1], -v[2]))
        out = {"hips": place(p["hips"]), "key": p["key"]} | {k: angle(p[k]) for k in ("turn", "torso", "head")}
        for a, b in ("LR", "RL"):
            out |= {"arm" + a: angle(p["arm" + b]), "foot" + a: angle(p["foot" + b]), "boot" + a: place(p["boot" + b])}
        return out
    return other


def turned(e):
    return R.turned(e)


def solve(p):
    """{bone: rotation}, place of the hips, and by how much a boot misses its place (metres) because the leg is too short."""
    r = {b: Matrix.Identity(3) for b in BONES}
    hips = Vector(p["hips"])
    r["Hips"], r["Torso"], r["Head"] = turned(p["turn"]), turned(p["torso"]), turned(p["head"])
    r["Key"] = Matrix.Rotation(math.radians(p["key"][0]), 3, "Z")
    miss = 0.0
    for side, k, s in SIDES:
        r[side + "Arm"] = turned(p["arm" + k])
        foot = turned(p["foot" + k])
        ankle = Vector(p["boot" + k]) - foot @ SOLE
        v = r["Hips"].inverted() @ (ankle - hips) - Vector((LEG_X * s, 0, 0))
        far = min(max(v.length, THIGH - SHIN + 0.02), THIGH + SHIN - 1e-4)
        miss = max(miss, abs(v.length - far))
        roll = math.atan2(v.x, -v.y)
        way = math.atan2(-v.z, math.hypot(v.x, v.y))
        corner = lambda a, b, c: math.acos(max(-1, min(1, (a * a + b * b - c * c) / (2 * a * b))))
        r[side + "Leg"] = Matrix.Rotation(roll, 3, "Z") @ Matrix.Rotation(way - corner(THIGH, far, SHIN), 3, "X")
        r[side + "Shin"] = Matrix.Rotation(math.pi - corner(THIGH, SHIN, far), 3, "X")
        r[side + "Boot"] = (r["Hips"] @ r[side + "Leg"] @ r[side + "Shin"]).inverted() @ foot
    return r, hips, miss


def places(r, hips):
    """{bone: (place, rotation)} in the file's space."""
    out = {"Root": (Vector((0, 0, 0)), Matrix.Identity(3))}
    for b, (up, at) in BONES.items():
        if up:
            q, turn = out[up]
            out[b] = (hips.copy() if b == "Hips" else q + turn @ (Vector(at) - Vector(BONES[up][1])), turn @ r[b])
    return out


# ---------------------------------------------------------------- clips

ease, rush, fall, even = R.ease, R.rush, R.fall, R.even
wave = R.wave
stamp = DESIGN["stomp"]


def keyed(keys, f):
    return R.keyed(keys, f)


def spin(p, degrees):
    return p | {"key": (degrees,)}


def stand(f):
    """Breathes, looks along the row of his goal, weighs his mitts. The key turns once in the 60 frames."""
    b = wave(f, 60)
    return spin(add(STAND, hips=(0.02 * wave(f, 60, 0.1), 0.028 * b, 0), torso=(1.6 * wave(f, 60, 0.1), 0, 0), head=(2 + 1.5 * b, 0, 13 * wave(f, 60, 0.05)),
                    armL=(4 * wave(f, 60, 0.15), -3 * b, 0), armR=(4 * wave(f, 60, 0.65), 3 * b, 0)), 6 * f)


STEP, HOLD, SPEED = 10, 7, 6.8                                  # frames of a step, frames a boot stays on the ground, walkSpeed of the yard


def walk(f):
    """A heavy trot at 6.8 m/s: a boot on the ground goes back exactly as fast as he goes forward, so nothing slides."""
    half = SPEED * HOLD / FPS / 2
    c = math.cos(2 * math.pi * (f - HOLD / 2) / 20)             # 1: the left boot carries, -1: the right one
    p = pose(hips=(0.10 * c, 1.90 + 0.045 * math.cos(2 * math.pi * (f - 8.5) / STEP), FORWARD - SOLE.z), turn=(0, 2.5 * c, -9 * math.cos(2 * math.pi * f / 20)))
    for k, s, start in (("L", 1, 0), ("R", -1, STEP)):
        t = (f - start) % 20
        if t <= HOLD:
            p[f"boot{k}"], p[f"foot{k}"] = (LEG_X * s, 0, FORWARD + half - SPEED * t / FPS), (0, 0, 0)
        else:
            u = (t - HOLD) / (20 - HOLD)
            p[f"boot{k}"] = (LEG_X * s, 0.62 * math.sin(math.pi * u) ** 0.8, FORWARD - half + 2 * half * ease(u))
            p[f"foot{k}"] = (34 * math.sin(math.pi * min(u / 0.7, 1)) - 14 * max(0.0, math.sin(math.pi * (u - 0.45) / 0.55)) if u > 0.45 else 34 * math.sin(math.pi * u / 0.7), 0, 0)
    a = math.cos(2 * math.pi * f / 20)                          # 1: the left boot lands, so the left arm is back
    p |= {"torso": (9, 0, 13 * a), "head": (4, 0, -5 * a), "armL": (32 * a - 6, -26, 0), "armR": (-32 * a - 6, 26, 0)}
    return spin(p, 18 * f)


UP = pose(hips=(-LEG_X, 2.20, -0.18), turn=(-4, 0, 6), torso=(-6, 0, 6), head=(26, 0, -6), armL=(-30, -118, 0), armR=(-24, 112, 0),
          bootL=(0, 1.20, 0.42), footL=(-12, 0, 0), bootR=(-2 * LEG_X + 0.08, 0.16, -0.36), footR=(30, 0, 0))                      # the held threat: boot, mitts and brows
SLAM = pose(hips=(-LEG_X + 0.02, 1.90, -0.32), torso=(24, 0, 5), head=(16, 0, 0), armL=(-34, -58, 0), armR=(-20, 62, 0),
            bootL=(0, 0, 0), bootR=(-2 * LEG_X, 0.55, -0.55), footR=(34, 0, 0))                                                    # the boot lands; the other one is still in the air
SQUASH = pose(SLAM, hips=(-LEG_X + 0.02, 1.52, -0.30), torso=(34, 0, 4), head=(-4, 0, 0), armL=(-10, -84, 0), armR=(-6, 86, 0), bootL=(0, SUNK, 0), bootR=(-2 * LEG_X - 0.04, 0, -0.38), footR=(0, 0, 0))
GRIP = pose(SQUASH, hips=(-LEG_X - 0.04, 1.74, -0.36), torso=(30, 0, -14), head=(10, 0, 14), armL=(-30, 4, 0), armR=(-34, -30, 0))   # both mitts at the stuck leg
PULL = pose(GRIP, hips=(-LEG_X - 0.16, 1.98, -0.52), turn=(-6, 0, 0), torso=(4, 0, -12), head=(-8, 0, 18), armL=(-28, 2, 0), armR=(-36, -26, 0))


def lift(f):
    """0.6 s after the lock: off the ground, the left boot goes up as high as it can, the mitts fly out, the key races."""
    p = keyed([(0, STAND, even), (4, pose(STAND, hips=(-0.42, 2.17, -0.12), torso=(-4, 0, 0), armL=(-20, -60, 0), armR=(-16, 58, 0), bootL=(0.42, 0.18, 0.10), footL=(16, 0, 0), bootR=(-1.24, 0.03, 0.0), footR=(20, 0, 0)), rush),
               (12, UP, ease), (18, add(UP, bootL=(0, 0.06, 0.05), torso=(-3, 0, 0), armL=(0, -5, 0), armR=(0, 5, 0)), ease)], f)
    return spin(p, 60 * f)


def stomp(f):
    """The boot comes down in 9 frames, flat on the origin; then he sinks on it and grabs his leg."""
    p = keyed([(0, lift(18), even), (4, pose(UP, hips=(-LEG_X, 2.16, -0.24), torso=(8, 0, 6), bootL=(0, 0.86, 0.22), footL=(-4, 0, 0)), ease), (9, SLAM, fall), (11, SQUASH, rush), (15, stuck(0), ease)], f)
    return spin(p, 1080 + (60 * f if f <= 9 else 540 + 60 * (f - 9) * (1 - (f - 9) / 12)))


def stuck(f):
    """Tugs once in 24 frames; the boot does not move. The key stands still."""
    p = keyed([(0, GRIP, even), (9, PULL, ease), (12, add(PULL, hips=(0.02, 0.03, 0), torso=(-3, 0, 2)), ease), (15, add(PULL, hips=(-0.02, 0.0, 0), torso=(-2, 0, -2)), ease), (24, GRIP, ease)], f)
    return spin(p, 0)


def spring(f):
    """1.4 s through the air to the next keeper spot. The boot comes free with a jerk; he flaps his mitts, kicks, and lands on both feet."""
    free = pose(STAND, hips=(-0.62, 2.18, -0.30), torso=(-22, 0, 0), head=(-14, 0, 0), armL=(-28, -62, 0), armR=(-28, 62, 0), bootL=(0.24, 0.30, 0.42), footL=(-26, 0, 0), bootR=(-1.42, 0.10, -0.30), footR=(26, 0, 0))
    fly = lambda k, up: pose(STAND, hips=(0, 2.10, -0.10), torso=(-6, 0, 6 * k), head=(12, 0, 0), armL=(-16, -up, 0), armR=(-16, up, 0),
                               bootL=(LEG_X, 0.42 + 0.20 * k, 0.12 + 0.42 * k), footL=(12 - 20 * k, 0, 0), bootR=(-LEG_X, 0.42 - 0.20 * k, 0.12 - 0.42 * k), footR=(12 + 20 * k, 0, 0))
    ready = pose(STAND, hips=(0, 2.14, -0.10), torso=(6, 0, 0), head=(16, 0, 0), bootL=(LEG_X, 0.10, 0.12), footL=(-8, 0, 0), bootR=(-LEG_X, 0.10, 0.12), footR=(-8, 0, 0), armL=(-20, -104, 0), armR=(-20, 104, 0))
    down = pose(STAND, hips=(0, 1.84, -0.14), torso=(18, 0, 0), head=(4, 0, 0), armL=(-14, -42, 0), armR=(-14, 42, 0))
    p = keyed([(0, GRIP, even), (4, free, rush), (10, fly(1, 128), ease), (15, fly(0.4, 58), ease), (20, fly(-1, 128), ease), (25, fly(-0.4, 58), ease), (30, fly(1, 128), ease), (37, ready, ease), (42, down, fall)], f)
    return spin(p, 36 * f - 36 * 42)


# ---- zone 9

SEAT, FALL = 14.35, (6, 30)                                     # height of the snow on the beam of the portal over the road, and the frames of klonk-drop in which he falls
CHASE, RUN_STEP, RUN_HOLD = 19.0, 8, 2                          # his speed on the last road, frames of a step, frames a boot stays on the ground
RELEASE = 12                                                    # frame of klonk-throw in which the ball leaves the mitt
BALL = (0, -3.05, 0.1)                                          # middle of the snowball in the mitt, in the space of the bone RightArm


def dangle(p, side, angle, turn=0.0):
    """One leg over the edge of the beam: the thigh lies level, the shin hangs and swings forward by an angle."""
    k, s = side
    a, hips = math.radians(angle), Vector(p["hips"])
    ankle = hips + Vector((LEG_X * s * 1.04, -SHIN * math.cos(a) - 0.05, THIGH + SHIN * math.sin(a)))
    foot = (-angle + 8, turn, 0)
    return p | {"boot" + k: tuple(ankle + turned(foot) @ SOLE), "foot" + k: foot}


def sit(f):
    """Sits on the last portal with his mitts beside him, lets his boots dangle and looks down at the road."""
    b = wave(f, 60)
    p = pose(hips=(0, 0.27, 0.46), torso=(11 + 1.6 * b, 0, 0), head=(20 + 2 * b, 0, 12 * wave(f, 60, 0.05)), armL=(-4 + 2 * b, 11, 0), armR=(-4 + 2 * b, -11, 0))
    p = dangle(dangle(p, ("L", 1), 17 + 13 * wave(f, 30)), ("R", -1), 17 - 13 * wave(f, 30))
    return spin(p, 6 * f)


def run(f):
    """After Tavi with long strides, 5 m each: a boot on the ground goes back exactly as fast as he goes forward; between two steps both are in the air."""
    whole, half = 2 * RUN_STEP, CHASE * RUN_HOLD / FPS / 2
    c = math.cos(2 * math.pi * (f - RUN_HOLD / 2) / whole)      # 1: the left boot carries, -1: the right one
    t = f % RUN_STEP
    u = (t - RUN_HOLD) / (RUN_STEP - RUN_HOLD)
    high = 1.84 - 0.07 * math.sin(math.pi * t / RUN_HOLD) if t <= RUN_HOLD else 1.84 + 0.32 * 4 * u * (1 - u)
    p = pose(hips=(0.09 * c, high, FORWARD - SOLE.z), turn=(6, 3 * c, -13 * math.cos(2 * math.pi * f / whole)))
    for k, s, start in (("L", 1, 0), ("R", -1, RUN_STEP)):
        t = (f - start) % whole
        if t <= RUN_HOLD:
            p[f"boot{k}"], p[f"foot{k}"] = (LEG_X * s, 0, FORWARD + half - CHASE * t / FPS), (0, 0, 0)
        else:
            u = (t - RUN_HOLD) / (whole - RUN_HOLD)
            p[f"boot{k}"] = (LEG_X * s, 0.95 * math.sin(math.pi * u) ** 0.75, FORWARD - half + 2 * half * ease(u) - 0.30 * math.sin(math.pi * min(u / 0.6, 1)))
            p[f"foot{k}"] = (62 * math.sin(math.pi * min(u / 0.7, 1)) - (20 * math.sin(math.pi * (u - 0.5) / 0.5) if u > 0.5 else 0), 0, 0)
    a = math.cos(2 * math.pi * f / whole)                       # 1: the left boot lands, so the left arm is back
    p |= {"torso": (17, 0, 20 * a), "head": (-8, 0, -9 * a), "armL": (52 * a - 14, -34, 0), "armR": (-52 * a - 14, 34, 0)}
    return spin(p, 22.5 * f)


def drop(f):
    """Pushes himself off the beam, falls with his mitts up, and comes down on the left boot in the first step of the run."""
    fly = pose(hips=(0, 1.95, -0.10), torso=(-8, 0, 0), head=(26, 0, 0), armL=(-20, -128, 0), armR=(-20, 128, 0), bootL=(LEG_X, 0.52, 0.55), footL=(-16, 0, 0), bootR=(-LEG_X, 0.44, -0.30), footR=(24, 0, 0))
    off = pose(hips=(0, 1.10, 0.34), torso=(24, 0, 0), head=(6, 0, 0), armL=(44, -22, 0), armR=(44, 22, 0), bootL=(LEG_X, -0.62, 0.95), footL=(8, 0, 0), bootR=(-LEG_X, -0.70, 0.80), footR=(14, 0, 0))
    ready = pose(fly, hips=(0.04, 1.92, -0.09), torso=(8, 0, 10), head=(8, 0, -4), armL=(6, -84, 0), armR=(-40, 84, 0), bootL=(LEG_X, 0.34, 0.85), footL=(-14, 0, 0), bootR=(-LEG_X, 0.62, -0.62), footR=(46, 0, 0))
    p = keyed([(0, sit(0), even), (FALL[0], off, ease), (13, fly, ease), (22, add(fly, armL=(0, 16, 0), armR=(0, -16, 0), torso=(4, 0, 0)), ease), (27, ready, ease), (FALL[1], run(0), ease)], f)
    return spin(p, 48 * f)


def throw(f):
    """Runs on, takes the ball back over his shoulder and throws it far ahead with his whole body."""
    p = run(f)
    back = {"torso": (-6, 0, 34), "head": (6, 0, -26), "armR": (-206, -16, 0), "armL": (-58, -40, 0)}
    away = {"torso": (34, 0, -22), "head": (-14, 0, 14), "armR": (-126, -4, 0), "armL": (30, -44, 0)}
    after = {"torso": (30, 0, -26), "head": (-10, 0, 18), "armR": (-48, 12, 0), "armL": (34, -44, 0)}
    hold = lambda q: {k: q[k] for k in back}
    upper = keyed([(0, hold(run(0)), even), (7, back, ease), (RELEASE, away, ease), (17, after, ease), (24, hold(run(24)), ease)], min(f, 24)) if f < 24 else hold(p)
    return spin(p | upper, 22.5 * f)


def cheer(f):
    """Both mitts up, he dips in the knees twice in 40 frames and sways from side to side; his soles stay on the snow."""
    dip, sway = 0.5 - 0.5 * wave(f, 20, 0.25), wave(f, 40)
    return spin(pose(hips=(0.07 * sway, 2.11 - 0.30 * dip, FORWARD - SOLE.z), turn=(0, 0, 5 * sway), torso=(-5 + 8 * dip, 0, 6 * sway), head=(-6 + 5 * dip, 0, 9 * sway),
                     armL=(-16 - 8 * dip, -136 + 22 * dip + 8 * sway, 0), armR=(-16 - 8 * dip, 136 - 22 * dip + 8 * sway, 0)), 18 * f)


def falls(f):
    """How high the origin of klonk-drop has to lie over the road in frame f."""
    u = max(0.0, (f - FALL[0]) / (FALL[1] - FALL[0]))
    return SEAT * (1 - u * u)


#        name            frames loop  made by  speed it belongs to
TABLE = [("klonk-stand", 60, 1, stand, 0.0), ("klonk-walk", 20, 1, walk, SPEED), ("klonk-lift", 18, 0, mirror(lift), 0.0), ("klonk-stomp", 15, 0, mirror(stomp), 0.0),
         ("klonk-stuck", 24, 1, mirror(stuck), 0.0), ("klonk-spring", 42, 0, mirror(spring), 0.0),
         ("klonk-sit", 60, 1, sit, 0.0), ("klonk-drop", FALL[1], 0, drop, 0.0), ("klonk-run", 2 * RUN_STEP, 1, run, CHASE), ("klonk-throw", 4 * RUN_STEP, 0, throw, CHASE), ("klonk-cheer", 40, 1, cheer, 0.0)]
STEPS = {"klonk-walk": (SPEED, STEP, HOLD), "klonk-run": (CHASE, RUN_STEP, RUN_HOLD)}          # speed, frames of a step, frames a boot stays on the ground
STAMP, OTHER = "R", "L"                                         # the boot that stamps
LAND = 9                                                        # frame of klonk-stomp in which the boot is down


def hop(f, whole):
    """KlonkClock.Fly: how high the clock lifts him in frame f of a jump."""
    return 4 * 3.2 * (f / whole) * (1 - f / whole)


def layout():
    out, at = [], GAP
    for name, n, *_ in TABLE:
        out.append((name, at, at + n)); at += n + GAP
    return out


def frames():
    """(frame of the file, rotations, hips, miss) of every frame; between two clips the last pose stays."""
    rest = ({b: Matrix.Identity(3) for b in BONES}, Vector(BONES["Hips"][1]), 0.0)
    out = [(f, *rest) for f in range(GAP)]
    for (_, a, b), row in zip(layout(), TABLE):
        out += [(a + f, *solve(row[3](f))) for f in range(b - a + 1)]
        out += [(b + k, *out[-1][1:]) for k in range(1, GAP)]
    return out[:len(out) - GAP + 1]


def bake(path):
    S.gk.reset_scene("anim-klonk")
    ob, before = rig(), {}
    every, scene = frames(), bpy.context.scene
    scene.frame_start, scene.frame_end = 0, every[-1][0]
    scene.render.fps = FPS
    home = Vector(BONES["Hips"][1])
    for f, r, hips, _ in every:
        for bone in ob.pose.bones:
            q = r[bone.name].to_quaternion()
            if bone.name in before and before[bone.name].dot(q) < 0:
                q.negate()
            before[bone.name] = q
            bone.rotation_quaternion = q
            bone.keyframe_insert("rotation_quaternion", frame=f)
            if bone.name == "Hips":
                bone.location = hips - home
                bone.keyframe_insert("location", frame=f)
    ob.animation_data.action.name = "anim-klonk"
    scene.frame_set(0)
    S.gk.export_fbx(str(path), {"ARMATURE"}, True)


# ---------------------------------------------------------------- checks

def bring(path):
    """Import one of the two files; returns its armature. Blender's importer joins the hips to the root, because the root points at them, and a joined bone
    ignores its place: that is undone here. Unity knows no joined bones."""
    have = set(bpy.data.objects)
    S.gk.import_fbx(str(path))
    ob = next(o for o in bpy.data.objects if o not in have and o.type == "ARMATURE")
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for bone in ob.data.edit_bones:
        bone.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


def soles(r, hips):
    """For each boot: the middle of its sole, and the height of the lowest and the highest corner."""
    at, out = places(r, hips), {}
    for side, k, _ in SIDES:
        q, turn = at[side + "Boot"]
        corners = [(q + turn @ (SOLE + Vector((x * WIDE / 2, 0, z * LONG / 2)))).y for x in (-0.93, 0.93) for z in (-0.93, 0.93)]
        out[k] = (q + turn @ SOLE, min(corners), max(corners))
    return out


def check_clips():
    """What the clock needs of the clips, before anything is written."""
    bad = []
    home = Vector((0, 0, 0))
    for (name, a, _), row in zip(layout(), TABLE):
        n, make = row[1], row[3]
        got = [solve(make(f)) for f in range(n + 1)]
        feet = [soles(r, h) for r, h, _ in got]
        miss = max(q[2] for q in got)
        up = {"klonk-lift": lambda f: hop(f, 18 + LAND), "klonk-stomp": lambda f: hop(18 + f, 18 + LAND) if f < LAND else 0.0, "klonk-spring": lambda f: hop(f, n), "klonk-sit": lambda f: SEAT, "klonk-drop": falls}.get(name, lambda f: 0.0)
        low = min(min(s["L"][1], s["R"][1]) + up(f) for f, s in enumerate(feet))                                        # with the height that the clock adds
        turn = max(math.degrees((got[f][0][b].inverted() @ got[f + 1][0][b]).to_quaternion().angle) for f in range(n) for b in BONES if b != "Key")
        turn = min(turn, 360 - turn)
        print(f"  {name}: frames {a} to {a + n}, hips {min(q[1].y for q in got):.2f} to {max(q[1].y for q in got):.2f} m, lowest sole {low:+.3f} m, leg short by {miss * 1000:.0f} mm, fastest joint {turn:.0f} degrees a frame")
        if miss > 0.004:
            worst = max(range(n + 1), key=lambda f: got[f][2])
            bad.append(f"{name}: a leg is {miss * 1000:.0f} mm too short at frame {worst}")
        if low < SUNK - 0.002:
            bad.append(f"{name}: a sole goes {low:.3f} m into the ground")
        if turn > 60:
            bad.append(f"{name}: a joint turns {turn:.0f} degrees in one frame")
        if row[2]:
            gap = max(min(q, 360 - q) for q in (math.degrees((got[0][0][b].inverted() @ got[n][0][b]).to_quaternion().angle) for b in BONES))
            if gap > 0.5 or (got[0][1] - got[n][1]).length > 0.001:
                bad.append(f"{name}: the loop does not close ({gap:.1f} degrees)")
        flat = lambda f, k: feet[f][k][2] - feet[f][k][1] < 0.004
        if name in ("klonk-stand", "klonk-cheer") and not all(flat(f, k) and abs(feet[f][k][1]) < 0.003 for f in range(n + 1) for k in "LR"):
            bad.append(f"{name}: a sole leaves the ground")
        if name in ("klonk-stand", "klonk-cheer") and (feet[0]["L"][0] + feet[0]["R"][0]).length > 2 * FORWARD + 0.01:
            bad.append(f"{name}: his feet do not lie round the origin")
        if name in STEPS:
            speed, step, hold = STEPS[name]
            for k, start in (("L", 0), ("R", step)):
                for t in range(hold):
                    p, q = feet[(start + t) % (2 * step)][k][0], feet[(start + t + 1) % (2 * step)][k][0]
                    if abs((p.z - q.z) * FPS - speed) > 0.05 or abs(p.y) > 0.003 or not flat((start + t) % (2 * step), k):
                        bad.append(f"{name}: boot {k} slides or lifts at frame {start + t}")
        if name == "klonk-stomp":
            early = [f for f in range(LAND) if feet[f][STAMP][1] < 0.02]
            off = [f for f in range(LAND, n + 1) if (feet[f][STAMP][0] - home).length > abs(SUNK) + 0.003 or not flat(f, STAMP)]
            if early or off:
                bad.append(f"{name}: the boot lands early {early} or does not stand on the origin {off}")
        if name == "klonk-stuck" and any((feet[f][STAMP][0] - Vector((0, SUNK, 0))).length > 0.003 or abs(feet[f][OTHER][1]) > 0.003 for f in range(n + 1)):
            bad.append(f"{name}: a boot moves")
        if name == "klonk-spring" and not all(flat(n, k) and abs(feet[n][k][1]) < 0.003 for k in "LR"):
            bad.append(f"{name}: he does not land on both feet")
    chain = [("klonk-lift", 0, "klonk-stand", 0), ("klonk-stomp", 0, "klonk-lift", 18), ("klonk-stuck", 0, "klonk-stomp", 15), ("klonk-spring", 0, "klonk-stuck", 0),
             ("klonk-drop", 0, "klonk-sit", 0), ("klonk-run", 0, "klonk-drop", FALL[1]), ("klonk-throw", 0, "klonk-run", 0), ("klonk-run", 0, "klonk-throw", 4 * RUN_STEP)]
    make = {row[0]: row[3] for row in TABLE}
    for b, fb, a, fa in chain:
        p, q = solve(make[a](fa)), solve(make[b](fb))
        jump = max((places(p[0], p[1])[k][0] - places(q[0], q[1])[k][0]).length for k in BONES)
        if jump > 0.09:
            bad.append(f"{a} ends {jump * 100:.0f} cm from where {b} begins")
    return bad


def check_model(path):
    bad, tris = S.common_checks(path, 400)
    skeleton = bpy.data.objects["Armature"]
    if sorted(b.name for b in skeleton.data.bones) != sorted(BONES):
        bad.append("char-klonk: bones " + ", ".join(sorted(b.name for b in skeleton.data.bones)))
    if set(tris) != {"Klonk", "KlonkBoot"} or sum(tris.values()) > LIMIT:
        bad.append(f"char-klonk: {tris}, allowed {LIMIT} together")
    on, colours = {}, set()                                     # bone: its points
    for ob in (bpy.data.objects[n] for n in tris):
        names = {g.index: g.name for g in ob.vertex_groups}
        for v in ob.data.vertices:
            w = [(names[g.group], g.weight) for g in v.groups if g.weight > 1e-4]
            if len(w) != 1 or abs(w[0][1] - 1) > 1e-4 or (w[0][0] == "RightBoot") != (ob.name == "KlonkBoot"):
                bad.append(f"char-klonk: point {v.index} of {ob.name} hangs on {w}"); break
            on.setdefault(w[0][0], []).append(ob.matrix_world @ v.co)
        colours |= {C.hexed(q.color_srgb[:3]) for q in ob.data.color_attributes[0].data}
    if set(on) != set(BONES) - {"Root"}:
        bad.append(f"char-klonk: parts only on {sorted(on)}")
    pts, boots = [p for q in on.values() for p in q], on["RightBoot"]
    size = [(min(p[a] for p in pts), max(p[a] for p in pts)) for a in range(3)]
    long = max(p.y for p in boots) - min(p.y for p in boots)
    if sum(p.x for p in boots) > 0:                             # an imported file looks to -y: its right side is at -x
        bad.append("char-klonk: the right boot is on the left side")
    print(f"char-klonk: {tris} triangles, {size[0][1] - size[0][0]:.2f} m wide, {size[1][1] - size[1][0]:.2f} m deep, {size[2][0]:.3f} to {size[2][1]:.2f} m high, boot {long:.2f} m long, {path.stat().st_size / 1024:.0f} KB")
    if abs(size[2][0]) > 0.003 or not 5.7 < size[2][1] < 7.0:
        bad.append(f"char-klonk: from {size[2][0]:.3f} to {size[2][1]:.2f} m")
    if not LONG - 0.01 < long < LONG + 0.1:
        bad.append(f"char-klonk: a boot is {long:.2f} m long")
    if C.colour_table()["amber"] in colours:
        bad.append("char-klonk: wears the colour of a pressed key")
    return bad, sum(tris.values())


def check_take(path):
    """Read the file again and compare every joint of every frame with the plan."""
    bad, info = [], S.gk.read_fbx_nodes(str(path))
    if len(info["takes"]) != 1 or info["geometries"] or info["textures"]:
        bad.append(f"anim-klonk: takes {info['takes']}, meshes {info['geometries']}")
    S.gk.reset_scene()
    ob = bring(path)
    worst, where = 0.0, ""
    for f, r, hips, _ in frames():
        bpy.context.scene.frame_set(f)
        at = places(r, hips)
        for b in ob.pose.bones:
            off = (R.MAP @ (ob.matrix_world @ b.head) - at[b.name][0]).length
            if off > worst:
                worst, where = off, f"{b.name} in frame {f}"
    print(f"anim-klonk: {frames()[-1][0] + 1} frames, {path.stat().st_size / 1024:.0f} KB, joints within {worst * 1000:.2f} mm of the plan ({where})")
    if worst > 0.002:
        bad.append(f"anim-klonk: the file differs from the plan by {worst * 1000:.1f} mm: {where}")
    return bad


# ---------------------------------------------------------------- pictures

def picture(folder, name, tiles, cols, turn=0.0, wide=5.6, high=7.4):
    """Finished model in finished clips, side by side. tiles: (frame of the file or None for the rest pose, turn in degrees, height of the jump)."""
    S.gk.reset_scene()
    ob = bring(folder / "models" / "anim-klonk.fbx")
    basis = {}
    for f, *_ in tiles:
        if f is not None:
            bpy.context.scene.frame_set(f)
            basis[f] = {b.name: b.matrix_basis.copy() for b in ob.pose.bones}
    S.gk.reset_scene()
    mat, rows = S.preview_materials(), math.ceil(len(tiles) / cols)
    for i, (f, yaw, up) in enumerate(tiles):
        x, z = (i % cols - (cols - 1) / 2) * wide, (rows - 1 - i // cols) * high
        have = set(bpy.data.objects)
        bring(folder / "models" / "char-klonk.fbx")
        for o in set(bpy.data.objects) - have:
            if o.type == "ARMATURE":
                o.animation_data_clear()
                for b in o.pose.bones:
                    if f is not None:
                        b.matrix_basis = basis[f][b.name]
            else:
                o.data.materials.clear(); o.data.materials.append(mat)
            if o.parent is None:
                o.matrix_world = Matrix.Translation((x, 0, z + up)) @ Matrix.Rotation(math.radians(yaw + turn), 4, "Z") @ o.matrix_world
        m = S.Mesh()
        m.box((wide * 0.93, 3.4, 0.1), (x, 0, z - 0.05), "zone2.top")
        k = m.object("floor"); k.data.materials.clear(); k.data.materials.append(mat)
        m = S.Mesh()
        m.push((x, 0, z + 0.012), (90, 0, 0)); m.torus(0.8, 0.02, "coral", segs=32, sides=4); m.pop()          # where the clock says that the boot hits
        k = m.object("hit"); k.data.materials.clear(); k.data.materials.append(mat)
    S.stage("zone2", 46, 205)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = "ORTHO", max(cols * wide, rows * high + 0.4), 200        # Blender's scale is that of the longer side
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    mid = (rows - 1) * high / 2 + 3.2
    S.look(cam, (0, -40, mid + 9), (0, 0, mid))
    S.render(folder / "previews" / f"{name}.png", 2400, round(2400 * (rows * high + 0.4) / (cols * wide)), 32)


def pictures(folder):
    at = {name: a for name, a, _ in layout()}
    picture(folder, "sheet-klonk", [(at["klonk-stand"], 0, 0), (at["klonk-stand"], 38, 0), (at["klonk-stand"], 90, 0), (at["klonk-stand"], 180, 0)], 4)
    tiles = [(at["klonk-walk"] + f, -40, 0) for f in (0, 3, 7, 10, 13, 17)]
    tiles += [(at["klonk-lift"] + f, -25, hop(f, 27) * 0.3) for f in (0, 4, 8, 12, 15, 18)]
    tiles += [(at["klonk-stomp"] + f, -25, hop(18 + f, 27) * 0.3 if f < LAND else 0) for f in (3, 6, 8, 9, 11, 15)]
    tiles += [(at["klonk-stuck"] + f, -25, 0) for f in (0, 4, 8, 12, 16, 20)]
    tiles += [(at["klonk-spring"] + f, -25, hop(f, 42) * 0.3) for f in (2, 6, 14, 24, 36, 42)]
    picture(folder, "sheet-klonk-clips", tiles, 6, wide=6.0, high=8.2)
    tiles = [(at["klonk-sit"] + f, -35, 1.3) for f in (0, 8, 15, 23, 30, 45)]
    tiles += [(at["klonk-drop"] + f, -35, 1.3 * falls(f) / SEAT) for f in (3, 6, 13, 22, 27, 30)]
    tiles += [(at["klonk-run"] + f, -55, 0) for f in (0, 2, 5, 8, 10, 13)]
    tiles += [(at["klonk-throw"] + f, -55, 0) for f in (4, 7, 10, RELEASE, 15, 21)]
    tiles += [(at["klonk-cheer"] + f, -20, 0) for f in (0, 5, 10, 15, 25, 30)]
    picture(folder, "sheet-klonk-chase", tiles, 6, wide=6.4, high=8.6)


def main():
    S.start(__file__)
    out, put, rest = C.options()
    models = out / "models"
    models.mkdir(exist_ok=True)
    body_file, anim_file = models / "char-klonk.fbx", models / "anim-klonk.fbx"
    bad = check_clips()
    bad += S.twice(build, body_file)
    faults, triangles = check_model(body_file)
    bad += faults + S.twice(bake, anim_file) + check_take(anim_file)
    rows = [{"name": name, "file": "anim-klonk", "firstFrame": a, "lastFrame": b, "loop": row[2], "additive": 0, "leftStep": 0 if name in STEPS else -1, "rightStep": STEPS[name][1] if name in STEPS else -1,
             "speed": float(row[4]), "face": "", "scarf": 0.0} for (name, a, b), row in zip(layout(), TABLE)]
    if len(rows) != CLIPS or len(BONES) != 13:
        bad.append(f"{len(rows)} clips, {len(BONES)} bones")
    C.write_json(out / "clips-klonk.json", {"schema": "speedrunner.clips/1", "skeleton": "klonk-13", "framesPerSecond": FPS, "count": len(rows), "clips": rows})
    sources = [C.DESIGN_BLENDER / "cast.py", C.DESIGN_BLENDER / "kit.py"]
    model, clips = "Assets/Game/Art/Characters/char-klonk.fbx", "Assets/Game/Art/Animation/anim-klonk.fbx"
    T.staged_manifest(out, [T.staged_record(out, "char-klonk", model, __file__, sources, "mesh", triangles, "13 rigid bones"), T.staged_record(out, "anim-klonk", clips, __file__, sources, "animation", 0, "eleven clips in one take")])
    if not bad and put:
        C.install(body_file, C.PROJECT / model)
        C.record("char-klonk", C.PROJECT / model, __file__, sources, "mesh", triangles, S.BLENDER, "13 rigid bones")
        table = C.read_json(C.DATA_ART / "clips.json")              # sr_runner_clips.py writes this file whole: this script runs after it and adds its rows
        table["clips"] = [r for r in table["clips"] if r["file"] != "anim-klonk"] + rows
        table["count"] = len(table["clips"])
        C.install(C.write_json(out / "clips.json", table), C.DATA_ART / "clips.json")
        C.record("data-clips", C.DATA_ART / "clips.json", R.__file__, [*sources, Path(__file__)], "data")
        C.install(anim_file, C.PROJECT / clips)
        C.record("anim-klonk", C.PROJECT / clips, __file__, sources, "animation", 0, S.BLENDER, "eleven clips in one take")
    if "--no-pictures" not in rest:
        pictures(out)
    C.finish(bad, "sr_klonk")


if __name__ == "__main__":
    main()
