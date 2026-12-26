"""What the art scripts need inside Blender: low-poly shapes with vertex colours, the FBX writer, the reader for the checks, and preview renders.

Space. Shapes are authored in the axes of the FBX file, called F space in the kit's generators (asset-library/sources/blender/gk_char_common.py,
which this module reuses): F x = left of a thing that faces forward, F y = up, F z = forward, right-handed, metres. Unity mirrors x while it reads the
file, so Unity (x, y, z) = (-F x, F y, F z): forward is +Z, no object is turned or scaled. A shape that is the same on both sides needs no thought.
Design kit space (Blender: z up, a runner faces -y): F = (x, z, -y).

Colours are vertex colours in sRGB bytes, layer "Col", one colour a face corner. Alpha as in SR/VertexLit: 1 = lit surface, 0 = glows by itself;
in SR/Snow alpha 1 = snow. The builders take glow = 1 - alpha.
UV0 carries data for the shaders: x = sway weight or slot number, y = free. There are no textures and no material settings in a file.
"""
import math
import os
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

GK = C.REPO / "asset-library" / "sources" / "blender"
sys.path.insert(0, str(GK))
import gk_char_common as gk  # noqa: E402

gk.FBX_SETTINGS["colors_type"] = "SRGB"                         # the kit writes no colours; ours live in them
BLENDER = ".".join(str(n) for n in bpy.app.version)
FREE_GB = 6.0


def start(script, scene="Scene"):
    """Fixed hash seed (the FBX writer walks over sets), disk check, empty scene."""
    gk.restart_with_fixed_hash_seed(script)
    st = os.statvfs(str(C.PROJECT))
    if st.f_bavail * st.f_frsize < FREE_GB * 1e9:
        sys.exit("less than 6 GB of disk space free: stop")
    return gk.reset_scene(scene)


def hexa(name, table=C.colour_table()):
    return name if name.startswith("#") else table[name]


# ---------------------------------------------------------------- shapes

