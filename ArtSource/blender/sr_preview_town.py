"""The player's view with the real key floor, runners, surroundings and Klonk. For our eyes only; nothing of it ships.

    blender -b --factory-startup -t 5 --python sr_preview_town.py -- --out <staging folder> --floor <folder> <view>[@speed][:yaw] [...]

views: hall, gate1, zone1, zone1b, plaza, choice, zone2, klonk, stuck, boxc, boxd, arch, plaza2, shut.
<staging folder> holds models/ and backdrop.json; --floor names a folder with copies of keys-*.json, keycaps.json, legend-cells.json, the letter atlas, characters.json,
clips.json and the runners. Camera, light, fog, sky and the shape of the snow are the game's (CameraRules.cs, sr-palette.json, GameKitSky.shader,
GroundMeshBuilder.cs); the shaders are Blender's. The gates, the Bank column and the fence are plain stand-ins: their models come from another step.
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import sr_backdrop_layout as L  # noqa: E402
import sr_klonk as N  # noqa: E402
import sr_preview_clips as P  # noqa: E402
import sr_preview_floor as F  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402

Z1, P1, Z2, P2 = L.COURSE.z1, L.COURSE.p1, L.COURSE.z2, L.COURSE.p2
CHUNKS = (("hall", 0, Z1), ("zone1", Z1, P1), ("plaza", P1, Z2), ("zone2", Z2, P2), ("plaza", P2, L.COURSE.end))           # keys, start, end
YARD = C.read_json(C.AREAS / "zone2.json")
# view: (light, x, z of Tavi, share of the plaza camera, its side, speed, runners [(look, clip, frame, x, z)], Klonk (clip, frame, x, z, turn))
VIEWS = {
    "hall": ("hall", 0, 0, 0, 0, 6, [("tavi", "run", 1, 0, 0), ("tilda", "run", 11, -4.0, 9.0), ("eski", "idle", 10, 6.4, 13.4), ("enta", "sprint", 3, -1.5, 27), ("altie", "run", 6, 2.2, 34)], None),
    "gate1": ("hall", 0, 20, 0, 0, 6, [("tavi", "run", 1, 0, 20), ("enta", "sprint", 3, -2.5, 36), ("altie", "run", 6, 2.2, 43)], None),
    "zone1": ("zone1", 0, Z1 + 7, 0, 0, 6, [("tavi", "run", 1, 0, Z1 + 7), ("enta", "sprint", 12, -3.0, Z1 + 11), ("altie", "sprint", 2, 2.7, Z1 + 14), ("uppa", "bound", 5, 0.8, Z1 + 31), ("tabbo", "run", 14, -1.8, Z1 + 41)], None),
    "zone1b": ("zone1", 0, Z1 + 122, 0, 0, 12, [("tavi", "sprint", 1, 0.5, Z1 + 122), ("enta", "sprint", 12, -2.8, Z1 + 128), ("altie", "sprint", 2, 1.4, Z1 + 133)], None),
    "plaza": ("zone1", 0, P1 + 3, 1, -0.375, 6, [("tavi", "run", 1, 0, P1 + 3), ("eski", "idle", 10, 6.4, P1 + 10), ("altie", "run", 6, 4.2, P1 + 18)], None),
    "choice": ("zone1", 0, P1 - 40, 0, 0, 12, [("tavi", "sprint", 1, 0, P1 - 40), ("tabbo", "run", 14, 1.8, P1 - 30)], None),
    "zone2": ("zone2", -2, Z2 + 5, 0, 0, 6, [("tavi", "run", 1, -2, Z2 + 5), ("enta", "sprint", 12, 6.0, Z2 + 9), ("altie", "run", 2, -8.5, Z2 + 12)], ("klonk-stand", 0, 0, Z2 + 18, 0)),
    "klonk": ("zone2", 3.4, Z2 + 27, 0, 0, 6, [("tavi", "run", 1, 3.4, Z2 + 27), ("enta", "sprint", 12, 9.0, Z2 + 33), ("altie", "run", 2, -9, Z2 + 31)], ("klonk-stomp", 6, -1.5, Z2 + 42, 165)),
    "stuck": ("zone2", -5.5, Z2 + 31, 0, 0, 6, [("tavi", "run", 1, -5.5, Z2 + 31), ("enta", "sprint", 12, 7.0, Z2 + 40), ("uppa", "sprint", 5, -8.4, Z2 + 40)], ("klonk-stuck", 8, 0, Z2 + 40, 200)),
    "boxc": ("zone2", 2, Z2 + 60, 0, 0, 6, [("tavi", "run", 1, 2, Z2 + 60), ("enta", "sprint", 12, 6.5, Z2 + 66), ("altie", "run", 2, -6, Z2 + 65)], ("klonk-stand", 0, 4, Z2 + 71, 180)),
    "boxd": ("zone2", 4, Z2 + 86, 0, 0, 6, [("tavi", "run", 1, 4, Z2 + 86), ("uppa", "sprint", 5, -3.4, Z2 + 92)], ("klonk-stand", 0, 0, Z2 + 96, 180)),
    "arch": ("zone2", 0, Z2 + 100, 0, 0, 6, [("tavi", "run", 1, 0, Z2 + 100), ("altie", "run", 2, -2.5, Z2 + 107)], None),
    "plaza2": ("zone2", 0, P2 + 3, 1, -0.375, 6, [("tavi", "run", 1, 0, P2 + 3), ("eski", "idle", 10, 6.4, P2 + 10), ("altie", "run", 6, 4.2, P2 + 12)], None),
    "shut": ("zone2", 1, P2 + 15, 1, -0.3, 6, [("tavi", "run", 1, 1, P2 + 15)], None),
}


def lit_material(light):
    """SR/VertexLit in nodes: sun and ambient by the scene, the snow light on the camera's side (_Fill 0.35), and alpha 0 as light of its own."""
    m = bpy.data.materials.new("vertexlit")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, link = nt.nodes.new, nt.links.new
    col = N("ShaderNodeVertexColor"); col.layer_name = "Col"
    bsdf = N("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value, bsdf.inputs["Specular IOR Level"].default_value = 0.6, 0.2
    face = N("ShaderNodeLayerWeight"); face.inputs[0].default_value = 0.5
    fill = N("ShaderNodeMath"); fill.operation = "MULTIPLY_ADD"; fill.inputs[1].default_value, fill.inputs[2].default_value = -0.35, 0.35
    link(face.outputs["Facing"], fill.inputs[0])
    up = N("ShaderNodeMix"); up.data_type, up.blend_type = "RGBA", "MULTIPLY"
    up.inputs["Factor"].default_value = 1.0
    link(col.outputs["Color"], up.inputs[6]); up.inputs[7].default_value = (*C.linear(light["ambientUp"]), 1)
    glow, soft, both, out, mix = N("ShaderNodeEmission"), N("ShaderNodeEmission"), N("ShaderNodeAddShader"), N("ShaderNodeOutputMaterial"), N("ShaderNodeMixShader")
    link(up.outputs[2], soft.inputs[0]); link(fill.outputs[0], soft.inputs[1]); link(col.outputs["Color"], glow.inputs[0])
    link(col.outputs["Color"], bsdf.inputs["Base Color"])
    link(bsdf.outputs[0], both.inputs[0]); link(soft.outputs[0], both.inputs[1])
    link(col.outputs["Alpha"], mix.inputs[0]); link(glow.outputs[0], mix.inputs[1]); link(both.outputs[0], mix.inputs[2]); link(mix.outputs[0], out.inputs[0])
    return m


def fog(light):
    """Linear fog by the depth of the view, as MixFog does it: put before the output of every material."""
    for m in bpy.data.materials:
        if not m.use_nodes or m.name == "Dots Stroke":
            continue
        nt = m.node_tree
        out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
        if out is None or not out.inputs[0].links:
            continue
        shader = out.inputs[0].links[0].from_socket
        cam, ramp, haze, mix = (nt.nodes.new("ShaderNode" + n) for n in ("CameraData", "MapRange", "Emission", "MixShader"))
        ramp.inputs["From Min"].default_value, ramp.inputs["From Max"].default_value = light["fogFrom"], light["fogTo"]
        haze.inputs[0].default_value = (*C.linear(light["fog"]), 1)
        nt.links.new(cam.outputs["View Z Depth"], ramp.inputs["Value"])
        nt.links.new(ramp.outputs[0], mix.inputs[0]); nt.links.new(shader, mix.inputs[1]); nt.links.new(haze.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])


