"""Reads the finished key files again and checks them by rules of its own: nothing here calls sr_key_layout.py.

    python3 -B sr_check_keys.py [folder with keys-*.json]        default: Assets/Game/Data/Keys

Counts, places and pictures come from UNITY_PLAN.md 6, for zones 4 to 9 from zones-4-9/README.md 3 and 4 and the parts of the area files, letters from
SURFACE_AND_CREW.md 2.3, the system's dictionary and the lists of sr_letters.py. Exit code 0 only with "problems 0".
"""
import math
import sys
from bisect import bisect_right
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402
import sr_letters as L  # noqa: E402

KINDS = {"hall": {0: None, 1: None, 6: 64, 7: 48}, "zone1": {}, "plaza": {4: 1, 5: 1}, "zone2": {}, "zone3": {3: 9}}
TOTAL = {"hall": 364, "zone1": 296, "plaza": 78, "zone2": 675, "zone3": 791, "zone4": 225, "zone5": 550, "zone6": 640, "zone7": 342, "zone8": 380, "zone9": 1677, "crown": 90}
PICTURES = {  # how many keys show which cell
    "hall": {26: 5}, "zone1": {27: 5, 26: 4 + 4 + 3 + 4 + 5, 31: 5, -1: 5 + 4 + 4 + 3 + 4 + 5}, "plaza": {26: 12, 33: 1, 32: 1},
    "zone2": {37: 0, 36: 5}, "zone3": {34: 9}, "zone4": {29: 32, 30: 18}, "zone9": {29: 20, 30: 20}, "crown": {27: 8},
}
NAMES = ("m", "u", "halfM", "halfU", "kind", "bend", "glyph", "turn", "tiltM", "tiltU", "lift")
WIDTHS = {  # zones 4 to 9 and Crown: (letter, width of the part): widths of the keys of a row from left to right. Minus: a hole
    ("A", 6): [2, 2, 2], ("B", 6): [3, 3], ("A", 10): [2, 2, 2, 2, 2], ("B", 10): [3, 2, 2, 3], ("A", 12): [2, 2, 2, 2, 2, 2], ("B", 12): [3, 2, 2, 2, 3],
    ("P", 5): [2, 3], ("Q", 5): [3, 2], ("p", 5): [-2, 3], ("q", 5): [3, -2], ("L", 12): [2, 2, 2, 2, 2, 2], ("-", 12): [],
    ("A", 16): [2] * 8, ("B", 16): [3, 2, 2, 2, 2, 2, 3],
}
SEAM, LANE_SEAM, MOST_SHIFT = 0.24, 0.40, 0.85
ROUNDED = 1.6e-4                                                # an edge is the sum of two numbers with four decimals


class K:
    def __init__(self, data, i):
        for n in NAMES:
            setattr(self, n, data[n][i])
        self.i = i
        self.letter = L.ABC[self.glyph] if 0 <= self.glyph < 26 else None


