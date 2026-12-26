"""Shared helpers of the Speed Runner art scripts, and script 0 of UNITY_PLAN.md section 7: the palette file.

    python3 -I -B sr_common.py --out <staging folder> [--install]        writes sr-palette.json

This module needs no Blender and no numpy, so scripts 0, 2, 3 and the checks run under any Python 3.10 or newer.
What needs Blender (meshes, FBX files) lives in sr_mesh.py.

Every script writes to a staging folder first, checks its result there, and copies it into the project only with --install.
The design files are read-only. Tables that already exist there are read out of the source text (see design_constants), never typed twice
without a comparison.
"""
import ast
import hashlib
import json
import math
import shutil
import struct
import sys
import zlib
from pathlib import Path

sys.dont_write_bytecode = True                                  # the design folder and the repository stay free of __pycache__
HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent.parent
NAME = "projects/SpeedRunner3D"                                 # what the Factory and the manifest call it
REPO = PROJECT.parent.parent / "AI-Game-Factory"                # the game lies next to the Factory
DESIGN = REPO / "docs" / "designs" / "speed-runner"
DESIGN_BLENDER = DESIGN / "source" / "blender"
GAME = PROJECT / "Assets" / "Game"
AREAS = GAME / "Data" / "Areas"
DATA_KEYS = GAME / "Data" / "Keys"
DATA_ART = GAME / "Data" / "Art"
ART = GAME / "Art"
MANIFEST = PROJECT / "ArtSource" / "art-manifest.json"
PREVIEWS = PROJECT / "ArtSource" / "previews"


# ---------------------------------------------------------------- command line, staging, installing

def options(argv=None):
    """(staging folder, install?, remaining words). Works under Python and behind "--" of Blender."""
    argv = list(sys.argv[1:] if argv is None else argv)
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    if "--out" not in argv:
        sys.exit("give a staging folder: --out <folder outside Assets>")
    i = argv.index("--out")
    out = Path(argv[i + 1]).resolve()
    del argv[i:i + 2]
    if GAME in out.parents or out == GAME:
        sys.exit("the staging folder must lie outside Assets")
    install = "--install" in argv
    if install:
        argv.remove("--install")
    out.mkdir(parents=True, exist_ok=True)
    return out, install, argv


def install(staged, target):
    """Copy a checked file into the project; leaves the target alone when nothing changed, so Unity imports nothing twice."""
    target = Path(target)
    data = Path(staged).read_bytes()
    if target.exists() and target.read_bytes() == data:
        return False
    target.parent.mkdir(parents=True, exist_ok=True)
    part = target.with_name("." + target.name + ".part")        # a reader never sees half a file; Unity ignores names that start with a dot
    part.write_bytes(data)
    part.replace(target)
    return True


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


# ---------------------------------------------------------------- JSON for JsonUtility

def _number(v):
    if isinstance(v, bool):
        return "true" if v else "false"
    if isinstance(v, int):
        return str(v)
    if not math.isfinite(v):
        raise ValueError("not a finite number")
    s = f"{v:.4f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def _write(value, depth, width=200):
    pad = " " * (2 * depth)
    if isinstance(value, dict):
        if not value:
            raise ValueError("empty object")
        body = ", ".join(f"{json.dumps(k)}: {_write(v, depth + 1)}" for k, v in value.items())
        if len(body) < width and "\n" not in body:
            return "{ " + body + " }"
        return "{\n" + ",\n".join(f"{pad}  {json.dumps(k)}: {_write(v, depth + 1)}" for k, v in value.items()) + "\n" + pad + "}"
    if isinstance(value, (list, tuple)):
        if any(isinstance(v, (list, tuple)) for v in value):
            raise ValueError("an array inside an array: JsonUtility cannot read that")
        if any(isinstance(v, dict) for v in value):
            if len({tuple(v) for v in value}) != 1:
                raise ValueError("the objects of a list must all have the same names in the same order")
            return "[\n" + ",\n".join(f"{pad}  {_write(v, depth + 1)}" for v in value) + "\n" + pad + "]"
        return "[" + ", ".join(_write(v, depth) for v in value) + "]"
    if value is None:
        raise ValueError("null: JsonUtility reads it as nothing")
    if isinstance(value, str):
        return json.dumps(value, ensure_ascii=False)
    return _number(value)


def write_json(path, data):
    """UTF-8, at most four decimals, one line per small object, no null and no nested arrays (formats.md section 1)."""
    text = _write(data, 0) + "\n"
    json.loads(text)
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_text(text, encoding="utf-8")
    return path


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


