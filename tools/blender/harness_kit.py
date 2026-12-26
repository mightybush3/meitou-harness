"""Shared helpers for the Meitou Harness vehicle meshes (rigid VehicleFramework parts).

Imported by build_wagon.py, build_handcart.py and check_meshes.py, which run inside
headless Blender 3.6 with the Kenshi_IO_Continued add-on (kenshi-blender skill).

Frames
  Game vehicle space (VF USING_FRAMEWORK.md "Good to know"): units of 10 cm, x across
  (+x is the left side facing forward), y up, z forward, origin at the middle of the
  vehicle's physics box. Every coordinate in the build scripts is in this space.
  The add-on writes Blender (bx, by, bz) as Ogre (bx, bz, -by), so a game point
  (x, y, z) is built at Blender (x, -z, y). That is a turn, not a mirror: windings and
  normals stay as they are. Ogre mesh space then equals game vehicle space.

Geometry is made from boxes, beams, rings and cylinders in a bmesh, in game space, then
turned into Blender space once per object (G2B). UVs are box-projected in game space
(tiling textures), and a simple up/down shade goes into vertex colours, which the
materials multiply in ('diffuse vertexcolour').

Materials are new names in our own script meitou_harness.material, written beside the
meshes. They use vanilla textures only (no new texture files).
"""
import math
import os
import sys
import tempfile

sys.path.insert(0, os.environ.get("KENSHI_BLENDER_SCRIPTS") or os.path.expanduser("~/.claude/skills/kenshi-blender/scripts"))
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import kenshi_bridge as kb  # noqa: E402

PREFIX = "meitou_harness"
MATERIAL_FILE = PREFIX + ".material"

# name -> (diffuse, normal or None, UV tiles per game unit). All textures are vanilla
# (paths under Kenshi/data are listed for the check script; the game resolves bare names).
MATERIALS = {
    "MeitouHarnessTimber": ("OldTimber_DIF.dds", "OldTimber_NML.dds", 0.08),
    "MeitouHarnessCanvas": ("Tiling_Cloth_diffuse.dds", "Tiling_Cloth_normal.dds", 0.06),
    "MeitouHarnessIron": ("basicGate.dds", "basicGate_n.dds", 0.10),
    "MeitouHarnessLeather": ("Leatheresque_DIF.dds", "Leatheresque_NML.dds", 0.15),
}
TEXTURE_PATHS = {   # relative to Kenshi/data, for the check script only
    "OldTimber_DIF.dds": "newland/Assets/Buildings/OldTimber_DIF.dds",
    "OldTimber_NML.dds": "newland/Assets/Buildings/OldTimber_NML.dds",
    "Tiling_Cloth_diffuse.dds": "buildings/materials/Tiling_Cloth_diffuse.dds",
    "Tiling_Cloth_normal.dds": "buildings/materials/Tiling_Cloth_normal.dds",
    "basicGate.dds": "buildings/materials/basicGate.dds",
    "basicGate_n.dds": "buildings/materials/basicGate_n.dds",
    "Leatheresque_DIF.dds": "buildings/materials/Leatheresque_DIF.dds",
    "Leatheresque_NML.dds": "buildings/materials/Leatheresque_NML.dds",
}
TIMBER, CANVAS, IRON, LEATHER = MATERIALS

# Game (x, y, z) -> Blender (x, -z, y)
G2B = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def g2b(p):
    return (G2B @ Vector((p[0], p[1], p[2], 1.0))).to_3d()


def b2g(v):
    return Vector((v[0], v[2], -v[1]))


def args(n, doc):
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(a) < n:
        print(doc)
        sys.exit(2)
    return a


def start():
    """Empty scene; converter logs go to a temp folder, not the repo."""
    kb.clear_scene()
    os.chdir(tempfile.mkdtemp(prefix="meitou_harness_"))


def material(name):
    m = bpy.data.materials.get(name)
    return m if m else bpy.data.materials.new(name)