def corners(k, centre, grow=0.0):
    """Outline points of a cap in area coordinates (m, u)."""
    hm, hu = k.halfM + grow, k.halfU + grow
    if k.bend == 0:
        return [(k.m + a * hm, k.u + b * hu) for a, b in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
    a0 = math.atan2(k.u - centre[1], k.m - centre[0])
    return [(centre[0] + (k.bend + a * hm) * math.cos(a0 + b * hu / k.bend), centre[1] + (k.bend + a * hm) * math.sin(a0 + b * hu / k.bend)) for a, b in ((1, 1), (1, -1), (-1, -1), (-1, 1))]


def apart(p, q):
    """True when two convex outlines do not overlap (separating axis)."""
    for a, b in ((p, q), (q, p)):
        for (x0, y0), (x1, y1) in zip(a, a[1:] + a[:1]):
            nx, ny = y1 - y0, x0 - x1
            pa, pb = [nx * x + ny * y for x, y in a], [nx * x + ny * y for x, y in b]
            if max(pa) <= min(pb) + 1e-4 or max(pb) <= min(pa) + 1e-4:
                return True
    return False


def reading_lines(keys):
    """Every line of neighbours that an eye can follow, found from the places alone."""
    out = []
    flat = [k for k in keys if k.bend == 0 and k.letter]
    right = {}
    for a in flat:
        near = [b for b in flat if abs(a.m - b.m) < 0.3 and 0 < (a.u - a.halfU) - (b.u + b.halfU) < 0.45]
        if near:
            right[a.i] = max(near, key=lambda b: b.u)
    out += chains("row", flat, right)
    for kind, low, high in (("column", -0.75, 0.75), ("diagonal", 0.75, 2.6), ("diagonal", -2.6, -0.75)):
        below = {}
        for a in flat:
            near = [b for b in flat if -0.01 < (a.m - a.halfM) - (b.m + b.halfM) < 0.45 and low < b.u - a.u < high]
            if near:
                below[a.i] = min(near, key=lambda b: abs(b.u - a.u))
        out += chains(kind, flat, below)
    rings = {}
    for k in keys:
        if k.bend:
            rings.setdefault(k.bend, []).append(k)
    for bend, ring in rings.items():                                             # file order is the order round the ring; read it once and a bit
        text = "".join(k.letter or " " for k in ring)
        if len(ring) > 6:
            out.append(("row", text + text[:L.LONGEST - 1]))
        else:
            out += [("row", text[:3]), ("row", text[3:])]
    return out


def chains(kind, keys, following):
    heads = [k for k in keys if k.i not in {b.i for b in following.values()}]
    out = []
    for k in heads:
        text = k.letter
        while k.i in following:
            k = following[k.i]
            text += k.letter
        out.append((kind, text))
    return out


def road_middle(area, m):
    """u of the smooth centre line at m."""
    if "bends" not in area:
        return 0.0
    at, value = area["bends"]["m"], area["bends"]["value"]
    i = min(max(bisect_right(at, m), 1), len(at) - 1)
    share = min(max((m - at[i - 1]) / (at[i] - at[i - 1]), 0.0), 1.0)
    return value[i - 1] * (1 - share) + value[i] * share


def row_at(area, m):
    """(part, letter, widths of its keys, u of its left side, m of its near side) of the row at m, None before and behind the zone."""
    for part in area["parts"]:
        if part["m"][0] <= m < part["m"][1]:
            i = int((m - part["m"][0]) // 2)
            letter, near = part["rows"][i], part["m"][0] + 2 * i
            if (letter, part["width"]) == ("L", 25):                             # as in zone 3: 2 + 3 and 3 + 2 take turns, from row to row and from lane to lane
                widths = [w for lane in range(5) for w in ((3, 2) if (i + lane) % 2 else (2, 3))]
            else:
                widths = WIDTHS[letter, part["width"]]
            return part, letter, widths, road_middle(area, near + 1) + part["width"] / 2, near
    return None


def ground(area, m, u):
    """Is there ground at this place?"""
    row = row_at(area, m)
    if row is None or not 0 <= row[3] - u <= row[0]["width"]:
        return False
    left = row[3]
    for w in row[2]:
        if w < 0 and left + w < u < left:
            return False
        left -= abs(w)
    return True


def check_parts(name, keys, area):
    """Zones 4 to 9: every cap on its row and inside its deck, with the seams it should have, and none over a hole or on a row without keys."""
    bad, at, shift, before, holes = [], 0, 0.0, None, 0
    for m0 in range(0, area["length"], 2):
        part, letter, widths, left, _ = row_at(area, m0 + 1)
        first, lane = left, part["width"] / part["lanes"] if letter == "L" else None
        shift, before = max(shift, abs(left - part["width"] / 2 - before) if before is not None else 0.0), left - part["width"] / 2
        for w in widths:
            u1, u0 = left, left - abs(w)
            left = u0
            if w < 0:
                holes += 1
                continue
            if at == len(keys):
                return [f"{name}: the keys end before m {m0}"]
            k, inset = keys[at], []
            at += 1
            for u in (u0, u1):                                                   # nothing at the edge of the deck, half a seam elsewhere
                across = first - u
                on_lane = lane and abs(across / lane - round(across / lane)) < 1e-6
                inset.append(0.0 if min(abs(across), abs(across - part["width"])) < 1e-6 else LANE_SEAM / 2 if on_lane else SEAM / 2)
            for m in (m0 - 0.5, m0 + 2.5):                                       # a side with no ground at all behind it has grown
                inset.append(SEAM / 2 if any(ground(area, m, u0 + (i + 0.5) / 50 * w) for i in range(50)) else 0.0)
            want = (u0 + inset[0], u1 - inset[1], m0 + inset[2], m0 + 2 - inset[3])
            got = (k.u - k.halfU, k.u + k.halfU, k.m - k.halfM, k.m + k.halfM)
            if max(abs(a - b) for a, b in zip(got, want)) > ROUNDED or k.kind != (1 if w == 3 else 0):
                bad.append(f"{name} key {k.i}, kind {k.kind}: lies at {[round(q, 3) for q in got]}, row {letter} at m {m0} wants {[round(q, 3) for q in want]}")
    if at != len(keys):
        bad.append(f"{name}: {len(keys) - at} keys too many")
    if shift > MOST_SHIFT:
        bad.append(f"{name}: a row stands {shift:.3f} m beside the one before it")
    for k in keys:                                                               # the same question without the plan of the row: what lies under the corners of the cap?
        spots = [(k.m + a * (k.halfM - 0.001), k.u + b * (k.halfU - 0.001)) for a in (1, -1) for b in (1, 0, -1)]
        if row_at(area, k.m)[1] == "-" or not all(ground(area, m, u) for m, u in spots):
            bad.append(f"{name} key {k.i}: over a hole, beside the deck or on a row without keys")
    least = {"row": 99.0, "lane": 99.0, "along": 99.0}
    for i, a in enumerate(keys):
        for b in keys[i + 1:]:
            if b.m - a.m > 2.5:
                break
            along, across = (b.m - b.halfM) - (a.m + a.halfM), max(a.u - a.halfU - b.u - b.halfU, b.u - b.halfU - a.u - a.halfU)
            if across < 0:                                                       # one behind the other
                least["along"] = min(least["along"], along)
            elif along < 0:                                                      # side by side
                part, letter, _, left, _ = row_at(area, a.m)
                lane = part["width"] / part["lanes"] if letter == "L" else None
                line = (left - (a.u - a.halfU - across / 2)) / lane if lane else 0.5
                what = "lane" if abs(line - round(line)) < 0.01 else "row"
                least[what] = min(least[what], across)
    for what, want in (("row", SEAM), ("lane", LANE_SEAM), ("along", SEAM)):
        if least[what] < want - 2 * ROUNDED:
            bad.append(f"{name}: only {least[what]:.3f} m between two caps ({what}), wanted {want}")
    print(f"       {area['length'] // 2} rows, seams {least['row']:.3f} m, along the road {least['along']:.3f} m" + (f", between lanes {least['lane']:.3f} m" if least["lane"] < 99 else "")
          + f", {holes} keys left out for holes, largest shift of a row {shift:.3f} m")
    return bad


def check_area(name, data, area, words):
    bad = []
    n = data["count"]
    if data["schema"] != "speedrunner.keys/1" or data["area"] != name or n != TOTAL[name] or any(len(data[f]) != n for f in NAMES):
        return [f"{name}: schema, area, count {n} or the length of an array"]
    keys = [K(data, i) for i in range(n)]
    centre = (area["deck"]["centre"][1], -area["deck"]["centre"][0]) if name == "hall" else (0, 0)
    # counts
    kinds, glyphs, pictures = Counter(k.kind for k in keys), Counter(k.glyph for k in keys), PICTURES.get(name, {})      # zones 5 to 8 show letters only
    for kind, want in KINDS.get(name, {}).items():
        if want is not None and kinds[kind] != want:
            bad.append(f"{name}: {kinds[kind]} keys of kind {kind}, wanted {want}")
    for cell, want in pictures.items():
        if cell == 37:
            want = sum(1 for k in keys if any(abs(k.m - b["line"]) < 0.01 for b in area["boxes"]))
        if glyphs[cell] != want:
            bad.append(f"{name}: {glyphs[cell]} keys with cell {cell}, wanted {want}")
    if set(glyphs) - set(range(26)) - set(pictures):
        bad.append(f"{name}: unexpected pictures {set(glyphs) - set(range(26)) - set(pictures)}")
    for k in keys:
        if k.kind in (2, 3, 4, 5) and k.letter:
            bad.append(f"{name} key {k.i}: a letter on a signal key of kind {k.kind}")
        if k.turn != 0 or max(abs(k.tiltM), abs(k.tiltU)) > 0.5 or not -0.0101 <= k.lift <= 0.0081:
            bad.append(f"{name} key {k.i}: turn, tilt or lift")
        want = {0: (0.88, 0.88), 1: (0.88, 1.38), 6: (1.13, 0.8863), 7: (1.005, 1.3772)}.get(k.kind)
        if want and (abs(k.halfM - want[0]) > 0.0601 or abs(k.halfU - want[1]) > 0.0601):
            bad.append(f"{name} key {k.i}: size {k.halfM} x {k.halfU}")
    # no two caps overlap; seams are at least 0.19 m wide where caps have sharp corners in this test
    out = [corners(k, centre) for k in keys]
    seams = []
    for i, a in enumerate(keys):
        for j in range(i + 1, n):
            b = keys[j]
            if abs(a.m - b.m) < 5 and abs(a.u - b.u) < 7 and not apart(out[i], out[j]):
                bad.append(f"{name}: keys {i} and {j} overlap")
            if a.bend == b.bend == 0 and abs(a.m - b.m) < 0.3 and 0 < a.u - b.u < 6:
                seams.append((a.u - a.halfU) - (b.u + b.halfU))
    near = [s for s in seams if s < 0.5]
    # the outline of the deck is reached and never passed
    edge = 0.0
    if name == "zone1":
        for isl in area["islands"]:
            mine = [k for k in keys if isl["m"][0] - 1e-3 <= k.m <= isl["m"][1] + 1e-3]
            box = (min(k.m - k.halfM for k in mine), max(k.m + k.halfM for k in mine), min(k.u - k.halfU for k in mine), max(k.u + k.halfU for k in mine))
            want = (isl["m"][0], isl["m"][1], isl["u"] - isl["width"] / 2, isl["u"] + isl["width"] / 2)
            edge = max(edge, *(abs(a - b) for a, b in zip(box, want)))
            for what in ("returnKey", "earlyReturn"):
                hit = [k for k in mine if abs(k.m - isl[what][0]) < 0.011 and abs(k.u - isl[what][1]) < 0.061]
                if len(hit) != 1 or (what == "returnKey" and (hit[0].glyph == 31) != isl["hook"]):
                    bad.append(f"island {isl['id']}: {what} is no key, or its picture is wrong")
    elif name == "hall":
        far = max(math.hypot(m - centre[0], u - centre[1]) for k, o in zip(keys, out) for m, u in o if not (k.bend > 24))
        edge = max(0.0, far - area["deck"]["radius"])
        # places named in formats.md
        first = keys[246 + 1]
        if abs(first.m - 27.4013) > 2e-4 or abs(first.u + 2.0094) > 2e-4 or keys[246].u != 0 or keys[-6].u < 0:
            bad.append("hall: loop key 1 or the order of the alcoves")
    elif "parts" in area:
        bad += check_parts(name, keys, area)
    else:
        w, le = area["width"] / 2, area["length"]
        start = 0.0 if name != "zone2" else area["threshold"] + 0.12
        box = (min(k.m - k.halfM for k in keys), max(k.m + k.halfM for k in keys), min(k.u - k.halfU for k in keys), max(k.u + k.halfU for k in keys))
        edge = max(abs(a - b) for a, b in zip(box, (start, le - start, -w, w)))
    if edge > 1.1e-3:
        bad.append(f"{name}: the caps end {edge:.4f} m beside the outline of the deck")
    if name == "zone2":
        for b in area["boxes"]:
            if [k.glyph for k in keys if abs(k.m - b["spot"][0]) < 0.01 and abs(k.u - b["spot"][1]) < 0.01] != [36]:
                bad.append(f"zone2: keeper spot {b['id']} is no key with a ring")
    if name == "zone3":
        for s in area["shelters"]:
            mine = [k for k in keys if k.kind == 3 and s["m"] < k.m < s["m"] + s["length"] and abs(k.u - (3 - s["lane"]) * 5) < 0.01]
            if len(mine) != 3:
                bad.append(f"zone3: shelter at {s['m']} has {len(mine)} bars")
        lane = [k for k in keys for e in (k.u - k.halfU, k.u + k.halfU) if any(abs(e - q) < 0.199 for q in (-7.5, -2.5, 2.5, 7.5))]
        if lane:
            bad.append(f"zone3: {len(lane)} caps reach into a lane seam of 0.40 m")
    if name == "crown" and any((k.glyph == 27) != (k.m < 2) for k in keys):       # the amber row lies on the line, and nowhere else
        bad.append("crown: the amber row does not lie on the finish line")
    if "wind" in area:                                                           # an arrow lies in the first or the last 2 m of a fan column and points where that column pushes
        w = area["wind"]
        for k in keys:
            column, inside = divmod(k.m - w["from"], w["every"])
            ends = 0 <= column < len(w["push"]) and (inside < 2 or w["length"] - 2 < inside < w["length"])
            if k.glyph != (29 if w["push"][int(column)] > 0 else 30) if ends else not k.letter:
                bad.append(f"{name} key {k.i} at m {k.m}: picture {k.glyph}")
    # order in the file: rows with rising m, inside a row from left to right
    straight = [k for k in keys if k.bend == 0 and k.kind != 5]
    for a, b in zip(straight, straight[1:]):
        if not (b.m > a.m + 0.3 or (abs(a.m - b.m) < 0.3 and b.u < a.u)):
            bad.append(f"{name}: keys {a.i} and {b.i} are not in order")
    # letters
    lettered = [k for k in keys if k.letter]
    for b in range(0, len(lettered), 26):
        block = [k.letter for k in lettered[b:b + 26]]
        if len(set(block)) != len(block):
            bad.append(f"{name}: letters {b} to {b + 25} hold one letter twice")
    least = 99.0
    for i, a in enumerate(lettered):
        for b in lettered[i + 1:]:
            if a.letter == b.letter:
                least = min(least, math.hypot(a.m - b.m, a.u - b.u))
    if least < L.NEAR:
        bad.append(f"{name}: the same letter twice within {least:.2f} m")
    rings = [k for k in keys if k.glyph == 36]
    apart_from_ring = min((math.hypot(a.m - b.m, a.u - b.u) for a in rings for b in lettered if b.letter == L.RING_LOOKS_LIKE), default=99.0)
    if apart_from_ring < L.NEAR:
        bad.append(f"{name}: the letter {L.RING_LOOKS_LIKE} only {apart_from_ring:.2f} m from a ring")
    text = reading_lines(keys)
    for kind, t in text:
        for part in t.split():
            bad += [f"{name}: '{w}' in the {kind} {part}" for w in words.faults(part, kind)]
    rows = [len(t) for kind, t in text if kind == "row"]
    use = Counter(k.letter for k in lettered)
    print(f"{name:6} {n} keys, {len(lettered)} letters ({min(use.values())} to {max(use.values())} of each), pictures {dict(sorted((g, c) for g, c in glyphs.items() if not 0 <= g < 26))}, "
          f"seams {min(near, default=0):.2f} to {max(near, default=0):.2f} m, same letter at least {least:.2f} m apart, rings {len(rings)} with the next {L.RING_LOOKS_LIKE} at {apart_from_ring:.2f} m, {len(rows)} rows, {sum(1 for q, _ in text if q == 'column')} columns read")
    return bad


def border_words(files, a, b, border, words):
    """Forbidden strings in the lines that run over the border of two areas. b begins at m border of a."""
    keys = []
    for name, shift in ((a, 0.0), (b, border)):
        for k in (K(files[name], i) for i in range(files[name]["count"])):
            k.m, k.i = k.m + shift, (name, k.i)
            if abs(k.m - border) < 2 * L.LONGEST + 2:
                keys.append(k)
    return [f"border {a} to {b}: '{w}' in the {kind} {t}" for kind, t in reading_lines(keys) for part in t.split() for w in words.faults(part, kind)]


def across(files, areas, words):
    """The borders: a zone and the hall or plaza beside it, as they lie in the world."""
    bad = []
    place = lambda name, shift: [(k.m + shift, k.u, k.letter) for k in (K(files[name], i) for i in range(files[name]["count"])) if k.letter]
    zones = [f"zone{k}" for k in range(1, 10)]
    pairs = [("hall", 0.0, "zone1", areas["zone1"]["originZ"])] + [(z, 0.0, "plaza", areas[z]["length"]) for z in zones[:-1]] + [("plaza", 0.0, z, 24.0) for z in zones[1:]]
    pairs.append(("zone9", 0.0, "crown", areas["zone9"]["length"]))
    for a, sa, b, sb in pairs:
        if "parts" in areas[a] or "parts" in areas[b]:                           # the files of zones 1 to 3 are older than this rule
            bad += border_words(files, a, b, sb, words)
        least = min((math.hypot(p[0] - q[0], p[1] - q[1]) for p in place(a, sa) for q in place(b, sb) if p[2] == q[2]), default=99)
        print(f"border {a} to {b}: same letter at least {least:.2f} m apart")
        if least < L.NEAR:
            bad.append(f"border {a} to {b}: the same letter within {least:.2f} m")
    # the lanes on the ramp of zone 9 are those of zone 3, row for row; a shelter bar stands for two keys there
    rows = [{}, {}]
    for row, name in zip(rows, ("zone3", "zone9")):
        for k in (K(files[name], i) for i in range(files[name]["count"])):
            if 2 < k.m < 98:
                row.setdefault(int(k.m // 2), []).append((k.u, k.halfU, k.kind))
    if len(rows[0]) != 48 or any(rows[0][r] != rows[1][r] for r in rows[0] if all(kind != 3 for _, _, kind in rows[0][r])):
        bad.append("zone9: the lanes of its ramp differ from those of zone 3")
    return bad


def check(folder):
    words = L.Words()
    print(f"word lists: {len(words.odd)} odd strings (both ways), {words.dictionary} dictionary words of 3 to {L.LONGEST} letters, {len(words.vietnamese)} Vietnamese syllables, {len(words.keyboard)} keyboard runs")
    bad = [] if words.dictionary > 50000 else ["the system dictionary was not found: words are not fully checked"]
    files, areas = {}, {}
    for name in TOTAL:
        files[name] = C.read_json(Path(folder) / f"keys-{name}.json")
        areas[name] = C.read_json(C.AREAS / f"{name}.json")
        bad += check_area(name, files[name], areas[name], words)
    return bad + across(files, areas, words)


if __name__ == "__main__":
    C.finish(check(sys.argv[1] if len(sys.argv) > 1 else C.DATA_KEYS), "sr_check_keys")
