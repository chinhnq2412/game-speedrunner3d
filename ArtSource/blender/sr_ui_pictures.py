"""The pictures of the menu screens: title picture, city map, views of the zones, the row of sneakers and the running Tavi of the trail shop.

    python3 -I -B sr_ui_pictures.py --out <staging folder> [--install]

Title picture, map and views are the pictures that the owner approved with the design (preview/assets, from zone 4 on zones-4-9/concepts), the views cut to the
card of the map. The two rows are
rendered again from the design's own scene script at twice its size, because the shop shows them larger than the preview did; this script starts Blender for them
by itself. A row that already lies in the staging folder is used again; delete it there to render it anew.
"""
import runpy
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

PICTURES = C.DESIGN / "preview" / "assets"
TARGET = C.ART / "Interface"
SCENE = C.DESIGN_BLENDER / "s_sprite.py"
SCENE_PARTS = [SCENE, C.DESIGN_BLENDER / "kit.py", C.DESIGN_BLENDER / "cast.py"]
FULL = (2400, 1080)
CARD = (1008, 480)
SHIFT = 10.0 / 256.0                                            # the pairs stand that far to the right in their cells of 1 m; the last sole would touch the edge
CELLS = 8
ROWS = {"ui-sneakers": ("shoes", 4096, 512, 64), "ui-runner": ("run", 4096, 640, 48)}
COPIES = {"ui-home": "home", "ui-map": "map"}
LATER = C.DESIGN_LATER / "concepts"
VIEWS = {"ui-zone-1": PICTURES / "way.jpg", "ui-zone-2": PICTURES / "yard.jpg", "ui-zone-3": PICTURES / "hill.jpg", "ui-zone-4": LATER / "28-alley.jpg",
         "ui-zone-5": LATER / "29-press.jpg", "ui-zone-6": LATER / "30-belt.jpg", "ui-zone-7": LATER / "31-fade.jpg",
         "ui-zone-8": LATER / "32-swing.jpg", "ui-zone-9": LATER / "33-grand.jpg"}


def size_of(path):
    """Width and height of a picture."""
    done = subprocess.run(["sips", "-g", "pixelWidth", "-g", "pixelHeight", str(path)], capture_output=True, text=True, check=True)
    return tuple(int(line.split()[-1]) for line in done.stdout.splitlines()[-2:])


def render_row(name, out):
    cam, width, height, samples = ROWS[name]
    subprocess.run(["blender", "-b", "--factory-startup", "-t", "5", "--python", str(Path(__file__).resolve()), "--", "--out", str(out), "--res", str(width),
                    "--h", str(height), "--samples", str(samples), "--cam", cam, "--vt", "Khronos PBR Neutral"], capture_output=True, check=True)


def cut_view(source, out):
    width = round(FULL[1] * CARD[0] / CARD[1])
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(source), "-vf", f"crop={width}:{FULL[1]},scale={CARD[0]}:{CARD[1]}:flags=lanczos", "-q:v", "2",
                    "-map_metadata", "-1", "-bitexact", str(out)], check=True)


def inside_blender():
    """Runs the design's scene. Its camera looks at the pairs from a little further right, so that each stands in the middle of its cell."""
    sys.path.insert(0, str(C.DESIGN_BLENDER))
    import kit
    camera = kit.camera

    def centred(place, target, **words):
        move = SHIFT if kit.args()["cam"] == "shoes" else 0.0
        return camera((place[0] + move, *place[1:]), (target[0] + move, *target[1:]), **words)

    kit.camera = centred
    runpy.run_path(str(SCENE), run_name="__main__")


def edges_of(path):
    """Largest opacity in the first and the last column of every cell of a row: a pair or a step may not reach into the next cell."""
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(path), "-vf", "extractplanes=a", "-f", "rawvideo", "-pix_fmt", "gray", "-"], capture_output=True, check=True).stdout
    width, height = size_of(path)
    cell = width // CELLS
    return max(max(raw[y * width + x] for y in range(height)) for i in range(CELLS) for x in (i * cell, (i + 1) * cell - 1))


def main():
    out, put, _ = C.options()
    bad, made = [], []
    for name, source in COPIES.items():
        path = out / f"{name}.jpg"
        path.write_bytes((PICTURES / f"{source}.jpg").read_bytes())
        made.append((name, path, [PICTURES / f"{source}.jpg"], FULL, "approved with the design; colours, no mips"))
    for name, source in VIEWS.items():
        path = out / f"{name}.jpg"
        cut_view(source, path)
        made.append((name, path, [source], CARD, "cut from a picture that was approved with the design"))
    for name, (_, width, height, _) in ROWS.items():
        path = out / f"{name}.png"
        if not path.exists():
            render_row(name, path)
        if edges_of(path) > 8:
            bad.append(f"{name}: something reaches over the edge of its cell")
        made.append((name, path, SCENE_PARTS, (width, height), f"{CELLS} cells side by side, straight alpha"))
    for name, path, _, size, _ in made:
        if size_of(path) != size:
            bad.append(f"{name}: {size_of(path)}, wanted {size}")
    if not bad and put:
        for name, path, sources, _, note in made:
            target = TARGET / path.name
            C.install(path, target)
            C.record(name, target, __file__, sources, "texture", blender="5.3.1" if name in ROWS else "", note=note)
    print(f"pictures {len(made)}, {sum(path.stat().st_size for _, path, _, _, _ in made) / 1e6:.1f} MB")
    C.finish(bad, "sr_ui_pictures")


if __name__ == "__main__":
    if "bpy" in sys.modules:
        inside_blender()
    else:
        main()
