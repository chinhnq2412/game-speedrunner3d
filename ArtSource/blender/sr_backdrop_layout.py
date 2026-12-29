"""Where the pieces of sr_backdrop.py stand: writes backdrop.json, and checks it from the player's camera. Needs no Blender.

    python3 -B sr_backdrop_layout.py --out <staging folder> [--whole]          the folder must hold models.json of sr_backdrop.py

The town reaches as far as the road is open (plaza.json, go.shutFrom), for the builder of the scene wants to find every piece again. --whole lays the whole road to
the Crown before that, to look at it and to check it; it cannot be installed.

World axes of Unity: x to the right of a runner who follows the road, y up, z along the road. The hill side of the design is x below 0, the sky side x above 0.
"turn" is the angle round +y as Unity counts it (clockwise from above); the front of a piece looks along +z at turn 0, so a piece that faces the
runners has turn 180.

Checks, all from the camera of GDD.md section 3 (CameraRules.cs), at 6 and at 24 m/s, looked round in every direction:
at most 60 draws and 30,000 triangles in one view, 45 and 28,000 from zone 4 on (a draw is one "batch": pieces that the scene builder combines to one mesh); 3 m of free snow beside every
deck, for all that reaches up to it; nothing before Gate 1, the Bank column, the Go gate or an arch; lamps by the rhythm of LEVEL_DESIGN.md 6; every view ahead has houses, pines and a cloud in it;
beside zones 4, 7, 8 and 9 and plaza 7 no cloud near the deck comes up to it, and beside zone 4 no pine stands close to it.
"""
import math
import random
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

DRAWS, TRIANGLES, FREE = 60, 30000, 3.0
HIGH_DRAWS, HIGH_TRIANGLES = 45, 28000                          # from zone 4 on, where the moving pieces of the zones, their lamps and walls come on top
BELOW = 3.0                                                     # what ends so far below the road stands beside no deck
WHOLE = "--whole" in sys.argv
RANGE = 201.0                                                   # SpeedCamera.SeeUntil: what lies wholly behind the fog is not drawn; the fog closes at 200 m in the hall and earlier in the zones
PARTS = 4                                                       # processes that look round at the same time
CELL = 40.0                                                   # pieces of one side and one stretch of this length are drawn as one mesh
GROUND = -0.22                                                  # DeckMeshBuilder.GroundHeight
HIGHEST_HILL = 45.0                                             # GroundMeshBuilder.HighestHill
FAR_RISES = 0.35                                                # AreaStreamer.FarRises: share of the height of the road by which the horizon comes up with it


# ---------------------------------------------------------------- the course

def between(xs, ys, x):
    """The value at x on the line through the points, level before the first and after the last one."""
    if x <= xs[0]:
        return ys[0]
    for (a, c), (b, d) in zip(zip(xs, ys), zip(xs[1:], ys[1:])):
        if x <= b:
            return c + (d - c) * (x - a) / (b - a)
    return ys[-1]


CROWN_LONG, CROWN_HALF, CROWN_FOOT = 24.0, 8.0, 17.0                                 # README of zones 4 to 9: the plaza of the Crown, its width as in picture 34, and where its steps begin (GrandPlan.cs)


