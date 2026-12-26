"""Finished models in finished clips, side by side. For our eyes only.

    blender -b --factory-startup -t 5 --python sr_preview_clips.py -- --out <folder> <picture> <yaw> <look>:<clip>:<frame>[,<frame>...] [...]      yaw 90: seen from the side, 180: from behind
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_preview_runner as R  # noqa: E402
import bpy  # noqa: E402


def poses(out, wanted):
    """{(clip, frame): {bone: basis matrix}} read from the FBX files."""
    table = {c["name"]: c for c in C.read_json(out / "clips.json")["clips"]}
    got = {}
    for file in sorted({table[c]["file"] for c, _ in wanted}):
        S.gk.reset_scene()
        S.gk.import_fbx(str(out / f"{file}.fbx"))
        rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        for clip, f in wanted:
            if table[clip]["file"] == file:
                bpy.context.scene.frame_set(table[clip]["firstFrame"] + f)
                got[clip, f] = {b.name: b.matrix_basis.copy() for b in rig.pose.bones}
    return got, table


def put(out, look, basis, clip, at, yaw, mat, sizes):
    rig = R.bring(out / ("char-tavi.fbx" if look == "tavi" else f"char-crew-{look}.fbx"), at, yaw, sizes[look], (clip["face"],), False, mat)
    for b in rig.pose.bones:
        b.matrix_basis = basis[b.name]
    for ob in bpy.data.objects:
        if ob.type == "MESH" and ob.data.shape_keys and "stream" in ob.data.shape_keys.key_blocks and any(m.type == "ARMATURE" and m.object == rig for m in ob.modifiers):
            ob.data.shape_keys.key_blocks["stream"].value = clip["scarf"]
    return rig


def main():
    out, _, rest = C.options()
    name, yaw = rest[0], float(rest[1])
    tiles = [(w.split(":")[0], w.split(":")[1], int(f)) for w in rest[2:] for f in w.split(":")[2].split(",")]
    basis, table = poses(out, {(c, f) for _, c, f in tiles})
    S.gk.reset_scene()
    sizes = {r["id"]: r["scale"] for r in C.read_json(out / "characters.json")["characters"]}
    mat, cols = S.preview_materials(), 7
    rows = math.ceil(len(tiles) / cols)
    for i, (look, clip, f) in enumerate(tiles):
        x, z = (i % cols - (cols - 1) / 2) * 1.9, (rows - 1 - i // cols) * 2.9
        put(out, look, basis[clip, f], table[clip], (x, 0, z), yaw, mat, sizes)
        S.Mesh()
        m = S.Mesh(); m.box((1.7, 0.06, 1.7), (x, z - 0.03, 0), "zone1.top"); o = m.object("key"); o.rotation_euler = (math.radians(90), 0, 0); o.data.materials.clear(); o.data.materials.append(mat)
    S.stage("hall", 46, 150)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type, cam.data.ortho_scale = "ORTHO", cols * 1.9
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    mid = (rows - 1) * 1.45 + 1.0
    S.look(cam, (0, -14, mid + 1.6), (0, 0, mid))
    S.render(out / f"{name}.png", 2100, round(2100 * (rows * 2.9 + 0.3) / (cols * 1.9)), 32)


if __name__ == "__main__":
    main()
