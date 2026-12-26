"""Script 6 of UNITY_PLAN.md section 7: the clips of Tavi and the crew, baked from the poses of cast.py on the skeleton of sr_runner_body.py.

    blender -b --factory-startup -t 5 --python sr_runner_clips.py -- --out <staging folder> [--install]

anim-sr-runner.fbx: 13 clips. anim-crew-extra.fbx: wave, tumble and sit-snow. One take a file, 30 frames a second, cut by clips.json. Everything is in place: the
game moves the runner, the hips only go up and down (and turn over in a tumble). Position 0 is the sole on the key.

A step is 10 frames in run, sprint and bound: the left foot lands on frame 0, the right one on frame 10, so 20 ticks of StepClock are 10 frames at normal speed.
clips.json also says which face ("smile", "open", "dizzy") and how far the scarf flies (0 to 1) belong to a clip; both are shape keys, set by code.
lean-left and lean-right are made to be laid over the others: additive, against their own first frame.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Quaternion, Vector  # noqa: E402

import gk_humanoid as H  # noqa: E402
import sr_runner_body as B  # noqa: E402

POSES = C.design_constants("cast", "POSES")[0]
K, FPS, GAP = B.K, 30, 5
MAP = Matrix(((1, 0, 0), (0, 0, 1), (0, -1, 0)))                 # design axes (z up, faces -y) to F axes (y up, faces +z)
DROP = {"Left": Matrix.Rotation(math.radians(-90), 3, "Z"), "Right": Matrix.Rotation(math.radians(90), 3, "Z")}   # the arm of the T-pose, hanging down
SOLE = [Vector((x, -B.ANKLE, z)) for x in (-0.12, 0.12) for z in (-0.157, 0.287)]
JOINT = {"leg": "UpperLeg", "knee": "LowerLeg", "ank": "Foot", "arm": "UpperArm", "elbow": "LowerArm"}
PARTS = ("legL", "legR", "kneeL", "kneeR", "footL", "footR", "torso", "head", "armL", "armR", "elbowL", "elbowR", "root")


# ---------------------------------------------------------------- poses: joint -> (x, y, z) degrees as in cast.py, and "lift"

def pose(name="idle", **over):
    """A pose of cast.py with every joint filled in; like cast.runner it starts from idle."""
    p = {k: (0.0, 0.0, 0.0) for k in PARTS}
    p["lift"] = 0.0
    for q in (POSES["idle"], POSES[name], over):
        p.update({k: v for k, v in q.items() if k in p})
    return p


def add(p, **more):
    """Turn joints by some degrees more."""
    q = dict(p)
    for k, v in more.items():
        q[k] = q[k] + v if k == "lift" else tuple(a + b for a, b in zip(q[k], v))
    return q


def blend(a, b, t):
    return {k: a[k] + (b[k] - a[k]) * t if k == "lift" else tuple(x + (y - x) * t for x, y in zip(a[k], b[k])) for k in a}


ease = lambda t: t * t * (3 - 2 * t)
rush = lambda t: 1 - (1 - t) ** 2
fall = lambda t: t * t
even = lambda t: t


def keyed(keys, f):
    """keys: [(frame, pose, how it is reached)]."""
    if f <= keys[0][0]:
        return keys[0][1]
    for (f0, a, _), (f1, b, how) in zip(keys, keys[1:]):
        if f <= f1:
            return blend(a, b, how((f - f0) / (f1 - f0)))
    return keys[-1][1]


def stride(f, lean, hip, fold=78.0, arm=52.0, roll=7.0, tuck=0.0):
    """cast.run_pose with a longer or shorter swing. f: frame, 20 a cycle. The foot that carries is set flat, which the design's figure cannot do."""
    a = 2 * math.pi * f / 20
    c = math.cos(a)
    knee = lambda p: 18 + fold * max(0.0, math.sin(p + 0.55)) ** 1.4
    p = pose("idle", legL=(-hip * c + 6 - tuck, 0, 0), legR=(hip * c + 6 - tuck, 0, 0), kneeL=(knee(a - math.pi), 0, 0), kneeR=(knee(a), 0, 0),
             armL=(arm * c, -13, 0), armR=(-arm * c, 13, 0), elbowL=(-86 + 14 * c, 0, 0), elbowR=(-86 - 14 * c, 0, 0), torso=(lean, 0, roll * c), head=(-lean * 0.7, 0, -5 * c))
    for side, start in (("L", 0), ("R", 10)):
        t = (f - start) % 20 / 10                                               # 0: this foot lands, 1: the other one does
        near = 1 - ease(min(t / 0.55, 1)) if t < 1 else ease(max(0, (t - 1.75) / 0.25)) * 1.0
        tilt = p["leg" + side][0] + p["knee" + side][0]
        p["foot" + side] = (max(-42, min(42, -tilt * 0.85 * near)), 0, 0)
    return p