def sky(light, zenith):
    """GameKitSky.shader with its falloffs 0.7 and 0.8, seen by the camera only."""
    nt = bpy.context.scene.world.node_tree
    back = next(n for n in nt.nodes if n.type == "MIX_SHADER").inputs[2].links[0].from_node
    N, link = nt.nodes.new, nt.links.new
    geo, sep = N("ShaderNodeNewGeometry"), N("ShaderNodeSeparateXYZ")
    link(geo.outputs["Incoming"], sep.inputs[0])
    last = None
    for sign, power, colour in ((-1.0, 0.7, zenith), (1.0, 0.8, light["fog"])):       # Incoming looks towards the camera
        high = N("ShaderNodeMath"); high.operation, high.use_clamp = "MULTIPLY", True
        high.inputs[1].default_value = sign
        link(sep.outputs["Z"], high.inputs[0])
        p = N("ShaderNodeMath"); p.operation = "POWER"; p.inputs[1].default_value = power
        link(high.outputs[0], p.inputs[0])
        mix = N("ShaderNodeMix"); mix.data_type = "RGBA"
        link(p.outputs[0], mix.inputs["Factor"])
        if last:
            link(last, mix.inputs[6])
        else:
            mix.inputs[6].default_value = (*C.linear(light["horizon"]), 1)
        mix.inputs[7].default_value = (*C.linear(colour), 1)
        last = mix.outputs[2]
    link(last, back.inputs[0])


