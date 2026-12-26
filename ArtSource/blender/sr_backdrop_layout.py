"""Where the pieces of sr_backdrop.py stand: writes backdrop.json, and checks it from the player's camera. Needs no Blender.

    python3 -B sr_backdrop_layout.py --out <staging folder>          the folder must hold models.json of sr_backdrop.py

World axes of Unity: x to the right of a runner who follows the road, y up, z along the road. The hill side of the design is x below 0, the sky side x above 0.
"turn" is the angle round +y as Unity counts it (clockwise from above); the front of a piece looks along +z at turn 0, so a piece that faces the
runners has turn 180.

Checks, all from the camera of GDD.md section 3 (CameraRules.cs), at 6 and at 24 m/s, looked round in every direction:
at most 60 draws and 30,000 triangles in one view (a draw is one "batch": pieces that the scene builder combines to one mesh); 3 m of free snow beside every deck; nothing before Gate 1, the Bank column or the Go gate; lamps by the
rhythm of LEVEL_DESIGN.md 6; every view ahead has houses, pines and a cloud in it.
"""
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

DRAWS, TRIANGLES, FREE = 60, 30000, 3.0
RANGE = 201.0                                                   # SpeedCamera.SeeUntil: what lies wholly behind the fog is not drawn; the fog closes at 200 m in the hall and earlier in the zones
CELL = 40.0                                                   # pieces of one side and one stretch of this length are drawn as one mesh
GROUND = -0.22                                                  # DeckMeshBuilder.GroundHeight


# ---------------------------------------------------------------- the course

class Course:
    """Places and outlines of the decks up to the shut gate of the second plaza, from the area files."""

    def __init__(self):
        hall, z1, plaza, z2 = (C.read_json(C.AREAS / f"{n}.json") for n in ("hall", "zone1", "plaza", "zone2"))
        self.hall = (hall["deck"]["centre"][0], hall["deck"]["centre"][1], hall["deck"]["radius"])
        self.alcoves = [(a["at"][0], a["at"][1], a["radius"]) for a in hall["alcoves"]]
        half, neck = hall["deck"]["neckHalfWidth"], hall["deck"]["neckToY"]
        self.boxes = [(-half, half, self.hall[1], neck)]        # x from, to, z from, to
        self.z1 = z1["originZ"]
        for i in z1["islands"]:
            self.boxes.append((-i["u"] - i["width"] / 2, -i["u"] + i["width"] / 2, self.z1 + i["m"][0], self.z1 + i["m"][1]))
        self.basin = (self.z1, self.z1 + z1["length"], z1["basinDepth"])
        self.p1 = self.z1 + z1["length"]
        self.boxes.append((-plaza["width"] / 2, plaza["width"] / 2, self.p1, self.p1 + plaza["length"]))
        self.z2 = z2["originZ"]
        self.yard = z2["width"] / 2
        self.p2 = self.z2 + z2["length"]
        self.end = self.p2 + plaza["length"]
        self.boxes += [(-self.yard, self.yard, self.z2, self.p2), (-plaza["width"] / 2, plaza["width"] / 2, self.p2, self.end)]
        post = 1.4
        g, go, b = hall["gate"], plaza["go"], plaza["bank"]
        self.gate1 = (g["at"][0], g["at"][1], g["opening"] / 2 + post, g["header"] + 1.4)                       # x, z, half width with posts, top of the header
        self.gate2 = (-go["u"], self.p1 + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4)
        self.bank = (-b["u"], self.p1 + b["m"], b["diameter"] / 2, b["column"])
        self.arch2 = (0, self.p2 - 0.7, (go["opening"] / 2 + post) * 1.18, go["header"] + 1.4)                  # WorldScenery: ArchBefore, ArchWidth
        self.gate3 = (-go["u"], self.p2 + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4)
        self.bank2 = (-b["u"], self.p2 + b["m"], b["diameter"] / 2, b["column"])
        self.lights = {q["id"]: q for q in C.palette()["lights"]}
        self.spans = {"hall": (self.hall[1] - self.hall[2], neck), "zone1": (self.z1, self.p1), "plaza1": (self.p1, self.p1 + plaza["length"]), "zone2": (self.z2, self.p2),
                      "plaza2": (self.p2, self.end)}

    def away(self, x, z, alcoves=True):
        """Distance to the nearest deck, below 0 inside (GroundMeshBuilder.DeckDistance); with the alcoves of the hall if wanted."""
        d = math.hypot(x - self.hall[0], z - self.hall[1]) - self.hall[2]
        for a, b, c, e in self.boxes:
            ox, oz = max(a - x, x - b), max(c - z, z - e)
            d = min(d, math.hypot(max(ox, 0), max(oz, 0)) + min(0, max(ox, oz)))
        if alcoves:
            d = min([d] + [math.hypot(x - ax, z - az) - r for ax, az, r in self.alcoves])
        return d