# ---------------------------------------------------------------- from a pose to bones

def turned(e):
    """A joint's rotation in F axes."""
    return MAP @ Euler([math.radians(v) for v in e], "XYZ").to_matrix() @ MAP.inverted()


def solve(p):
    """{bone: rotation}, position of the hips (metres of the file), both in the bones' own axes (which are the axes of the file)."""
    r = {b: Matrix.Identity(3) for b in H.BONES}
    r["Hips"] = turned(p["root"])
    r["Spine"], r["Head"] = turned(p["torso"]), turned(p["head"])
    for s, side in (("L", "Left"), ("R", "Right")):
        d = DROP[side]
        r[side + "UpperArm"] = turned(p["arm" + s]) @ d
        r[side + "LowerArm"] = d.inverted() @ turned(p["elbow" + s]) @ d
        r[side + "UpperLeg"], r[side + "LowerLeg"], r[side + "Foot"] = turned(p["leg" + s]), turned(p["knee" + s]), turned(p["foot" + s])
    pivot = Vector((0, 0.7, 0))                                                 # cast.runner turns a tumbling body round this point
    hips = pivot + r["Hips"] @ Vector((0, -0.1, 0)) + Vector((0, p["lift"], 0))
    return r, hips * K


def places(r, hips):
    """{bone: (place, rotation)} in the file's space."""
    rest, out = H.joints(B.SPEC), {}
    for b in H.BONES:
        up = H.PARENTS[b]
        out[b] = (hips, r[b]) if up is None else (out[up][0] + out[up][1] @ (rest[b] - rest[up]), out[up][1] @ r[b])
    return out


def lowest(p):
    """Height of the lowest corner of a sole, design metres, and which foot it is."""
    at = places(*solve(p))
    low = [(min((at[side + "Foot"][0] + at[side + "Foot"][1] @ (q * K)).y for q in SOLE) / K, side) for side in ("Left", "Right")]
    return min(low)


def ground(p, over=0.0):
    """Lift or lower the body until the lowest sole is `over` metres above the key."""
    return add(p, lift=over - lowest(p)[0])


def lie(p, over=0.0):
    """Like ground(), but for a body that rolls: the lowest of soles, head with its hat, seat, back and hands is `over` metres above the key."""
    at = places(*solve(p))
    low = [lowest(p)[0]]
    for bone, y, z, r in (("Head", 0.27, 0.0, 0.42), ("Head", 0.55, -0.15, 0.22), ("Hips", 0.02, 0.0, 0.15), ("Spine", 0.22, -0.05, 0.27), ("LeftHand", 0.0, 0.0, 0.10), ("RightHand", 0.0, 0.0, 0.10)):
        low.append((at[bone][0] + at[bone][1] @ (Vector((0, y, z)) * K)).y / K - r)
    return add(p, lift=over - min(low))


# ---------------------------------------------------------------- clips

CROUCH = pose("ready", legL=(-62, -3, 0), legR=(-50, 3, 0), kneeL=(100, 0, 0), kneeR=(92, 0, 0), footL=(-38, 0, 0), footR=(-42, 0, 0), torso=(30, 0, 0), head=(-22, 0, 0),
              armL=(58, -20, 0), armR=(52, 20, 0), elbowL=(-34, 0, 0), elbowR=(-34, 0, 0))