def snowfield(mat, z0, z1):
    """The ground of GroundMeshBuilder.cs without its small drifts."""
    right, x, d = [], 0.0, 3.0
    while x < 150:
        right.append(x); d = d * 1.45 if x >= 30 else 3.0; x += d
    right.append(150.0)
    cols = [-v for v in right[:0:-1]] + right
    rows = [z0 + 5 * i for i in range(int((z1 - z0) / 5) + 1)]
    m, m_pc = S.Mesh(), []
    table = C.colour_table()
    for z in rows:
        shade = table[("hall" if z < Z1 or P1 <= z < Z2 else "zone1" if z < P1 else "zone2") + ".snowShade"]
        for x in cols:
            y = L.height(x, z)
            m.p.append((x, z, y)); m.uv.append((0, 0)); m.w.append(None)
            share = 0.80 + 0.3 * (L.layers(x * 0.13, z * 0.13, 17) - 0.5) - 0.08 * min(4, max(0, -y - 0.6))
            share -= 0.9 * L.step(2.5, 4, -y) * (1 - L.step(3, 11, abs(x)))
            m_pc.append(C.mix(shade, table["track"], min(-share, 1)) if share < 0 else C.mix(shade, table["snow"], min(share, 1)))
    n = len(cols)
    for r in range(len(rows) - 1):
        for c in range(n - 1):
            a = r * n + c
            if L.COURSE.away(cols[c] + 1.5, rows[r] + 2.5, False) > -2.5 or Z1 < rows[r] < P1:
                m.quad(a, a + 1, a + n + 1, a + n, "snow")
    m.pc = m_pc
    ob = m.object("ground")
    ob.data.materials.clear(); ob.data.materials.append(mat)