# ---------------------------------------------------------------- PNG

def write_png(path, width, height, channels, rows):
    """Write 8-bit pixels. rows: bytes, first line at the top. channels: 1 grey, 3 RGB, 4 RGBA. No time stamp, so the same bytes every time."""
    kind = {1: 0, 3: 2, 4: 6}[channels]
    stride = width * channels
    if len(rows) != stride * height:
        raise ValueError("wrong number of pixels")
    raw = b"".join(b"\0" + rows[y * stride:(y + 1) * stride] for y in range(height))

    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body))
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, kind, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_bytes(data)
    return path


def read_png(path):
    """(width, height, channels, bytes) of a PNG written by write_png (no filters, one IDAT)."""
    data = Path(path).read_bytes()
    pos, idat, head = 8, b"", None
    while pos < len(data):
        size, tag = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + size]
        if tag == b"IHDR":
            head = struct.unpack(">IIBBBBB", body)
        elif tag == b"IDAT":
            idat += body
        pos += size + 12
    w, h, _, kind = head[:4]
    n = {0: 1, 2: 3, 6: 4}[kind]
    raw, stride = zlib.decompress(idat), w * n
    if any(raw[y * (stride + 1)] for y in range(h)):
        raise ValueError("filtered PNG: not one of ours")
    return w, h, n, b"".join(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)] for y in range(h))


# ---------------------------------------------------------------- design tables, read from the source text

def design_constants(module, *names):
    """Literal values of module-level names of a design script, without running it (world.py and kit.py need Blender to be imported)."""
    tree = ast.parse((DESIGN_BLENDER / f"{module}.py").read_text(encoding="utf-8"))
    found = {}
    for node in tree.body:
        if isinstance(node, ast.Assign):
            targets, value = node.targets[0], node.value
            pairs = zip(targets.elts, value.elts) if isinstance(targets, ast.Tuple) and isinstance(value, ast.Tuple) else [(targets, value)]
            for t, v in pairs:
                if isinstance(t, ast.Name) and t.id in names:
                    if isinstance(v, ast.Call) and isinstance(v.func, ast.Name) and v.func.id == "frozenset":   # frozenset("""...""".split())
                        text = v.args[0].func.value if isinstance(v.args[0], ast.Call) else None
                        found[t.id] = tuple(ast.literal_eval(text).split()) if text is not None else None
                    elif isinstance(v, ast.Tuple) and any(isinstance(e, ast.Name) for e in v.elts):
                        found[t.id] = tuple(found[e.id] if isinstance(e, ast.Name) and e.id in found else ast.literal_eval(e) for e in v.elts)
                    else:
                        found[t.id] = ast.literal_eval(v)
    missing = [n for n in names if found.get(n) is None]
    if missing:
        raise KeyError(f"{module}.py no longer defines {missing}")
    return [found[n] for n in names]


# ---------------------------------------------------------------- colours

def rgb(hexa):
    h = hexa.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def hexed(c):
    """Three floats in code values as a hex colour."""
    return "#" + "".join("%02X" % round(255 * min(max(v, 0), 1)) for v in c)


def mix(a, b, t):
    """Mix two hex colours in code values, as world.mix_hex does."""
    return "#" + "".join("%02X" % round((1 - t) * x + t * y) for x, y in zip(rgb(a), rgb(b)))


def linear(hexa):
    """sRGB hex to linear floats."""
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in (v / 255 for v in rgb(hexa)))


GROUPS = ("hall", "zone1", "zone2", "zone3")
ZONE_OF = {"hall": "hall", "zone1": "way", "zone2": "yard", "zone3": "hill"}        # our name: the name in world.py
OWNER_TOPS = {"hall": "#5B62B8", "zone1": "#1A78C4", "zone2": "#14876B", "zone3": "#9A4FCB"}

# Fixed names of formats.md section 5. "amber" is the lit key, not the "amber" of kit.py.
COLOURS = {
    "skirt": "#372B8C", "cream": "#FFF4DE", "snow": "#F3F7FF", "snowShade": "#C9CDF5", "snowSoft": "#D9E2F2", "track": "#9591C6",
    "aqua": "#1FC8E3", "amber": "#FFA412", "letterLit": "#FFE066", "coral": "#FF4F4A", "ink": "#221A55", "white": "#FFFFFF",
    "crater": "#6A64B1", "farHaze": "#E4EAFB",
}
# Further colours: kit.PAL, cast.CREW and the bodies of props. Each comes from the design file named beside it. The red of kit.PAL ("danger",
# #F0303F) stays out: every danger of the game has one colour, "coral" (SURFACE_AND_CREW.md 5.3), on threatened keys as on marks.
KIT_COLOURS = {"indigo": "indigo", "violet": "violet", "lilac": "lilac", "sea": "sea", "ice": "ice", "mint": "mint", "jacket": "amber", "pink": "pink",
               "sun": "sun", "orange": "orange", "rose": "rose", "skin": "skin", "skin2": "skin2", "steel": "steel", "dark": "dark",
               "gold": "gold", "brown": "brown", "grass": "grass", "sky": "sky"}      # our id: name in kit.PAL