STAND = pose("idle", legL=(-7, -3, 0), legR=(-7, 3, 0), kneeL=(14, 0, 0), kneeR=(14, 0, 0), footL=(-7, 0, 0), footR=(-7, 0, 0), armL=(6, -15, 0), armR=(6, 15, 0), elbowL=(-24, 0, 0), elbowR=(-24, 0, 0))
LAUNCH = pose("jump", lift=0.0, legL=(-30, -4, 0), kneeL=(44, 0, 0), legR=(22, 4, 0), kneeR=(12, 0, 0), footR=(24, 0, 0), torso=(6, 0, 0), armL=(-120, -20, 0), armR=(-70, 20, 0))
TOUCH = pose("jump", lift=0.0, legL=(-34, -5, 0), kneeL=(26, 0, 0), footL=(4, 0, 0), legR=(-4, 6, 0), kneeR=(34, 0, 0), footR=(-10, 0, 0), torso=(14, 0, 0), head=(-6, 0, 0), armL=(-34, -84, 0), armR=(-24, 84, 0), elbowL=(-26, 0, 0), elbowR=(-26, 0, 0))
HIT = pose("idle", legL=(-26, -8, 0), kneeL=(16, 0, 0), legR=(-10, 10, 0), kneeR=(10, 0, 0), torso=(-16, 0, 6), head=(-16, 0, 6), armL=(-60, -64, 0), armR=(-70, 58, 0), elbowL=(-18, 0, 0), elbowR=(-20, 0, 0))
wave = lambda f, n, turn=0.0: math.sin(2 * math.pi * (f / n + turn))


def idle(f):
    b = wave(f, 60)
    return ground(add(STAND, legL=(-1.6 * b, 0, 0), legR=(-1.6 * b, 0, 0), kneeL=(3.2 * b, 0, 0), kneeR=(3.2 * b, 0, 0), footL=(-1.6 * b, 0, 0), footR=(-1.6 * b, 0, 0),
                      torso=(1.6 * wave(f, 60, 0.1), 0, 0), head=(-1.2 * wave(f, 60, 0.2), 0, 7 * wave(f, 60, 0.05)), armL=(2 * wave(f, 60, 0.15), -2.5 * b, 0), armR=(2 * wave(f, 60, 0.15), 2.5 * b, 0),
                      elbowL=(-4 * wave(f, 60, 0.2), 0, 0), elbowR=(-4 * wave(f, 60, 0.2), 0, 0)))


def runs(lean, hip, high, carry, **more):
    """A stride whose sole stays on the key for `carry` of a step and then flies up to `high` metres."""
    def clip(f):
        t = (f % 10) / 10
        fly = high * math.sin(math.pi * (t - carry) / (1 - carry)) ** 1.5 if t > carry else 0.0
        return ground(stride(f, lean, hip, **more), fly)
    return clip


def jump_start(f):
    if f <= 2:
        return ground(keyed([(0, blend(STAND, CROUCH, 0.35), even), (2, CROUCH, ease)], f))
    return ground(keyed([(2, CROUCH, even), (5, LAUNCH, rush)], f), 0.0)


def jump_rise(f):
    return keyed([(0, ground(LAUNCH), even), (7, add(pose("jump"), lift=-1.0), ease), (12, add(pose("jump"), lift=-1.0, legL=(-6, 0, 0), torso=(4, 0, 0)), ease)], f)


def jump_fall(f):
    return keyed([(0, jump_rise(12), even), (7, add(TOUCH, legL=(-14, 0, 0), kneeL=(16, 0, 0), armL=(0, -14, 0), armR=(0, 14, 0)), ease), (12, ground(TOUCH), ease)], f)


def land(f):
    low = blend(STAND, CROUCH, 0.85)
    return ground(keyed([(0, TOUCH, even), (2, low, rush), (6, STAND, ease)], f))


def lean(side):
    return lambda f: ground(add(STAND, torso=(0, 15 * side * ease(f / 10), 6 * side * ease(f / 10)), head=(0, -7 * side * ease(f / 10), 8 * side * ease(f / 10)),
                                armL=(0, (-16 if side < 0 else 4) * ease(f / 10), 0), armR=(0, (16 if side > 0 else -4) * ease(f / 10), 0)))


def knock_out(f):
    """Thrown on the back, once over, and down on the seat. The game throws the body 0.9 m high and 1.8 m away; here it only turns."""
    t = pose("tumble")
    seat = ground(pose("sit"))
    return keyed([(0, ground(HIT), even), (3, {**blend(HIT, t, 0.6), "root": (-38, 6, 0), "lift": 0.10}, rush), (8, {**t, "root": (-138, 14, 0), "lift": 0.10}, even),
                  (13, {**t, "root": (-268, 8, 0), "lift": 0.06}, even), (16, {**seat, "root": (-352, 0, 0), "lift": seat["lift"] + 0.03}, even), (18, {**seat, "root": (-360, 0, 0)}, ease)], f)


