"""Script 3 of UNITY_PLAN.md section 7: every key of the road, with its letter or its picture.

    python3 -B sr_key_layout.py --out <staging folder> [--install]

Reads Assets/Game/Data/Areas/*.json and writes keys-hall, keys-plaza, keys-zone1 to keys-zone9 and keys-crown.json as formats.md section 2 says.
A change of a layout means: run this again, then sr_check_keys.py (the letters depend on the places). Letters and word rules: sr_letters.py.

The hall, the plaza and zones 1 to 3 have a function each. Zones 4 to 9 and the Crown are made of parts and share one, on_parts.
"""
import math
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402
import sr_letters as L  # noqa: E402

GAP, GROW, LANE = 0.12, 0.12, 0.08                              # half a seam; growth at an outer edge; what a cap gives up at a lane seam
STEP, WIDE, TALL, BAR, GO, BANK, LOOP, RIM = range(8)
CHEVRON, CHEVRON2, ARROW_LEFT, ARROW_RIGHT, HOOK, BANKMARK, GOMARK, ROOF, RING, LINE = 26, 27, 29, 30, 31, 32, 33, 34, 36, 37
SEEDS = {"hall": 1, "zone1": 2, "plaza": 3, "zone2": 4, "zone3": 5, "zone4": 6, "zone5": 7, "zone6": 8, "zone7": 9, "zone8": 10, "zone9": 11, "crown": 12}
COUNTS = {"hall": 364, "zone1": 296, "plaza": 78, "zone2": 675, "zone3": 791, "zone4": 225, "zone5": 550, "zone6": 640, "zone7": 342, "zone8": 380, "zone9": 1677, "crown": 90}
ORDER = ("hall", "plaza", *(f"zone{k}" for k in range(1, 10)), "crown")  # in which the letters are dealt: the last ones keep away from zone 9
LATER = ORDER[5:]                                               # zones 4 to 9 and the Crown, made of parts
FIELDS = ("m", "u", "halfM", "halfU", "kind", "bend", "glyph", "turn", "tiltM", "tiltU", "lift")


class Key:
    def __init__(self, m, u, half_m, half_u, kind, glyph=None, bend=0.0, row=None, ring=None):
        """glyph None: an ordinary key that still waits for its letter."""
        self.m, self.u, self.halfM, self.halfU, self.kind, self.glyph, self.bend = m, u, half_m, half_u, kind, glyph, bend
        self.row, self.ring = row, ring


def cap(m0, m1, u0, u1, kind, grow=(), lane=(), glyph=None, row=None):
    """Cap of the module m0..m1, u0..u1. grow, lane: names of the sides that lie on an outer edge, or at a lane seam ("near", "far", "right", "left")."""
    side = {s: 0.0 if s in grow else GAP + (LANE if s in lane else 0.0) for s in ("near", "far", "right", "left")}
    a, b, c, d = m0 + side["near"], m1 - side["far"], u0 + side["right"], u1 - side["left"]
    return Key((a + b) / 2, (c + d) / 2, (b - a) / 2, (d - c) / 2, kind, glyph, row=row)


def modules(width, phase):
    """[(u from, u to, kind)] of a row centred on u 0, from left to right (falling u). A, T: 2 m keys; B: a 3 m key at each end."""
    half = width / 2
    if phase in "AT":
        n = round(width / 2)
        return [(half - 2 * (i + 1), half - 2 * i, STEP) for i in range(n)]
    n = round((width - 6) / 2)
    return [(half - 3, half, WIDE)] + [(half - 3 - 2 * (i + 1), half - 3 - 2 * i, STEP) for i in range(n)] + [(-half, -half + 3, WIDE)]


def rows_of(rows, start, tall=(), depth=2.0):
    """[(m from, m to, letter)] of a row string."""
    out, m = [], start
    for i, p in enumerate(rows):
        d = tall[0] if p == "T" and i == 0 else tall[1] if p == "T" else depth
        out.append((m, m + d, p)); m += d
    return out


def close(a, b):
    return abs(a - b) < 1e-6


def ring_of(centre, middle, half_m, half_u, kind, angles, name):
    """Bent keys round a circle: angles clockwise from +m, seen from above."""
    out = []
    for a in angles:
        r = math.radians(a)
        out.append(Key(centre[1] + middle * math.cos(r), -(centre[0] + middle * math.sin(r)), half_m, half_u, kind, bend=middle, ring=(name, a % 360)))
    return out