# ---- a Part is a bmesh being filled in game space, one per output object -------------

class Part:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []          # material names, index = slot
        self.mat_layer = None

    def _slot(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def _tag(self, faces, mat):
        s = self._slot(mat)
        for f in faces:
            f.material_index = s

    def box(self, lo, hi, mat):
        """Axis-aligned box between game corners lo and hi."""
        c = [(a + b) / 2 for a, b in zip(lo, hi)]
        s = [abs(b - a) for a, b in zip(lo, hi)]
        self.oriented_box(c, s, Matrix.Identity(3), mat)

    def oriented_box(self, centre, size, axes, mat):
        """Box of size (along the columns of axes) at centre, game space."""
        geom = bmesh.ops.create_cube(self.bm, size=1.0)
        m = axes.to_4x4()
        for v in geom["verts"]:
            local = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
            v.co = Vector(centre) + m.to_3x3() @ local
        faces = {f for v in geom["verts"] for f in v.link_faces}
        self._tag(faces, mat)

    def beam(self, a, b, sect, mat, up=(0, 1, 0)):
        """Square (or (w, h)) beam from a to b, game space."""
        a, b = Vector(a), Vector(b)
        d = b - a
        z = d.normalized()
        x = Vector(up).cross(z)
        if x.length < 1e-6:
            x = Vector((1, 0, 0)).cross(z)
        x.normalize()
        y = z.cross(x)
        w, h = (sect, sect) if not isinstance(sect, (tuple, list)) else sect
        self.oriented_box((a + b) / 2, (w, h, d.length), Matrix((x, y, z)).transposed(), mat)

    def polyline(self, pts, sect, mat, up=(0, 1, 0)):
        """Beams along a list of points, each joint overlapped by half a section."""
        for a, b in zip(pts, pts[1:]):
            a, b = Vector(a), Vector(b)
            d = (b - a).normalized() * (sect if not isinstance(sect, (tuple, list)) else max(sect)) * 0.5
            self.beam(a - d, b + d, sect, mat, up)

    def cylinder_x(self, centre, radius, length, seg, mat):
        """Capped cylinder, axis along game x."""
        geom = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=seg,
                                     radius1=radius, radius2=radius, depth=length)
        rot = Matrix.Rotation(math.radians(90), 3, "Y")      # local z (axis) -> x
        for v in geom["verts"]:
            v.co = Vector(centre) + rot @ v.co
        faces = {f for v in geom["verts"] for f in v.link_faces}
        self._tag(faces, mat)

    def ring_x(self, centre, r_in, r_out, width, seg, mat):
        """Ring (rectangular section) around the game x axis."""
        cx, cy, cz = centre
        rows = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            ca, sa = math.cos(a), math.sin(a)
            rows.append([self.bm.verts.new((cx + dx, cy + r * sa, cz + r * ca))
                         for r, dx in ((r_out, -width / 2), (r_out, width / 2),
                                       (r_in, width / 2), (r_in, -width / 2))])
        faces = []
        for i in range(seg):
            p, q = rows[i], rows[(i + 1) % seg]
            for k in range(4):
                k2 = (k + 1) % 4
                faces.append(self.bm.faces.new((p[k], p[k2], q[k2], q[k])))
        self._tag(faces, mat)

    def arch_shell(self, z0, z1, half_w, y_base, y_spring, rise, seg, thick, mat):
        """Canvas cover over z0..z1: vertical walls from y_base to y_spring at +-half_w,
        then a half ellipse of rise; a closed solid shell thick deep (inner face visible
        from inside, so the open ends do not show through a one-sided material)."""
        prof = [(half_w, y_base)]
        for k in range(seg + 1):
            a = math.pi * k / seg
            prof.append((half_w * math.cos(a), y_spring + rise * math.sin(a)))
        prof.append((-half_w, y_base))

        def inset(i):
            # point i moved inward by thick (normal of the profile, rough)
            x, y = prof[i]
            if i in (0, len(prof) - 1):
                return (x - math.copysign(thick, x), y)
            a = math.pi * (i - 1) / seg
            nx, ny = math.cos(a) / half_w, math.sin(a) / rise
            ln = math.hypot(nx, ny)
            return (x - thick * nx / ln, y - thick * ny / ln)

        n = len(prof)
        outer = [[self.bm.verts.new((x, y, z)) for x, y in prof] for z in (z0, z1)]
        inner = [[self.bm.verts.new((*inset(i), z)) for i in range(n)] for z in (z0, z1)]
        faces = []
        for i in range(n - 1):
            faces.append(self.bm.faces.new((outer[0][i], outer[0][i + 1], outer[1][i + 1], outer[1][i])))
            faces.append(self.bm.faces.new((inner[0][i], inner[1][i], inner[1][i + 1], inner[0][i + 1])))
            for e in (0, 1):   # end caps (the shell's edges at z0 and z1)
                faces.append(self.bm.faces.new((outer[e][i], inner[e][i], inner[e][i + 1], outer[e][i + 1])))
        # bottom edges of the two walls
        faces.append(self.bm.faces.new((outer[0][0], outer[1][0], inner[1][0], inner[0][0])))
        faces.append(self.bm.faces.new((outer[0][n - 1], inner[0][n - 1], inner[1][n - 1], outer[1][n - 1])))
        self._tag(faces, mat)

    # ---- finish --------------------------------------------------------------------

    def to_object(self):
        """Fix normals, UVs and shade in game space, then turn into a Blender object."""
        bm = self.bm
        # No remove_doubles: parts are separate closed solids, and welding two that touch
        # at a corner would break the per-solid normal fix below.
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.normal_update()
        uv = bm.loops.layers.uv.new("UVMap")
        col = bm.loops.layers.color.new("Col")
        for f in bm.faces:
            n = f.normal
            tile = MATERIALS[self.mats[f.material_index]][2]
            ax = max(range(3), key=lambda i: abs(n[i]))
            u_i, v_i = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[ax]
            shade = 0.62 + 0.38 * (0.5 + 0.5 * n.y)
            for lp in f.loops:
                co = lp.vert.co
                lp[uv].uv = (co[u_i] * tile, co[v_i] * tile)
                lp[col] = (shade, shade, shade, 1.0)
        bm.transform(G2B)
        bm.normal_update()
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(material(m))
        for p in me.polygons:
            p.use_smooth = False
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def game_bounds(ob):
    ws = [b2g(ob.matrix_world @ v.co) for v in ob.data.vertices]
    lo = Vector([min(w[i] for w in ws) for i in range(3)])
    hi = Vector([max(w[i] for w in ws) for i in range(3)])
    return lo, hi