def cheer(f):
    low = ground(blend(STAND, CROUCH, 0.7))
    return keyed([(0, low, even), (8, pose("cheer"), rush), (15, ground(blend(STAND, CROUCH, 0.75)), fall), (18, low, ease), (26, pose("win"), rush), (33, ground(blend(STAND, CROUCH, 0.8)), fall), (36, low, ease)], f)


def charge(f):
    deep = blend(CROUCH, pose("ready"), 0.15)
    deep = {**deep, "armL": (20, -34, 0), "armR": (20, 34, 0), "elbowL": (-96, 0, 0), "elbowR": (-96, 0, 0)}
    shake = lambda q: add(q, torso=(0, 1.6 * (-1) ** f, 0), head=(0, -1.6 * (-1) ** f, 0)) if 4 <= f <= 13 else q
    return ground(shake(keyed([(0, pose("ready"), even), (7, deep, ease), (13, add(deep, torso=(4, 0, 0)), even), (18, add(pose("hero"), torso=(-8, 0, 0)), rush), (24, pose("hero"), ease)], f)))


def crew_wave(f):
    w = pose("wave")
    swing = lambda k: add(w, armR=(0, 13 * k, 0), elbowR=(0, 20 * k, 0), head=(0, 2 * k, 0))
    return ground(keyed([(0, STAND, even), (6, swing(-1), ease), (11, swing(1), ease), (16, swing(-1), ease), (21, swing(1), ease), (26, swing(-1), ease), (36, STAND, ease)], f))


def crew_tumble(f):
    """A trip: head over heels forwards, and up on the feet again."""
    t = {**pose("tumble"), "head": (30, 0, 0)}
    p = keyed([(0, add(STAND, torso=(18, 0, 0), armL=(-50, -20, 0), armR=(-60, 20, 0)), even), (4, {**t, "root": (62, 6, 0)}, rush), (9, {**t, "root": (178, 8, 0)}, even),
               (14, {**CROUCH, "root": (322, 3, 0)}, even), (16, {**CROUCH, "root": (360, 0, 0)}, ease), (18, {**blend(STAND, CROUCH, 0.5), "root": (360, 0, 0)}, ease)], f)
    return lie(p, 0.10 * math.sin(math.pi * min(f / 14, 1)) if f < 14 else 0.0)


def sit_snow(f):
    return add(pose("sit_snow"), torso=(1.5 * wave(f, 30), 0, 0), armR=(0, 12 * wave(f, 30), 0), elbowR=(0, 16 * wave(f, 30, -0.08), 0), head=(0, 3 * wave(f, 30), 0))


#          name              frames loop  made by                                  face    scarf  speed it belongs to; the sole is on the ground at the start, at the end
RUNNER = [("idle", 60, 1, idle, "smile", 0.0, 0), ("run", 20, 1, runs(16, 50, 0.07, 0.40), "smile", 0.85, 6), ("sprint", 20, 1, runs(22, 56, 0.11, 0.34, fold=84, arm=58), "smile", 1.0, 12),
          ("bound", 20, 1, runs(26, 64, 0.20, 0.26, fold=88, arm=64, roll=9), "open", 1.0, 24), ("jump-start", 5, 0, jump_start, "smile", 0.7, 0), ("jump-rise", 12, 0, jump_rise, "open", 0.9, 0),
          ("jump-fall", 12, 0, jump_fall, "open", 1.0, 0), ("land", 6, 0, land, "smile", 0.6, 0), ("lean-left", 10, 0, lean(1), "smile", 0.6, 0), ("lean-right", 10, 0, lean(-1), "smile", 0.6, 0),
          ("knock-out", 18, 0, knock_out, "dizzy", 0.6, 0), ("cheer", 36, 1, cheer, "open", 0.5, 0), ("overdrive-charge", 24, 0, charge, "open", 0.4, 0)]
EXTRA = [("crew-wave", 36, 0, crew_wave, "open", 0.0, 0), ("crew-tumble", 18, 0, crew_tumble, "dizzy", 0.0, 0), ("sit-snow", 30, 1, sit_snow, "open", 0.0, 0)]
FILES = {"anim-sr-runner": RUNNER, "anim-crew-extra": EXTRA}