def hall(a):
    cx, cy = a["deck"]["centre"]
    limit, keys = a["keys"]["field"]["maxRadius"], []
    inside = lambda x0, x1, y0, y1: all(math.hypot(x - cx, y - cy) <= limit + 1e-9 for x in (x0, x1) for y in (y0, y1))
    for j in range(-20, 21):
        y, row = 2.0 * j, [(-3, -1), (-1, 1), (1, 3)]
        for side in (1, -1):
            x, first = 3.0, True
            while x < 30:
                w = 3.0 if first and j % 2 else 2.0
                row.append((x, x + w) if side > 0 else (-x - w, -x))
                x, first = x + w, False
        for x0, x1 in sorted(row):
            if inside(x0, x1, y - 1, y + 1):
                arrow = CHEVRON if close((x0 + x1) / 2, 0) and any(close(y, q) for q in a["keys"]["arrowsY"]) else None
                keys.append(cap(y - 1, y + 1, -x1, -x0, WIDE if x1 - x0 > 2.5 else STEP, glyph=arrow, row=y))
    for name, kind in (("loop", LOOP), ("rim", RIM)):
        r = a["keys"][name]
        middle = (r["inner"] + r["outer"]) / 2
        keys += ring_of((cx, cy), middle, (r["outer"] - r["inner"]) / 2 - GAP, math.pi * middle / r["count"] - GAP, kind, [360.0 * i / r["count"] for i in range(r["count"])], name)
    out, n = a["keys"]["alcove"]["radius"], a["keys"]["alcove"]["count"]
    for one in sorted(a["alcoves"], key=lambda q: q["at"][0]):                   # the left one first
        axis = math.degrees(math.atan2(one["at"][0] - cx, one["at"][1] - cy))
        step = math.degrees(2.0 / out)
        keys += ring_of((cx, cy), out, 1 - GAP, 1 - GAP, STEP, [axis + step * (i - (n - 1) / 2) for i in range(n)], f"alcove{one['at'][0]:.0f}")
    return keys


def zone1(a):
    keys = []
    for isl in a["islands"]:
        rows = rows_of(isl["rows"], isl["m"][0], isl["tall"])
        if not close(rows[-1][1], isl["m"][1]):
            sys.exit(f"island {isl['id']}: the rows end at {rows[-1][1]}")
        for i, (m0, m1, p) in enumerate(rows):
            mods = modules(isl["width"], p)
            for k, (u0, u1, kind) in enumerate(mods):
                grow = [s for s, yes in (("near", i == 0), ("far", i == len(rows) - 1), ("left", k == 0), ("right", k == len(mods) - 1)) if yes]
                glyph = None
                if p == "T":
                    kind = TALL
                    glyph = ({"plain": -1, "chevron": CHEVRON}[isl["landing"]] if i == 0 else {"plain": -1, "amber": CHEVRON2, "lip": -1}[isl["takeoff"]])
                elif isl["hook"] and close((m0 + m1) / 2, isl["returnKey"][0]) and close((u0 + u1) / 2 + isl["u"], isl["returnKey"][1]):
                    glyph = HOOK
                keys.append(cap(m0, m1, u0 + isl["u"], u1 + isl["u"], kind, grow, glyph=glyph, row=m0))
    return keys


def plaza(a):
    keys, rows = [], rows_of(a["rows"], 0.0)
    bank, go = a["bank"], a["go"]
    clear = bank["diameter"] / 2 + 2 * GAP
    left_out = replaced = 0
    for i, (m0, m1, p) in enumerate(rows):
        mods = modules(a["width"], p)
        for k, (u0, u1, kind) in enumerate(mods):
            grow = [s for s, yes in (("near", i == 0), ("far", i == len(rows) - 1), ("left", k == 0), ("right", k == len(mods) - 1)) if yes]
            if close(m0, go["barM"][0]) and u0 > go["barU"][0] - 1e-6 and u1 < go["barU"][1] + 1e-6:
                replaced += 1
                if close(u1, go["barU"][1]):
                    keys.append(cap(m0, m1, go["barU"][0], go["barU"][1], GO, [s for s in grow if s in ("near", "far")], glyph=GOMARK, row=m0))
                continue
            key = cap(m0, m1, u0, u1, kind, grow, row=m0)
            if math.hypot(max(abs(key.m - bank["m"]) - key.halfM, 0), max(abs(key.u - bank["u"]) - key.halfU, 0)) < clear:
                left_out += 1
                continue
            if i + 1 in a["chevronRows"] and u0 > a["chevronU"][0] - 1e-6 and u1 < a["chevronU"][1] + 1e-6:
                key.glyph = CHEVRON
            keys.append(key)
    if (left_out, replaced) != (a["leaveOut"]["bank"], a["leaveOut"]["goBar"]):
        sys.exit(f"plaza: {left_out} keys under the Bank key and {replaced} under the Go bar")
    keys.append(Key(bank["m"], bank["u"], bank["diameter"] / 2, bank["diameter"] / 2, BANK, BANKMARK))
    return keys


