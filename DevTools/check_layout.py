"""Checks Assets/Game/Data/Areas/*.json: recounts the keys from the rules of UNITY_PLAN.md section 6 and of the design of zones 4 to 9
(zones-4-9/README.md sections 3 and 4), checks that every return key, keeper spot and fence lies where a key is, that JsonUtility can read the files, and that every name is a field of the wire classes in
Contracts.cs. Checks every Data/Keys/keys-*.json that exists the same way, and the example in formats.md.

Usage: python3 -I -B DevTools/check_layout.py      Exit code 0 only when it reports "problems 0". Starts no Unity.
"""
import json, re, sys, math
from pathlib import Path
HERE = Path(__file__).resolve().parent
GAME = HERE.parent / "Assets" / "Game"
AREAS = ("hall", "zone1", "plaza", "zone2", "zone3", "zone4", "zone5", "zone6", "zone7", "zone8", "zone9", "crown")
COUNTS = {"hall": 364, "zone1": 296, "plaza": 78, "zone2": 675, "zone3": 791, "zone4": 225, "zone5": 550, "zone6": 640, "zone7": 342, "zone8": 380, "zone9": 1677, "crown": 90}
blocks = {}
for path in sorted((GAME / "Data" / "Areas").glob("*.json")):
    data = json.loads(path.read_text(encoding="utf-8"))
    if data.get("id") != path.stem or data.get("schema") != "speedrunner.area/1": sys.exit(f"{path.name}: id or schema does not match the file name")
    blocks[data["id"]] = data
if sorted(blocks) != sorted(AREAS): sys.exit(f"expected the areas {AREAS}, found {sorted(blocks)}")
def row(width, phase): return round(width / 2) if phase in "AT" else 2 + round((width - 6) / 2)
bad = 0
def friendly(v, path):
    if v is None: return [path + " null"]
    if isinstance(v, dict): return [q for k, w in v.items() for q in friendly(w, path + "." + k)]
    if isinstance(v, list):
        out = [path + " nested array"] if any(isinstance(w, list) for w in v) else []
        if any(isinstance(w, dict) for w in v) and len({frozenset(w) for w in v}) > 1: out.append(path + " uneven objects")
        return out + [q for i, w in enumerate(v) for q in friendly(w, f"{path}[{i}]")]
    return []
def check(name, got, want):
    global bad
    ok = abs(got - want) < 1e-6; bad += not ok
    print("ok  " if ok else "FAIL", name, got, want)
h = blocks["hall"]
cx, cy = h["deck"]["centre"]; R = h["keys"]["field"]["maxRadius"]
def inside(a, b, y0, y1): return all(math.hypot(x - cx, y - cy) <= R + 1e-9 for x in (a, b) for y in (y0, y1))
count = runway = 0
for j in range(-20, 21):
    y = 2 * j
    for c in (-2, 0, 2):
        if inside(c - 1, c + 1, y - 1, y + 1): count += 1; runway += 1
    for s in (1, -1):
        x = 3.0; first = True
        while x < 30:
            w = 3.0 if (first and j % 2) else 2.0
            if inside(s * x, s * (x + w), y - 1, y + 1): count += 1
            x += w; first = False
check("hall field", count, 246); check("runway", runway, 54)
check("hall total", count + h["keys"]["loop"]["count"] + h["keys"]["rim"]["count"] + 6, 364)
z = blocks["zone1"]; total = 0; prev = None
for i in z["islands"]:
    a, b = i["m"]; lens = {"T0": i["tall"][0], "T1": i["tall"][1]}
    rows = i["rows"]; m = a; centres = []
    for k, p in enumerate(rows):
        d = i["tall"][0] if k == 0 else i["tall"][1] if k == len(rows) - 1 else 2.0
        centres.append((m + d / 2, p)); m += d
    check(f"island {i['id']} length", m, b)
    n = sum(row(i["width"], p) for p in rows); total += n
    w = i["width"]
    for name in ("returnKey", "earlyReturn"):
      rm, ru = i[name]; hit = [p for c, p in centres if abs(c - rm) < 1e-6]; p = hit[0] if hit else "?"
      check(f"island {i['id']} {name} row", p in "AB", True)
      us = [i["u"] - w / 2 + 1 + 2 * q for q in range(round(w / 2))] if p == "A" else [i["u"] - w / 2 + 1.5] + [i["u"] - w / 2 + 4 + 2 * q for q in range(round((w - 6) / 2))] + [i["u"] + w / 2 - 1.5]
      check(f"island {i['id']} {name} key", min(abs(q - ru) for q in us), 0); check("  nearest to centre line", min(abs(q) for q in us), abs(ru))
    first = [c for c, p in centres if p in "AB"][0]
    check(f"island {i['id']} early return is the first standard row", i["earlyReturn"][0], first)