def layout(clips):
    out, at = [], GAP
    for name, n, *_ in clips:
        out.append((name, at, at + n)); at += n + GAP
    return out


def frames(clips):
    """(frame of the file, solved pose) of every frame; between two clips the last pose stays."""
    rest = ({b: Matrix.Identity(3) for b in H.BONES}, Vector((0, B.HIP, 0)) * K)
    out = [(f, rest) for f in range(GAP)]
    for (name, a, b), clip in zip(layout(clips), clips):
        for f in range(b - a + 1):
            out.append((a + f, solve(clip[3](f))))
        out += [(b + k, out[-1][1]) for k in range(1, GAP)]
    return out[:len(out) - GAP + 1]


def bake(name, clips, path):
    S.gk.reset_scene(name)
    rig = H.build_rig(B.SPEC)
    scene, before = bpy.context.scene, {}
    every = frames(clips)
    scene.frame_start, scene.frame_end = 0, every[-1][0]
    home = Vector((0, B.HIP, 0)) * K
    for f, (r, hips) in every:
        for bone in rig.pose.bones:
            q = r[bone.name].to_quaternion()
            if bone.name in before and before[bone.name].dot(q) < 0:
                q.negate()
            before[bone.name] = q
            bone.rotation_quaternion = q
            bone.keyframe_insert("rotation_quaternion", frame=f)
            if bone.name == "Hips":
                bone.location = hips - home
                bone.keyframe_insert("location", frame=f)
    rig.animation_data.action.name = name
    scene.frame_set(0)
    S.gk.export_fbx(str(path), {"ARMATURE"}, True)


# ---------------------------------------------------------------- checks

def design_joints(poses):
    """Places of the joints of cast.py itself for some poses, in F axes and design metres: {name: {joint: place}}."""
    sys.path.insert(0, str(C.DESIGN_BLENDER))
    import cast
    S.gk.reset_scene()
    out = {}
    for name, p in poses.items():
        root = cast.runner("q", (0, 0, 0), 0, p, "tavi", scale=1.0, face="smile")
        bpy.context.view_layer.update()
        row = {}
        for s, side in (("L", "Left"), ("R", "Right")):
            for ours, bone in JOINT.items():
                row[side + bone] = MAP @ bpy.data.objects[f"q_{ours}{s}"].matrix_world.translation
            row[side + "HandTip"] = MAP @ bpy.data.objects[f"q_hand{s}"].matrix_world.translation
        row["Head"], row["Spine"], row["Hips"] = (MAP @ bpy.data.objects[f"q_{n}"].matrix_world.translation for n in ("head", "torso", "hips"))
        out[name] = {k: v.copy() for k, v in row.items()}
        for ob in [root, *root.children_recursive]:
            bpy.data.objects.remove(ob)
    return out


def check_design():
    """Our bones against the design's joints, for every pose that is used here and for eight phases of the run."""
    sys.path.insert(0, str(C.DESIGN_BLENDER))
    import cast
    poses = {n: POSES[n] for n in ("idle", "ready", "hero", "jump", "win", "sit", "wave", "cheer", "sit_snow", "tumble")}
    poses.update({f"run {i}": cast.run_pose(i / 8) for i in range(8)})
    worst, bad = 0.0, []
    for name, joints in design_joints(poses).items():
        if name.startswith("run"):
            mine = {**stride(int(name[4:]) * 2.5, 16, 50), "footL": (0, 0, 0), "footR": (0, 0, 0), "lift": poses[name]["lift"]}
        else:
            mine = pose(name)
        at = places(*solve(mine))
        for bone, want in joints.items():
            have = at[bone[:-3]][0] + at[bone[:-3]][1] @ (Vector((0.065 if bone.startswith("Left") else -0.065, 0, 0)) * K) if bone.endswith("HandTip") else at[bone][0]
            d = (have / K - want).length
            worst = max(worst, d)
            if d > 0.005:
                bad.append(f"pose {name}: {bone} is {d * 1000:.0f} mm from cast.py")
    print(f"{len(poses)} poses against cast.py: largest distance {worst * 1000:.2f} mm")
    return bad