class Mesh:
    """A growing list of points, triangles and corner colours in F space. Every builder returns the numbers of the points it added.

    smooth groups: triangles that share points are shaded smooth; a shape that wants a hard edge adds its points twice (see split).
    """

    def __init__(self):
        self.p, self.t, self.c, self.uv, self.w = [], [], [], [], []   # points; triangles; colour name and glow of each triangle; uv of each point; weights of each point
        self.slot, self.s = -1.0, []                            # number of the colour slot that new triangles belong to (UV0.x), and that of each triangle
        self.morph = {}                                         # shape key: {point: place}
        self.stack = [Matrix.Identity(4)]
        self.pc = None                                          # colours by point, instead of by triangle (snow)
        self.bones = None
        self.data = (0.0, 0.0)

    # ---- placing
    def push(self, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
        """Everything added until pop() is scaled, turned (degrees round x, then y, then z of F space) and moved."""
        r = Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ Matrix.Rotation(math.radians(rot[1]), 4, "Y") @ Matrix.Rotation(math.radians(rot[0]), 4, "X")
        s = Matrix.Diagonal((*((scale,) * 3 if isinstance(scale, (int, float)) else scale), 1))
        self.stack.append(self.stack[-1] @ Matrix.Translation(loc) @ r @ s)
        return self

    def pop(self):
        self.stack.pop()

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.pop()

    def point(self, x, y, z):
        q = self.stack[-1] @ Vector((x, y, z))
        self.p.append((q.x, q.y, q.z)); self.uv.append(self.data); self.w.append(self.bones(q) if callable(self.bones) else self.bones)
        return len(self.p) - 1

    def key(self, name, i, x, y, z):
        """Place of point i when shape key `name` is fully on."""
        q = self.stack[-1] @ Vector((x, y, z))
        self.morph.setdefault(name, {})[i] = (q.x, q.y, q.z)

    def tri(self, a, b, c, colour, glow=0.0):
        """Counter-clockwise seen from outside (right-handed); a mirroring scale turns the triangle round."""
        if self.stack[-1].determinant() < 0:
            b, c = c, b
        self.t.append((a, b, c)); self.c.append((hexa(colour), glow)); self.s.append(self.slot)

    def quad(self, a, b, c, d, colour, glow=0.0):
        self.tri(a, b, c, colour, glow); self.tri(a, c, d, colour, glow)

    # ---- building blocks
    def loops(self, rings, colours, closed=True, caps=(None, None), glow=0.0):
        """Skin over rings of points (lists of numbers, counter-clockwise seen from the end). colours: one a band, or one for all."""
        n = len(rings[0])
        for k in range(len(rings) - 1):
            col = colours if isinstance(colours, str) else colours[k]
            a, b = rings[k], rings[k + 1]
            for i in range(n if closed else n - 1):
                j = (i + 1) % n
                if a[i] == a[j]:
                    self.tri(a[i], b[j], b[i], col, glow)
                elif b[i] == b[j]:
                    self.tri(a[i], a[j], b[i], col, glow)
                else:
                    self.quad(a[i], a[j], b[j], b[i], col, glow)
        for ring, col, flip in ((rings[0], caps[0], True), (rings[-1], caps[1], False)):
            if col:
                self.fan(ring, col, flip, glow)

    def fan(self, ring, colour, flip=False, glow=0.0, own=True):
        """Close a ring with a flat face; own: the face gets points of its own, so its edge stays sharp."""
        if own:
            inv = self.stack[-1].inverted()
            old, ring = ring, [self.point(*(inv @ Vector(self.p[i]))) for i in ring]
            for i, k in zip(ring, old):                         # the copies move and shine as their originals
                self.w[i], self.uv[i] = self.w[k], self.uv[k]
                for places in self.morph.values():
                    if k in places:
                        places[i] = places[k]
        n = len(ring)
        # a strip instead of a fan from one corner: rounder shading, no long thin triangles
        lo, hi, flat = 0, n - 1, []
        while hi - lo > 1:
            flat.append((ring[lo], ring[lo + 1], ring[hi])); lo += 1
            if hi - lo > 1:
                flat.append((ring[lo], ring[hi - 1], ring[hi])); hi -= 1
        for a, b, c in flat:
            self.tri(*((a, c, b) if flip else (a, b, c)), colour, glow)

    def lathe(self, profile, segs, colours, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), glow=0.0, start=0.0):
        """Turn [(radius, height)] round the y axis, lowest first. Radius 0 closes the shape with one point; a repeated pair makes a sharp edge."""
        with self.push(loc, rot, scale):
            rings, bands, prev = [], [], None
            cols = [colours] * (len(profile) - 1) if isinstance(colours, str) else colours
            for k, (r, h) in enumerate(profile):
                if r < 1e-6:
                    c = self.point(0, h, 0)
                    ring = [c] * segs
                else:
                    ring = [self.point(r * math.sin(2 * math.pi * (i + start) / segs), h, r * math.cos(2 * math.pi * (i + start) / segs)) for i in range(segs)]
                if prev is not None and math.hypot(r - prev[0], h - prev[1]) > 1e-6:
                    rings.append((bands[-1], ring)); self._band(bands[-1], ring, cols[k - 1], glow)
                bands.append(ring); prev = (r, h)
        return bands

    def _band(self, a, b, col, glow):
        n = len(a)
        for i in range(n):
            j = (i + 1) % n
            if a[i] == a[j] and b[i] == b[j]:
                continue
            if a[i] == a[j]:
                self.tri(a[i], b[j], b[i], col, glow)
            elif b[i] == b[j]:
                self.tri(a[i], a[j], b[i], col, glow)
            else:
                self.quad(a[i], a[j], b[j], b[i], col, glow)

    def ball(self, r, loc=(0, 0, 0), colour="white", segs=8, rings=5, scale=(1, 1, 1), rot=(0, 0, 0), low=-90.0, high=90.0, glow=0.0):
        """Sphere or a slice of one between two heights in degrees; closed at a pole only."""
        prof = []
        for i in range(rings + 1):
            a = math.radians(low + (high - low) * i / rings)
            prof.append((0.0 if abs(abs(math.degrees(a)) - 90) < 1e-6 else r * math.cos(a), r * math.sin(a)))
        return self.lathe(prof, segs, colour, loc, rot, scale, glow)

    def box(self, size, loc=(0, 0, 0), colour="white", bevel=0.0, rot=(0, 0, 0), top=None, bottom=True, taper=1.0, glow=0.0, edge=None):
        """Box with cut corners round its height (bevel) and a bevelled top edge (edge, normally as bevel); 44 triangles, or 12 without bevel. top: colour of the upper face and bevel."""
        x, y, z = (s / 2 for s in size)
        with self.push(loc, rot):
            if bevel <= 0:
                for f in (((-x, -y, z), (x, -y, z), (x * taper, y, z * taper), (-x * taper, y, z * taper)), ((x, -y, -z), (-x, -y, -z), (-x * taper, y, -z * taper), (x * taper, y, -z * taper)),
                          ((x, -y, z), (x, -y, -z), (x * taper, y, -z * taper), (x * taper, y, z * taper)), ((-x, -y, -z), (-x, -y, z), (-x * taper, y, z * taper), (-x * taper, y, -z * taper)),
                          ((-x * taper, y, z * taper), (x * taper, y, z * taper), (x * taper, y, -z * taper), (-x * taper, y, -z * taper)), ((-x, -y, -z), (x, -y, -z), (x, -y, z), (-x, -y, z))):
                    if f[0][1] < 0 and all(q[1] < 0 for q in f) and not bottom:
                        continue
                    q = [self.point(*v) for v in f]
                    self.quad(*q, top if top and all(v[1] > 0 for v in f) else colour, glow)
                return
            b = min(bevel, x * 0.98, z * 0.98)
            e = min(bevel if edge is None else edge, y * 0.9)
            outline = lambda i, h, t: [(sx * (x * t - i) - (sx * (b - i) if k else 0) * 1.0, h, sz * (z * t - i) - (0 if k else sz * (b - i))) for sx, sz, k in
                                       ((1, 1, 1), (-1, 1, 1), (-1, 1, 0), (-1, -1, 0), (-1, -1, 1), (1, -1, 1), (1, -1, 0), (1, 1, 0))][::-1]
            low = [self.point(*q) for q in outline(0.0, -y, 1.0)]
            high = [self.point(*q) for q in outline(0.0, y - e, taper)]
            rim = [self.point(*q) for q in outline(e * 0.9, y, taper)]
            self.loops([low, high], colour, glow=glow)
            self.loops([high, rim], top or colour, glow=glow)
            self.fan(rim, top or colour, glow=glow, own=False)
            if bottom:
                self.fan(low, colour, flip=True, glow=glow)

    def tube(self, pts, r, colour, segs=6, closed=False, caps=True, glow=0.0, flat=1.0, up=(0, 1, 0)):
        """Round bar along points. r: one radius or one a point. flat: height of the section against its width."""
        P = [Vector(q) for q in pts]
        n, rings = len(P), []
        ref = Vector(up)
        for i, q in enumerate(P):
            a = P[(i - 1) % n] if closed or i else q
            b = P[(i + 1) % n] if closed or i < n - 1 else q
            d = (b - a).normalized()
            side = d.cross(ref)
            if side.length < 1e-3:
                side = d.cross(Vector((0, 0, 1)))
            side.normalize()
            top = side.cross(d).normalized()
            rr = r[i] if isinstance(r, (list, tuple)) else r
            if rr < 1e-6:
                rings.append([self.point(*q)] * segs)
            else:
                rings.append([self.point(*(q + side * (rr * math.cos(2 * math.pi * k / segs)) + top * (rr * flat * math.sin(2 * math.pi * k / segs)))) for k in range(segs)])
        if closed:
            rings.append(rings[0])
        cols = colour
        for k in range(len(rings) - 1):
            self._band(rings[k + 1], rings[k], cols if isinstance(cols, str) else cols[k], glow)
        if caps and not closed:
            if len(set(rings[0])) > 1:
                self.fan(rings[0], cols if isinstance(cols, str) else cols[0], glow=glow, own=False)
            if len(set(rings[-1])) > 1:
                self.fan(rings[-1], cols if isinstance(cols, str) else cols[-1], flip=True, glow=glow, own=False)
        return rings

    def torus(self, major, minor, colour, loc=(0, 0, 0), rot=(0, 0, 0), segs=12, sides=5, scale=(1, 1, 1), arc=360.0, glow=0.0, flat=1.0):
        """Ring in the x-z plane round y."""
        with self.push(loc, rot, scale):
            whole = arc >= 360
            n = segs if whole else segs + 1
            pts = [(major * math.sin(math.radians(arc * i / segs)), 0, major * math.cos(math.radians(arc * i / segs))) for i in range(n)]
            return self.tube(pts, minor, colour, sides, closed=whole, glow=glow, flat=flat)

    def plate(self, outline, thick, colour, side=None, loc=(0, 0, 0), rot=(0, 0, 0), back=True, glow=0.0):
        """Flat shape from an outline [(x, y)], counter-clockwise from the front (+z), with a rim. Convex or star-shaped round its middle."""
        with self.push(loc, rot):
            h = thick / 2
            f = [self.point(x, y, h) for x, y in outline]
            self._poly(f, colour, False, glow)
            if back:
                b = [self.point(x, y, -h) for x, y in outline]
                self._poly(b, colour, True, glow)
            if side:
                f2, b2 = [self.point(x, y, h) for x, y in outline], [self.point(x, y, -h) for x, y in outline]
                self.loops([b2, f2], side, glow=glow)

    def _poly(self, ring, colour, flip, glow):
        """Ear clipping in the plane of the points (needed for shapes that are not convex)."""
        pts = [Vector(self.p[i]) for i in ring]
        inv = self.stack[-1].inverted()
        flat = [((inv @ q).x, (inv @ q).y) for q in pts]
        idx = list(range(len(ring)))
        cross = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        guard = 0
        while len(idx) > 3 and guard < 4000:
            guard += 1
            for k in range(len(idx)):
                a, b, c = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
                if cross(flat[a], flat[b], flat[c]) <= 1e-9:
                    continue
                if any(cross(flat[a], flat[b], flat[q]) >= 0 and cross(flat[b], flat[c], flat[q]) >= 0 and cross(flat[c], flat[a], flat[q]) >= 0 for q in idx if q not in (a, b, c)):
                    continue
                self.tri(*((ring[a], ring[c], ring[b]) if flip else (ring[a], ring[b], ring[c])), colour, glow)
                idx.pop(k)
                break
            else:
                raise ValueError("outline crosses itself or runs clockwise")
        a, b, c = idx
        self.tri(*((ring[a], ring[c], ring[b]) if flip else (ring[a], ring[b], ring[c])), colour, glow)

    # ---- finishing
    def object(self, name, material="sr-vertex", sharp=None, rig=None):
        """Blender object with corner colours and smooth normals. sharp: angle in degrees above which an edge stays hard."""
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.p, [], self.t)
        me.update()
        if material not in bpy.data.materials:
            bpy.data.materials.new(material).use_nodes = False
        me.materials.append(bpy.data.materials[material])
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        vals = np.zeros((len(self.t) * 3, 4))
        for i, (h, g) in enumerate(self.c):
            vals[3 * i:3 * i + 3] = (*(v / 255 for v in C.rgb(h)), 1 - g)
            if self.pc:
                for k, q in enumerate(self.t[i]):
                    vals[3 * i + k, :3] = [v / 255 for v in C.rgb(self.pc[q])]
        col.data.foreach_set("color_srgb", vals.ravel())
        uv = me.uv_layers.new(name="UVMap")
        loops = np.array([self.uv[i] if q < 0 else (q, 0.0) for t, q in zip(self.t, self.s) for i in t], dtype=float)
        uv.data.foreach_set("uv", loops.ravel())
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        if sharp is not None:
            me.set_sharp_from_angle(angle=math.radians(sharp))
        if me.validate():
            raise ValueError(f"{name}: Blender had to repair the mesh")
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        if rig:
            for w in sorted({b for q in self.w for b in q}):
                ob.vertex_groups.new(name=w)
            for i, q in enumerate(self.w):
                for b, w in sorted(q.items()):
                    ob.vertex_groups[b].add([i], w, "REPLACE")
            mod = ob.modifiers.new("Armature", "ARMATURE")
            mod.object, mod.use_vertex_groups = rig, True
        if self.morph:
            ob.shape_key_add(name="Basis", from_mix=False)
            for key in sorted(self.morph):
                k = ob.shape_key_add(name=key, from_mix=False)
                k.value = 0.0
                for i, q in self.morph[key].items():
                    k.data[i].co = q
        return ob

    def count(self):
        return len(self.t)