check("zone1 keys", total, 296)
z = blocks["zone2"]; rows = z["rows"]; check("zone2 rows", len(rows), 54); check("zone2 keys", sum(row(26, p) for p in rows), 675)
for m, want in [(b["spot"][0], "A") for b in z["boxes"]] + [(b["fence"], "A") for b in z["boxes"]] + [(z["practice"][0], "B")]:
    check(f"zone2 row m{m} {want}", rows[(m - 2) // 2] == want, True)
def yard_keys(shut): return sum(row(26, p) for i, p in enumerate(rows) if not shut or z["firstRowM"] + 2 * i <= shut)
check("zone2 keys in this build", yard_keys(z["closedAt"]), 675); check("zone2 keys up to a fence at 56", yard_keys(56), 351)
z = blocks["zone3"]; r = z["ramp"]; places = (r["to"] - r["from"] + 12) / 2 * 10; bars = sum(round(q["length"] / 2) for q in z["shelters"])
check("zone3 places", places, 800); check("zone3 keys", places - bars, 791)
check("ramp run", round((r["to"] - r["from"]) * math.cos(math.radians(r["degrees"])), 3), r["run"]); check("ramp rise", round((r["to"] - r["from"]) * math.sin(math.radians(r["degrees"])), 3), r["rise"])
p = blocks["plaza"]; check("plaza places", sum(row(16, q) for q in p["rows"]), 90); check("plaza step keys", 90 - p["leaveOut"]["bank"] - p["leaveOut"]["goBar"], 76); check("every Go gate is open", p["go"]["shutFrom"], 0)
q = blocks["zone5"]["press"]; check("presses end at the arch", q["from"] + q["every"] * (q["count"] - 1) + q["length"], blocks["zone5"]["length"]); check("round of the presses", round(q["open"] + q["shake"] + q["drop"] + q["down"], 3), 3)
z = blocks["zone7"]; check("the bridge falls where its deck is open", [[q["from"], q["to"]] for q in z["fade"]["sections"]] == [q["m"] for q in z["parts"] if q["open"]], True); check("a touched key falls before the fall comes", 0 < z["fade"]["touched"] < z["fade"]["wait"] and z["fade"]["speed"] > 0 and z["fade"]["back"] > 0, True)
z = blocks["zone8"]; q = z["swing"]; check("the bolsters hang over their stretches", all(g["from"] % 2 == 0 and g["to"] % 2 == 0 and g["from"] <= m - q["length"] / 2 and m + q["length"] / 2 <= g["to"] for g in q["groups"] for m in g["bolsters"]), True)
check("the stretches lie where the deck is open, one after the other", all(a["to"] <= b["from"] for a, b in zip(q["groups"], q["groups"][1:])) and all(any(p["open"] and p["m"][0] <= g["from"] and g["to"] <= p["m"][1] for p in z["parts"]) for g in q["groups"]), True)
# zones 4 to 9: parts without a gap on even metres, letters that fit the width, the key counts of the approved design, one road without a gap
def part_keys(p, letter):
    """Keys of one row, or None when the letter does not fit the part."""
    if letter == "-": return 0
    if letter == "L": return 2 * p["lanes"] if p["lanes"] > 0 and p["seam"] > 0 else None
    if letter in "PQpq": return (2 if letter in "PQ" else 1) if p["width"] == 5 else None
    return row(p["width"], letter) if letter in "AB" and p["width"] % 2 == 0 else None
def on_line(line, m):
    """Value of a profile at m: straight between its points, level outside."""
    points = list(zip(line["m"], line["value"]))
    for (a, p), (b, q) in zip(points, points[1:]):
        if a <= m <= b: return p + (q - p) * (m - a) / (b - a)
    return points[0][1] if m < points[0][0] else points[-1][1]
z = blocks["zone3"]; start = z["originZ"] + z["ramp"]["from"] + z["ramp"]["run"] + z["length"] - z["ramp"]["to"] + p["length"]
for name in AREAS[5:]:
    z = blocks[name]; at = 0; counts = []; steepest = shift = 0
    if name == "crown": start -= p["length"]                  # it follows on zone 9, without a plaza between them
    for q in z["parts"]:
        check(f"{name} m{q['m'][0]} follows on an even metre", q["m"][0] == at and q["m"][0] % 2 == 0 and 2 * len(q["rows"]) == q["m"][1] - q["m"][0], True)
        at = q["m"][1]; counts += [part_keys(q, letter) for letter in q["rows"]]
    check(f"{name} length", at, z["length"]); check(f"{name} width", max(q["width"] for q in z["parts"]), z["width"])
    check(f"{name} letters fit", None in counts, False); check(f"{name} keys", sum(n or 0 for n in counts), COUNTS[name]); check(f"{name} start", round(z["originZ"] - start, 3), 0)
    for line in ("bends", "climb"):
        if line in z: check(f"{name} {line} from end to end", z[line]["m"] == sorted(set(z[line]["m"])) and len(z[line]["m"]) == len(z[line]["value"]) and [z[line]["m"][0], z[line]["m"][-1]] == [0, z["length"]], True)
    if "bends" in z: check(f"{name} rows shift 0.85 m at most", max(abs(on_line(z["bends"], m + 2) - on_line(z["bends"], m)) for m in range(1, z["length"] - 2, 2)) <= 0.85, True)
    if "climb" in z: check(f"{name} climbs less than 8 degrees", max(on_line(z["climb"], m + 1) - on_line(z["climb"], m) for m in range(z["length"])) < math.tan(math.radians(8)), True)
    if "ramp" in z:
        r = z["ramp"]; long = r["to"] - r["from"]; a = math.radians(r["degrees"])
        check(f"{name} ramp run", round(long * math.cos(a), 3), r["run"]); check(f"{name} ramp rise", round(long * math.sin(a), 3), r["rise"]); start += r["run"] - long
    start += z["length"] + p["length"]
check("end of the Crown in the world", round(start - p["length"], 3), 2370.863)
# zone 9: every danger of a beat lies between its beacon and the next one, and he comes back so near to a beacon that he is on the ground of no danger
z = blocks["zone9"]; b = z["beacons"]; g = z["ramp"]; w = z["wind"]; q = z["press"]; c = z["chase"]
beats = [(g["from"], g["to"]), (q["from"], q["from"] + q["every"] * (q["count"] - 1) + q["length"]), (z["belts"]["blocks"][0]["m"], z["belts"]["blocks"][-1]["m"] + z["belts"]["blocks"][-1]["length"]),
         (z["fade"]["sections"][0]["from"], z["fade"]["sections"][-1]["to"]), (c["from"], z["length"])]
check("zone9 beacons", b["m"] == [0, 100, 200, 300, 400] and len(b["back"]) == len(b["m"]), True)
for i, (first, last) in enumerate(beats):
    check(f"zone9 beat {i + 1} lies behind its beacon and before the next", b["m"][i] <= first and last <= ([*b["m"], z["length"]][i + 1]), True)
    check(f"zone9 return {i + 1} is clear of the beats", all(b["back"][i] < f - 0.4 or b["back"][i] > t + 0.4 for f, t in beats[:4]) and b["back"][i] < first, True)
check("zone9 fans stand on the ramp", w["from"] >= g["from"] and w["from"] + w["every"] * (len(w["push"]) - 1) + w["length"] <= g["to"], True)
check("zone9 bolsters swing over the fading deck", all(z["fade"]["sections"][0]["from"] <= s["from"] and s["to"] <= z["fade"]["sections"][0]["to"] for s in z["swing"]["groups"]), True)
check("zone9 tyres follow one another", all(abs(b1 - a1 - z["tyres"]["spacing"]) < 1e-6 for a1, b1 in zip(z["tyres"]["startM"], z["tyres"]["startM"][1:])) and abs(z["tyres"]["spacing"] - z["tyres"]["speed"] * z["tyres"]["period"]) < 1e-6
      and abs(z["tyres"]["spawnM"] + z["tyres"]["speed"] * z["tyres"]["firstSpawn"] - z["tyres"]["startM"][-1] - z["tyres"]["spacing"]) < 0.01, True)
bend = list(zip(z["bends"]["m"], z["bends"]["value"])); run = bend[1][0] - c["from"] + sum(math.dist(p0, p1) for p0, p1 in zip(bend[1:], bend[2:]))
check("zone9 metres to run in the chase", round(run), 168)
s = blocks["crown"]["steps"]; check("crown steps end with it, behind 18 m of floor", s["m"] == 18 and s["m"] + s["depth"] * s["count"] == blocks["crown"]["length"], True)
for name, data in blocks.items():
    f = friendly(data, name); bad += len(f); print("JsonUtility", name, f or "readable")
# every JSON name must be a field of the wire classes in the C# block, with a matching kind of value
code = re.sub(r"//[^\n]*", "", (GAME / "Scripts" / "Contracts" / "Contracts.cs").read_text(encoding="utf-8")); types = {}
for found in re.finditer(r"\bclass (\w+)\s*\{", code):
    name, depth, end = found.group(1), 1, found.end()
    while depth: depth += {"{": 1, "}": -1}.get(code[end], 0); end += 1
    body = code[found.end():end - 1]; fields = {}
    for kind, names in re.findall(r"public ([\w\[\]]+) ([^;{(]+);", body):
        for one in names.split(","): fields[one.split("=")[0].strip()] = kind
    types[name] = fields
def fits(value, kind, path):
    if kind.endswith("[]"): return [q for i, v in enumerate(value) for q in fits(v, kind[:-2], f"{path}[{i}]")] if isinstance(value, list) else [path + " not a list"]
    if kind == "string": return [] if isinstance(value, str) else [path + " not text"]
    if kind == "bool": return [] if isinstance(value, bool) else [path + " not true/false"]
    if kind == "int": return [] if isinstance(value, int) and not isinstance(value, bool) else [path + " not whole"]
    if kind == "float": return [] if isinstance(value, (int, float)) and not isinstance(value, bool) else [path + " not a number"]
    if not isinstance(value, dict): return [path + " not an object"]
    return [q for k, v in value.items() for q in (fits(v, types[kind][k], path + "." + k) if k in types[kind] else [f"{path}.{k} is no field of {kind}"])]
for name, data in blocks.items():
    f = fits(data, "AreaData", name); bad += len(f); print("AreaData", name, f or "fits")
# the wire classes were really found: a parser that finds nothing would let every wrong name pass or fail
check("fields of AreaData", len(types.get("AreaData", {})), 53); check("fields of KeyData", len(types.get("KeyData", {})), 15)
def keys_file(name, data, whole):
    """whole: a real file with all its keys; else the short example of formats.md."""
    global bad
    f = fits(data, "KeyData", name) + [f"{name}.{k} is missing" for k in types["KeyData"] if k not in data]
    f += [f"{name}.{k} has {len(v)} entries, count is {data.get('count')}" for k, v in data.items() if isinstance(v, list) and len(v) != data.get("count")]
    f += friendly(data, name)
    if data.get("schema") != "speedrunner.keys/1": f.append(name + " wrong schema")
    if whole and data.get("count") != COUNTS.get(data.get("area")): f.append(f"{name} has {data.get('count')} keys, the plan says {COUNTS.get(data.get('area'))}")
    bad += len(f); print("KeyData", name, f or "fits")
formats = HERE / "formats.md"
if formats.exists():
    shown = [json.loads(raw) for raw in re.findall(r"```json\n(.*?)```", formats.read_text(encoding="utf-8"), re.S)]
    examples = [one for one in shown if one.get("schema") == "speedrunner.keys/1"]; check("key example in formats.md", len(examples), 1)
    for one in shown: print("example", one.get("schema"), "parses")
    for one in examples: keys_file("example", one, False)
for path in sorted((GAME / "Data" / "Keys").glob("keys-*.json")): keys_file(path.stem, json.loads(path.read_text(encoding="utf-8")), True)
print("problems", bad); sys.exit(bad > 0)
