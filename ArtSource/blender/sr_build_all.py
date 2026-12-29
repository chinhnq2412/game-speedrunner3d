"""Script 12: runs every art script in order, then checks the project's files against the manifest.

    python3 -B sr_build_all.py --out <staging folder> [--install] [--previews]

One Blender at a time: it stops when another one runs. --previews also renders the 12 sheets of the plan into ArtSource/previews.
"""
import hashlib
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent.parent
NUMPY = "/Applications/Blender.app/Contents/Resources/5.3/python/bin/python3.13"
THREADS = "5"
STEPS = [("sr_common", "plain"), ("sr_legend_atlas", "numpy"), ("sr_keycaps", "plain"), ("sr_snow_tiers", "plain"), ("sr_key_layout", "plain"),
         ("sr_snow", "blender"), ("sr_vfx_atlas", "blender"), ("sr_runner_body", "blender"), ("sr_runner_clips", "blender"),
         ("sr_hall_props", "blender"), ("sr_course_props", "blender"), ("sr_hill_props", "blender"), ("sr_alley_props", "blender"), ("sr_press_props", "blender"),
         ("sr_belt_props", "blender"), ("sr_swing_props", "blender"), ("sr_grand_props", "blender"),
         ("sr_backdrop", "blender"), ("sr_backdrop_layout", "plain"), ("sr_klonk", "blender"),
         ("sr_ui_pictures", "plain"), ("sr_sounds", "numpy")]
CREW = "bax tabbo enta tilda uppa altie eski asti"
SHEETS = [("preview-scene", "sr_preview_scene", ""), *((f"preview-floor-{a}", "sr_preview_floor", a) for a in ("hall", "zone1", "zone2", "zone3")),
          ("cast-front", "sr_preview_runner", f"cast-front 20 tavi {CREW}"), ("cast-back", "sr_preview_runner", f"cast-back 200 tavi {CREW}"),
          ("clips-side", "sr_preview_clips", "clips-side 90 tavi:run:0,2,5,8,10,13,16 tavi:bound:0,3,6,9,10,13,16 tavi:jump-start:0,2,4,5 tavi:jump-rise:3,7,12 tavi:jump-fall:6,12 tavi:land:0,2,4,6 tavi:idle:0"),
          ("clips-front", "sr_preview_clips", "clips-front 25 tavi:knock-out:0,3,6,9,13,16,18 tavi:cheer:0,8,15,26 enta:crew-wave:6,11 uppa:sit-snow:0 tabbo:crew-tumble:0,4,7,9,12,14,18 tavi:overdrive-charge:0,7,13,18,24 tavi:lean-left:10 tavi:lean-right:10")]


def blender(script, words):
    if subprocess.run(["pgrep", "-f", "Blender"], capture_output=True).returncode == 0:
        raise SystemExit("another Blender runs: wait for it")
    return ["blender", "-b", "--factory-startup", "-t", THREADS, "--python", str(HERE / f"{script}.py"), "--", *words]


def run(command, name):
    done = subprocess.run(command, capture_output=True, text=True)
    lines = [s for s in (done.stdout + done.stderr).splitlines() if "problems" in s or "FAIL" in s or "Error" in s]
    print(f"{name}: " + (" | ".join(lines) or "done"), flush=True)
    return done.returncode == 0 and not any("Error" in s or "FAIL" in s for s in lines)


def main():
    out, put, rest = C.options()
    bad = []
    for script, how in STEPS:
        words = ["--out", str(out)] + (["--install"] if put else [])
        command = blender(script, words) if how == "blender" else [NUMPY if how == "numpy" else sys.executable, "-B", str(HERE / f"{script}.py"), *words]
        if not run(command, script):
            bad.append(script)
            break
    if "--previews" in rest and not bad:
        for name, script, words in SHEETS:
            if not run(blender(script, ["--out", str(out), *words.split()]), name):
                bad.append(name)
        sheets = HERE.parent / "previews"
        sheets.mkdir(exist_ok=True)
        for name in [s[0] for s in SHEETS] + ["preview-legends", "preview-snow", "preview-vfx"]:
            subprocess.run(["sips", "-s", "format", "jpeg", "-s", "formatOptions", "82", "--resampleWidth", "1280", str(out / f"{name}.png"), "--out", str(sheets / f"{name}.jpg")], capture_output=True)
    known = {r["file"]: r["sha256"] for r in C.read_json(HERE.parent / "art-manifest.json")["records"]}
    for r in C.read_json(HERE.parent / "art-manifest.json")["records"]:           # a changed script or module means: the output has to be made again
        for file, sha in [(PROJECT / r["script"], r["scriptSha256"])] + [(C.file_of(s["file"]), s["sha256"]) for s in r["sources"]]:
            if not file.is_file() or C.sha256(file) != sha:
                bad.append(f"{r['id']}: {file.name} has changed since this was made")
    for file, sha in known.items():
        path = PROJECT / file
        if not path.is_file() or hashlib.sha256(path.read_bytes()).hexdigest() != sha:
            bad.append(f"{file} is not the file of the manifest")
    ours = [p for d in ("Assets/Game/Art", "Assets/Game/Data/Art", "Assets/Game/Data/Keys") for p in (PROJECT / d).rglob("*") if p.is_file() and p.suffix in (".fbx", ".png", ".json", ".wav")]
    for p in ours:
        if str(p.relative_to(PROJECT)) not in known:
            bad.append(f"{p.relative_to(PROJECT)} has no record")
    print(f"{len(known)} records, {len(ours)} files, {sum(p.stat().st_size for p in ours) / 1e6:.1f} MB")
    C.finish(bad, "sr_build_all")


if __name__ == "__main__":
    main()
