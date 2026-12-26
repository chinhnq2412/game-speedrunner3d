"""Reads the finished key files again and checks them by rules of its own: nothing here calls sr_key_layout.py.

    python3 -B sr_check_keys.py [folder with keys-*.json]        default: Assets/Game/Data/Keys

Counts, places and pictures come from UNITY_PLAN.md 6, letters from SURFACE_AND_CREW.md 2.3, the system's dictionary and the lists of sr_letters.py.
Exit code 0 only with "problems 0".
"""
import math
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402
import sr_letters as L  # noqa: E402

KINDS = {"hall": {0: None, 1: None, 6: 64, 7: 48}, "zone1": {}, "plaza": {4: 1, 5: 1}, "zone2": {}, "zone3": {3: 9}}
TOTAL = {"hall": 364, "zone1": 296, "plaza": 78, "zone2": 675, "zone3": 791}
PICTURES = {  # how many keys show which cell
    "hall": {26: 5}, "zone1": {27: 5, 26: 4 + 4 + 3 + 4 + 5, 31: 5, -1: 5 + 4 + 4 + 3 + 4 + 5}, "plaza": {26: 12, 33: 1, 32: 1},
    "zone2": {37: 0, 36: 5}, "zone3": {34: 9},
}
NAMES = ("m", "u", "halfM", "halfU", "kind", "bend", "glyph", "turn", "tiltM", "tiltU", "lift")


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


def check_area(name, data, area, words):
    bad = []
    n = data["count"]
    if data["schema"] != "speedrunner.keys/1" or data["area"] != name or n != TOTAL[name] or any(len(data[f]) != n for f in NAMES):
        return [f"{name}: schema, area, count {n} or the length of an array"]
    keys = [K(data, i) for i in range(n)]
    centre = (area["deck"]["centre"][1], -area["deck"]["centre"][0]) if name == "hall" else (0, 0)
    # counts
    kinds, glyphs = Counter(k.kind for k in keys), Counter(k.glyph for k in keys)
    for kind, want in KINDS[name].items():
        if want is not None and kinds[kind] != want:
            bad.append(f"{name}: {kinds[kind]} keys of kind {kind}, wanted {want}")
    for cell, want in PICTURES[name].items():
        if cell == 37:
            want = sum(1 for k in keys if any(abs(k.m - b["line"]) < 0.01 for b in area["boxes"]))
        if glyphs[cell] != want:
            bad.append(f"{name}: {glyphs[cell]} keys with cell {cell}, wanted {want}")
    if set(glyphs) - set(range(26)) - set(PICTURES[name]):
        bad.append(f"{name}: unexpected pictures {set(glyphs) - set(range(26)) - set(PICTURES[name])}")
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


def across(files, areas):
    """The borders: a zone and the hall or plaza beside it, as they lie in the world."""
    bad = []
    place = lambda name, shift: [(k.m + shift, k.u, k.letter) for k in (K(files[name], i) for i in range(files[name]["count"])) if k.letter]
    pairs = [("hall", 0.0, "zone1", areas["zone1"]["originZ"])] + [(z, 0.0, "plaza", areas[z]["length"]) for z in ("zone1", "zone2", "zone3")] + [("plaza", 0.0, z, 24.0) for z in ("zone2", "zone3")]
    for a, sa, b, sb in pairs:
        least = min((math.hypot(p[0] - q[0], p[1] - q[1]) for p in place(a, sa) for q in place(b, sb) if p[2] == q[2]), default=99)
        print(f"border {a} to {b}: same letter at least {least:.2f} m apart")
        if least < L.NEAR:
            bad.append(f"border {a} to {b}: the same letter within {least:.2f} m")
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
    return bad + across(files, areas)


if __name__ == "__main__":
    C.finish(check(sys.argv[1] if len(sys.argv) > 1 else C.DATA_KEYS), "sr_check_keys")
