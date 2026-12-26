"""Checks Assets/Game/Data/Areas/*.json: recounts the keys from the rules of UNITY_PLAN.md section 6, checks that every return key,
keeper spot and fence lies where a key is, that JsonUtility can read the files, and that every name is a field of the wire classes in
Contracts.cs. Checks every Data/Keys/keys-*.json that exists the same way, and the example in formats.md.

Usage: python3 -I -B DevTools/check_layout.py      Exit code 0 only when it reports "problems 0". Starts no Unity.
"""
import json, re, sys, math
from pathlib import Path
HERE = Path(__file__).resolve().parent
GAME = HERE.parent / "Assets" / "Game"
AREAS = ("hall", "zone1", "plaza", "zone2", "zone3")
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
p = blocks["plaza"]; check("plaza places", sum(row(16, q) for q in p["rows"]), 90); check("plaza step keys", 90 - p["leaveOut"]["bank"] - p["leaveOut"]["goBar"], 76); check("first shut Go gate", p["go"]["shutFrom"], 2)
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
check("fields of AreaData", len(types.get("AreaData", {})), 41); check("fields of KeyData", len(types.get("KeyData", {})), 15)
COUNTS = {"hall": 364, "zone1": 296, "plaza": 78, "zone2": 675, "zone3": 791}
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