def fmt(v):
    return "(" + ", ".join(f"{c:.2f}" for c in v) + ")"


def export(path, objects):
    """Export the objects as one .mesh (copies joined, one submesh per material), with
    vertex colours and tangents. Retries with the 1.10 converter like the bridge."""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    copies = []
    for o in objects:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.scene.collection.objects.link(c)
        c.select_set(True)
        copies.append(c)
    bpy.context.view_layer.objects.active = copies[0]
    if len(copies) > 1:
        bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = os.path.splitext(os.path.basename(path))[0]
    kb.merge_duplicate_materials(joined)
    n_tris = tris(joined)
    # The add-on writes ONE submesh per selected object, named after that object's last
    # material slot (OgreExport.bCollectMeshData). So split by material, one object per
    # material with only its own slot, and export them all together.
    bpy.ops.object.select_all(action="DESELECT")
    joined.select_set(True)
    bpy.context.view_layer.objects.active = joined
    if len(joined.data.materials) > 1:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.separate(type="MATERIAL")
        bpy.ops.object.mode_set(mode="OBJECT")
    pieces = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    for o in pieces:
        bpy.context.view_layer.objects.active = o
        used = {p.material_index for p in o.data.polygons}
        for i in sorted(set(range(len(o.data.materials))) - used, reverse=True):
            o.active_material_index = i
            with bpy.context.temp_override(object=o):
                bpy.ops.object.material_slot_remove()
        if o.data.vertex_colors:
            o.data.vertex_colors.active = o.data.vertex_colors[0]
    bpy.ops.object.select_all(action="DESELECT")
    for o in pieces:
        o.select_set(True)
    bpy.context.view_layer.objects.active = pieces[0]
    tried = []
    try:
        for conv in (kb.CONVERTER, kb.CONVERTER_COMPAT):
            if os.path.exists(path):
                os.remove(path)
            op = kb._Op()
            kb.OgreExport.save(op, bpy.context, filepath=path, xml_converter=conv, keep_xml=False,
                               export_tangents=True, export_colour=True, apply_transform=True,
                               apply_modifiers=True, export_materials=False)
            tried.append((os.path.basename(os.path.dirname(conv)), op.messages))
            if os.path.isfile(path) and not any(k == "ERROR" for k, _ in op.messages):
                with open(path, "rb") as f:
                    head = f.read(40)
                ver = head[2:head.index(b"]") + 1].decode("ascii", "replace") if b"]" in head else "?"
                print(f"EXPORT {os.path.basename(path)}: {os.path.getsize(path)} bytes, {ver}, "
                      f"converter {tried[-1][0]}, {n_tris} tris, submeshes "
                      f"{[(o.data.materials[0].name, tris(o)) for o in pieces]}")
                return path
        raise RuntimeError(f"export failed: {tried}")
    finally:
        for o in pieces:
            bpy.data.objects.remove(o, do_unlink=True)