def zone2(a):
    keys = []
    lines = [b["line"] for b in a["boxes"]]
    spots = [b["spot"] for b in a["boxes"]] + [a["practice"]]
    for m0, m1, p in rows_of(a["rows"], a["firstRowM"] - 1.0):
        mods, mid = modules(a["width"], p), (m0 + m1) / 2
        for k, (u0, u1, kind) in enumerate(mods):
            grow = [s for s, yes in (("left", k == 0), ("right", k == len(mods) - 1)) if yes]
            glyph = LINE if any(close(mid, q) for q in lines) else RING if any(close(mid, q[0]) and close((u0 + u1) / 2, q[1]) for q in spots) else None
            keys.append(cap(m0, m1, u0, u1, kind, grow, glyph=glyph, row=m0))
    return keys


def lane_pair(top, w, lane, r):
    """The two keys of a lane whose left side is at top. In a lane of 5 m the pair swaps sides on every row, and from lane to lane."""
    cut = top - (2.0 if close(w, 4) or (lane + r) % 2 == 0 else 3.0)
    return [(cut, top, STEP if top - cut < 2.5 else WIDE), (top - w, cut, STEP if cut - top + w < 2.5 else WIDE)]


def zone3(a):
    keys, lanes = [], a["lanes"]
    n, w = lanes["count"], lanes["width"]
    left = lanes["firstU"] + w / 2
    rows = round((a["ramp"]["to"] - a["ramp"]["from"]) / 2) + round(a["ramp"]["from"] / 2) + round((a["length"] - a["ramp"]["to"]) / 2)
    for r in range(rows):
        m0 = 2.0 * r
        shelter = [s["lane"] - 1 for s in a["shelters"] if s["m"] - 1e-6 < m0 and m0 + 2 < s["m"] + s["length"] + 1e-6]
        for lane in range(n):
            top = left - w * lane
            pair = [(top - w, top, BAR)] if lane in shelter else lane_pair(top, w, lane, r)
            for u0, u1, kind in pair:
                grow, seam = [s for s, yes in (("near", r == 0), ("far", r == rows - 1)) if yes], []
                if close(u1, top):
                    (grow if lane == 0 else seam).append("left")
                if close(u0, top - w):
                    (grow if lane == n - 1 else seam).append("right")
                keys.append(cap(m0, m0 + 2, u0, u1, kind, grow, seam, glyph=ROOF if kind == BAR else None, row=m0))
    return keys


def centre_line(a, m):
    """u of the middle of the road at m: straight between the points of "bends", level outside them, 0 without bends."""
    if "bends" not in a:
        return 0.0
    points = list(zip(a["bends"]["m"], a["bends"]["value"]))
    for (m0, u0), (m1, u1) in zip(points, points[1:]):
        if m0 <= m <= m1:
            return u0 + (u1 - u0) * (m - m0) / (m1 - m0)
    return points[0][1] if m < points[0][0] else points[-1][1]


def row_of_part(part, letter, r):
    """[(u from, u to, kind)] of row r of a part, from left to right and measured from the middle of the road. Letters: PartData.rows in Contracts.cs."""
    half = part["width"] / 2
    if letter == "-":
        return []
    if letter == "L":
        w = part["width"] / part["lanes"]
        return [key for lane in range(part["lanes"]) for key in lane_pair(half - w * lane, w, lane, r)]
    if letter in "AB":
        return modules(part["width"], letter)
    cut = half - (2.0 if letter in "Pp" else 3.0)
    pair = [(cut, half, STEP if letter in "Pp" else WIDE), (-half, cut, WIDE if letter in "Pp" else STEP)]
    return pair if letter in "PQ" else [key for key in pair if key[2] == WIDE]   # a small letter: the 2 m key is missing


def at_end(a, part, beside, m, u0, u1):
    """Is the side of a cap from u0 to u1 the end of its deck? beside: the next part in that direction, None at the end of the zone; m: middle of its nearest row."""
    if beside is None:
        return True
    left, right = centre_line(a, m) + beside["width"] / 2, centre_line(a, m) - beside["width"] / 2
    return not close(beside["width"], part["width"]) and (u0 > left - 1e-6 or u1 < right + 1e-6)