def check_file(name, clips, path):
    """Read the finished file: bones, take, every frame against the plan, loops, soles."""
    bad = []
    info = S.gk.read_fbx_nodes(str(path))
    if len(info["takes"]) != 1 or info["geometries"] or info["textures"]:
        bad.append(f"{name}: takes {info['takes']}, meshes {info['geometries']}")
    S.gk.reset_scene()
    S.gk.import_fbx(str(path))
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    want, back = dict(frames(clips)), MAP.inverted()
    have, worst = {}, 0.0
    for f in sorted(want):
        bpy.context.scene.frame_set(f)
        have[f] = {b.name: MAP @ (rig.matrix_world @ b.head) for b in rig.pose.bones}
        at = places(*want[f])
        worst = max(worst, max((have[f][b] - at[b][0]).length for b in H.BONES))
    if worst > 0.001:
        bad.append(f"{name}: the file differs from the plan by {worst * 1000:.1f} mm")
    for (clip, a, b), row in zip(layout(clips), clips):
        first, last = want[a], want[b]
        turn = max(math.degrees((first[0][q].inverted() @ last[0][q]).to_quaternion().angle) for q in H.BONES)
        turn = min(turn, 360 - turn)
        if row[2] and (turn > 0.5 or (first[1] - last[1]).length > 0.001):
            bad.append(f"{clip}: the loop does not close: {turn:.1f} degrees, {(first[1] - last[1]).length * 1000:.0f} mm")
        soles = [lowest(row[3](f))[0] * K for f in range(b - a + 1)]
        steps = [math.degrees((want[f][0][q].inverted() @ want[f + 1][0][q]).to_quaternion().angle) for f in range(a, b) for q in H.BONES]
        steps = [min(v, 360 - v) for v in steps]
        sway = max(abs(want[f][1].x) + abs(want[f][1].z) for f in range(a, b + 1))
        print(f"  {clip}: frames {a} to {b}, soles {min(soles):+.3f} to {max(soles):+.3f} m, fastest joint {max(steps):.0f} degrees a frame, hips {min(want[f][1].y for f in range(a, b + 1)):.2f} to {max(want[f][1].y for f in range(a, b + 1)):.2f} m")
        if clip in ("run", "sprint", "bound"):
            for f, side in ((0, "Left"), (10, "Right")):
                low, foot = lowest(row[3](f))
                if abs(low * K) > 0.01 or foot != side:
                    bad.append(f"{clip}: at frame {f} the {foot} sole is {low * K:.3f} m high")
        if clip in ("idle", "run", "sprint", "bound", "jump-start", "land", "lean-left", "lean-right", "overdrive-charge", "crew-wave") and (min(soles) < -0.001 or sway > 0.001):
            bad.append(f"{clip}: a sole {min(soles):.3f} m, hips {sway:.3f} m to the side")
    return bad


def main():
    S.start(__file__)
    out, put, _ = C.options()
    bad = check_design()
    table = []
    for name, clips in FILES.items():
        path = out / f"{name}.fbx"
        bad += S.twice(lambda p, name=name, clips=clips: bake(name, clips, p), path)
        print(f"{name}: {len(clips)} clips, {frames(clips)[-1][0] + 1} frames, {path.stat().st_size / 1024:.0f} KB")
        bad += check_file(name, clips, path)
        for (clip, a, b), row in zip(layout(clips), clips):
            two = clip in ("run", "sprint", "bound")
            table.append({"name": clip, "file": name, "firstFrame": a, "lastFrame": b, "loop": row[2], "additive": int(clip.startswith("lean")), "leftStep": 0 if two else -1, "rightStep": 10 if two else -1,
                          "speed": float(row[6]), "face": row[4], "scarf": float(row[5])})
    cut = C.write_json(out / "clips.json", {"schema": "speedrunner.clips/1", "skeleton": "gk-humanoid-22", "framesPerSecond": FPS, "count": len(table), "clips": table})
    if len(table) != 16:
        bad.append(f"{len(table)} clips")
    if not bad and put:
        src = [C.DESIGN_BLENDER / "cast.py", Path(B.__file__), S.GK / "gk_humanoid.py"]
        for name in FILES:
            C.install(out / f"{name}.fbx", C.ART / "Animation" / f"{name}.fbx")
            C.record(name, C.ART / "Animation" / f"{name}.fbx", __file__, src, "animation", 0, S.BLENDER)
        C.install(cut, C.DATA_ART / "clips.json")
        C.record("data-clips", C.DATA_ART / "clips.json", __file__, src, "data")
    C.finish(bad, "sr_runner_clips")


if __name__ == "__main__":
    main()