def slab(mat, box, deep, colour="skirt"):
    """A stand-in for DeckMeshBuilder: the dark side of a deck and the snow plane under its seams."""
    x0, x1, z0, z1 = box
    m = S.Mesh()
    m.box((x1 - x0, z1 - z0, deep), ((x0 + x1) / 2, (z0 + z1) / 2, -0.17 - deep / 2), colour)
    m.box((x1 - x0 + 0.12, z1 - z0 + 0.12, 0.22), ((x0 + x1) / 2, (z0 + z1) / 2, -0.27), "snow")
    ob = m.object("deck")
    ob.data.materials.clear(); ob.data.materials.append(mat)


def gate(mat, spec):
    x, z, half, top = spec
    m = S.Mesh()
    for s in (-1, 1):
        m.box((1.4, 1.2, top), (x + s * (half - 0.7), z, top / 2), "violet", 0.2)
        m.box((0.3, 0.1, top - 2.2), (x + s * (half - 0.7), z - 0.62, top / 2 - 0.4), "aqua", glow=1.0)
    m.box((2 * half + 0.4, 1.3, 1.5), (x, z, top - 0.75), "violet", 0.2)
    m.box((2 * half + 0.6, 1.5, 0.25), (x, z, top + 0.1), "snow")
    ob = m.object("gate"); ob.data.materials.clear(); ob.data.materials.append(mat)


def fence(mat, z, mouth):
    m = S.Mesh()
    for a, b in ((-13, -mouth[1]), (-mouth[0], 13)):
        m.box((b - a, 0.8, 2.6), ((a + b) / 2, z, 1.3), "lilac", 0.15)
        m.box((b - a, 1.0, 0.22), ((a + b) / 2, z, 2.68), "snow")
    ob = m.object("fence"); ob.data.materials.clear(); ob.data.materials.append(mat)


def town(folder, cam_z, mat, areas=None):
    rows, first = C.read_json(folder / "backdrop.json")["objects"], {}
    for r in rows:
        if areas and r["area"] not in areas:
            continue
        if r["model"] not in first:
            have = set(bpy.data.objects)
            S.gk.import_fbx(str(folder / "models" / f"{r['model']}.fbx"))
            ob = next(o for o in set(bpy.data.objects) - have if o.type == "MESH")
            me = ob.data
            me.transform(ob.matrix_world)
            me.materials.clear(); me.materials.append(mat)
            for o in set(bpy.data.objects) - have:
                bpy.data.objects.remove(o)
            first[r["model"]] = me
        ob = bpy.data.objects.new(r["model"], first[r["model"]])
        ob.matrix_world = Matrix.Translation((r["x"], r["z"] + (cam_z if r["follow"] else 0), r["y"])) @ Matrix.Rotation(math.radians(180 - r["turn"]), 4, "Z") @ Matrix.Scale(r["scale"], 4)
        ob.visible_shadow = bool(r["shadow"])
        bpy.context.scene.collection.objects.link(ob)


def bring_klonk(folder, spec, mat):
    """Klonk in one frame of a clip, with the bones as his files hold them."""
    clip, frame, x, z, turn = spec
    fly = {"klonk-lift": 0.0, "klonk-stomp": 0.6}.get(clip)                          # seconds from the lock to the start of the clip; the boot lands 0.9 s after the lock
    t = 1.0 if fly is None else min(1.0, (fly + frame / 30) / 0.9)
    up = 4 * 3.2 * t * (1 - t)                                                       # KlonkClock.Lift
    row = next(c for c in C.read_json(folder / "clips-klonk.json")["clips"] if c["name"] == clip)
    rig = N.bring(folder / "models" / "anim-klonk.fbx")
    bpy.context.scene.frame_set(row["firstFrame"] + frame)
    basis = {b.name: b.matrix_basis.copy() for b in rig.pose.bones}
    bpy.data.objects.remove(rig)
    have = set(bpy.data.objects)
    rig = N.bring(folder / "models" / "char-klonk.fbx")
    new = set(bpy.data.objects) - have
    rig.animation_data_clear()
    for b in rig.pose.bones:
        b.matrix_basis = basis[b.name]
    for o in new:
        if o.type == "MESH":
            o.data.materials.clear(); o.data.materials.append(mat)
    for o in new:
        if o.parent is None:
            o.matrix_world = Matrix.Translation((x, z, up)) @ Matrix.Rotation(math.radians(180 - turn), 4, "Z") @ o.matrix_world


