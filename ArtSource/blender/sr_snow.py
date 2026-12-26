"""Script 4 of UNITY_PLAN.md section 7: loose snow as meshes, for dressing gates, stands, arches and the rim of a floor.

    blender -b --factory-startup -t 5 --python sr_snow.py -- --out <staging folder> [--install]

snow-drift-s, -m, -l: loose drifts of 1.2 x 0.35, 2.4 x 0.6 and 4.0 x 1.0 m (48, 96, 160 triangles at most). Origin on the ground in the middle; long side to the wind.
snow-bank: 6 m of bank, 1.2 m wide and 0.4 m high, along Z, both ends of the same shape, so pieces join (300). Its foot lies at Y 0.
snow-ground: 32 x 32 m, repeats in both directions (512). snow-basin: 40 x 20 m of deep powder, repeats (300 at most).
Lay ground at Y -0.22 beside a road: it then never rises above -0.05 m. The heights follow world.py: _mound, drift, berm, snow_field.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import numpy as np  # noqa: E402

sys.path.insert(0, str(C.DESIGN_BLENDER))
import kit  # noqa: E402
import world  # noqa: E402

LIMIT = {"snow-drift-s": 48, "snow-drift-m": 96, "snow-drift-l": 160, "snow-bank": 300, "snow-ground": 512, "snow-basin": 300}
GROUND_TOP = 0.17                                               # highest point of the ground tile; -0.22 + 0.17 = -0.05


def tint(low):
    """Colour of a point: 0 lit snow, 1 a hollow."""
    return C.mix(C.COLOURS["snow"], C.COLOURS["snowShade"], min(max(low, 0), 1))


def drift(size, around, rings, seed):
    dia, high = {"s": (1.2, 0.35), "m": (2.4, 0.6), "l": (4.0, 1.0)}[size]
    r = dia / 2

    def h(x, y):                                                # height and shape of world.drift, made gentle for few triangles
        X, Y = np.array([[float(x)]]), np.array([[float(y)]])
        return float((world._mound(np, X, Y, 0.12 * r, 0, r, high * 1.1, seed + 3) + 0.05 * high * (kit.fbm(X * 1.6 / r + seed, Y * 1.6 / r, seed, 2) - 0.5))[0, 0])
    m = S.Mesh()
    m.pc = []
    edge = []
    for i in range(around):
        a = 2 * math.pi * (i + 0.5) / around
        q = 0.3 * r
        while q < 2.2 * r and h(q * math.cos(a), q * math.sin(a)) > 0.03 * high:
            q += 0.02 * r
        edge.append((a, q))
    top = m.point(0, h(0, 0), 0); m.pc.append(tint(0))
    before = [top] * around
    for k in range(1, rings + 1):
        f, ring = (k / rings) ** 0.9, []
        for a, q in edge:
            x, y = f * q * math.cos(a), f * q * math.sin(a)
            hh = h(x, y) if k < rings else -0.05
            ring.append(m.point(x, hh, -y)); m.pc.append(tint(0.75 * (1 - hh / high) ** 3 + (0.12 if x > 0.2 * r else 0)))
        m._band(before, ring, "snow", 0.0)
        before = ring
    # the bands above run outwards and down: turn them, so that they face up
    m.t = [(a, c, b) for a, b, c in m.t] if up(m) < 0 else m.t
    return m


def up(m):
    """Mean upward part of the normals."""
    return sum(((S.Vector(m.p[b]) - S.Vector(m.p[a])).cross(S.Vector(m.p[c]) - S.Vector(m.p[a]))).y for a, b, c in m.t)


def wave(t, seed, n=4):
    """Repeats with period 1."""
    rnd = np.random.RandomState(seed)
    a, p = rnd.rand(n), rnd.rand(n)
    return sum((0.5 + 0.5 * a[k]) / (k + 1) * math.sin(2 * math.pi * ((k + 1) * t + p[k])) for k in range(n)) / 1.6


def grid(nx, nz, sx, sz, height, low):
    m = S.Mesh()
    m.pc = []
    idx = [[0] * (nz + 1) for _ in range(nx + 1)]
    for i in range(nx + 1):
        for k in range(nz + 1):
            x, z, h = height(i / nx, k / nz)
            idx[i][k] = m.point(x, h, z)
            m.pc.append(tint(low(i / nx, k / nz, h)))
    for i in range(nx):
        for k in range(nz):
            a, b, c, d = idx[i][k], idx[i][k + 1], idx[i + 1][k + 1], idx[i + 1][k]
            if (i + k) % 2:
                m.quad(a, b, c, d, "snow")
            else:
                m.quad(b, c, d, a, "snow")
    if up(m) < 0:
        m.t = [(a, c, b) for a, b, c in m.t]
    return m


def bank():
    length, width, high, rows = 6.0, 1.2, 0.4, 6

    def h(v, s):
        s = s % 1.0
        v = 2 * v - 1
        wide, tall, lean = 1 + 0.16 * wave(s, 2), 1 + 0.22 * wave(s, 5), 0.12 * wave(s, 8)
        c = (v - lean) / (1 + lean) if v < lean else (v - lean) / (1 - lean)
        return v * width / 2 * wide, 0.0, high * tall * max(1 - c * c, 0) ** 1.15 - 0.05
    return grid(rows, 25, width, length, lambda i, k: (h(i, k)[0], length * (k - 0.5), h(i, k)[2]), lambda i, k, q: 0.8 * (1 - max(q, 0) / high) ** 2)


def periodic(i, k, seed, many):
    """Soft waves that repeat over the tile."""
    rnd = np.random.RandomState(seed)
    out = 0.0
    for fx, fz in many:
        a, p = rnd.rand(), rnd.rand()
        out += (0.6 + 0.4 * a) / math.hypot(fx, fz) * math.sin(2 * math.pi * (fx * i + fz * k + p))
    return out


WAVES = ((1, 0), (0, 1), (1, 1), (1, -2), (2, 1), (3, 1), (-2, 3))


def ground():
    raw = [[periodic(i / 16, k / 16, 3, WAVES) for k in range(17)] for i in range(17)]
    lo, hi = min(map(min, raw)), max(map(max, raw))
    h = lambda i, k: (raw[round(i * 16)][round(k * 16)] - lo) / (hi - lo) * 0.32 + GROUND_TOP - 0.32
    return grid(16, 16, 32, 32, lambda i, k: (32 * (i - 0.5), 32 * (k - 0.5), h(i, k)), lambda i, k, q: 0.7 * (GROUND_TOP - q) / 0.32)


def basin():
    raw = [[periodic(i / 15, k / 10, 9, WAVES) for k in range(11)] for i in range(16)]
    lo, hi = min(map(min, raw)), max(map(max, raw))
    h = lambda i, k: (raw[round(i * 15)][round(k * 10)] - lo) / (hi - lo) * 0.9 - 0.45
    return grid(15, 10, 40, 20, lambda i, k: (40 * (i - 0.5), 20 * (k - 0.5), h(i, k)), lambda i, k, q: 0.9 * (0.45 - q) / 0.9)


PIECES = {"snow-drift-s": lambda: drift("s", 9, 3, 1), "snow-drift-m": lambda: drift("m", 13, 4, 2), "snow-drift-l": lambda: drift("l", 17, 5, 3), "snow-bank": bank, "snow-ground": ground, "snow-basin": basin}


def main():
    S.start(__file__)
    out, put, _ = C.options()
    bad, counts = [], {}
    for name, make in PIECES.items():
        path = out / f"{name}.fbx"

        def write(p, name=name, make=make):
            S.gk.reset_scene()
            make().object(name)
            S.export(p)
        bad += S.twice(write, path)
        faults, tris = S.common_checks(path, 64, want_triangles={name: LIMIT[name]})
        bad += faults
        counts[name] = tris.get(name, 0)
        ob = S.bpy.data.objects[name]
        pts = [ob.matrix_world @ v.co for v in ob.data.vertices]                 # Blender: z up
        size = [max(p[a] for p in pts) - min(p[a] for p in pts) for a in range(3)]
        high = max(p.z for p in pts)
        down = sum(1 for q in ob.data.polygons if (ob.matrix_world.to_3x3() @ q.normal).z < 0.02)
        print(f"{name}: {counts[name]} triangles, {size[0]:.2f} x {size[1]:.2f} m, top at {high:.2f} m, {path.stat().st_size / 1024:.0f} KB")
        if down:
            bad.append(f"{name}: {down} triangles do not face up")
        if name == "snow-ground" and high > GROUND_TOP + 1e-3:
            bad.append(f"{name}: rises to {high:.3f} m")
        if name.startswith("snow-drift"):
            want = {"s": (1.2, 0.35), "m": (2.4, 0.6), "l": (4.0, 1.0)}[name[-1]]
            if not 0.8 * want[1] < high < 1.15 * want[1] or not 0.8 * want[0] < min(size[:2]) < 1.3 * want[0]:
                bad.append(f"{name}: size {size[0]:.2f} x {size[1]:.2f} x {high:.2f} m")
        if name in ("snow-bank", "snow-ground", "snow-basin"):                   # the borders fit the next piece
            for axis in ((1,) if name == "snow-bank" else (0, 1)):
                lo, hi = min(p[axis] for p in pts), max(p[axis] for p in pts)
                a = sorted((round(p[1 - axis], 3), round(p.z, 3)) for p in pts if abs(p[axis] - lo) < 1e-3)
                b = sorted((round(p[1 - axis], 3), round(p.z, 3)) for p in pts if abs(p[axis] - hi) < 1e-3)
                if a != b:
                    bad.append(f"{name}: the borders do not fit each other")
    # preview: all pieces in the light of zone 1
    S.gk.reset_scene()
    mat = S.preview_materials()
    S.stage("zone1", 45, -60)
    for name, at in (("snow-ground", (0, 12, 0)), ("snow-drift-s", (-3.2, 0, 0.08)), ("snow-drift-m", (-1.0, 0.2, 0.09)), ("snow-drift-l", (2.6, 0.8, 0.1)), ("snow-bank", (-4.6, 4, 0.04)), ("snow-basin", (38, 14, -0.5))):
        have = set(S.bpy.data.objects)
        S.gk.import_fbx(str(out / f"{name}.fbx"))
        for ob in set(S.bpy.data.objects) - have:
            ob.location = at
            ob.data.materials.clear(); ob.data.materials.append(mat)
            if name == "snow-bank":
                ob.rotation_euler = (*ob.rotation_euler[:2], math.radians(60))
    S.look(S.camera(40), (0.5, -8.5, 3.2), (0, 1.2, 0.2))
    S.render(out / "preview-snow.png", 1600, 800)
    if not bad and put:
        for name in PIECES:
            target = C.ART / "Models" / f"{name}.fbx"
            C.install(out / f"{name}.fbx", target)
            C.record(name, target, __file__, [C.DESIGN_BLENDER / "world.py", C.DESIGN_BLENDER / "kit.py"], "mesh", counts[name], S.BLENDER)
    C.finish(bad, "sr_snow")


if __name__ == "__main__":
    main()