COURSE = Course()


# ---------------------------------------------------------------- the snow of GroundMeshBuilder.cs, on a level road

def _hash(x, y, seed):
    h = (x * 374761393 + y * 668265263 + seed * 2246822519) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h ^= h >> 16
    return (h & 0xFFFFFF) / 0xFFFFFF


def value(x, y, seed):
    ix, iy = math.floor(x), math.floor(y)
    ease = lambda t: t * t * t * (t * (t * 6 - 15) + 10)
    fx, fy = ease(x - ix), ease(y - iy)
    a, b, c, d = _hash(ix, iy, seed), _hash(ix + 1, iy, seed), _hash(ix, iy + 1, seed), _hash(ix + 1, iy + 1, seed)
    low, high = a + (b - a) * fx, c + (d - c) * fx
    return low + (high - low) * fy


def layers(x, y, seed):
    return (value(x, y, seed) * 4 + value(x * 2.1, y * 2.1, seed + 1) * 2 + value(x * 4.3, y * 4.3, seed + 2)) / 7


def step(a, b, v):
    t = min(1.0, max(0.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


def height(x, z):
    """GroundMeshBuilder.Height for a course whose road lies at y 0 everywhere."""
    outside = COURSE.away(x, z, alcoves=False)
    waves = 0.36 * (layers(x * 0.16, z * 0.11, 3) - 0.42) * (0.25 + 0.75 * step(0, 4, outside))
    hills = step(9, 75, outside) * (1.2 + 11 * max(0.0, layers(x * 0.021 + 7, z * 0.016, 5) - 0.28))
    h = GROUND + waves + hills - 0.45 * min(1.0, max(0.0, -outside / 0.5 + 0.25))
    a, b, deep = COURSE.basin
    k = step(a + 1.5, a + 8, z) * (1 - step(b - 8, b - 1.5, z)) * (1 - step(9, 24, abs(x)))
    if k > 0:
        h += (-deep + 0.9 * (layers(x * 0.2, z * 0.17, 9) - 0.5) - h) * k
    return h


# ---------------------------------------------------------------- placing

class Town:
    def __init__(self, models):
        self.models, self.rows, self.discs = models, [], []

    def reach(self, model, scale):
        m = self.models[model]
        return scale * math.hypot(m["width"], m["depth"]) / 2

    def add(self, area, model, x, z, turn=0.0, scale=1.0, y=None, sink=0.0, follow=0, shadow=0, batch=None):
        ground, side = y is None, "l" if x < 0 else "r"
        batch = batch or (f"far-{'back' if z < -60 else side if abs(x) > 105 else 'front'}" if follow else f"{area}-{side}{int((z + 150) // CELL)}{'-near' if shadow else ''}")
        self.rows.append({"area": area, "batch": batch, "model": model, "x": round(x, 2), "y": round(height(x, z) - sink if ground else y, 2), "z": round(z, 2),
                          "turn": round(turn % 360, 1), "scale": round(scale, 3), "ground": int(ground), "sink": round(sink, 2), "follow": follow, "shadow": shadow})
        if not follow:
            self.discs.append((x, z, self.reach(model, scale)))

    def free(self, model, x, z, scale, near=0.8, deck=FREE + 0.3):
        """Whether a piece fits: away from the decks and not inside another piece (near: how much of the two radii must lie between them)."""
        r = self.reach(model, scale)
        return COURSE.away(x, z) > deck + r * 0.9 and all(math.hypot(x - a, z - b) > near * (r + q) for a, b, q in self.discs)

    def wood(self, area, spots, rnd, big=1.0, shadow=0):
        """Pines and groves at the given places; a place that does not fit is moved outwards a little, or left out."""
        for i, (x, z, model, size) in enumerate(spots):
            scale = size * big * rnd.uniform(0.92, 1.1)
            along = 90 * (1 if x < 0 else -1) + rnd.uniform(-25, 25) if "grove" in model else rnd.uniform(0, 360)      # the long side of a grove lies along the slope
            for k in range(6):
                px = x + math.copysign(0.8 * k, x)
                if self.free(model, px, z, scale):
                    self.add(area, model, px, z, along, scale, sink=0.55 * scale, shadow=shadow)
                    break


PINES = ("prop-pine-m", "prop-pine-l", "prop-pine-m", "prop-pine-s")
FACE = lambda x, z, tx, tz: math.degrees(math.atan2(tx - x, tz - z))                                                # turn that looks from (x, z) to (tx, tz)
BANNERS = ("prop-banner-a", "prop-banner-b")


def polar(angle, r):
    """A place round the hall: angle in degrees from straight ahead, plus to the right."""
    a = math.radians(angle)
    return COURSE.hall[0] + r * math.sin(a), COURSE.hall[1] + r * math.cos(a)


def hall(t):
    rnd, (cx, cz, _) = random.Random(5), COURSE.hall
    for angle, r, scale in ((21, 28.6, 1.0), (72, 28.6, 0.92), (128, 28.6, 1.0)):
        for s in (-1, 1):
            x, z = polar(s * angle, r)
            t.add("hall", "prop-road-lamp", x, z, FACE(x, z, cx, cz - 3), scale, y=0.0, shadow=1)
    for k, angle in enumerate((27.5, 60, 84)):
        for s in (-1, 1):
            x, z = polar(s * angle, 28.2)
            t.add("hall", BANNERS[(k + (s > 0)) % 2], x, z, 180 if s < 0 else 180, 1.0, y=0.0, shadow=1)
    first = [(30, 38), (39, 40), (52, 36), (64, 34), (77, 35), (92, 34), (106, 35), (121, 35), (137, 34), (152, 35), (168, 34)]
    for i, (angle, r) in enumerate(first):
        for s in (-1, 1):
            x, z = polar(s * (angle + rnd.uniform(-2.5, 2.5)), r + rnd.uniform(-1, 3))
            t.wood("hall", [(x, z, ("prop-pine-l", "prop-grove-b", "prop-pine-m", "prop-grove-a")[(i + 2 * (s > 0)) % 4], 0.95)], rnd, shadow=1)
    for i, angle in enumerate(range(26, 180, 25)):
        for s in (-1, 1):
            x, z = polar(s * (angle + rnd.uniform(-5, 5)), rnd.uniform(49, 57))
            t.wood("hall", [(x, z, ("prop-grove-b", "prop-pine-l")[(i + (s > 0)) % 2], 1.1)], rnd)
    names = "fbdace"
    for i, angle in enumerate((40, 62, 84, 107, 131, 156, 180)):                      # the first row stands free; ahead of the hall the rows of zone 1 take over
        for s in (-1, 1) if angle < 180 else (1,):
            x, z = polar(s * angle, 83 + 6 * (i % 2))
            t.add("hall", f"prop-city-block-{names[(i * 2 + (s > 0)) % 6]}{'' if angle < 80 else '-far'}", x, z, FACE(x, z, cx, cz), 1.0, sink=0.6)
    for i, angle in enumerate((51, 75, 100, 126, 154)):
        for s in (-1, 1):
            x, z = polar(s * angle, 107 + 5 * (i % 2))
            t.add("hall", f"prop-city-block-{names[(i * 2 + 3 + (s > 0)) % 6]}-far", x, z, FACE(x, z, cx, cz), 1.15, sink=0.6)


def zone1(t):
    rnd = random.Random(12)
    a, b = COURSE.basin[0], COURSE.basin[1]
    m = 12.0
    while m < 180:                                                                   # the rhythm of LEVEL_DESIGN.md 6
        t.add("zone1", "prop-road-lamp", 9.3, a + m, 235, 0.95, y=0.0, shadow=1)
        m += 12 if m < 156 else 6
    for i, m in enumerate((10, 41, 74, 103, 133, 162)):
        t.add("zone1", BANNERS[i % 2], -9.4, a + m, 180, 1.0, y=0.0, shadow=1)
    for i in range(10):                                                              # the slopes of the basin
        for s in (-1, 1):
            z = a + 12 + 18 * i + rnd.uniform(-4, 4)
            t.wood("zone1", [(s * (14.5 + rnd.uniform(0, 5)), z, ("prop-grove-b", "prop-pine-l", "prop-grove-a", "prop-pine-m")[(i + 2 * (s > 0)) % 4], 1.0)], rnd, shadow=1)
    for i in range(7):                                                               # the edge of the wood
        for s in (-1, 1):
            z = a + 24 + 26 * i + (9 if s > 0 else 0) + rnd.uniform(-3, 3)
            t.wood("zone1", [(s * (28 + rnd.uniform(0, 5)), z, ("prop-pine-l", "prop-grove-b")[(i + (s > 0)) % 2], 1.1)], rnd)
    town(t, "zone1", a + 34, b + 8, rnd, 0)


def town(t, area, z0, z1, rnd, shift, then=None):
    """Two rows of houses on each side. They look at the runners who come up the road. then: (z from which on they belong to the next area, its name)."""
    at = lambda q: then[1] if then and q > then[0] else area
    names, i = "acebdf", 0
    z = z0
    while z < z1:
        for s in (-1, 1):
            x = s * (57 + 7 * (i % 2) + rnd.uniform(-1.5, 1.5))
            q = z + (10 if s > 0 else 0)
            t.add(at(q), f"prop-city-block-{names[(i + shift + 3 * (s > 0)) % 6]}", x, q, FACE(x, q, 0, q - 66), rnd.uniform(0.86, 0.98), sink=0.6)     # beside the road the plain ones would be told apart
            x, q = s * (87 + 8 * ((i + 1) % 2)), q + 13
            t.add(at(q), f"prop-city-block-{names[(2 * i + shift + 1 + 2 * (s > 0)) % 6]}-far", x, q, FACE(x, q, 0, q - 90), rnd.uniform(1.05, 1.25), sink=0.6)
        z += 29
        i += 1


def plaza1(t):
    a = COURSE.p1
    for s in (-1, 1):
        t.add("plaza1", "prop-banner-line", s * 12.2, a + 7.5, 90, 1.0, y=0.0, shadow=1)
    t.wood("plaza1", [(-17, a + 3, "prop-pine-l", 1.0), (17.5, a + 5, "prop-grove-b", 1.0), (-18.5, a + 14, "prop-grove-b", 1.0), (18.5, a + 17, "prop-pine-l", 0.95),
                      (-28, a + 8, "prop-grove-a", 1.1), (30, a + 14, "prop-grove-a", 1.1)], random.Random(2), shadow=1)


def stands(t):
    """The two peg stands of LEVEL_DESIGN.md 4.2 beside boxes A and B, as near as the free snow beside the deck allows. Each is a draw of its own, and keeps the wood off with four discs."""
    wide, deep = (t.models["prop-yard-stand"][k] for k in ("width", "depth"))
    for s in (-1, 1):
        x, z = s * (COURSE.yard + FREE + 0.02 + deep / 2), COURSE.z2 + 14
        t.add("zone2", "prop-yard-stand", x, z, -90 * s, y=-0.25, batch=f"zone2-stand-{'l' if s < 0 else 'r'}")
        t.discs[-1:] = [(x, z + wide * (k - 1.5) / 4, math.hypot(wide / 4, deep) / 2) for k in range(4)]


def zone2(t):
    stands(t)
    rnd, near = random.Random(31), random.Random(32)
    a, b = COURSE.z2, COURSE.p2
    for i in range(6):
        for s in (-1, 1):
            z = a + 6 + 20 * i + (8 if s > 0 else 0) + rnd.uniform(-3, 3)
            if z > a + 31:                                                           # up to there a stand hides it
                t.wood("zone2", [(s * (31 + rnd.uniform(0, 4)), z, ("prop-grove-a", "prop-grove-b")[(i + (s > 0)) % 2], 1.1)], rnd)
    town(t, "zone2", a + 14, b + 40, rnd, 2, (b, "plaza2"))
    for i, m in enumerate(range(38, 108, 11)):                                       # beside boxes C and D, where no stand is
        for s in (-1, 1):
            t.wood("zone2", [(s * (19 + near.uniform(0, 4)), a + m + (5 if s > 0 else 0), "prop-grove-b" if i == 2 else PINES[i % 3], 1.0)], near)


def plaza2(t):
    """The second plaza and what is seen over its shut gate, where zone 3 will go on. The left side stays open for Beacon Hill."""
    rnd, a, e = random.Random(8), COURSE.p2, COURSE.end
    for s in (-1, 1):
        t.add("plaza2", "prop-banner-line", s * 12.2, a + 7.5, 90, 1.0, y=0.0, shadow=1)
    t.wood("plaza2", [(17, a + 6, "prop-pine-l", 1.0), (-17.5, a + 6, "prop-grove-b", 1.0), (18.5, a + 15, "prop-grove-b", 1.0), (-18, a + 17, "prop-pine-l", 1.0),
                      (29, a + 9, "prop-grove-b", 1.1), (-29, a + 13, "prop-grove-b", 1.1)], rnd, shadow=1)
    t.wood("plaza2", [(-13, e + 9, "prop-grove-b", 1.0), (-2, e + 15, "prop-pine-l", 1.0), (10, e + 10, "prop-grove-b", 1.05), (21, e + 8, "prop-pine-l", 1.0),
                      (-23, e + 6, "prop-pine-l", 1.0), (4, e + 26, "prop-grove-a", 1.1), (-17, e + 27, "prop-grove-b", 1.1), (24, e + 25, "prop-pine-l", 1.0)], rnd)
    for x, z, w in ((-2, 58, "e"), (18, 52, "a"), (38, 62, "d"), (9, 88, "f-far"), (30, 92, "c-far")):
        t.add("plaza2", f"prop-city-block-{w}", x, e + z, FACE(x, e + z, 0, e - 20), 1.0, sink=0.6)
    town(t, "plaza2", e + 25, e + 83, rnd, 7)                                        # goes on with the 29 m rhythm of zone 2


def far(t):
    """The horizon. It moves along the road with the camera: z counts from the camera, x and y stay."""
    add = lambda model, x, z, turn, scale=1.0, y=-1.5: t.add("far", model, x, z, turn, scale, y=y, follow=1)
    add("prop-crown-hill", -49, 150, 180, 1.0, -1.0)
    add("prop-snow-hill-a", 72, 158, 188, 1.1)
    add("prop-snow-hill-b", -128, 118, 135, 1.2)
    add("prop-snow-hill-b", 140, 92, 236, 1.2)
    add("prop-snow-hill-a", -150, 0, 90, 1.3)
    add("prop-snow-hill-a", 150, -20, 270, 1.3)
    add("prop-snow-hill-b", -95, -115, 40, 1.2)
    add("prop-snow-hill-a", 10, -150, 0, 1.2)
    add("prop-snow-hill-b", 100, -112, 318, 1.2)
    for model, x, z, scale in (("d", 27, 140, 1.15), ("a", 47, 146, 1.2), ("f", 68, 138, 1.25), ("c", -92, 132, 1.25), ("b", -24.5, 156, 1.0)):
        add(f"prop-city-block-{model}-far", x, z, FACE(x, z, 0, 0), scale)
    for model, x, y, z, scale in (("a", -74, 24, 152, 0.9), ("b", 40, 27, 156, 0.85), ("b", -12, 36, 160, 1.0), ("a", 108, 25, 128, 1.0), ("a", -140, 27, 70, 1.0), ("b", 150, 30, 30, 1.0),
                                  ("a", -90, 28, -130, 1.0), ("b", 60, 30, -150, 1.0)):
        add(f"prop-cloud-{model}", x, z, FACE(x, z, 0, 0), scale, y)


# ---------------------------------------------------------------- checks from the camera

class Camera:
    """CameraRules.cs without smoothing. plaza: the share of the pull-back on a plaza. yaw: degrees to the right of straight ahead, by a drag."""

    def __init__(self, x, z, speed=6.0, plaza=0.0, yaw=0.0, side=0.0, aspect=2400 / 1080):
        f = min(max((speed - 6) / 18, 0), 1)
        back, up, aim, self.fov = 6.5 + 2 * f + 2 * plaza, 3.4 + 0.6 * f + 0.8 * plaza, 5.5 + 6.5 * f, 50 + 10 * f
        a = math.radians(yaw)
        self.ahead, self.right = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a))
        x += side
        self.at = (x - self.ahead[0] * back, up, z - self.ahead[1] * back)
        self.to = (x + self.ahead[0] * aim, 0.0, z + self.ahead[1] * aim)
        self.pitch = math.atan2(up, back + aim)
        self.tan = math.tan(math.radians(self.fov / 2))
        self.aspect = aspect

    def view(self, p):
        """(right, up, depth) of a world point."""
        dx, dy, dz = p[0] - self.at[0], p[1] - self.at[1], p[2] - self.at[2]
        flat = dx * self.ahead[0] + dz * self.ahead[1]
        c, s = math.cos(self.pitch), math.sin(self.pitch)
        return dx * self.right[0] + dz * self.right[1], dy * c + flat * s, flat * c - dy * s

    def sees(self, corners):
        """As Unity decides it: a box is drawn unless all its corners lie outside one side of the view."""
        q = [self.view(p) for p in corners]
        if all(d < 0.3 for *_, d in q) or all(d > RANGE for *_, d in q):
            return False
        t = self.tan
        return not (all(r > d * t * self.aspect for r, _, d in q) or all(r < -d * t * self.aspect for r, _, d in q) or all(u > d * t for _, u, d in q) or all(u < -d * t for _, u, d in q))