def wind_arrow(a, m0):
    """The picture of a row that starts at m0: the first and the last row of a fan column show where the wind pushes, all others wait for letters."""
    if "wind" not in a:
        return None
    w = a["wind"]
    for k, push in enumerate(w["push"]):
        start = w["from"] + w["every"] * k
        if close(m0, start) or close(m0 + 2, start + w["length"]):
            return ARROW_LEFT if push > 0 else ARROW_RIGHT                       # u grows to the left
    return None


def picture(a, m0):
    """The picture of a row of an area made of parts, None for letters. The first row of the Crown is the finish line: amber, with the double chevrons of a take-off."""
    return CHEVRON2 if a["id"] == "crown" and m0 == 0 else wind_arrow(a, m0)


def on_parts(a):
    """Keys of a zone made of parts. A row stands with its middle on the centre line and is never turned.

    The left and the right side of the deck grow as everywhere. A near or far side grows only at the end of a deck, where the next part has another width,
    and only when no ground at all lies behind it: a cap in front of a wider or narrower part keeps its half of the seam. Nothing grows into a hole.
    """
    keys, parts = [], a["parts"]
    for i, part in enumerate(parts):
        half, last = part["width"] / 2, len(part["rows"]) - 1
        lane = part["width"] / part["lanes"] if part["lanes"] else None
        if lane and not close(part["seam"], 2 * (GAP + LANE)):
            sys.exit(f"{a['id']}: a lane seam of {part['seam']} m")

        for r, letter in enumerate(part["rows"]):
            m0 = part["m"][0] + 2.0 * r
            shift = centre_line(a, m0 + 1)
            for u0, u1, kind in row_of_part(part, letter, r):
                grow = [s for s, u in (("left", u1), ("right", -u0)) if close(u, half)]
                seam = [s for s, u in (("left", u1), ("right", u0)) if letter == "L" and s not in grow and close((half - u) / lane, round((half - u) / lane))]
                if r == 0 and at_end(a, part, parts[i - 1] if i else None, m0 - 1, u0 + shift, u1 + shift):
                    grow.append("near")
                if r == last and at_end(a, part, parts[i + 1] if i + 1 < len(parts) else None, m0 + 3, u0 + shift, u1 + shift):
                    grow.append("far")
                keys.append(cap(m0, m0 + 2, u0 + shift, u1 + shift, kind, grow, seam, glyph=picture(a, m0), row=m0))
    return keys


def lines_of(keys):
    """Neighbours that can be read as a line: [(kind, [index among the ordinary keys], closed)]. keys: the ordinary keys in order."""
    out, at = [], {id(k): i for i, k in enumerate(keys)}
    rows, rings = {}, {}
    for k in keys:
        if k.ring:
            rings.setdefault(k.ring[0], []).append(k)
        else:
            rows.setdefault(k.row, []).append(k)
    for row in rows.values():                                                    # from left to right; a gap or a picture ends the line
        row.sort(key=lambda q: -q.u)
        run = [row[0]]
        for a, b in zip(row, row[1:]):
            if (a.u - a.halfU) - (b.u + b.halfU) > 0.45:
                out.append(("row", [at[id(q)] for q in run], False)); run = []
            run.append(b)
        out.append(("row", [at[id(q)] for q in run], False))
    for name, ring in rings.items():
        out.append(("row", [at[id(q)] for q in ring], not name.startswith("alcove")))
    flat = [k for k in keys if not k.ring]
    for kind, low, high in (("column", -0.75, 0.75), ("diagonal", 0.75, 2.6), ("diagonal", -2.6, -0.75)):   # from the far end to the near one, as the runner reads
        below = {}
        for a in flat:
            near = [b for b in flat if -0.01 < (a.m - a.halfM) - (b.m + b.halfM) < 0.45 and low < b.u - a.u < high]     # 0 at the border of two areas
            if near:
                below[id(a)] = min(near, key=lambda b: abs(b.u - a.u))
        heads = [k for k in flat if id(k) in below and id(k) not in {id(b) for b in below.values()}]
        for k in heads:
            run = [k]
            while id(run[-1]) in below:
                run.append(below[id(run[-1])])
            out.append((kind, [at[id(q)] for q in run], False))
    return [q for q in out if len(q[1]) > 1]