# ---------------------------------------------------------------- files

def export(path, anim=False, kinds=("MESH",)):
    """Write the scene to one FBX, with colours, without textures and without a path inside."""
    return gk.export_fbx(str(path), kinds, anim)


def common_checks(path, limit_kb=None, colours=True, want_triangles=None, bones=False):
    """Checks that hold for every FBX of ours. Leaves the re-imported scene open. Returns (faults, {object: triangles})."""
    bad, path = [], Path(path)
    info = gk.read_fbx_nodes(str(path))
    if abs(info.get("UnitScaleFactor", 0) - 100) > 1e-6 or info["textures"]:
        bad.append(f"{path.name}: unit scale {info.get('UnitScaleFactor')}, textures {info['textures']}")
    for node in info["nodes"]:
        if node["type"] in ("Mesh", "Null") and (any(abs(v) > 1e-5 for v in node["rotation"] + node["pre_rotation"]) or any(abs(v - 1) > 1e-5 for v in node["scaling"])):
            bad.append(f"{path.name}: {node['name']} is turned or scaled in the file")
    if limit_kb and path.stat().st_size > limit_kb * 1024:
        bad.append(f"{path.name}: {path.stat().st_size / 1024:.0f} KB, allowed {limit_kb}")
    gk.reset_scene()
    gk.import_fbx(str(path))
    tris = {}
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        me = ob.data
        tris[ob.name] = len(me.polygons)
        if any(len(q.vertices) != 3 for q in me.polygons):
            bad.append(f"{path.name}: {ob.name} has a face that is no triangle")
        thin = sum(1 for q in me.polygons if q.area < 1e-8)
        if thin:
            bad.append(f"{path.name}: {ob.name} has {thin} triangles without area")
        if colours and not me.color_attributes:
            bad.append(f"{path.name}: {ob.name} came back without vertex colours")
    if want_triangles:
        for name, most in want_triangles.items():
            if name not in tris or tris[name] > most:
                bad.append(f"{path.name}: {name} has {tris.get(name)} triangles, allowed {most}")
    return bad, tris