def frame(row, model, cam_z=0.0):
    """Middle, half width, half depth, foot, top and the two level axes of a piece."""
    a, s = math.radians(row["turn"]), row["scale"]
    return ((row["x"], row["z"] + (cam_z if row["follow"] else 0)), s * model["width"] / 2, s * model["depth"] / 2, row["y"] + s * model["foot"], row["y"] + s * model["height"],
            (math.cos(a), -math.sin(a)), (math.sin(a), math.cos(a)))


def corners(f):
    """Corners of the box along the world axes, which is what Unity tests."""
    (x, z), w, d, low, high, side, front = f
    ex, ez = abs(side[0]) * w + abs(front[0]) * d, abs(side[1]) * w + abs(front[1]) * d
    return [(x + i * ex, y, z + k * ez) for i in (-1, 1) for k in (-1, 1) for y in (low, high)]


def around(boxes):
    """The box round several boxes: what Unity tests for a combined mesh."""
    lo, hi = [min(p[a] for b in boxes for p in b) for a in range(3)], [max(p[a] for b in boxes for p in b) for a in range(3)]
    return [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]


def crosses(a, b, f):
    """Whether the straight line from a to b passes through a piece, as a turned box."""
    (x, z), w, d, low, high, side, front = f
    lo, hi = 0.0, 1.0
    for p, q, m in (((a[0] - x) * side[0] + (a[2] - z) * side[1], (b[0] - x) * side[0] + (b[2] - z) * side[1], (-w, w)),
                    ((a[0] - x) * front[0] + (a[2] - z) * front[1], (b[0] - x) * front[0] + (b[2] - z) * front[1], (-d, d)), (a[1], b[1], (low, high))):
        if abs(q - p) < 1e-9:
            if not m[0] <= p <= m[1]:
                return False
            continue
        s, e = sorted(((m[0] - p) / (q - p), (m[1] - p) / (q - p)))
        lo, hi = max(lo, s), min(hi, e)
    return lo < hi


