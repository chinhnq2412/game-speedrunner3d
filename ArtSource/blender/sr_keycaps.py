"""Script 2 of UNITY_PLAN.md section 7: the stretchable key cap templates.

    python3 -I -B sr_keycaps.py --out <staging folder> [--install]

Writes keycaps.json (formats.md section 3). One template fits every cap of its shape: a vertex is sign x half size + offset.
The measures are those of world.keycap() in the design: a low pillow with a rounded corner of 0.30 m, a light shoulder of 0.14 m and a dished top.

What keeps the pillow look at 100 triangles: the shoulder is one flat bevel, but its normals turn from almost level at the outer edge to almost
upright at the top, so light runs over it as over a rounded edge; the normals of the top lean a little to the middle, so the dish shows.
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

HEIGHT, CORNER, SHOULDER, DISH, PRESS = 0.30, 0.30, 0.14, 0.04, 0.07
EDGE = -0.07                                                    # lower edge of the shoulder
SEAM = -0.062                                                   # surface of the snow ring
FAR_EDGE = -0.11                                                # far caps have no skirt: their shoulder reaches below the flat snow between them at -0.062
BAND = 0.16                                                     # ink band of the Bank key
SKIRT, SHOULDERS, TOP, CENTRE, SNOW = 0, 1, 2, 3, 4             # "part"
INK = 5                                                         # "tint" only
LOW, HIGH = 14.0, 78.0                                          # degrees above level: normals of the shoulder at its outer and its inner edge
LEAN = 7.0                                                      # degrees: normals of the top's rim lean this far to the middle
ROUND = 5                                                       # points of a near corner; with 3 the caps looked like octagons in the first captures, with 4 the close-up still had straight pieces
NAMES = ("signX", "signZ", "offX", "offY", "offZ", "normalX", "normalY", "normalZ", "part", "tint")


class Template:
    """Collects vertices and triangles. Axes: x right, y up, z forward; triangles clockwise seen from outside (Unity)."""

    def __init__(self, name, kinds, level):
        self.head = {"id": name, "kinds": list(kinds), "level": level}
        self.v, self.tri = [], []

    def add(self, p, y, normal, part, tint=None):
        """p: (sign x, sign z, offset x, offset z) of a point of an outline."""
        n = math.sqrt(sum(c * c for c in normal))
        self.v.append((p[0], p[1], p[2], y, p[3], *(c / n for c in normal), part, part if tint is None else tint))
        return len(self.v) - 1

    def ring(self, points, y, normal, part, tint=None):
        """normal: function of the outward direction (x, z)."""
        return [self.add(p, y, normal(p[4], p[5]), part, tint) for p in points]

    def band(self, low, high):
        """Quads between a lower or outer ring and a higher or inner one, both clockwise seen from above."""
        n = len(low)
        for i in range(n):
            j = (i + 1) % n
            self.tri += [(low[i], low[j], high[j]), (low[i], high[j], high[i])]

    def wire(self):
        out = dict(self.head)
        for k, name in enumerate(NAMES):
            out[name] = [row[k] if name in ("part", "tint") else float(row[k]) for row in self.v]
        out["triangles"] = [i for t in self.tri for i in t]
        return out


def rounded(inset, per_corner=3, corner=CORNER):
    """Outline of a rounded rectangle, inset metres inside the cap's edge, clockwise seen from above, starting at the right end of the far side.

    A point: (sign x, sign z, offset x, offset z, outward x, outward z)."""
    out = []
    for sx, sz, a0 in ((1, 1, 90), (1, -1, 0), (-1, -1, -90), (-1, 1, 180)):
        for i in range(per_corner):
            a = math.radians(a0 - 90.0 * i / (per_corner - 1))
            ox, oz = math.cos(a), math.sin(a)
            r = corner - inset
            out.append((sx, sz, -sx * corner + r * ox, -sz * corner + r * oz, ox, oz))
    return out


def circle(inset, sides):
    """The same for a round cap: its half size is its radius."""
    out = []
    for i in range(sides):
        a = math.radians(90.0 - 360.0 * i / sides)
        c, s = math.cos(a), math.sin(a)
        out.append((c, s, -inset * c, -inset * s, c, s))
    return out


def tilt(degrees):
    """Normal that points outwards and up."""
    e = math.radians(degrees)
    return lambda x, z: (math.cos(e) * x, math.sin(e), math.cos(e) * z)


def inwards(degrees):
    e = math.radians(degrees)
    return lambda x, z: (-math.sin(e) * x, math.cos(e), -math.sin(e) * z)


def near(name, kinds, centres):
    """100 triangles and more: skirt, shoulder, and a dished top round one centre point or round a row of them along x."""
    t = Template(name, kinds, 0)
    out, top = rounded(0.0, ROUND), rounded(SHOULDER, ROUND)
    t.band(t.ring(out, -HEIGHT, tilt(0), SKIRT), t.ring(out, EDGE, tilt(0), SKIRT))
    t.band(t.ring(out, EDGE, tilt(LOW), SHOULDERS), t.ring(top, 0.0, tilt(HIGH), SHOULDERS))
    rim = t.ring(top, 0.0, inwards(LEAN), TOP)
    row = []
    for i in range(centres):                                    # from the right end to the left end
        s = 1 - 2 * i / (centres - 1) if centres > 1 else 0.0
        row.append(t.add((s, 0.0, -s * 0.88, 0.0), -DISH, (0, 1, 0), CENTRE))
    n = len(rim)
    if centres == 1:
        t.tri += [(row[0], rim[i], rim[(i + 1) % n]) for i in range(n)]
        return t
    mid = centres // 2
    # the outline runs: far right corner, near right, near left, far left, ROUND points each; the long sides are a-b and the last one to 0
    a, b, last = 2 * ROUND - 1, 2 * ROUND, 4 * ROUND - 1
    t.tri += [(row[0], rim[i], rim[i + 1]) for i in range(a)] + [(row[-1], rim[i], rim[i + 1]) for i in range(b, last)]
    t.tri += [(row[mid], rim[a], rim[b]), (row[mid], rim[last], rim[0])]
    for i in range(mid):                                        # right half: fans at the two right corners
        t.tri += [(row[i + 1], row[i], rim[a]), (row[i], row[i + 1], rim[0])]
    for i in range(mid, centres - 1):                           # left half
        t.tri += [(row[i + 1], row[i], rim[b]), (row[i], row[i + 1], rim[last])]
    return t


def bank():
    t = Template("bank", (5,), 0)
    out, top, inner = circle(0.0, 24), circle(SHOULDER, 24), circle(SHOULDER + BAND, 24)
    t.band(t.ring(out, -HEIGHT, tilt(0), SKIRT), t.ring(out, EDGE, tilt(0), SKIRT))
    t.band(t.ring(out, EDGE, tilt(LOW), SHOULDERS), t.ring(top, 0.0, tilt(HIGH), SHOULDERS))
    t.band(t.ring(top, 0.0, inwards(0), TOP, INK), t.ring(inner, -0.002, inwards(3), TOP, INK))
    rim = t.ring(inner, -0.002, inwards(4), TOP)
    c = t.add((0, 0, 0, 0), -DISH, (0, 1, 0), CENTRE)
    t.tri += [(c, rim[i], rim[(i + 1) % 24]) for i in range(24)]
    return t


def far(name, kinds, shape):
    """22 triangles: shoulder and a flat top of eight points; for 20 to 60 m."""
    t = Template(name, kinds, 1)
    t.band(t.ring(shape(0.0), FAR_EDGE, tilt(LOW), SHOULDERS), t.ring(shape(SHOULDER), 0.0, tilt(HIGH), SHOULDERS))
    rim = t.ring(shape(SHOULDER), 0.0, inwards(0), TOP)
    t.tri += [(rim[0], rim[i], rim[i + 1]) for i in range(1, 7)]
    return t


def seam():
    """Snow ring round a near cap. It stays where it is when the key goes down, and then lies over the edge of the shoulder."""
    t = Template("seam", (0, 1, 2, 3, 4, 6, 7), 0)
    square = [(sx, sz, 0.12 * sx, 0.12 * sz, 0.7071 * sx, 0.7071 * sz) for sx, sz in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
    o = t.ring(square, SEAM, tilt(90), SNOW)                    # flat where four rings meet
    i = t.ring(rounded(0.02, 2), SEAM, tilt(64), SNOW)          # rises towards the cap, as snow that leans on it
    for k in range(4):
        t.tri += [(o[k], i[2 * k + 1], i[2 * k]), (o[k], i[(2 * k + 2) % 8], i[2 * k + 1]), (o[k], o[(k + 1) % 4], i[(2 * k + 2) % 8])]
    return t


def build():
    rect = (0, 1, 2, 6, 7)
    parts = [near("cap", rect, 1), near("bar", (3,), 5), near("gobar", (4,), 9), bank(),
             far("cap-far", (0, 1, 2, 3, 4, 6, 7), lambda i: rounded(i, 2)), far("bank-far", (5,), lambda i: circle(i, 8)), seam()]
    return {"schema": "speedrunner.keycaps/1", "capHeight": HEIGHT, "cornerRadius": CORNER, "press": PRESS, "templates": [p.wire() for p in parts]}


WANTED = {"cap": (100, 101), "bar": (108, 105), "gobar": (116, 109), "bank": (168, 169), "cap-far": (22, 24), "bank-far": (22, 24), "seam": (12, 12)}   # triangles, vertices
SIZES = {"cap": [(0.88, 0.88), (1.38, 0.88), (0.88, 1.44), (0.94, 1.19), (0.8863, 1.13), (1.3772, 1.005), (0.84, 0.88), (1.34, 0.88)],   # half u, half m
         "bar": [(2.38, 0.88)], "gobar": [(3.88, 0.88), (3.88, 0.94)], "bank": [(2.5, 2.5)], "cap-far": [(0.88, 0.88), (3.88, 0.94)], "bank-far": [(2.5, 2.5)], "seam": [(0.88, 0.88), (3.88, 0.94)]}


def stretch(t, hu, hm):
    """Vertices of a template at one size, as B2 computes them."""
    return [(sx * hu + ox, oy, sz * hm + oz) for sx, sz, ox, oy, oz in zip(t["signX"], t["signZ"], t["offX"], t["offY"], t["offZ"])]


def check(data):
    bad = []
    if data["schema"] != "speedrunner.keycaps/1" or {t["id"] for t in data["templates"]} != set(WANTED):
        bad.append("schema or template names")
    for t in data["templates"]:
        name, n = t["id"], len(t["signX"])
        tri = [tuple(t["triangles"][i:i + 3]) for i in range(0, len(t["triangles"]), 3)]
        if (len(tri), n) != WANTED[name]:
            bad.append(f"{name}: {len(tri)} triangles, {n} vertices, wanted {WANTED[name]}")
        if any(len(t[k]) != n for k in NAMES) or max(t["triangles"]) >= n or set(range(n)) != set(t["triangles"]):
            bad.append(f"{name}: arrays of different length, or a vertex without a triangle")
        if any(abs(s) > 1 for k in ("signX", "signZ") for s in t[k]):
            bad.append(f"{name}: a sign outside -1 to 1")
        nor = list(zip(t["normalX"], t["normalY"], t["normalZ"]))
        if any(abs(math.sqrt(sum(c * c for c in q)) - 1) > 1e-3 for q in nor):
            bad.append(f"{name}: a normal of the wrong length")
        for hu, hm in SIZES[name]:
            v = stretch(t, hu, hm)
            area = 0.0
            for a, b, c in tri:
                p, q = [v[b][k] - v[a][k] for k in range(3)], [v[c][k] - v[a][k] for k in range(3)]
                face = (p[1] * q[2] - p[2] * q[1], p[2] * q[0] - p[0] * q[2], p[0] * q[1] - p[1] * q[0])
                size = math.sqrt(sum(k * k for k in face))
                if size < 1e-5:
                    bad.append(f"{name} {hu} x {hm}: a triangle without area")
                elif min(sum(f * g for f, g in zip(face, nor[i])) / size for i in (a, b, c)) < 0.15:      # Unity: cross(b - a, c - a) looks at the viewer
                    bad.append(f"{name} {hu} x {hm}: triangle {a} {b} {c} turned round, or a normal that leaves its side")
                if face[1] > 0:
                    area += face[1] / 2
            if name in ("cap", "bar", "gobar", "bank", "cap-far", "bank-far"):
                xs, zs = [p[0] for p in v], [p[2] for p in v]
                if max(abs(max(xs) - hu), abs(min(xs) + hu), abs(max(zs) - hm), abs(min(zs) + hm)) > 1e-3:
                    bad.append(f"{name}: does not fill {hu} x {hm}")
                if abs(max(p[1] for p in v)) > 1e-6:
                    bad.append(f"{name}: the flat part is not at 0")
                corner = 0.0                                                     # distance of the outline from world.keycap(), a rounded rectangle
                for x, y, z in v:
                    if y <= EDGE + 1e-6 and name in ("cap", "bar", "gobar"):
                        qx, qz = abs(x) - (hu - CORNER), abs(z) - (hm - CORNER)
                        d = math.hypot(max(qx, 0), max(qz, 0)) + min(max(qx, qz), 0) - CORNER
                        corner = max(corner, abs(d))
                if corner > 0.005:
                    bad.append(f"{name} {hu} x {hm}: outline {corner * 1000:.1f} mm beside the design's")
                flat = 4 * hu * hm - (4 - math.pi) * CORNER ** 2 if name not in ("bank", "bank-far") else math.pi * hu * hu
                if not 0.88 < area / flat < 1.002:
                    bad.append(f"{name} {hu} x {hm}: seen from above it covers {area:.3f} of {flat:.3f} m2 (a hole or an overlap)")
        print(f"{name:9} level {t['level']} kinds {t['kinds']}: {len(tri)} triangles, {n} vertices")
    cap = next(t for t in data["templates"] if t["id"] == "cap")
    ring = next(t for t in data["templates"] if t["id"] == "seam")
    rise = SHOULDER / -EDGE                                                       # the bevel is SEAM high this far inside
    if 0.02 < (SEAM - EDGE) * rise or min(ring["offY"]) != SEAM or min(cap["offY"]) != -HEIGHT:
        bad.append("the snow ring would show a slit beside a key that is up")
    return bad


def main():
    out, put, _ = C.options()
    path = C.write_json(out / "keycaps.json", build())
    first = path.read_bytes()
    C.write_json(path, build())
    bad = check(C.read_json(path))
    if path.read_bytes() != first:
        bad.append("a second run gives other bytes")
    if not bad and put:
        target = C.DATA_ART / "keycaps.json"
        C.install(path, target)
        C.record("data-keycaps", target, __file__, [C.DESIGN_BLENDER / "world.py"], "data", triangles=sum(w[0] for w in WANTED.values()), note="triangles: the seven templates together")
    C.finish(bad, "sr_keycaps")


if __name__ == "__main__":
    main()