def twice(make, path):
    """Run make(path) two times; returns a fault when the bytes differ."""
    make(path)
    first = Path(path).read_bytes()
    make(path)
    return [] if Path(path).read_bytes() == first else [f"{Path(path).name}: a second run gives other bytes"]


# ---------------------------------------------------------------- previews (never shipped)

def preview_materials():
    """Material that shows "Col" as diffuse colour and its alpha as light of its own."""
    m = bpy.data.materials.get("preview") or bpy.data.materials.new("preview")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out, bsdf = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeBsdfPrincipled")
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(col.outputs["Color"], bsdf.inputs["Emission Color"])
    dark = nt.nodes.new("ShaderNodeMath"); dark.operation = "SUBTRACT"; dark.inputs[0].default_value = 1.0
    nt.links.new(col.outputs["Alpha"], dark.inputs[1]); nt.links.new(dark.outputs[0], bsdf.inputs["Emission Strength"])
    bsdf.inputs["Roughness"].default_value = 0.6
    bsdf.inputs["Specular IOR Level"].default_value = 0.25
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return m


def look(cam, pos, target):
    cam.location = pos
    cam.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()


def stage(light="hall", height=50.0, turn=-127.0, sky=None, ground=True):
    """Blender z-up scene with the light of an area: one sun, ambient light from the sky, gradient sky behind. Adds no camera."""
    scene = bpy.context.scene
    lamp = next(q for q in C.palette()["lights"] if q["id"] == light)
    data = bpy.data.lights.new("sun", "SUN")
    data.color, data.energy, data.angle = C.linear(lamp["sun"]), math.pi * lamp["sunStrength"], math.radians(1.5)
    ob = bpy.data.objects.new("sun", data)
    e, t = math.radians(height), math.radians(turn)
    towards = Vector((-math.sin(t) * math.cos(e), math.cos(t) * math.cos(e), math.sin(e)))      # turn: from straight ahead (+y), plus to the left (-x)
    ob.rotation_euler = towards.to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(ob)
    w = bpy.data.worlds.new("sky")
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out, mix_, path = nt.nodes.new("ShaderNodeOutputWorld"), nt.nodes.new("ShaderNodeMixShader"), nt.nodes.new("ShaderNodeLightPath")
    amb, back = nt.nodes.new("ShaderNodeBackground"), nt.nodes.new("ShaderNodeBackground")
    geo, sep, ramp = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(geo.outputs["Incoming"], sep.inputs[0])
    flip = nt.nodes.new("ShaderNodeMath"); flip.operation = "MULTIPLY_ADD"; flip.inputs[1].default_value = -0.5; flip.inputs[2].default_value = 0.5
    nt.links.new(sep.outputs["Z"], flip.inputs[0]); nt.links.new(flip.outputs[0], ramp.inputs[0])
    for node, stops in ((ramp, ((0.49, lamp["ambientDown"]), (0.51, lamp["ambientUp"]))),):
        el = node.color_ramp.elements
        for k, (at, h) in enumerate(stops):
            el[k].position, el[k].color = at, (*C.linear(h), 1)
    nt.links.new(ramp.outputs[0], amb.inputs[0])
    sk = nt.nodes.new("ShaderNodeValToRGB")
    el = sk.color_ramp.elements
    el[0].position, el[0].color = 0.5, (*C.linear(lamp["horizon"]), 1)
    el[1].position, el[1].color = 0.72, (*C.linear(sky or C.read_json(C.AREAS / f"{light}.json")["light"]["sky"]), 1)
    nt.links.new(flip.outputs[0], sk.inputs[0]); nt.links.new(sk.outputs[0], back.inputs[0])
    nt.links.new(path.outputs["Is Camera Ray"], mix_.inputs[0]); nt.links.new(amb.outputs[0], mix_.inputs[1]); nt.links.new(back.outputs[0], mix_.inputs[2])
    nt.links.new(mix_.outputs[0], out.inputs[0])
    scene.world = w
    return ob


def render(path, width, height, samples=32, engine="BLENDER_EEVEE"):
    """Standard view transform, no filmic curve: the picture shows the colours as the game's shaders will."""
    s = bpy.context.scene
    s.render.engine = engine
    if engine == "CYCLES":
        s.cycles.samples = samples
        s.cycles.use_denoising = True
        s.cycles.device = "CPU"
    else:
        s.eevee.taa_render_samples = samples
        for k, v in (("use_shadows", True), ("use_raytracing", False)):
            if hasattr(s.eevee, k):
                setattr(s.eevee, k, v)
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = width, height, 100
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGB"
    s.view_settings.view_transform = "Standard"
    s.view_settings.look = "None"
    s.render.use_stamp = False
    s.render.filepath = str(path)
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.render.render(write_still=True)


def camera(fov=50.0):
    """Camera with a vertical field of view in degrees, as Unity counts it."""
    d = bpy.data.cameras.new("cam")
    d.sensor_fit, d.angle = "VERTICAL", math.radians(fov)
    d.clip_start, d.clip_end = 0.1, 600
    ob = bpy.data.objects.new("cam", d)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.scene.camera = ob
    return ob