def shown(area, tavi_z, eye_z):
    """AreaStreamer.cs: the scenery of an area is switched off while the area lies behind the fog. The later of its two limits is taken."""
    if area == "far":
        return True
    start, end = COURSE.spans[area]
    reach = COURSE.lights["hall" if tavi_z < COURSE.z1 + 10 else "zone1" if tavi_z < COURSE.z2 + 10 else "zone2"]["fogTo"]          # the light of zone 2 stays: gate 3 is shut
    return max(start - eye_z, eye_z - end) < reach + 12


def stops():
    """Places of Tavi along the way: (name, x, z, plaza share, side of the camera)."""
    out = [(f"hall {x:.0f},{z:.0f}", x, z, 0, 0) for x, z in ((0, 0), (0, 12), (0, 24), (-14, 7), (14, 7), (0, -13), (-8, 20), (9, 14))]
    out += [(f"zone 1 m {m}", 0, COURSE.z1 + m, 0, 0) for m in range(0, 180, 12)]
    for m in (2, 8, 14, 20):
        for u in (0, 4.5, -3):
            out.append((f"plaza m {m} u {u}", -u, COURSE.p1 + m, 1, -0.3 * (1.25 - u)))
            out.append((f"plaza 2 m {m} u {u}", -u, COURSE.p2 + m, 1, -0.3 * (1.25 - u)))
    out += [(f"zone 2 m {m}", x, COURSE.z2 + m, 0, 0) for m in range(0, 110, 9) for x in (0, -8, 8)]
    return out