CREW_ORDER = ("bax", "tabbo", "enta", "tilda", "uppa", "altie", "eski", "asti")      # CrewView.Id 0 to 7, atlas cells 39 to 46

LIGHTS = [  # formats.md section 5, start values
    ("hall", "#FFE7C2", 0.718, "#B3C5DA", "#A2B3C6", "#8290A0", "#D3EAFF", "#D3E8FF", 46, 200),
    ("zone1", "#FFE7C2", 0.959, "#B3C5DA", "#A2B3C6", "#8290A0", "#D9F1FF", "#D3E8FF", 42, 170),
    ("zone2", "#FFEFD0", 0.607, "#B3C0D3", "#A2ADBF", "#828C9B", "#C6E9FF", "#CFE6FF", 44, 175),
    ("zone3", "#FFDCAE", 1.1, "#B3CCE3", "#C6B6D2", "#A690B2", "#FFD2C6", "#FFD8C8", 50, 190),
]


def palette():
    """The content of sr-palette.json."""
    tops, tints, snow = design_constants("world", "KEYTOP_B", "KEYCOL", "SNOWTINT")
    pal, = design_constants("kit", "PAL")
    crew, = design_constants("cast", "CREW")
    groups = []
    for g in GROUPS:
        z = ZONE_OF[g]
        if tops[z] != OWNER_TOPS[g]:
            sys.exit(f"{g}: the design's top {tops[z]} is not the owner's {OWNER_TOPS[g]}")
        shoulder = mix(tints[z], "#FFFFFF", 0.32)
        groups.append({"id": g, "top": tops[z], "dish": mix(tops[z], "#FFFFFF", 0.10), "shoulder": shoulder, "farStrip": mix(tops[z], shoulder, 0.29), "snowShade": snow[z]})
    for ours, theirs in (("skirt", "indigo"), ("cream", "cream"), ("snow", "snow"), ("snowShade", "snow_shade"), ("track", "track"), ("aqua", "aqua"), ("coral", "coral"), ("ink", "ink")):
        if COLOURS[ours] != pal[theirs]:
            sys.exit(f"colour {ours} differs from kit.PAL[{theirs}]")
    colours = [{"id": k, "hex": v} for k, v in COLOURS.items()]
    colours += [{"id": k, "hex": pal[v]} for k, v in KIT_COLOURS.items()]
    colours += [{"id": "crew-" + n, "hex": crew[n]["jacket"]} for n in CREW_ORDER]
    lights = [dict(zip(("id", "sun", "sunStrength", "ambientUp", "ambientSide", "ambientDown", "horizon", "fog", "fogFrom", "fogTo"), row)) for row in LIGHTS]
    return {"schema": "speedrunner.palette/1", "groups": groups, "colours": colours, "lights": lights}


def colour_table():
    """Every named colour, the key groups included as "hall.top" and so on."""
    p = palette()
    out = {c["id"]: c["hex"] for c in p["colours"]}
    for g in p["groups"]:
        out.update({f'{g["id"]}.{k}': v for k, v in g.items() if k != "id"})
    return out


EXPECTED_GROUPS = {  # the table of formats.md section 5, compared with what palette() computes
    "hall": ("#5B62B8", "#6B72BF", "#C0B6FC", "#787ACC", "#C3C4F6"), "zone1": ("#1A78C4", "#3186CA", "#7ACFEB", "#3691CF", "#B4CAF2"),
    "zone2": ("#14876B", "#2C937A", "#7CD8BA", "#329E82", "#B4CCE7"), "zone3": ("#9A4FCB", "#A461D0", "#D1C1F9", "#AA70D8", "#C7C7F5"),
}


