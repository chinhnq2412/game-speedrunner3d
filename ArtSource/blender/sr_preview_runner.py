"""Our runners beside the design's: upper row docs/designs/.../cast.py, lower row our FBX. For our eyes only.

    blender -b --factory-startup -t 5 --python sr_preview_runner.py -- --out <folder> <name of the picture> <yaw> <look> [look ...]      yaw 0: from the front, 180: from behind
    An "open", "dizzy", "stream" or "far" among the looks switches a shape key on, or shows BodyFar.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import bpy  # noqa: E402


def bring(path, at, yaw, size=1.0, keys=(), far=False, mat=None):
    """Import a runner; returns its armature."""
    have = set(bpy.data.objects)
    S.gk.import_fbx(str(path))
    new = [o for o in bpy.data.objects if o not in have]
    rig = next(o for o in new if o.type == "ARMATURE")
    for ob in new:
        if ob.type == "MESH":
            ob.data.materials.clear(); ob.data.materials.append(mat)
            if ob.name.startswith("BodyFar") != far and ob.name.startswith("Body") and any(q.name.startswith("BodyFar") for q in new):
                ob.hide_render = True
            for k in keys:
                if ob.data.shape_keys and k in ob.data.shape_keys.key_blocks:
                    ob.data.shape_keys.key_blocks[k].value = 1.0
    turn = bpy.data.objects.new("turn", None)
    bpy.context.scene.collection.objects.link(turn)
    for ob in new:
        if ob.parent is None:
            ob.parent = turn
    turn.location, turn.rotation_euler, turn.scale = at, (0, 0, math.radians(yaw)), (size,) * 3
    return rig


def main():
    out, _, rest = C.options()
    name, yaw, words = rest[0], float(rest[1]), rest[2:]
    keys = [w for w in words if w in ("open", "dizzy", "stream")]
    looks = [w for w in words if w not in (*keys, "far")]
    sys.path.insert(0, str(C.DESIGN_BLENDER))
    import cast
    S.gk.reset_scene()
    table = {r["id"]: r for r in C.read_json(out / "characters.json")["characters"]}
    mat, gap = S.preview_materials(), 1.35
    for i, look in enumerate(looks):
        x = (i - (len(looks) - 1) / 2) * gap
        cast.runner(f"d_{look}", (x, 0, 2.3), yaw, "idle", look, scale=(0.91 if look == "tavi" else None))
        bring(out / ("char-tavi.fbx" if look == "tavi" else f"char-crew-{look}.fbx"), (x, 0, 0), yaw, table[look]["scale"], keys, "far" in words, mat)
    S.stage("hall", 46, 150)
    wide = max(len(looks) * gap + 0.4, 3.0)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type, cam.data.ortho_scale = "ORTHO", max(wide, 4.5)
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    S.look(cam, (0, -12, 3.2), (0, 0, 2.15))
    w = 2000 if wide > 6 else 1400
    S.render(out / f"{name}.png", w, round(w * 4.5 / max(wide, 4.5)), 32)


if __name__ == "__main__":
    main()