def write_material_script(out_dir):
    """meitou_harness.material: one pass per material, diffuse x vertex colour, vanilla
    textures by bare name (the same layout as the game's and VF mods' scripts)."""
    lines = ["// Meitou Harness materials. Generated by tools/blender/harness_kit.py; do not edit.",
             "// Vanilla Kenshi textures only."]
    for name, (dif, nml, _tile) in MATERIALS.items():
        lines += [f"material {name}", "{", "    technique", "    {", "        pass", "        {",
                  "            diffuse vertexcolour",
                  "            texture_unit diffuse", "            {", f"                texture {dif}", "            }"]
        if nml:
            lines += ["            texture_unit normal", "            {", f"                texture {nml}", "            }"]
        lines += ["        }", "    }", "}", ""]
    path = os.path.join(out_dir, MATERIAL_FILE)
    with open(path, "w", newline="\n") as f:
        f.write("\n".join(lines))
    print(f"WROTE {path}")
    return path


def spoked_wheel(name, radius, width, spokes, seg):
    """A cart wheel: iron tyre, timber felloe, spokes and hub; axle along x, hub centre at
    the origin, symmetric in x (so VF's Mirrored makes no difference)."""
    p = Part(name)
    tyre = 0.32
    felloe = max(0.55, radius * 0.13)
    hub_r = max(0.7, radius * 0.18)
    p.ring_x((0, 0, 0), radius - tyre, radius, width, seg, IRON)
    p.ring_x((0, 0, 0), radius - tyre - felloe, radius - tyre + 0.02, width * 0.85, seg, TIMBER)
    p.cylinder_x((0, 0, 0), hub_r, width * 1.7, 10, TIMBER)
    p.cylinder_x((0, 0, 0), hub_r * 0.55, width * 2.1, 8, IRON)       # axle cap through the hub
    for i in range(spokes):
        a = 2 * math.pi * (i + 0.5) / spokes
        d = Vector((0, math.sin(a), math.cos(a)))
        p.beam(d * (hub_r * 0.8), d * (radius - tyre - felloe + 0.15), (0.32, 0.42), TIMBER, up=(1, 0, 0))
    return p.to_object()