def check(town):
    bad, worst, rows, models = [], {}, town.rows, town.models
    for r in rows:
        if r["follow"]:                                                              # the horizon passes over every place of the road once
            f = frame(r, models[r["model"]])
            near = min(abs(c[0]) for c in corners(f)) if min(c[0] for c in corners(f)) * max(c[0] for c in corners(f)) > 0 else 0
            if r["z"] > 0 and f[3] < 5 and near < 13 + FREE:
                bad.append(f"far {r['model']} at x {r['x']}: only {near:.1f} m beside the middle of the road")
            continue
        f = frame(r, models[r["model"]])
        (x, z), w, d, _, _, side, front = f
        ring = [(x + side[0] * w * i / 4 + front[0] * d * k / 4, z + side[1] * w * i / 4 + front[1] * d * k / 4) for i in range(-4, 5) for k in range(-4, 5)]
        gap = min(COURSE.away(*q) for q in ring)
        if gap < FREE:
            bad.append(f"{r['area']} {r['model']} at {r['x']}, {r['z']}: {gap:.2f} m beside a deck")
        early = COURSE.spans[r["area"]][0] - min(c[2] for c in corners(f))
        if r["area"] != "hall" and early > 17:                                       # its area comes on where the fog closes: a tenth of the way before that it could be seen to pop up
            bad.append(f"{r['area']} {r['model']} at {r['x']}, {r['z']}: {early:.1f} m before its area")
    # what stands in a view: the draws are the batches, the pieces are counted to see that the picture is full
    empty, batches = [], {}
    for r in rows:
        batches.setdefault(r["batch"], []).append(r)
    for name, group in batches.items():
        if len({(r["area"], r["follow"], r["shadow"]) for r in group}) > 1:
            bad.append(f"batch {name} mixes areas, shadows or the horizon with the road")
    size = {k: sum(models[r["model"]]["triangles"] for r in g) for k, g in batches.items()}
    fixed = {k: around([corners(frame(r, models[r["model"]])) for r in g]) for k, g in batches.items() if not g[0]["follow"]}
    for name, x, z, plaza, side in stops():
        for speed in (6, 24) if not plaza else (6,):
            for yaw in range(0, 360, 15):
                cam = Camera(x, z, speed, plaza, yaw, side)
                boxes = {k: fixed.get(k) or around([corners(frame(r, models[r["model"]], cam.at[2])) for r in g]) for k, g in batches.items()}
                drawn = [k for k, b in boxes.items() if shown(batches[k][0]["area"], z, cam.at[2]) and cam.sees(b)]
                tris = sum(size[k] for k in drawn)
                where = f"{name}, {speed} m/s, {yaw} degrees"
                worst["draws"] = max(worst.get("draws", (0, "")), (len(drawn), where))
                worst["triangles"] = max(worst.get("triangles", (0, "")), (tris, where))
                if len(drawn) > DRAWS or tris > TRIANGLES:
                    bad.append(f"{where}: {len(drawn)} draws, {tris} triangles")
                if yaw == 0:
                    seen = [r for r in rows if shown(r["area"], z, cam.at[2]) and cam.sees(corners(frame(r, models[r["model"]], cam.at[2])))]
                    worst["pieces ahead"] = max(worst.get("pieces ahead", (0, "")), (len(seen), where))
                    kinds = {k: sum(1 for r in seen if k in r["model"]) for k in ("city", "pine", "grove", "cloud", "crown")}
                    if kinds["city"] < 6 or kinds["pine"] + kinds["grove"] < 4 or not kinds["cloud"] or not kinds["crown"]:
                        empty.append(f"{name} at {speed} m/s: {kinds}")
    bad += empty
    # landmarks: from the middle of the road, and one metre and a half to both sides of it
    still = [(r, frame(r, models[r["model"]])) for r in rows]

    def hidden(name, target, eyes, plaza):
        x, z, half, top = target
        goals = [(x + half * i / 4, top * k / 4, z) for i in range(-4, 5) for k in range(1, 5)]
        blocked = {}
        for ez in eyes:
            for ex in (-1.5, 0, 1.5):
                for speed in (6, 24):
                    cam = Camera(ex, ez, speed, plaza)
                    for r, f in still:
                        g = frame(r, models[r["model"]], cam.at[2]) if r["follow"] else f
                        if any(crosses(cam.at, p, g) for p in goals):
                            blocked.setdefault(f"{r['model']} at {r['x']}, {r['z']}", ez)
        bad.extend(f"{k} stands before the {name}, seen from z {v}" for k, v in blocked.items())
    hidden("header of Gate 1", COURSE.gate1, range(-14, 27, 4), 0)
    hidden("Bank column", COURSE.bank, range(int(COURSE.bank[1]) - 60, int(COURSE.bank[1]) - 4, 4), 0)
    hidden("Bank column", COURSE.bank, range(COURSE.p1 + 1, COURSE.p1 + 6, 2), 1)
    hidden("Go gate", COURSE.gate2, range(int(COURSE.gate2[1]) - 64, int(COURSE.gate2[1]) - 3, 4), 0)
    for name, goal in (("Bank column of plaza 2", COURSE.bank2), ("arch of plaza 2", COURSE.arch2), ("Go gate of plaza 2", COURSE.gate3)):
        hidden(name, goal, range(int(goal[1]) - 64, int(goal[1]) - 3, 4), 0)
    # the rhythm of the lamps
    lamps = sorted(r["z"] - COURSE.z1 for r in rows if r["area"] == "zone1" and r["model"] == "prop-road-lamp")
    if any(r["x"] < 0 for r in rows if r["area"] == "zone1" and r["model"] == "prop-road-lamp") or any(abs(b - a - (12 if b <= 156 else 6)) > 0.01 for a, b in zip(lamps, lamps[1:])):
        bad.append(f"the lamps of zone 1 stand at m {lamps}")
    if any(r["model"] == "prop-road-lamp" for r in rows if r["area"] == "zone2"):
        bad.append("a lamp beside Klonk")
    return bad, worst


