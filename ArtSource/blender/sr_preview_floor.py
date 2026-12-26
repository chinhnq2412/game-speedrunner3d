"""Preview of the key floor from the finished files, put together the way formats.md tells B2 to do it. For our eyes only; nothing of it ships.

    blender -b --factory-startup -t 5 --python sr_preview_floor.py -- --out <folder> <area> [m of the runner] [u] [name of the picture] [speed]

It reads keys-<area>.json, keycaps.json, legend-cells.json, the letter atlas and the palette from the staging folder, so it also proves that these
files fit together. The camera is the game's: at 6 m/s 50 degrees, 6.5 m behind and 3.4 m up, aimed 5.5 m ahead (GDD.md section 3).
"""
import math
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_mesh as S  # noqa: E402
import sr_common as C  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402

AQUA, WHITE, CREAM, INK, AMBER, SKIP = "aqua", "white", "cream", "ink", "amber", None


def template_for(templates, kind, level):
    return next(t for t in templates if kind in t["kinds"] and t["level"] == level and t["id"] != "seam")


def floor(folder, area_name, runner, press=(), near=20.0, far=60.0, group=None, shift=0.0, keep=None, threat=()):
    """Build the caps of an area as one Blender mesh. runner: (m, u). press: numbers of keys that are down. Returns the object."""
    d, caps = C.read_json(folder / f"keys-{area_name}.json"), C.read_json(folder / "keycaps.json")["templates"]
    cells, area = C.read_json(folder / "legend-cells.json"), C.read_json(C.AREAS / f"{area_name}.json")
    table = C.colour_table()
    group = group or area["palette"]
    lin = {k: C.linear(v) for k, v in table.items()}
    tints = [lin["skirt"], lin[group + ".shoulder"], lin[group + ".top"], lin[group + ".dish"], lin["snow"], lin["ink"]]
    seam = next(t for t in caps if t["id"] == "seam")
    centre = (area["deck"]["centre"][1], -area["deck"]["centre"][0]) if "deck" in area else (0, 0)
    P, N, T, col, uv, inner, fill, edge = [], [], [], [], [], [], [], []
    for i in range(d["count"]):
        kind, m, u, bend, glyph = d["kind"][i], d["m"][i], d["u"][i], d["bend"][i], d["glyph"][i]
        ahead = m - runner[0]
        if keep and not keep(m, u):
            continue
        level = 0 if -8 < ahead < near else 1
        if ahead > far:
            continue
        down = i in press
        hot = i in threat
        parts = [template_for(caps, kind, level)] + ([seam] if level == 0 and kind != 5 else [])
        if hot:
            glyph = 35
        name = cells["name"][glyph] if glyph >= 0 else ""
        style = CREAM if 0 <= glyph < 26 else {26: AQUA, 27: INK, 31: AQUA, 32: INK, 33: AQUA, 34: AQUA, 35: WHITE, 36: WHITE, 37: WHITE}.get(glyph)
        if area_name == "hall" and glyph == 26:
            style = WHITE
        strength = 0.85 * min(max((20 - ahead) / 8, 0), 1) if 0 <= glyph < 26 else 1.0
        if glyph >= 26 and ahead > 20 and glyph not in (32, 33):
            glyph = 38                                          # the far block
        mine = list(tints)
        if down:
            mine[2] = mine[3] = lin["amber"]
            style, strength = "letterLit" if d["glyph"][i] < 26 else style, 1.0
        if hot:
            mine[2] = mine[3] = lin["coral"]
        if kind == 5 or d["glyph"][i] == 27:
            mine[2] = mine[3] = lin["amber"]
        if kind == 5:
            mine[1] = lin["cream"]
        for t in parts:
            snow = t["id"] == "seam"
            base = len(P)
            a0 = math.atan2(-(u - centre[1]), m - centre[0]) if bend else 0.0        # clockwise from +m, seen from above
            dy = 0.0 if snow else d["lift"][i] - (0.07 if down else 0.0)
            for k in range(len(t["signX"])):
                x = t["signX"][k] * d["halfU"][i] + t["offX"][k]
                z = t["signZ"][k] * d["halfM"][i] + t["offZ"][k]
                y = t["offY"][k]
                n = [t["normalX"][k], t["normalY"][k], t["normalZ"][k]]
                if bend:
                    a = x / bend
                    x, z = (bend + z) * math.sin(a), (bend + z) * math.cos(a) - bend
                    n = [n[0] * math.cos(a) + n[2] * math.sin(a), n[1], -n[0] * math.sin(a) + n[2] * math.cos(a)]
                    x, z = x * math.cos(a0) + z * math.sin(a0), -x * math.sin(a0) + z * math.cos(a0)
                    n = [n[0] * math.cos(a0) + n[2] * math.sin(a0), n[1], -n[0] * math.sin(a0) + n[2] * math.cos(a0)]
                q = math.radians(-d["turn"][i])
                lx, lz = x * math.cos(q) - z * math.sin(q), x * math.sin(q) + z * math.cos(q)
                if not snow:                                    # higher m higher; higher u (left, -x) higher
                    y += math.tan(math.radians(d["tiltM"][i])) * z - math.tan(math.radians(d["tiltU"][i])) * x
                P.append((-u + x, m + z + shift, y + dy))       # Blender: x, y = Unity's z, z = Unity's y
                N.append((n[0], n[2], n[1]))
                col.append((*mine[t["tint"][k]], 1))
                part = t["part"][k]
                top = part in (2, 3) and t["tint"][k] != 5
                c, size = (glyph if glyph >= 0 else 63), cells["metres"][glyph] if glyph >= 0 else 1.0
                iu, iv = lx / size + 0.5, lz / size + 0.5
                inner.append((iu if top or part == 2 else -9, iv))
                uv.append(((c % 8 + iu) / 8, (c // 8 + iv) / 8))
                fill.append((*(lin[style] if style else (0, 0, 0)), strength if style and glyph >= 0 else 0.0))
                span = cells["range"][glyph] if glyph >= 0 else 0.32
                edge.append((1.0 if part == 2 and not down else 0.0, 1.0 if style == AQUA and not hot else 0.0, 0.08 / span, 1.0 if snow else 0.0))
            tri = t["triangles"]
            T += [(base + tri[j], base + tri[j + 2], base + tri[j + 1]) for j in range(0, len(tri), 3)]
    me = bpy.data.meshes.new("keys")
    me.from_pydata(P, [], T)
    for name, data in (("Tint", col), ("Fill", fill), ("Edge", edge)):
        me.color_attributes.new(name, "FLOAT_COLOR", "POINT").data.foreach_set("color", np.array(data, dtype=np.float32).ravel())
    loop = np.array(T).ravel()
    for name, data in (("cell", uv), ("inner", inner)):
        me.uv_layers.new(name=name).data.foreach_set("uv", np.array(data, dtype=np.float32)[loop].ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.normals_split_custom_set_from_vertices(N)
    me.materials.append(key_material(folder))
    ob = bpy.data.objects.new("keys", me)
    bpy.context.scene.collection.objects.link(ob)
    print(f"{area_name}: {len(T)} triangles, {len(P)} vertices")
    return ob


def key_material(folder):
    """The key shader in nodes: tint, snow dust near the rim, outline, picture."""
    if "keycap" in bpy.data.materials:
        return bpy.data.materials["keycap"]
    m = bpy.data.materials.new("keycap")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N, link = nt.nodes.new, nt.links.new

    def math_(op, a, b=None, c=None, clamp=False):
        n = N("ShaderNodeMath"); n.operation, n.use_clamp = op, clamp
        for k, v in enumerate((a, b, c)):
            if v is not None:
                link(v, n.inputs[k]) if hasattr(v, "node") else setattr(n.inputs[k], "default_value", v)
        return n.outputs[0]

    def mix(f, a, b):
        n = N("ShaderNodeMix"); n.data_type = "RGBA"
        link(f, n.inputs["Factor"])
        for s, v in ((n.inputs[6], a), (n.inputs[7], b)):
            link(v, s) if hasattr(v, "node") else setattr(s, "default_value", (*v, 1))
        return n.outputs[2]

    def attr(name):
        n = N("ShaderNodeVertexColor"); n.layer_name = name
        return n
    tint, fill, edge = attr("Tint"), attr("Fill"), attr("Edge")
    es = N("ShaderNodeSeparateColor"); link(edge.outputs["Color"], es.inputs[0])
    img = N("ShaderNodeTexImage")
    img.image = bpy.data.images.load(str(folder / "tex-key-legends.png"))
    img.image.colorspace_settings.name = "Non-Color"
    img.extension = "CLIP"
    a, b = N("ShaderNodeUVMap"), N("ShaderNodeUVMap")
    a.uv_map, b.uv_map = "cell", "inner"
    link(a.outputs[0], img.inputs[0])
    sep = N("ShaderNodeSeparateXYZ"); link(b.outputs[0], sep.inputs[0])
    inside = math_("MULTIPLY", math_("COMPARE", sep.outputs[0], 0.5, 0.5), math_("COMPARE", sep.outputs[1], 0.5, 0.5))
    val = math_("MULTIPLY", img.outputs[0], inside)
    soft = 0.03
    core = math_("DIVIDE", math_("SUBTRACT", val, 0.5 - soft / 2), soft, clamp=True)
    line = math_("MULTIPLY", math_("DIVIDE", math_("SUBTRACT", math_("ADD", val, es.outputs[2]), 0.5 - soft / 2), soft, clamp=True), es.outputs[1])
    noise = N("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value, noise.inputs["Detail"].default_value = 1.6, 5
    geo = N("ShaderNodeNewGeometry"); link(geo.outputs["Position"], noise.inputs["Vector"])
    rim = math_("DIVIDE", math_("SUBTRACT", es.outputs[0], 0.62), 0.3, clamp=True)
    dust = math_("MULTIPLY", math_("DIVIDE", math_("SUBTRACT", noise.outputs[0], 0.55), 0.12, clamp=True), rim)
    snow = C.linear(C.COLOURS["snow"])
    c = mix(math_("MULTIPLY", dust, 0.75), tint.outputs["Color"], snow)
    lump = N("ShaderNodeTexNoise"); lump.inputs["Scale"].default_value, lump.inputs["Detail"].default_value = 3.0, 4
    link(geo.outputs["Position"], lump.inputs["Vector"])
    shade = math_("MULTIPLY", math_("DIVIDE", math_("SUBTRACT", 0.62, lump.outputs[0]), 0.3, clamp=True), edge.outputs["Alpha"])
    c = mix(math_("MULTIPLY", shade, 0.8), c, C.linear(C.COLOURS["snowShade"]))
    c = mix(line, c, C.linear(C.COLOURS["cream"]))
    c = mix(math_("MULTIPLY", core, fill.outputs["Alpha"]), c, fill.outputs["Color"])
    bsdf, out = N("ShaderNodeBsdfPrincipled"), N("ShaderNodeOutputMaterial")
    link(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.42
    topface = math_("GREATER_THAN", sep.outputs[0], -8.0)                         # gloss on the shoulder only: a low sun straight ahead (zone 3) washes the letters out on glossy tops
    link(math_("SUBTRACT", 0.4, math_("MULTIPLY", topface, 0.36)), bsdf.inputs["Specular IOR Level"])
    bump = N("ShaderNodeBump"); bump.inputs["Distance"].default_value = 0.06
    link(edge.outputs["Alpha"], bump.inputs["Strength"]); link(lump.outputs[0], bump.inputs["Height"]); link(bump.outputs[0], bsdf.inputs["Normal"])
    link(bsdf.outputs[0], out.inputs[0])
    return m


def plane(z, colour, size=400, at=(0, 0)):
    me = bpy.data.meshes.new("plane")
    s = size / 2
    me.from_pydata([(at[0] - s, at[1] - s, z), (at[0] + s, at[1] - s, z), (at[0] + s, at[1] + s, z), (at[0] - s, at[1] + s, z)], [], [(0, 1, 2, 3)])
    m = bpy.data.materials.new("plane"); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*C.linear(S.hexa(colour)), 1)
    b.inputs["Roughness"].default_value = 0.9
    me.materials.append(m)
    ob = bpy.data.objects.new("plane", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def chase(m, u, speed=6.0, fov=None):
    """The player's camera."""
    f = min(max((speed - 6) / 18, 0), 1)
    cam = S.camera(fov or 50 + 10 * f)
    S.look(cam, (-u, m - 6.5 - 2 * f, 3.4 + 0.6 * f), (-u, m + 5.5 + 6.5 * f, 0.0))
    return cam


def main():
    out, _, rest = C.options()
    area = rest[0]
    m, u = float(rest[1]) if len(rest) > 1 else 10.0, float(rest[2]) if len(rest) > 2 else 0.0
    name = rest[3] if len(rest) > 3 else f"preview-floor-{area}"
    speed = float(rest[4]) if len(rest) > 4 else 6.0
    S.gk.reset_scene()
    d = C.read_json(out / f"keys-{area}.json")
    nearest = min(range(d["count"]), key=lambda i: math.hypot(d["m"][i] - m, d["u"][i] - u))
    floor(out, area, (m, u), press=(nearest,))
    light = C.read_json(C.AREAS / f"{'hall' if area == 'plaza' else area}.json")["light"]
    S.stage("hall" if area == "plaza" else area, light["height"], light["turn"])
    plane(-0.12, "snow", at=(0, m))
    if len(rest) > 5:                                                            # close-up: height of the camera above the key
        S.look(S.camera(40), (-u - 1.2, m - 2.6, float(rest[5])), (-u + 0.4, m + 1.2, 0))
    else:
        chase(m, u, speed)
    S.render(out / f"{name}.png", 1600, 720, samples=32)


if __name__ == "__main__":
    main()