def moved(keys, by):
    """The keys with a letter, by metres further along the road: a neighbour as an area sees it from its own m 0."""
    return [Key(k.m + by, k.u, k.halfM, k.halfU, k.kind, k.glyph, row=k.row + by) for k in keys if k.glyph in range(26)]


def finish_area(name, keys, words, fixed, beside=()):
    """Deal the letters, add the small irregularities, and make the wire object. beside: keys with letters in front of the area and behind it."""
    plain = [k for k in keys if k.glyph is None]
    letters = L.deal([(k.m, k.u) for k in plain], lines_of([*plain, *beside]), words, f"{name} {SEEDS[name]}", fixed, [L.ABC[k.glyph] for k in beside])
    for k, c in zip(plain, letters):
        k.glyph = L.ABC.index(c)
    rng = random.Random(f"speed-runner tilt {name} {SEEDS[name]}")
    data = {"schema": "speedrunner.keys/1", "area": name, "seed": SEEDS[name], "count": len(keys)}
    data.update({f: [] for f in FIELDS})
    for k in keys:
        a, b, c = rng.uniform(-0.5, 0.5), rng.uniform(-0.5, 0.5), rng.uniform(-0.010, 0.008)
        reach = min(1.0, 1.38 / k.halfU)                                         # a long bar tilts less, so its ends do not stick out
        flat = k.kind in (GO, BANK)
        for f, v in zip(FIELDS, (k.m, k.u, k.halfM, k.halfU, k.kind, k.bend, k.glyph, 0.0, 0.0 if flat else a, 0.0 if flat else b * reach, 0.0 if flat else c)):
            data[f].append(v if isinstance(v, int) else float(v))
    if data["count"] != COUNTS[name]:
        sys.exit(f"{name}: {data['count']} keys, the plan says {COUNTS[name]}")
    return data


def build():
    """{area: wire object}. The hall and the plaza are dealt first, each by itself; a zone then keeps away from the letters on both sides of it."""
    area = {n: C.read_json(C.AREAS / f"{n}.json") for n in ORDER}
    words, keys = L.Words(), {n: on_parts(area[n]) if n in LATER else globals()[n](area[n]) for n in ORDER}
    out = {}
    for n in ORDER:
        fixed, beside = [], []
        if n == "crown":                                                         # dealt last: its first letters keep away from those at the end of zone 9
            beside = moved(keys["zone9"], -area["zone9"]["length"])
            fixed = [(k.m, k.u, L.ABC[k.glyph]) for k in beside]
        elif n in LATER:                                                         # their lines run on into the plazas; the files of zones 1 to 3 are older than that rule and keep their bytes
            beside = moved(keys["plaza"], -area["plaza"]["length"]) + (moved(keys["plaza"], area[n]["length"]) if n != "zone9" else [])
        if n.startswith("zone"):
            before = [(k.m - (area["zone1"]["originZ"] if n == "zone1" else area["plaza"]["length"]), k.u, k.glyph) for k in keys["hall" if n == "zone1" else "plaza"]]
            after = [(k.m + area[n]["length"], k.u, k.glyph) for k in keys["plaza"]] if n != "zone9" else []         # the Crown behind zone 9 is dealt after it
            fixed = [(m, u, L.ABC[g]) for m, u, g in before + after if 0 <= g < 26]
        fixed += [(k.m, k.u, L.RING_LOOKS_LIKE) for k in keys[n] if k.glyph == RING]
        out[n] = finish_area(n, keys[n], words, fixed, beside)
    return out


def main():
    out, put, _ = C.options()
    first = None
    for _ in range(2):
        files = {n: C.write_json(out / f"keys-{n}.json", d) for n, d in build().items()}
        now = {n: p.read_bytes() for n, p in files.items()}
        same = first is None or first == now
        first = now
    import sr_check_keys                                                         # reads the finished files by its own rules
    bad = sr_check_keys.check(out) + ([] if same else ["a second run gives other bytes"])
    if not bad and put:
        for n, path in files.items():
            target = C.DATA_KEYS / path.name
            C.install(path, target)
            design = [C.DESIGN_BLENDER / "world.py", C.DESIGN / "SURFACE_AND_CREW.md"] + ([C.DESIGN_LATER / "README.md"] if n in LATER else [])
            C.record(f"data-keys-{n}", target, __file__, [C.AREAS / f"{n}.json", *design], "data", note=f"{COUNTS[n]} keys, seed {SEEDS[n]}")
    C.finish(bad, "sr_key_layout")


if __name__ == "__main__":
    main()
