"""One picture made only of finished files: key floor, runners in their clips, drifts, snow from the effects atlas. For our eyes only.

    blender -b --factory-startup -t 5 --python sr_preview_scene.py -- --out <folder>

It stands in for concept 25 and 05 until the Unity capture exists: camera, light, sizes and colours are the game's; the shaders are Blender's.
"""
import math
import random
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_preview_clips as P  # noqa: E402
import sr_preview_floor as F  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402


def card_material(out):
    m = bpy.data.materials.new("card")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    tex, tr, em, mix, o = (nt.nodes.new("ShaderNode" + n) for n in ("TexImage", "BsdfTransparent", "Emission", "MixShader", "OutputMaterial"))
    tex.image = bpy.data.images.load(str(out / "tex-vfx.png"))
    nt.links.new(tex.outputs["Color"], em.inputs[0]); nt.links.new(tex.outputs["Alpha"], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], o.inputs[0])
    m.surface_render_method = "BLENDED"
    return m


def kick(at, speed, cam, mat, clod, rnd, share=1.0):
    """Snow of one step, about 0.12 s after the foot landed, by the numbers of snow-tiers.json (default set)."""
    f = min(max((speed - 6) / 18, 0), 1)
    right = (cam.matrix_world.to_3x3() @ Vector((1, 0, 0)))
    up = cam.matrix_world.to_3x3() @ Vector((0, 1, 0))
    for i in range(round((4 + 3 * f) * share) + round(4 * share)):
        pop = i >= round((4 + 3 * f) * share)
        size = 0.26 if pop else 0.55 + 0.2 * f
        c = Vector(at) + Vector((rnd.uniform(-0.8, 0.8), rnd.uniform(-1.3, 0.2), 0.08 if pop else rnd.uniform(0.15, 0.5)))
        cell = 4 if pop else rnd.randrange(3)
        u, v = cell % 4 / 4, cell // 4 / 4
        me = bpy.data.meshes.new("card")
        me.from_pydata([c + (right * x + up * y) * size / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [], [(0, 1, 2, 3)])
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", [u, v, u + 0.25, v, u + 0.25, v + 0.25, u, v + 0.25])
        me.materials.append(mat)
        ob = bpy.data.objects.new("card", me)
        ob.visible_shadow = False
        bpy.context.scene.collection.objects.link(ob)
    for i in range(round((6 + 3 * f) * share)):
        ob = bpy.data.objects.new("clod", clod)
        ob.location = Vector(at) + Vector((rnd.uniform(-0.8, 0.8), rnd.uniform(-1.2, 0.3), rnd.uniform(0.25, 1.0)))
        ob.rotation_euler = [rnd.uniform(0, 6) for _ in range(3)]
        ob.scale = (rnd.uniform(0.12, 0.24),) * 3
        bpy.context.scene.collection.objects.link(ob)


def main():
    out, _, _ = C.options()
    speed, m0 = 9.0, 6.6
    cast = [("tavi", "run", 1, m0, 0.6), ("enta", "sprint", 12, m0 + 5.2, -1.6), ("uppa", "bound", 5, m0 + 8.5, 2.2), ("bax", "run", 11, m0 + 2.2, 3.2), ("altie", "sprint", 2, m0 + 13, -0.4)]
    basis, table = P.poses(out, {(c, f) for _, c, f, *_ in cast})
    S.gk.reset_scene()
    data = C.read_json(out / "keys-zone1.json")
    mat, rnd = S.preview_materials(), random.Random(3)
    sizes = {r["id"]: r["scale"] for r in C.read_json(out / "characters.json")["characters"]}
    under = lambda m, u: min(range(data["count"]), key=lambda i: max(abs(data["m"][i] - m) - data["halfM"][i], 0) + max(abs(data["u"][i] - u) - data["halfU"][i], 0))
    press = tuple(under(m, u) for look, c, f, m, u in cast if c != "bound")
    F.floor(out, "zone1", (m0, 0), press)
    for look, clip, f, m, u in cast:
        P.put(out, look, basis[clip, f], table[clip], (-u, m, 0.0 if clip == "bound" else -0.07), 180, mat, sizes)
    area = C.read_json(C.AREAS / "zone1.json")
    S.stage("zone1", area["light"]["height"], area["light"]["turn"])
    F.plane(-5.0, "snow", at=(0, 60))
    cam = F.chase(m0, 0.2, speed)
    S.look(cam, (-0.9, m0 - 6.0, 3.0), (-0.1, m0 + 5.0, 0.15))
    bpy.context.view_layer.update()
    S.gk.import_fbx(str(out / "snow-clod.fbx"))
    first = bpy.data.objects["snow-clod"]
    clod = first.data
    clod.materials.clear(); clod.materials.append(mat)
    first.location = (0, 0, -50)
    card = card_material(out)
    for look, clip, f, m, u in cast:
        if clip != "bound":
            kick((-u, m - 0.25, 0), speed, cam, card, clod, rnd, 1.0 if look == "tavi" else 0.4)
    for file, at, turn in (("snow-drift-l", (-7.2, 13, -5), 20), ("snow-drift-m", (5.4, 10, -5), 60), ("snow-drift-l", (8.2, 24, -5), 0)):
        have = set(bpy.data.objects)
        S.gk.import_fbx(str(out / f"{file}.fbx"))
        for ob in set(bpy.data.objects) - have:
            ob.location = at; ob.scale = (2.5,) * 3
            ob.data.materials.clear(); ob.data.materials.append(mat)
    S.render(out / "preview-scene.png", 1800, 810, 48)


if __name__ == "__main__":
    main()