def check_palette(p):
    """Faults of a palette: colours that differ from formats.md, and light that would tint a key top (V17)."""
    bad = []
    for g in p["groups"]:
        for got, want in zip([g[k] for k in ("top", "dish", "shoulder", "farStrip", "snowShade")], EXPECTED_GROUPS[g["id"]]):
            if max(abs(a - b) for a, b in zip(rgb(got), rgb(want))) > 0:
                bad.append(f'{g["id"]}: {got} instead of {want}')
    if len({c["id"] for c in p["colours"]}) != len(p["colours"]):
        bad.append("a colour name occurs twice")
    for light in p["lights"]:
        height = read_json(AREAS / f'{light["id"]}.json')["light"]["height"]
        k = light["sunStrength"] * math.sin(math.radians(height))
        total = [k * s + a for s, a in zip(linear(light["sun"]), linear(light["ambientUp"]))]
        if max(abs(t - 1) for t in total) > 0.05:
            bad.append(f'{light["id"]}: light on a flat top is {[round(t, 3) for t in total]}, wanted 1 +- 0.05')
    return bad


# ---------------------------------------------------------------- manifest

def is_ours(path):
    """Does a file lie in the game or in the Factory?"""
    parents = Path(path).resolve().parents
    return PROJECT in parents or REPO in parents


def name_of(path):
    """The name of a file of ours in the manifest: from the top of the Factory, and projects/SpeedRunner3D/... for the game."""
    path = Path(path).resolve()
    return f"{NAME}/{path.relative_to(PROJECT)}" if PROJECT in path.parents else str(path.relative_to(REPO))


def file_of(name):
    """The file behind a name of the manifest."""
    return PROJECT / name[len(NAME) + 1:] if name.startswith(NAME + "/") else REPO / name


def modules_of(script):
    """The files of ours that a running script has imported (sr_mesh.py, sr_letters.py, kit.py of the design, ...), without the script itself."""
    out = set()
    for module in list(sys.modules.values()):
        file = getattr(module, "__file__", None)
        if file and Path(file).is_file() and is_ours(file) and Path(file).resolve() != Path(script).resolve():
            out.add(Path(file).resolve())
    return out | ({Path(__file__).resolve()} - {Path(script).resolve()})


def record(asset, target, script, sources, kind, triangles=0, blender="", note=""):
    """Write or refresh the record of one output in art-manifest.json. sources: design files and data files that went in; the modules of ours that the
    script has imported are added to them.

    state stays "approved" only while the output keeps the bytes that a person approved; any change makes it a candidate again.
    """
    book = read_json(MANIFEST) if MANIFEST.exists() else {"schema": "speedrunner.art-manifest/1", "records": []}
    old = next((r for r in book["records"] if r["id"] == asset), None)
    target, script = Path(target), Path(script)
    new = {
        "id": asset, "file": str(target.relative_to(PROJECT)), "kind": kind, "sha256": sha256(target), "bytes": target.stat().st_size, "triangles": triangles,
        "script": str(script.relative_to(PROJECT)), "scriptSha256": sha256(script),
        "sources": [{"file": name_of(s), "sha256": sha256(s)} for s in sorted({Path(s).resolve() for s in sources} | modules_of(script))],
        "blender": blender, "origin": "made in this project from our own scripts, no outside input", "note": note, "state": "candidate",
    }
    if old and old["state"] == "approved" and old["sha256"] == new["sha256"]:
        new["state"] = "approved"
    book["records"] = sorted([r for r in book["records"] if r["id"] != asset] + [new], key=lambda r: r["id"])
    MANIFEST.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST.write_text(json.dumps(book, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    return new


def finish(problems, name):
    """Print the result line of a script and leave with an error when a check failed."""
    for p in problems[:20]:
        print("FAIL", p)
    if len(problems) > 20:
        print(f"... and {len(problems) - 20} more")
    print(f"[SpeedRunner art] {name}: problems {len(problems)}")
    if problems:
        sys.exit(1)


def main():
    out, put, _ = options()
    data = palette()
    path = write_json(out / "sr-palette.json", data)
    bad = check_palette(read_json(path))
    first = Path(path).read_bytes()
    write_json(path, palette())
    if Path(path).read_bytes() != first:
        bad.append("a second run gives other bytes")
    if not bad and put:
        target = DATA_ART / "sr-palette.json"
        install(path, target)
        record("data-palette", target, __file__, [DESIGN_BLENDER / "world.py", DESIGN_BLENDER / "kit.py", DESIGN_BLENDER / "cast.py"], "data")
    print(f"groups {len(data['groups'])}, colours {len(data['colours'])}, lights {len(data['lights'])}")
    finish(bad, "sr_common palette")


if __name__ == "__main__":
    main()