def shoot(folder, inputs, word, size=(2400, 1080)):
    name, _, yaw = word.partition(":")
    name, _, speed = name.partition("@")
    light_id, x, z, plaza, side, own, cast, klonk = VIEWS[name]
    speed = float(speed) if speed else own
    basis, table = P.poses(inputs, {(c, f) for _, c, f, *_ in cast})
    S.gk.reset_scene()
    light = L.COURSE.lights[light_id]
    mat = lit_material(light)
    cam = L.Camera(x, z, speed, plaza, float(yaw or 0), side, size[0] / size[1])
    sizes = {r["id"]: r["scale"] for r in C.read_json(inputs / "characters.json")["characters"]}
    for area, start, end in CHUNKS:
        if start - z > 185:                                                          # beyond the fog: nothing to build
            continue
        d = C.read_json(inputs / f"keys-{area}.json")
        under = lambda px, pz: min(range(d["count"]), key=lambda i: max(abs(d["m"][i] + start - pz) - d["halfM"][i], 0) + max(abs(-d["u"][i] - px) - d["halfU"][i], 0))
        press = tuple(under(px, pz) for _, c, _, px, pz in cast if c != "bound" and start - (17 if area == "hall" else 0) <= pz < end)
        F.floor(inputs, area, (z - start, 0), press, 20.0, 190.0, "hall" if area == "plaza" else None, start)
    for k, box in enumerate(L.COURSE.boxes):
        slab(mat, box, 5.3 if 1 <= k <= 6 else 0.5)
    disc = S.Mesh()
    disc.push((0, 7, -0.27), (90, 0, 0)); disc.lathe([(24.05, -0.2), (24.05, 0.1), (0, 0.1)], 48, "snow"); disc.pop()
    ob = disc.object("disc"); ob.data.materials.clear(); ob.data.materials.append(mat)
    snowfield(mat, -107, L.COURSE.end + 150)
    for spec in (L.COURSE.gate1, L.COURSE.gate2, L.COURSE.arch2, L.COURSE.gate3):
        gate(mat, spec)
    for f in YARD["boxes"]:
        fence(mat, Z2 + f["fence"], f["mouth"])
    town(folder, cam.at[2], mat)
    if klonk and (folder / "clips-klonk.json").exists():
        bring_klonk(folder, klonk, mat)
    for look, clip, f, px, pz in cast:
        P.put(inputs, look, basis[clip, f], table[clip], (px, pz, 0.0 if clip == "bound" else -0.07), 180, mat, sizes)
    area = C.read_json(C.AREAS / f"{light_id}.json")["light"]
    S.stage(light_id, area["height"], area["turn"])
    sky(light, area["sky"])
    fog(light)
    view = S.camera(cam.fov)
    view.data.clip_end = L.RANGE
    S.look(view, (cam.at[0], cam.at[2], cam.at[1]), (cam.to[0], cam.to[2], cam.to[1]))
    file = folder / "previews" / f"view-{word.replace('@', '-').replace(':', '-turn')}{'' if size[0] == 2400 else '-%dx%d' % size}.png"
    S.render(file, *size, 32)
    print("wrote", file)


def main():
    out, _, rest = C.options()
    at = rest.index("--floor")
    inputs = Path(rest[at + 1]).resolve()
    size = (2400, 1080)
    for word in rest[:at] + rest[at + 2:]:
        if word.startswith("--size="):
            size = tuple(int(v) for v in word[7:].split("x"))
            continue
        shoot(out, inputs, word, size)


if __name__ == "__main__":
    main()
