"""First part of script 11 of UNITY_PLAN.md section 7: snow-tiers.json, the numbers of the snow under the feet.

    python3 -I -B sr_snow_tiers.py --out <staging folder> [--install]

The tables are those of formats.md section 6, which come from UNITY_PLAN.md 4.5 and SURFACE_AND_CREW.md 4.2 to 4.6. "default" is the snow that
the game shows. What differs from the design's table (the owner decides at Gate A): eight pops instead of four, streaks behind a fast heel, puffs
and clods that start larger and rise higher with speed ("grow", "rise"), and a wall of snow around the pressed key ("wall"), because the first
captures looked poorer than concepts 21 and 22. "soft" is the earlier set, kept for a comparison at Gate A and as the fallback on a phone.
The picture of a puff and the shape of a clod come from sr_vfx_atlas.py.
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

LOW, HIGH = 6.0, 24.0
LIFE_MOST, LIFE_SHARE = 0.7, 0.8
POOL = 128                                                      # pieces at once; check() works out how many a full field of runners needs
STEPS_A_SECOND = 3
CAMERA = {6: 6.5, 12: 6.5 + 2.0 / 3, 24: 8.5}                   # distance of the camera at a speed, GDD.md section 3

TRIGGER = ("id", "pops", "puffsLow", "puffsHigh", "clodsLow", "clodsHigh", "streaksLow", "streaksHigh", "puff", "clod", "within", "every", "spread", "radius", "outward")
TRIGGERS = [
    ("step-tavi", 8, 3, 8, 5, 11, 0, 5, "puff-tavi", "clod-tavi", 0, 0, 0, 0, 0),
    ("step-near", 0, 2, 2, 3, 3, 0, 1, "puff-near", "clod-near", 12, 0, 0, 0, 0),
    ("step-far", 0, 1, 1, 1, 1, 0, 0, "puff-far", "clod-far", 30, 0, 0, 0, 0),
    ("take-off", 0, 6, 6, 0, 0, 0, 0, "puff-takeoff", "", 0, 0, 0, 0.7, 1.4),
    ("land", 0, 12, 12, 6, 6, 0, 0, "puff-land", "clod-burst", 0, 0, 0, 0.7, 1.4),
    ("land-short", 0, 8, 8, 3, 3, 0, 0, "puff-land", "clod-burst", 0, 0, 0, 0.7, 1.4),
    ("poof", 0, 16, 16, 8, 8, 0, 0, "puff-deep", "clod-burst", 0, 0, 0, 1.1, 1.4),
    ("poof-out", 0, 8, 8, 0, 0, 0, 0, "puff-land", "", 0, 0, 0, 0.7, 1.4),
    ("tumble", 0, 8, 8, 0, 0, 0, 0, "puff-land", "", 0, 0, 0, 0.7, 1.4),
    ("arrival-drop", 0, 8, 8, 0, 0, 0, 0, "puff-land", "", 0, 0, 0, 0.9, 1.4),
    ("arrival-hop", 0, 8, 8, 4, 4, 0, 0, "puff-land", "clod-burst", 0, 0, 0, 0.8, 1.4),
    ("stomp-ring", 0, 24, 24, 0, 0, 0, 0, "puff-deep", "", 0, 0, 0, 3.0, 2.6),
    ("stomp-cloud", 0, 12, 12, 0, 0, 0, 0, "puff-cloud", "", 0, 0, 1.8, 2.2, 0.15),
    ("bank", 0, 12, 12, 0, 0, 0, 0, "puff-land", "", 0, 0, 0, 2.2, 1.4),
    ("spin-ring", 0, 1, 1, 0, 0, 0, 0, "puff-land", "", 0, 0.25, 0, 0.5, 0),
    ("tyre", 0, 1, 1, 0, 0, 0, 0, "puff-land", "", 30, 0.1, 0, 0.5, 0),
    ("ball-tail", 0, 1, 1, 0, 0, 0, 0, "puff-tail", "", 60, 0.03, 0, 0.3, 0),   # a snowball of Klonk in the air, and where it lands (picture 34)
    ("ball-burst", 0, 18, 18, 12, 12, 0, 0, "puff-ball", "clod-ball", 60, 0, 0, 0.7, 3.6),
]
PIECE = ("id", "startMin", "startMax", "endLow", "endHigh", "life", "upMin", "upMax", "side", "carryMin", "carryMax", "gravity", "opacity", "grow", "rise")
PIECES = [
    ("pop", 0.24, 0.38, 0.46, 0.92, 0.42, 0.9, 2, 0.25, 0.05, 0.12, 0, 1, 1.5, 1.4),
    ("puff-tavi", 0.3, 0.36, 0.62, 1.35, 0.5, 1.3, 2.3, 0.8, 0.55, 0.75, 0, 1, 1.7, 1.55),
    ("clod-tavi", 0.12, 0.24, 0, 0, 0.7, 3, 4.8, 1.6, 0.35, 0.75, 9.8, 1, 1.15, 1.35),
    ("streak", 1.1, 1.5, 2.2, 4.6, 0.6, 0.3, 0.8, 0.5, 0.55, 0.75, 0, 0.9, 1.7, 1.2),
    ("puff-near", 0.30, 0.30, 0.72, 0.72, 0.42, 1.5, 2.7, 0.7, 0.55, 0.55, 0, 1, 1, 1),
    ("clod-near", 0.14, 0.22, 0, 0, 0.65, 3.2, 4.8, 1.5, 0.3, 0.7, 9.8, 1, 1, 1),
    ("puff-far", 0.30, 0.30, 0.64, 0.64, 0.40, 1.5, 2.7, 0, 0.55, 0.55, 0, 1, 1, 1),
    ("clod-far", 0.16, 0.16, 0, 0, 0.60, 3.0, 4.0, 1.2, 0.45, 0.45, 9.8, 1, 1, 1),
    ("puff-takeoff", 0.28, 0.28, 0.60, 0.60, 0.35, 1.6, 1.6, 0, 0, 0, 0, 0.9, 1, 1),
    ("puff-land", 0.28, 0.28, 0.60, 0.60, 0.40, 1.6, 1.6, 0, 0, 0, 0, 0.9, 1, 1),
    ("puff-deep", 0.28, 0.28, 0.60, 0.60, 0.50, 1.6, 1.6, 0, 0, 0, 0, 0.9, 1, 1),
    ("puff-cloud", 0.28, 0.28, 0.60, 0.60, 0.50, 1.6, 1.6, 0, 0, 0, 0, 0.4, 1, 1),
    ("clod-burst", 0.10, 0.16, 0, 0, 0.60, 2.5, 3.5, 2.0, 0, 0, 9.8, 1, 1, 1),
    ("puff-tail", 0.55, 0.75, 1.0, 1.0, 0.45, -0.2, 0.3, 0.3, 0.05, 0.15, 0, 0.8, 1, 1),
    ("puff-ball", 0.5, 0.7, 1.5, 1.5, 0.6, 1.2, 3.4, 0.6, 0, 0, 0, 1, 1, 1),
    ("clod-ball", 0.16, 0.34, 0, 0, 0.7, 3.4, 5.6, 2.4, 0, 0, 9.8, 1, 1, 1),
    ("flake", 0.07, 0.07, 0.07, 0.07, 4.0, -0.8, -0.8, 0, 0, 0, 0, 0.7, 1, 1),
]
# What the softer set changes; everything else is the same in both.
SOFT_TRIGGERS = {"step-tavi": {"pops": 4, "streaksHigh": 0, "puffsLow": 3, "puffsHigh": 6, "clodsLow": 3, "clodsHigh": 4}, "step-near": {"streaksHigh": 0, "clodsLow": 1, "clodsHigh": 1},
                 "step-far": {"clodsLow": 0, "clodsHigh": 0, "clod": ""}}
_PUFF = {"startMin": 0.25, "startMax": 0.25, "endLow": 0.55, "endHigh": 0.70, "life": 0.35, "upMin": 1.6, "upMax": 1.6, "carryMin": 0.1, "carryMax": 0.1, "grow": 1, "rise": 1}
_CLOD = {"startMin": 0.10, "startMax": 0.16, "life": 0.60, "upMin": 2.5, "upMax": 3.5, "carryMin": 0.1, "carryMax": 0.1, "grow": 1, "rise": 1}
WALL = {"default": 1, "soft": 0.55}                             # height of the wall of snow around a pressed key
SOFT_PIECES = {"pop": {"startMin": 0.18, "startMax": 0.18, "endLow": 0.30, "endHigh": 0.30, "life": 0.30, "upMin": 1.2, "upMax": 1.2, "side": 0, "carryMin": 0.1, "carryMax": 0.1, "opacity": 0.9, "grow": 1, "rise": 1},
               "puff-tavi": _PUFF, "puff-near": _PUFF, "puff-far": _PUFF, "clod-tavi": _CLOD, "clod-near": _CLOD}


def build():
    rows = [dict(zip(TRIGGER, r)) for r in TRIGGERS]
    parts = [dict(zip(PIECE, r)) for r in PIECES]
    soft = {"id": "soft", "wall": WALL["soft"], "triggers": [{**r, **SOFT_TRIGGERS.get(r["id"], {})} for r in rows], "pieces": [{**p, **SOFT_PIECES.get(p["id"], {})} for p in parts]}
    return {"schema": "speedrunner.snow/1", "pool": POOL, "flakes": 24, "speedLow": LOW, "speedHigh": HIGH, "lifeMost": LIFE_MOST, "lifeShare": LIFE_SHARE,
            "sets": [{"id": "default", "wall": WALL["default"], "triggers": rows, "pieces": parts}, soft]}


def half_up(x):
    return math.floor(x + 0.5)


def step(data, which, trigger, speed):
    """(pops, puffs, clods, end size of a puff) of one step at a speed, as SnowKick works them out."""
    s = next(q for q in data["sets"] if q["id"] == which)
    t = next(q for q in s["triggers"] if q["id"] == trigger)
    f = min(max((speed - data["speedLow"]) / (data["speedHigh"] - data["speedLow"]), 0), 1)
    puff = next(q for q in s["pieces"] if q["id"] == t["puff"])
    return (t["pops"], half_up(t["puffsLow"] + f * (t["puffsHigh"] - t["puffsLow"])), half_up(t["clodsLow"] + f * (t["clodsHigh"] - t["clodsLow"])),
            puff["endLow"] + f * (puff["endHigh"] - puff["endLow"]))


def life(data, piece, speed, carry):
    """Seconds that a piece lives at a step of Tavi, as SnowSource.LifeOf works it out: it may not reach the camera, which follows at the same speed."""
    left = speed * (1 - carry)
    return min(piece["life"], data["lifeMost"], data["lifeShare"] * CAMERA[speed] / left if left > 0.5 else 9)


def demand(data, which, speed, near=3, far=5):
    """Most pieces in the air when Tavi, three near and five far co-players run at a speed and all step at the same moment, three steps a second each."""
    s = next(q for q in data["sets"] if q["id"] == which)
    parts = {p["id"]: p for p in s["pieces"]}
    f = (speed - data["speedLow"]) / (data["speedHigh"] - data["speedLow"])
    total = 0
    for trigger, runners in (("step-tavi", 1), ("step-near", near), ("step-far", far)):
        t = next(q for q in s["triggers"] if q["id"] == trigger)
        counts = [("pop", t["pops"])] + [(piece, half_up(t[k + "Low"] + f * (t[k + "High"] - t[k + "Low"]))) for piece, k in ((t["puff"], "puffs"), (t["clod"], "clods"), ("streak", "streaks"))]
        for piece, count in counts:
            if count:
                total += runners * count * math.ceil(life(data, parts[piece], speed, parts[piece]["carryMax"]) * STEPS_A_SECOND)
    return total


def check(data):
    """Test B5 of the plan, on the finished file."""
    bad = []
    for s in data["sets"]:
        ids = {p["id"] for p in s["pieces"]}
        if [tuple(t) for t in s["triggers"]] != [TRIGGER] * 18 or [tuple(p) for p in s["pieces"]] != [PIECE] * 17:
            bad.append(f"{s['id']}: a name or a row is missing")
        for t in s["triggers"]:
            for kind, low in (("puff", "puffsHigh"), ("clod", "clodsHigh")):
                if (t[kind] not in ids) if t[low] else (t[kind] != ""):
                    bad.append(f"{s['id']} {t['id']}: {kind} '{t[kind]}'")
        bad += [f"{s['id']} {p['id']}: lives longer than {LIFE_MOST} s" for p in s["pieces"] if p["id"] != "flake" and p["life"] > LIFE_MOST]
    got = {v: step(data, "default", "step-tavi", v) for v in (6, 12, 24)}
    if [(g[0], g[1], g[2]) for g in got.values()] != [(8, 3, 5), (8, 5, 7), (8, 8, 11)]:
        bad.append(f"pieces of a step: {got}")
    grow = got[24][1] * got[24][3] ** 2 / (got[6][1] * got[6][3] ** 2)
    if grow < 2.7:
        bad.append(f"the puffs of a step grow {grow:.2f} times, wanted 2.7")
    parts = {p["id"]: p for p in data["sets"][0]["pieces"]}
    for v, g in got.items():
        lives = [life(data, parts[p], v, parts[p]["carryMin"]) for p in ("pop", "puff-tavi", "clod-tavi")]
        most = demand(data, "default", v)
        print(f"{v:2} m/s: {g[0]} pops, {g[1]} puffs to {g[3]:.2f} m, {g[2]} clods = {sum(g[:3])}; life of pops, puffs, clods {', '.join('%.2f' % q for q in lives)} s; "
              f"{most} pieces when Tavi, 3 near and 5 far co-players step together")
        if most > data["pool"]:
            bad.append(f"{v} m/s: {most} pieces wanted, the pool holds {data['pool']}")
    return bad


def main():
    out, put, _ = C.options()
    path = C.write_json(out / "snow-tiers.json", build())
    first = path.read_bytes()
    C.write_json(path, build())
    bad = check(C.read_json(path))
    if path.read_bytes() != first:
        bad.append("a second run gives other bytes")
    if not bad and put:
        target = C.DATA_ART / "snow-tiers.json"
        C.install(path, target)
        C.record("data-snow-tiers", target, __file__, [C.DESIGN / "SURFACE_AND_CREW.md", C.DESIGN / "UNITY_PLAN.md"], "data", note="default set active; soft set for the comparison at Gate A")
    C.finish(bad, "sr_snow_tiers")


if __name__ == "__main__":
    main()