def make(folder):
    models = {m["id"]: m for m in C.read_json(folder / "models.json")["models"]}
    t = Town(models)
    for part in (hall, zone1, plaza1, zone2, plaza2, far):
        part(t)
    used = sorted({r["model"] for r in t.rows})
    casts = {r["model"] for r in t.rows if r["shadow"]}
    data = {"schema": "speedrunner.backdrop/1", "models": [{"id": n, "triangles": models[n]["triangles"], "shadow": int(n in casts)} for n in used], "objects": t.rows}
    return t, data


def main():
    out, put, _ = C.options()
    town_, data = make(out)
    path = C.write_json(out / "backdrop.json", data)
    first = path.read_bytes()
    C.write_json(path, make(out)[1])
    bad, worst = check(town_)
    if path.read_bytes() != first:
        bad.append("a second run gives other bytes")
    areas = {}
    for r in town_.rows:
        areas[r["area"]] = areas.get(r["area"], 0) + 1
    print(f"{len(town_.rows)} pieces: " + ", ".join(f"{k} {v}" for k, v in areas.items()))
    print(f"{sum(town_.models[r['model']]['triangles'] for r in town_.rows)} triangles in {len({r['batch'] for r in town_.rows})} batches")
    for k, v in sorted(worst.items()):
        print(f"most {k} in a view: {v[0]} at {v[1]}")
    if not bad and put:
        target = C.DATA_ART / "backdrop.json"
        C.install(path, target)
        C.record("data-backdrop", target, __file__, [out / "models.json"] if C.is_ours(out / "models.json") else [], "data", note="where the town stands")
    C.finish(bad, "sr_backdrop_layout")


if __name__ == "__main__":
    main()