class Course:
    """Places and outlines of the decks up to the plaza with the shut gate, from the area files."""

    def __init__(self):
        hall, z1, plaza, z2, z3, z4 = (C.read_json(C.AREAS / f"{n}.json") for n in ("hall", "zone1", "plaza", "zone2", "zone3", "zone4"))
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
        self.z3, self.ramp, self.hill = z3["originZ"], z3["ramp"], z3["width"] / 2
        self.p3 = self.z3 + z3["length"] - (self.ramp["to"] - self.ramp["from"]) + self.ramp["run"]
        self.end3 = self.p3 + plaza["length"]
        self.boxes += [(-self.hill, self.hill, self.z3, self.p3), (-plaza["width"] / 2, plaza["width"] / 2, self.p3, self.end3)]
        self.z4, self.alley = z4["originZ"], z4["width"] / 2
        self.p4 = self.z4 + z4["length"]
        self.end4 = self.p4 + plaza["length"]
        self.boxes += [(-self.alley, self.alley, self.z4, self.p4), (-plaza["width"] / 2, plaza["width"] / 2, self.p4, self.end4)]
        post = 1.4
        g, go, b = hall["gate"], plaza["go"], plaza["bank"]
        self.gate1 = (g["at"][0], g["at"][1], g["opening"] / 2 + post, g["header"] + 1.4)                       # x, z, half width with posts, top of the header
        self.gate2 = (-go["u"], self.p1 + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4)
        self.bank = (-b["u"], self.p1 + b["m"], b["diameter"] / 2, b["column"])
        self.arch2 = (0, self.p2 - 0.7, (go["opening"] / 2 + post) * 1.18, go["header"] + 1.4)                  # WorldScenery: ArchBefore, ArchWidth
        self.gate3 = (-go["u"], self.p2 + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4)
        self.bank2 = (-b["u"], self.p2 + b["m"], b["diameter"] / 2, b["column"])
        self.gate4 = (-go["u"], self.p3 + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4)
        self.bank3 = (-b["u"], self.p3 + b["m"], b["diameter"] / 2, b["column"])
        self.arch4 = (0, self.p4 - 0.7, self.arch2[2], self.arch2[3])
        self.gate5 = (-go["u"], self.p4 + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4)
        self.bank4 = (-b["u"], self.p4 + b["m"], b["diameter"] / 2, b["column"])
        self.climbs = []                                        # roads that rise as they go on: (where the zone begins, metres, heights)
        self.bends = {}                                         # number: (metres, how far the middle of the road lies to the left there)
        self.air = []                                           # from and to of every stretch that hangs over nothing: the snow breaks off there
        self.later = {}                                         # zones 5 and up, as far as the road is open: number: (where it begins, where its plaza begins, where that ends)
        self.goals = []                                         # and what must stay in sight there: (name, target)
        self.length = {}                                        # number: metres of the road, which on a ramp are more than those of the map
        for n in range(5, (9 if WHOLE else go["shutFrom"] or 9) + 1):
            zone = C.read_json(C.AREAS / f"zone{n}.json")
            self.length[n] = zone["length"]
            if n == 9:
                self.grand(zone)
                continue
            a, p, wide = zone["originZ"], zone["originZ"] + zone["length"], zone["width"] / 2
            if "climb" in zone:
                self.climbs.append((a, zone["climb"]["m"], zone["climb"]["value"]))
            if "bends" in zone and max(map(abs, zone["bends"]["value"])) > 0:
                self.bends[n] = zone["bends"]["m"], zone["bends"]["value"]
                wide = max(q["width"] / 2 + max(abs(self.line(n, m)) for m in range(q["m"][0], q["m"][1])) for q in zone["parts"])
            if sum(q["open"] for q in zone["parts"]) > 1:
                self.air.append((a, p))
            self.boxes.append((-wide, wide, a, p))
            self.boxes.append((-plaza["width"] / 2, plaza["width"] / 2, p, p + plaza["length"]))
            self.goals += [(f"arch of plaza {n}", (0, p - 0.7, self.arch2[2], self.arch2[3])), (f"Bank column of plaza {n}", (-b["u"], p + b["m"], b["diameter"] / 2, b["column"])),
                           (f"Go gate of plaza {n}", (-go["u"], p + go["lineM"], go["opening"] / 2 + post, go["header"] + 1.4))]
            self.later[n] = (a, p, p + plaza["length"])
        self.belts = C.read_json(C.AREAS / "zone6.json")["width"] / 2
        self.lights = {q["id"]: q for q in C.palette()["lights"]}
        self.spans = {"hall": (self.hall[1] - self.hall[2], neck), "zone1": (self.z1, self.p1), "plaza1": (self.p1, self.p1 + plaza["length"]), "zone2": (self.z2, self.p2),
                      "plaza2": (self.p2, self.end), "zone3": (self.z3, self.p3), "plaza3": (self.p3, self.end3), "zone4": (self.z4, self.p4), "plaza4": (self.p4, self.end4)}
        for n, (a, p, end) in self.later.items():
            self.spans[f"zone{n}"], self.spans[f"plaza{n}" if n < 9 else "crown"] = (a, p), (p, end)

    def grand(self, zone):
        """Zone 9 and the Crown: a ramp, one deck in the air, bends at the end. Each part has a box of its own, a bend one for every 10 m."""
        self.ramp9, a = zone["ramp"], zone["originZ"]
        self.later[9] = a, a, a                                 # place() asks for it
        z = lambda m: self.place(9, m)
        p = z(zone["length"])
        self.later[9] = a, p, p + CROWN_LONG
        self.bends[9] = zone["bends"]["m"], zone["bends"]["value"]
        self.climbs += [(a, [z(m) - a for m in zone["climb"]["m"]], zone["climb"]["value"]), (a, [self.ramp9["from"], self.ramp9["from"] + self.ramp9["run"]], [0, self.ramp9["rise"]])]
        for part in zone["parts"]:
            (first, last), half = part["m"], part["width"] / 2
            cuts = [first] + [m for m in range(10 * int(first // 10 + 1), last, 10) if self.line(9, m) or self.line(9, m - 10)] + [last]
            for lo, hi in zip(cuts, cuts[1:]):
                left = [self.line(9, m) for m in (lo, hi)] + [v for m, v in zip(*self.bends[9]) if lo < m < hi]
                self.boxes.append((-max(left) - half, half - min(left), z(lo), z(hi)))
            if part["open"]:
                self.air.append((z(first), z(last)))
        self.boxes += [(-CROWN_HALF, CROWN_HALF, p, p + CROWN_LONG), (-12.0, 12.0, p + CROWN_FOOT, p + CROWN_FOOT + 24.0)]          # the keys, and the round steps with the tower
        self.goals += [("finish", (0, p + 1.0, 7.7, 7.2)), ("Crown", (0, p + CROWN_FOOT + 11.7, 5.0, 30.0))]

    def place(self, n, m):
        """World z of a place m metres along zone 5 or a later one (CourseMap.ToWorld)."""
        if n < 9:
            return self.later[n][0] + m
        r = self.ramp9
        up = min(max(m - r["from"], 0), r["to"] - r["from"])
        return self.later[9][0] + m - up + up * r["run"] / (r["to"] - r["from"])

    def on_hill(self, m):
        """World z of a place m metres along the road of zone 3 (CourseMap.ToWorld)."""
        climb = min(max(m - self.ramp["from"], 0), self.ramp["to"] - self.ramp["from"])
        return self.z3 + m - climb + climb * self.ramp["run"] / (self.ramp["to"] - self.ramp["from"])

    def road(self, z):
        """Height of the road (GroundMeshBuilder.RoadHeight)."""
        return self.ramp["rise"] * min(max((z - self.z3 - self.ramp["from"]) / self.ramp["run"], 0), 1) + sum(between(m, up, z - a) for a, m, up in self.climbs)

    def line(self, n, m):
        """How far the middle of the road of a zone lies to the left at m metres, straight between the points of its file: near enough for the scenery."""
        return between(*self.bends[n], m) if n in self.bends else 0.0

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


# ---------------------------------------------------------------- the snow of GroundMeshBuilder.cs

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


def mountain(x, z):
    """GroundMeshBuilder.MountainShare: 1 along zone 4, 0 beside the plazas and far behind the crest."""
    near, far = z - COURSE.z4, COURSE.p4 - z
    if min(near, far) <= 1:
        return 0.0
    edge = 1 + 5 * value(x * 0.07 + 17, 2.5 if near < far else 7.5, 12)
    return step(edge, edge + 14, min(near, far)) * (1 - step(75, 140, -x))


def cliff(x, z):
    """GroundMeshBuilder.CliffShare: 1 where the snow has broken off beside a road in the air."""
    for a, b in COURSE.air:
        if a < z < b:
            edge = 2.5 * value(x * 0.09 + 31, 2.5 if z - a < b - z else 7.5, 12)
            return step(edge, edge + 9, min(z - a, b - z))
    return 0.0


def height(x, z):
    """GroundMeshBuilder.Height."""
    outside, road = COURSE.away(x, z, alcoves=False), COURSE.road(z)
    lost = 0.8 * step(12, 118, outside + 26 * (layers(x * 0.017 + 5, z * 0.02, 8) - 0.5))
    waves = 0.36 * (layers(x * 0.16, z * 0.11, 3) - 0.42) * (0.25 + 0.75 * step(0, 4, outside))
    hills = step(9, 75, outside) * (1.2 + 11 * max(0.0, layers(x * 0.021 + 7, z * 0.016, 5) - 0.28))
    high = min(HIGHEST_HILL, road)
    hills += high * step(5, 26, outside) * 0.42 * max(0.0, layers(x * 0.03 + 3, z * 0.024, 6) - 0.34)
    h = high * (1 - lost) + road - high + GROUND + waves + hills - 0.45 * min(1.0, max(0.0, -outside / 0.5 + 0.25))
    share = mountain(x, z)
    if share > 0:
        rise = step(12, 58, -x)
        h += (road + GROUND - 34 + 38 * rise + waves + 0.6 * hills * rise - h) * share
    h += (road + GROUND - 34 + waves - h) * cliff(x, z)
    a, b, deep = COURSE.basin
    k = step(a + 1.5, a + 8, z) * (1 - step(b - 8, b - 1.5, z)) * (1 - step(9, 24, abs(x)))
    if k > 0:
        h += (road - deep + 0.9 * (layers(x * 0.2, z * 0.17, 9) - 0.5) - h) * k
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


def town(t, area, z0, z1, rnd, shift, then=None, last=math.inf):
    """Two rows of houses on each side. They look at the runners who come up the road. then: (z from which on they belong to the next area, its name).
    last: behind it no house stands."""
    at = lambda q: then[1] if then and q > then[0] else area

    def house(model, x, q, back, scale):
        if q < last:
            t.add(at(q), model, x, q, FACE(x, q, 0, q - back), scale, sink=0.6)
    names, i = "acebdf", 0
    z = z0
    while z < z1:
        for s in (-1, 1):
            x = s * (57 + 7 * (i % 2) + rnd.uniform(-1.5, 1.5))
            q = z + (10 if s > 0 else 0)
            house(f"prop-city-block-{names[(i + shift + 3 * (s > 0)) % 6]}", x, q, 66, rnd.uniform(0.86, 0.98))                 # beside the road the plain ones would be told apart
            x, q = s * (87 + 8 * ((i + 1) % 2)), q + 13
            house(f"prop-city-block-{names[(2 * i + shift + 1 + 2 * (s > 0)) % 6]}-far", x, q, 90, rnd.uniform(1.05, 1.25))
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


def beside_plaza(t, area, start, rnd):
    """Banner lines and trees on both sides of a plaza. The left side stays open for Beacon Hill."""
    for s in (-1, 1):
        t.add(area, "prop-banner-line", s * 12.2, start + 7.5, 90, 1.0, y=COURSE.road(start), shadow=1)
    t.wood(area, [(17, start + 6, "prop-pine-l", 1.0), (-17.5, start + 6, "prop-grove-b", 1.0), (18.5, start + 15, "prop-grove-b", 1.0), (-18, start + 17, "prop-pine-l", 1.0),
                  (29, start + 9, "prop-grove-b", 1.1), (-29, start + 13, "prop-grove-b", 1.1)], rnd, shadow=1)


def plaza2(t):
    beside_plaza(t, "plaza2", COURSE.p2, random.Random(8))


HILL_LAMPS = [4 + 12 * i for i in range(12)] + [142, 148, 154]                       # m; the rhythm of LEVEL_DESIGN.md 6: 6 m apart in the last 24 m before the plaza


def zone3(t):
    """Tumble Hill. Lamps and banners stand upright beside the ramp, at the height of the road."""
    rnd, near, side = random.Random(41), random.Random(42), COURSE.hill + FREE + 0.75
    put = lambda model, x, m, turn, scale: t.add("zone3", model, x, COURSE.on_hill(m), turn, scale, y=COURSE.road(COURSE.on_hill(m)))
    for m in HILL_LAMPS:
        put("prop-road-lamp", side + 0.4, m, 235, 0.95)
    for i, m in enumerate(range(10, 150, 24)):
        put(BANNERS[i % 2], -side, m, 180, 1.0)
        put(BANNERS[(i + 1) % 2], -side, m + 12, 180, 1.0)
        put(BANNERS[(i + 1) % 2], side, m, 180, 1.0)
    for i in range(8):
        for s in (-1, 1):
            z = COURSE.on_hill(12 + 19 * i + (9 if s > 0 else 0) + near.uniform(-3, 3))
            t.wood("zone3", [(s * (21.5 + near.uniform(0, 4)), z, "prop-grove-b" if i % 4 == 2 else PINES[(i + (s > 0)) % 3], 1.05)], near)
    for i in range(6):
        for s in (-1, 1):
            z = COURSE.on_hill(16 + 26 * i + (11 if s > 0 else 0) + rnd.uniform(-3, 3))
            t.wood("zone3", [(s * (35 + rnd.uniform(0, 5)), z, ("prop-grove-b", "prop-grove-a")[(i + (s > 0)) % 2], 1.1)], rnd)
    town(t, "zone3", COURSE.end + 25, COURSE.end3 + 83, rnd, 7, (COURSE.p3, "plaza3"), COURSE.end3 - 5)   # goes on with the 29 m rhythm of zone 2, up to the edge of the snow


def plaza3(t):
    beside_plaza(t, "plaza3", COURSE.p3, random.Random(9))


HARBOUR = -46.0                                                                      # feet of the harbour town below the road: its lower half stands in the clouds


def zone4(t):
    """Gust Alley. On the hill side the slope of the mountain with its pines, on the sky side the sea of clouds and the harbour town in it. The wind walls give the light: no lamps, no banners."""
    rnd, sea, a, road = random.Random(51), random.Random(52), COURSE.z4, COURSE.road(COURSE.z4)
    put = lambda model, x, m, up, turn, scale: t.add("zone4", model, x, a + m, turn, scale, y=road + up)
    # The crest is round and the columns of the ground lie far apart there, at x -49.8, -63 and -82. What stands far from one of them floats over the straight snow between them.
    for i in range(7):                                                               # the crest: groves, and tall pines between them
        m = 18 + 24 * i + rnd.uniform(-4, 4)
        t.wood("zone4", [(-60 - rnd.uniform(0, 6), a + m, ("prop-grove-b", "prop-grove-a")[i % 3 == 1], 1.15), (-49 - rnd.uniform(0, 2), a + m + 12, "prop-pine-l", 1.05)], rnd)
    for i in range(26):                                                              # the slope: many above, few below
        t.wood("zone4", [(-20 - 30 * rnd.random() ** 0.6, a + 12 + 6.2 * i + rnd.uniform(-2.5, 2.5), PINES[i % 4], 1.05)], rnd)
    for i in range(3):                                                               # a village behind the crest
        x, m = -81 - 3 * (i % 2), 40 + 46 * i
        t.add("zone4", f"prop-city-block-{'fca'[i]}-far", x, a + m, FACE(x, m, 0, m - 60), 1.0, sink=1.2)
    for i in range(5):                                                               # the harbour town
        for k, (x, m) in enumerate(((90 - 14 * (i % 2), 30 + 29 * i), (124 + 9 * ((i + 1) % 2), 46 + 27 * i), (160 - 8 * (i % 2), 22 + 33 * i))):
            name = f"prop-city-block-{'fadcb'[(i + 2 * k) % 5]}{'-far' if k else ''}"
            put(name, x + rnd.uniform(-3, 3), m, HARBOUR, FACE(x, m, 0, m - 70), rnd.uniform(2.45, 2.75))
    for i in range(4):                                                               # long clouds under the deck: they cover the line where the slope ends
        put("prop-cloud-b", -12 + sea.uniform(-1, 1), 33 + 37 * i, -17 + sea.uniform(-1, 1), 90 + sea.uniform(-8, 8), 1.8)
    for i in range(18):                                                              # the sea of clouds: three rows, the near one low
        row, m = i % 3, min(20 + 8.8 * i, 162) + sea.uniform(-3, 3)
        x = (18, 48, 92)[row] + sea.uniform(-4, 4) * (1 + 2 * row)
        put("prop-cloud-b", x, m, -17.5 + sea.uniform(-1.4, 1.4), sea.uniform(-35, 35) + 180 * (i % 2), (1.35, 2.0, 2.6)[row] * sea.uniform(0.9, 1.1))
    for x, m, up, scale in ((52, 150, 21, 1.4), (-44, 176, 25, 1.6), (96, 120, 24, 1.7)):    # high in the sky
        put("prop-cloud-b", x, m, up, FACE(x, m, 0, 0), scale)


def lookout(t, area, e, rnd):
    """What is seen over the shut gate of the last plaza, which ends at e, until the next zone stands there."""
    t.wood(area, [(-13, e + 9, "prop-grove-b", 1.0), (-2, e + 15, "prop-pine-l", 1.0), (10, e + 10, "prop-grove-b", 1.05), (21, e + 8, "prop-pine-l", 1.0),
                  (-23, e + 6, "prop-pine-l", 1.0), (4, e + 26, "prop-grove-a", 1.1), (-17, e + 27, "prop-grove-b", 1.1), (24, e + 25, "prop-pine-l", 1.0)], rnd)
    for x, z, w in ((-2, 58, "e"), (18, 52, "a"), (38, 62, "d"), (9, 88, "f-far"), (30, 92, "c-far")):
        t.add(area, f"prop-city-block-{w}", x, e + z, FACE(x, e + z, 0, e - 20), 1.0, sink=0.6)


def plaza4(t):
    """The fourth plaza. Behind its gate stands the front of Press Hall, with trees at both corners; the houses of the town go on behind them."""
    rnd, e = random.Random(9), COURSE.end4
    beside_plaza(t, "plaza4", COURSE.p4, rnd)
    town(t, "plaza4", COURSE.p4 + 8, e + 78, rnd, 3, (e, "zone5"))


def zone5(t):
    """Press Hall. Nothing outside is seen from within but the sky, so there is only something beside its two ends."""
    rnd, (a, p, _) = random.Random(61), COURSE.later[5]
    for z, way in ((a, 1), (p, -1)):
        t.wood("zone5", [(s * x, z + way * m, model, 1.05) for m, x, model in ((3, 15, "prop-pine-l"), (12, 20, "prop-grove-b"), (17, 14.5, "prop-pine-m"), (27, 25, "prop-grove-a"),
                                                                               (33, 17, "prop-pine-l"), (44, 23, "prop-grove-b")) for s in (-1, 1)], rnd)


def plaza5(t):
    """The fifth plaza, between the back of Press Hall and the first houses of Belt Town."""
    rnd, (_, p, e) = random.Random(62), COURSE.later[5]
    beside_plaza(t, "plaza5", p, rnd)
    town(t, "zone5", p - 72, e, rnd, 1, (p, "plaza5"))


STREET_LAMP = 2.6                                                                    # m from the edge of the floor of Belt Town to the lamps, before the houses of BeltPlan.cs


def zone6(t):
    """Belt Town. Its houses stand right beside the road (BeltPlan.cs) and hide all but the sky and what is higher than they are: towers. Lamps on both sides."""
    rnd, (a, p, _), wide = random.Random(71), COURSE.later[6], COURSE.belts
    for i in range(int((p - a) / 14)):
        s, m = (1, -1)[i % 2], 9 + 14 * i
        t.add("zone6", "prop-road-lamp", s * (wide + STREET_LAMP), a + m, 180 + 55 * s, 0.8, y=COURSE.road(a), shadow=1)
    towers(t, "zone6", a + 8, p + 6, rnd)


def towers(t, area, z0, z1, rnd):
    """Tall houses behind the near ones, on both sides."""
    names, z, i = "fcadb", z0, 0
    while z < z1:
        for s in (-1, 1):
            x, q = s * (33 + 9 * ((i + (s > 0)) % 2) + rnd.uniform(-1.5, 1.5)), z + (11 if s > 0 else 0)
            t.add(area, f"prop-city-block-{names[(2 * i + (s > 0)) % 5]}-far", x, q, FACE(x, q, 0, q - 60), rnd.uniform(1.75, 2.2), sink=1.5)
        z, i = z + 27, i + 1


def plaza6(t):
    """The sixth plaza. The town ends with it: behind its gate the snow breaks off, and the bridge goes out over the clouds."""
    rnd, (_, p, e) = random.Random(72), COURSE.later[6]
    beside_plaza(t, "plaza6", p, rnd)
    town(t, "plaza6", p + 8, e - 4, rnd, 4)


SEA = -19.0                                                                          # the sea of clouds below the road where zone 7 begins; at its end the road is 25 m higher
BANK = 92.0                                                                          # m from the middle of the bridge to the bank of clouds that hides the feet of its town
BEHIND_BANK, FEET = (130.0, 162.0), (-28.5, -38.0)                                   # the two rows of houses behind it, and how far below the beginning of the bridge their walls end


def town_of_bridge(put, s, row, x, m, kind, climb, rnd):
    """A house behind the bank of clouds, a taller one in the second row. A cloud floats: who looks down past it sees what stands deep below. So the walls end at the
    height of the bank, not below it."""
    scale = rnd.uniform(*((1.6, 2.0), (2.4, 2.8))[row])
    put(f"prop-city-block-{kind}-far", s * (x + rnd.uniform(-3, 3)), m, FEET[row] + 0.2 * climb + 3 * scale, FACE(s * x, m, 0, m - 70), scale)


def bank_of_clouds(put, s, m, up, i, sea, scale=4.0):
    """A piece of the bank, along the road. The pieces lie end to end and overlap where they are thin."""
    put("prop-cloud-b", s * (BANK + sea.uniform(-3, 3)), m, up + sea.uniform(-0.8, 0.8), 90 + sea.uniform(-7, 7) + 180 * (i % 2), scale * sea.uniform(0.95, 1.05))


def zone7(t):
    """Fade Bridge, picture 31. Beside it are clouds and nothing else, deep below on both sides and under the road. The lit town stands far off behind a bank of
    clouds, which hides its feet from every place on the bridge."""
    rnd, sea, (a, p, _) = random.Random(81), random.Random(82), COURSE.later[7]
    road, long = COURSE.road(a), p - a
    # Pieces so light and so far off are drawn in stretches of 80 m, not of 40: the first of them are seen from Belt Town, whose pictures have no draw to spare.
    put = lambda model, x, m, up, turn, scale: t.add("zone7", model, x, a + m, turn, scale, y=road + up, batch=f"zone7-{'l' if x < 0 else 'r'}{int(m // 80)}")
    climb = lambda m: COURSE.road(a + m) - road
    for s in (-1, 1):
        for i in range(9):                                                           # the town, in two rows
            for k, x in enumerate(BEHIND_BANK):
                m = 40 + 28 * i + 13 * k + (9 if s > 0 else 0)
                town_of_bridge(put, s, k, x + 8 * ((i + k) % 2), m, "fadcb"[(i + 2 * k + (s > 0)) % 5], climb(m), rnd)
        for i in range(12):                                                          # the sea: two rows on each side, the near one low
            row, m = i % 2, 22 + (long - 28) * i / 11 + sea.uniform(-3, 3)
            put("prop-cloud-b", s * ((26, 56)[row] + sea.uniform(-4, 4) * (1 + 2 * row)), m, SEA + sea.uniform(-1.4, 1.4) + 0.25 * climb(m), sea.uniform(-35, 35) + 180 * (i % 3 % 2), (1.9, 2.6)[row] * sea.uniform(0.9, 1.1))
        for i in range(7):                                                           # and the bank. Its first piece is shorter: it ends where the zone begins, so no draw more is seen from Belt Town
            m = 28 + 42 * i + (9 if i == 0 else 0)
            bank_of_clouds(put, s, m, SEA + 0.25 * climb(m), i, sea, 3.1 if i == 0 else 4.0)
        for i, x in enumerate((14, 46, 88)):                                         # before the foot of the snow that breaks off
            put("prop-cloud-b", s * x, 17 + 2 * (i % 2), SEA + 1.5, sea.uniform(-12, 12), 1.9 + 0.3 * i)
    for i in range(7):                                                               # and under the road
        m = 34 + 37 * i
        put("prop-cloud-b", -COURSE.line(7, m) + sea.uniform(-3, 3), m, SEA - 3 + 0.25 * climb(m), 90 + sea.uniform(-20, 20), 1.8)
    for x, m, up, scale in ((-58, 170, 44, 1.5), (62, 250, 52, 1.7), (-104, 290, 60, 1.8), (90, 100, 40, 1.6)):    # high in the sky
        put("prop-cloud-b", x, m, up, FACE(x, m, 0, m - 150), scale)


def plaza7(t):
    """The seventh plaza. It hangs between two bridges (Footing.cs), so nothing stands beside it: the clouds and the lit town of zone 7 go on below it."""
    under_plaza7(t, COURSE.later[7][2] - 4)


def under_plaza7(t, last):
    """The town and the clouds below plaza 7, as high as they are at the end of zone 7, up to z last."""
    rnd, sea, (a, p, _) = random.Random(83), random.Random(84), COURSE.later[7]
    road, rise = COURSE.road(a), COURSE.road(p) - COURSE.road(a)
    put = lambda model, x, m, up, turn, scale: t.add("plaza7", model, x, p + m, turn, scale, y=road + up)
    rows, clouds = int((last - p - 14) / 29) + 1, int((last - p) / 15)
    for s in (-1, 1):
        for i in range(rows):
            for k, x in enumerate(BEHIND_BANK):
                town_of_bridge(put, s, k, x + 8 * ((i + k) % 2), min(16 + 29 * i + 6 * k, last - p), "dcbfa"[(i + 2 * k + (s > 0)) % 5], rise, rnd)
        for i in range(clouds):                                                      # the sea: two rows, the near one low
            row, m = i % 2, 20 + (last - p - 20) * i / clouds + sea.uniform(-3, 3)
            put("prop-cloud-b", s * ((27, 57)[row] + sea.uniform(-3, 3) * (1 + 2 * row)), m, SEA + sea.uniform(-1.4, 1.4) + 0.25 * rise, sea.uniform(-35, 35) + 180 * (i % 2), (1.9, 2.6)[row] * sea.uniform(0.9, 1.1))
        bank_of_clouds(put, s, last - p + 4, SEA + 0.25 * rise + 4, 0, sea, 3.75)
    for m in range(18, int(last - p), 30):                                           # and under the deck
        put("prop-cloud-b", sea.uniform(-3, 3), m, SEA - 3 + 0.25 * rise, 90 + sea.uniform(-20, 20), 1.8)


SKYLINE = -29.0                                                                      # feet of the towers beside zone 8, in the sea of clouds below its level road


def zone8(t):
    """Swing Yard, early night. The portals stand beside the road (SwingPlan.cs) and end in the clouds below it; farther out, on both sides, two rows of lit towers
    look over the clouds. Picture 32 has them at 170 and 220 m, where the fog of the game hides all: here they stand nearer and are smaller by as much."""
    rnd, sea, (a, p, _) = random.Random(91), random.Random(92), COURSE.later[8]
    road, long = COURSE.road(a), p - a
    put = lambda model, x, m, up, turn, scale: t.add("zone8", model, x, a + m, turn, scale, y=road + up)
    for s in (-1, 1):
        for k, (near, count, apart) in enumerate(((112, 6, 37), (146, 6, 39))):      # the towers, in two rows. The plain ones do: nobody comes nearer than 100 m
            for i in range(count):
                x, m = near + 9 * ((i + k) % 2) + rnd.uniform(-3, 3), min(26 + apart * i + 20 * k + rnd.uniform(-4, 4), long + 12)
                put(f"prop-city-block-{'dfbdfbf'[(i + 3 * k + 2 * (s > 0)) % 7]}-far", s * x, m, SKYLINE - 6 * k, FACE(s * x, m, 0, m - 70), rnd.uniform(1.9, 2.4) + 0.4 * k)
        for x, count, size in ((31, 3, 2.9), (65, 5, 4.1)):                          # the sea: two rows of few, large clouds, for those of zone 7 lie in the same view. The far row
            for i in range(count):                                                   # is a bank without a gap: behind it the feet of the towers are not seen
                put("prop-cloud-b", s * (x + sea.uniform(-3, 3)), 31 + (long - 43) * i / (count - 1) + sea.uniform(-4, 4), SEA - 0.55 * size + sea.uniform(-0.8, 0.8),
                    90 + sea.uniform(-14, 14) + 180 * (i % 2), size * sea.uniform(0.94, 1.06))
    for group in C.read_json(C.AREAS / "zone8.json")["swing"]["groups"]:             # one long cloud below each group: the legs of its three portals end in it
        put("prop-cloud-b", sea.uniform(-1, 1), group["from"] + 12, SEA - 1, 90 + sea.uniform(-6, 6), 2.4)


def plaza8(t):
    """The eighth plaza, and what is seen over its gate as long as that is shut."""
    rnd, (_, p, e) = random.Random(93), COURSE.later[8]
    beside_plaza(t, "plaza8", p, rnd)
    if 9 not in COURSE.later:
        lookout(t, "plaza8", e, rnd)
    town(t, "plaza8", p + 8, e - 4 if 9 in COURSE.later else e + 70, rnd, 5)


# The four districts beside zone 9, from the foot of the mountain to the Crown: how the names of its batches begin, from and to in metres of the zone, and its houses. No batch holds
# houses of two districts, so that the game can switch the windows of each to amber as a whole: at beacons 2 to 5, each of which has the next district before it.
DISTRICTS = (("zone9-harbour-steps", 24, 182, "ebadcf"), ("zone9-market-loop", 182, 298, "acebca"), ("zone9-theatre-hill", 298, 422, "dfbdfc"), ("zone9-crown-terrace", 422, 650, "fcdafd"))
ABYSS = -31.0                                                                        # feet of the houses beside the deck in the air, where there is no snow to stand on
GRAND_LAMPS = tuple(range(6, 300, 24))                                               # m of the road lamps, left and right in turn; the last beats have lights of their own


def zone9(t):
    """Grand Sparkway, night: the road runs along the back of the mountain, which falls away on both sides, and the lit town goes up with it. Where the deck of
    beat 4 hangs in the air the snow breaks off, and clouds lie below."""
    rnd, sea, near = random.Random(101), random.Random(102), random.Random(103)
    wide = lambda m: 12.5 if m < 107 else 6.0
    a, b = COURSE.air[-1]
    for name, first, last, houses in DISTRICTS:
        i, m = 0, first + 6.0
        while m < last:
            for s in (-1, 1):
                q = m + (11 if s > 0 else 0)
                for row, (x, on, size, far) in enumerate(((56 + 7 * (i % 2), 0, 1.05, ""), (86 + 8 * ((i + 1) % 2), 13, 1.65, "-far"), (124, 4, 2.5, "-far"))):
                    if row == 2 and i % 2 == (s > 0):
                        continue                                                     # the towers of the last row are as wide as two houses
                    x, z = s * (x + rnd.uniform(-2, 2)), COURSE.place(9, min(q + on, COURSE.length[9])) + max(0.0, q + on - COURSE.length[9])
                    if row == 0 and last > 590 and z > COURSE.later[9][1] + 12:
                        far = "-far"                                                 # behind the Crown nobody comes near them
                    hangs = a - 14 < z < b + 14
                    t.add("zone9", f"prop-city-block-{houses[(i + 2 * row + 3 * (s > 0)) % 6]}{far}", x, z, FACE(x, z, 0, z - 66 - 10 * row), size * rnd.uniform(0.94, 1.08),
                          y=COURSE.road(z) + ABYSS - 3 * row if hangs else None, sink=1.2 + 0.8 * row, batch=f"{name}-{'r' if s > 0 else 'l'}{int(q > (first + last) / 2)}")
            m, i = m + 29, i + 1
    group = lambda m: f"zone9-side-{int(m // 70)}"                                    # what stands near the road, both sides of 70 m in one mesh; "zone9-road-" is WorldScenery's own
    for k, m in enumerate(GRAND_LAMPS):
        s, z = (1, -1)[k % 2], COURSE.place(9, m)
        t.add("zone9", "prop-road-lamp", s * (wide(m) + FREE + 1.35), z, 180 + 55 * s, 0.95, y=COURSE.road(z), batch=group(m))
    for i in range(37):                                                              # pines before the town, and groves among them
        m = 10 + 15 * i
        for s in (-1, 1):
            q = m + (7 if s > 0 else 0) + near.uniform(-2.5, 2.5)
            z = COURSE.place(9, min(q, COURSE.length[9]))
            if a - 10 < z < b + 10:
                continue
            model = "prop-grove-b" if i % 4 == 2 else PINES[(i + (s > 0)) % 3]
            scale, x = near.uniform(0.95, 1.1), s * (wide(m) + (9 if i % 2 else 15) + (6 if m > 400 else 0) + near.uniform(0, 4))
            if t.free(model, x, z, scale):
                t.add("zone9", model, x, z, near.uniform(0, 360) if "pine" in model else 90 * s, scale, sink=0.55 * scale, batch=group(m))
    road, middle = COURSE.road((a + b) / 2), (a + b) / 2
    for s in (-1, 1):
        for x, count, size in ((24, 2, 2.3), (62, 2, 3.4)):                          # the clouds below the deck in the air, both sides
            for i in range(count):
                t.add("zone9", "prop-cloud-b", s * (x + sea.uniform(-2, 2)), middle + (i - (count - 1) / 2) * 38 + sea.uniform(-3, 3), 90 + sea.uniform(-14, 14) + 180 * (i % 2), size,
                      y=road + SEA - 0.55 * size + sea.uniform(-0.8, 0.8), batch=f"zone9-clouds-{'r' if s > 0 else 'l'}")
    t.add("zone9", "prop-cloud-b", sea.uniform(-1, 1), middle, 90 + sea.uniform(-6, 6), 2.6, y=road + SEA - 3, batch="zone9-clouds-r")
    for x, m, up, scale in ((-66, 150, 38, 1.5), (74, 262, 40, 1.7), (-80, 455, 42, 1.7)):                                                                      # high in the sky
        t.add("zone9", "prop-cloud-b", x, COURSE.place(9, m), FACE(x, m, 0, m - 150), scale, y=COURSE.road(COURSE.place(9, m)) + up, batch=f"zone9-sky-{m}")


def crown(t):
    """The place before the Crown: banners on both sides, pines round it. The Crown itself stands there by GrandPlan.cs."""
    rnd, (_, p, e) = random.Random(111), COURSE.later[9]
    for s in (-1, 1):
        t.add("crown", "prop-banner-line", s * (CROWN_HALF + FREE + 1.2), p + 8.0, 90, 1.0, y=COURSE.road(p), batch="crown-place")
    for x, m, model, size in ((16, 3, "prop-pine-l", 1.0), (18, 14, "prop-pine-m", 1.05), (22, 22, "prop-grove-b", 1.05), (20, 33, "prop-pine-l", 1.05), (13, 45, "prop-pine-m", 1.1), (5, 52, "prop-grove-b", 1.1)):
        for s in (-1, 1):
            q, scale = s * (x + rnd.uniform(-1, 1)), size * rnd.uniform(0.95, 1.08)
            if t.free(model, q, p + m, scale):
                t.add("crown", model, q, p + m, rnd.uniform(0, 360) if "pine" in model else 90 * s, scale, sink=0.55 * scale, batch="crown-place")
    for i, kind in enumerate("dbfacefbda"):                                          # the town behind the Crown: its windows light up in the picture of the finish
        x, z = 15.0 * (i - 4.5) + rnd.uniform(-2, 2), p + 92.0 + 11.0 * (i % 2)
        t.add("crown", f"prop-city-block-{kind}-far", x, z, FACE(x, z, 0, p), (1.75, 2.1)[i % 2] * rnd.uniform(0.95, 1.08), sink=2.0, batch="crown-town")


def far(t):
    """The horizon. It moves along the road with the camera: z counts from the camera, x stays, y counts from a share of the height of the road."""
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
        road = COURSE.road(z)
        self.at = (x - self.ahead[0] * back, road + up, z - self.ahead[1] * back)
        self.to = (x + self.ahead[0] * aim, road, z + self.ahead[1] * aim)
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
    y = row["y"] + (FAR_RISES * COURSE.road(cam_z) if row["follow"] else 0)
    return ((row["x"], row["z"] + (cam_z if row["follow"] else 0)), s * model["width"] / 2, s * model["depth"] / 2, y + s * model["foot"], y + s * model["height"],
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
    if area == "far":                                                                # from the bridge on the road is so high that the horizon would float below it like a tray
        return 7 not in COURSE.later or tavi_z < COURSE.later[7][0]
    start, end = COURSE.spans[area]
    reach = COURSE.lights["hall" if tavi_z < COURSE.z1 + 10 else "zone1" if tavi_z < COURSE.z2 + 10 else "zone2" if tavi_z < COURSE.z3 - 12 else "zone3" if tavi_z < COURSE.z4 - 12 else f"zone{max([4] + [n for n, (a, _, _) in COURSE.later.items() if tavi_z >= a - 12])}"]["fogTo"]
    return max(start - eye_z, eye_z - end) < reach + 12


GRAND_AIR = tuple(f"zone 9 m {m}" for m in range(290, 380, 10))                      # beside the deck of beat 4 nothing grows


def stops():
    """Places of Tavi along the way: (name, x, z, plaza share, side of the camera)."""
    out = [(f"hall {x:.0f},{z:.0f}", x, z, 0, 0) for x, z in ((0, 0), (0, 12), (0, 24), (-14, 7), (14, 7), (0, -13), (-8, 20), (9, 14))]
    out += [(f"zone 1 m {m}", 0, COURSE.z1 + m, 0, 0) for m in range(0, 180, 12)]
    for m in (2, 8, 14, 20):
        for u in (0, 4.5, -3):
            out.append((f"plaza m {m} u {u}", -u, COURSE.p1 + m, 1, -0.3 * (1.25 - u)))
            out.append((f"plaza 2 m {m} u {u}", -u, COURSE.p2 + m, 1, -0.3 * (1.25 - u)))
            out.append((f"plaza 3 m {m} u {u}", -u, COURSE.p3 + m, 1, -0.3 * (1.25 - u)))
            out.append((f"plaza 4 m {m} u {u}", -u, COURSE.p4 + m, 1, -0.3 * (1.25 - u)))
    out += [(f"zone 2 m {m}", x, COURSE.z2 + m, 0, 0) for m in range(0, 110, 9) for x in (0, -8, 8)]
    out += [(f"zone 3 m {m}", x, COURSE.on_hill(m), 0, 0) for m in range(0, 160, 10) for x in (0, -10, 10)]
    out += [(f"zone 4 m {m}", x, COURSE.z4 + m, 0, 0) for m in range(0, 180, 10) for x in (0, -2.5, 2.5)]
    for n, (a, p, end) in COURSE.later.items():
        step_, back = {7: (1.5, 1), 8: (2.5, 0)}.get(n, (4, 0))                       # where a danger comes from behind the camera stands as far back as on a plaza
        out += [(f"zone {n} m {m}", x - COURSE.line(n, m), COURSE.place(n, m), back, 0) for m in range(0, int(COURSE.length[n]), 10) for x in (0, -step_, step_)]
        out += [(f"plaza {n} m {m} u {u}" if n < 9 else f"crown m {m} u {u}", -u, p + m, 1, -0.3 * (1.25 - u)) for m in ((2, 8, 14, 20) if n < 9 else (2, 8, 14)) for u in (0, 4.5, -3)]
    return out


def views(job):
    """What stands in the views from some of the stops: the draws are the batches, the pieces are counted to see that the picture is full."""
    rows, models, places = job
    bad, worst, empty, batches = [], {}, [], {}
    for r in rows:
        batches.setdefault(r["batch"], []).append(r)
    size = {k: sum(models[r["model"]]["triangles"] for r in g) for k, g in batches.items()}
    fixed = {k: around([corners(frame(r, models[r["model"]])) for r in g]) for k, g in batches.items() if not g[0]["follow"]}
    for name, x, z, plaza, side in places:
        for speed in (6, 24) if not plaza or name.startswith("zone") else (6,):
            for yaw in range(0, 360, 15):
                cam = Camera(x, z, speed, plaza, yaw, side)
                boxes = {k: fixed.get(k) or around([corners(frame(r, models[r["model"]], cam.at[2])) for r in g]) for k, g in batches.items()}
                drawn = [k for k, b in boxes.items() if shown(batches[k][0]["area"], z, cam.at[2]) and cam.sees(b)]
                tris = sum(size[k] for k in drawn)
                where = f"{name}, {speed} m/s, {yaw} degrees"
                high = " from zone 4 on" if z >= COURSE.z4 else ""
                worst["draws" + high] = max(worst.get("draws" + high, (0, "")), (len(drawn), where))
                worst["triangles" + high] = max(worst.get("triangles" + high, (0, "")), (tris, where))
                if len(drawn) > (HIGH_DRAWS if high else DRAWS) or tris > (HIGH_TRIANGLES if high else TRIANGLES):
                    bad.append(f"{where}: {len(drawn)} draws, {tris} triangles")
                if yaw == 0 and not name.startswith("zone 5"):                      # inside the hall only the sky is seen
                    seen = [r for r in rows if shown(r["area"], z, cam.at[2]) and cam.sees(corners(frame(r, models[r["model"]], cam.at[2])))]
                    worst["pieces ahead"] = max(worst.get("pieces ahead", (0, "")), (len(seen), where))
                    kinds = {k: sum(1 for r in seen if k in r["model"]) for k in ("city", "pine", "grove", "cloud", "crown")}
                    wood = 0 if name.startswith(("zone 6", "plaza 5", "plaza 6", "zone 7", "plaza 7", "zone 8") + GRAND_AIR) else 4      # the houses of Belt Town leave no room for trees, and none grow in the air
                    if kinds["city"] < 6 or kinds["pine"] + kinds["grove"] < wood or not (kinds["cloud"] and kinds["crown"]) and shown("far", z, z):
                        empty.append(f"{name} at {speed} m/s: {kinds}")
    return bad + empty, worst


def feet_in_the_open(rows, models):
    """The houses from the bridge to the end of zone 8 hang in the air: they have no floor and no ground. From every place of the road there a cloud lies before the foot of
    their walls, as long as the fog leaves half of their colour. A cloud counts with the inner part of its box, for it is round. The way the camera looks makes no difference,
    so this holds in a fall too: the eye stays at the height of the road (SpeedCamera.cs)."""
    a, end = COURSE.later[7][0], COURSE.later[8][1]
    houses, clouds, bad = [], [], {}
    for r in rows:
        if r["area"] in ("zone7", "plaza7", "zone8") and ("city" in r["model"] or "cloud" in r["model"]):
            (x, z), w, d, low, high, side, front = f = frame(r, models[r["model"]])
            if "city" in r["model"]:
                houses.append((r, x, low, z))
            else:
                clouds.append((x, ((x, z), 0.9 * w, 0.8 * d, low + 0.1 * (high - low), high - 0.2 * (high - low), side, front)))
    light = COURSE.lights["zone7"]
    clear = 0.5 * (light["fogFrom"] + light["fogTo"])
    for m in range(0, int(end - a), 6):
        z = a + m
        for x in (-1.5 - COURSE.line(7, m), 1.5 - COURSE.line(7, m)) if z < COURSE.later[7][1] else (-4, 4):
            for speed in (6, 24):
                for yaw in range(0, 360, 45):
                    eye = Camera(x, z, speed, 1, yaw).at
                    for r, hx, low, hz in houses:
                        if math.hypot(hx - eye[0], hz - eye[2]) < clear and not any(crosses(eye, (hx, low, hz), f) for cx, f in clouds if cx * hx > 0 and abs(cx) < abs(hx)):
                            bad.setdefault(f"{r['area']} {r['model']} at {r['x']}, {r['z']}: its foot is seen from z {z:.0f}", 0)
    return list(bad)


def check(town):
    bad, worst, rows, models = [], {}, town.rows, town.models
    if 8 in COURSE.later:
        bad += feet_in_the_open(rows, models)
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
        over = f[4] - COURSE.road(z)                                                 # its top, seen from the road
        if gap < (STREET_LAMP - 1.0 if r["area"] == "zone6" and "lamp" in r["model"] else FREE) and over > -BELOW:
            bad.append(f"{r['area']} {r['model']} at {r['x']}, {r['z']}: {gap:.2f} m beside a deck")
        if r["area"] in ("zone4", "zone7", "plaza7", "zone8", "zone9") and "cloud" in r["model"] and gap < 12 and over > -9:
            bad.append(f"{r['area']} {r['model']} at {r['x']}, {r['z']}: its top is {over:.1f} m over the road, {gap:.1f} m beside the deck")
        if r["area"] == "zone4" and ("pine" in r["model"] or "grove" in r["model"]) and gap < 8:
            bad.append(f"zone4 {r['model']} at {r['x']}, {r['z']}: {gap:.1f} m beside the deck")
        early = COURSE.spans[r["area"]][0] - min(c[2] for c in corners(f))
        if r["area"] != "hall" and early > 17:                                       # its area comes on where the fog closes: a tenth of the way before that it could be seen to pop up
            bad.append(f"{r['area']} {r['model']} at {r['x']}, {r['z']}: {early:.1f} m before its area")
    batches = {}
    for r in rows:
        batches.setdefault(r["batch"], []).append(r)
    for name, group in batches.items():
        if len({(r["area"], r["follow"], r["shadow"]) for r in group}) > 1:
            bad.append(f"batch {name} mixes areas, shadows or the horizon with the road")
    places = stops()
    with ProcessPoolExecutor(PARTS) as pool:                                         # every fourth stop each, for the views of one stop cost much the same as those of the next
        for more, most in pool.map(views, [(rows, models, places[k::PARTS]) for k in range(PARTS)]):
            bad += more
            for k, v in most.items():
                worst[k] = max(worst.get(k, (0, "")), v)
    # landmarks: from the middle of the road, and one metre and a half to both sides of it
    still = []
    for r in rows:
        f = frame(r, models[r["model"]])
        box = corners(f)
        still.append((r, f, ([min(p[a] for p in box) for a in range(3)], [max(p[a] for p in box) for a in range(3)])))

    def hidden(name, target, eyes, plaza):
        x, z, half, top = target
        goals = [(x + half * i / 4, COURSE.road(z) + top * k / 4, z) for i in range(-4, 5) for k in range(1, 5)]
        blocked = {}
        for ez in eyes:
            for ex in (-1.5, 0, 1.5):
                for speed in (6, 24):
                    cam = Camera(ex, ez, speed, plaza)
                    lines = [cam.at, *goals]
                    low, high = [min(p[a] for p in lines) for a in range(3)], [max(p[a] for p in lines) for a in range(3)]
                    for r, f, (lo, hi) in still:
                        if not r["follow"] and any(hi[a] < low[a] or lo[a] > high[a] for a in range(3)):
                            continue                                                 # it lies beside, before or behind all lines of sight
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
    for name, goal, m in (("Bank column of plaza 3", COURSE.bank3, 140), ("Go gate of plaza 3", COURSE.gate4, 120)):    # LEVEL_DESIGN.md 4.3: from there on they stand over the crest
        hidden(name, goal, range(int(COURSE.on_hill(m)), int(goal[1]) - 3, 4), 0)
    for name, goal in (("arch of plaza 4", COURSE.arch4), ("Bank column of plaza 4", COURSE.bank4), ("Go gate of plaza 4", COURSE.gate5)):
        hidden(name, goal, range(int(goal[1]) - 64, int(goal[1]) - 3, 4), 0)
    for name, goal in COURSE.goals:
        hidden(name, goal, range(int(goal[1]) - 64, int(goal[1]) - 3, 4), 0)
    # the rhythm of the lamps
    lamps = sorted(r["z"] - COURSE.z1 for r in rows if r["area"] == "zone1" and r["model"] == "prop-road-lamp")
    if any(r["x"] < 0 for r in rows if r["area"] == "zone1" and r["model"] == "prop-road-lamp") or any(abs(b - a - (12 if b <= 156 else 6)) > 0.01 for a, b in zip(lamps, lamps[1:])):
        bad.append(f"the lamps of zone 1 stand at m {lamps}")
    gaps = [b - a for a, b in zip(HILL_LAMPS, HILL_LAMPS[1:])]
    if gaps != [12] * 11 + [6] * 3 or HILL_LAMPS[-4] != C.read_json(C.AREAS / "zone3.json")["length"] - 24:
        bad.append(f"the lamps of zone 3 stand at m {HILL_LAMPS}")
    if any(r["model"] == "prop-road-lamp" for r in rows if r["area"] == "zone2"):
        bad.append("a lamp beside Klonk")
    return bad, worst


def make(folder):
    models = {m["id"]: m for m in C.read_json(folder / "models.json")["models"]}
    t = Town(models)
    for part in (hall, zone1, plaza1, zone2, plaza2, zone3, plaza3, zone4, plaza4, zone5, plaza5, zone6, plaza6, zone7, plaza7, zone8, plaza8, *((zone9, crown) if 9 in COURSE.later else ()), far):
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
    if WHOLE and put:
        bad.append("--whole is for looking only: the builder of the scene has no zone 9 yet")
    if not bad and put:
        target = C.DATA_ART / "backdrop.json"
        C.install(path, target)
        C.record("data-backdrop", target, __file__, [out / "models.json"] if C.is_ours(out / "models.json") else [], "data", note="where the town stands")
    C.finish(bad, "sr_backdrop_layout")


if __name__ == "__main__":
    main()
