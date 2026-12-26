"""Check the Meitou Harness meshes: re-import every output and measure it.

Run (headless):
  "$BLENDER_EXE" --background --factory-startup \
      --python tools/blender/check_meshes.py -- <meshes dir> <animal dir> [<kenshi data dir>] [<preview dir>]
<animal dir> holds COPIES of pack_beast.mesh and bull.mesh (+ .skeleton) from the game's
data/animal/meshes (never the game folder itself). <kenshi data dir> is only read: it
checks that the material script's textures exist. <preview dir> gets PNG previews.

Checks (each prints PASS or FAIL):
  - every mesh re-imports; triangles, materials and game-space bounds are printed
  - every material used is in meitou_harness.material; its textures exist in the game
  - meshes carry vertex colours (the materials multiply them in)
  - wheels: hub at the origin, axle along x, diameter = 2 x radius
  - bodies: wheels' lowest points on the build's ground height
  - triangle budgets (kenshi-blender skill): wagon 3,000-8,000, hand cart <= 4,000
  - Garru and Bull at the wagon's shaft seat: clearance to the shafts and swingletree
"""
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import harness_kit as hk  # noqa: E402
import kenshi_bridge as kb  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import build_wagon as W  # noqa: E402
import build_handcart as H  # noqa: E402

FAILS = []


def check(ok, what):
    print(("PASS " if ok else "FAIL ") + what)
    if not ok:
        FAILS.append(what)


def load(path):
    """Re-import; the importer makes one object per submesh, so join them for the numbers."""
    objs = [o for o in kb.import_mesh(path) if o.type == "MESH"]
    mats = [m.name for o in objs for m in o.data.materials if m]
    has_col = all(len(o.data.vertex_colors) > 0 or len(o.data.color_attributes) > 0 for o in objs)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    lo, hi = hk.game_bounds(ob)
    print(f"MESH {os.path.basename(path)}: {hk.tris(ob)} tris, {len(objs)} submeshes {mats}, "
          f"bounds {hk.fmt(lo)}..{hk.fmt(hi)}, size {hk.fmt(hi - lo)} units")
    return ob, lo, hi, mats, has_col


def xml_facts(path):
    """Convert a copy of the .mesh to XML with the bundled converter: submeshes, materials,
    vertex buffer attributes (proves colours and tangents are in the file)."""
    tmp = tempfile.mkdtemp(prefix="mh_xml_")
    cp = os.path.join(tmp, os.path.basename(path))
    shutil.copy(path, cp)
    subprocess.run([kb.CONVERTER, cp, cp + ".xml"], cwd=tmp, capture_output=True)
    x = open(cp + ".xml", encoding="utf-8", errors="replace").read()
    subs = re.findall(r'<submesh material="([^"]+)"', x)
    vb = re.findall(r"<vertexbuffer ([^>]*)>", x)
    return subs, vb


def main():
    a = hk.args(2, __doc__)
    mdir, adir = os.path.abspath(a[0]), os.path.abspath(a[1])
    data = a[2] if len(a) > 2 else None
    prev = a[3] if len(a) > 3 else None
    hk.start()

    script = open(os.path.join(mdir, hk.MATERIAL_FILE)).read()
    declared = set(re.findall(r"^material\s+(\S+)", script, re.M))
    textures = set(re.findall(r"^\s*texture\s+(\S+)", script, re.M))
    if data:
        for t in sorted(textures):
            rel = hk.TEXTURE_PATHS.get(t)
            check(rel is not None and os.path.isfile(os.path.join(data, rel)), f"texture {t} exists ({rel})")

    names = {
        "wagon_body": W.NAME + "_body", "wagon_shafts": W.NAME + "_shafts",
        "wagon_rear": W.NAME + "_wheel_rear", "wagon_front": W.NAME + "_wheel_front",
        "cart_body": H.NAME + "_body", "cart_shafts": H.NAME + "_shafts", "cart_wheel": H.NAME + "_wheel",
    }
    m = {}
    for k, n in names.items():
        ob, lo, hi, mats, col = load(os.path.join(mdir, n + ".mesh"))
        m[k] = (ob, lo, hi)
        check(set(mats) <= declared, f"{n}: materials {mats} are declared in {hk.MATERIAL_FILE}")
        check(col, f"{n}: re-import has vertex colours")
        subs, vb = xml_facts(os.path.join(mdir, n + ".mesh"))
        check(sorted(subs) == sorted(set(mats)) and len(subs) == len(set(subs)),
              f"{n}: one submesh per material in the file {subs}")
        check(bool(vb) and all("colours_diffuse=\"true\"" in v and "tangents=\"true\"" in v for v in vb),
              f"{n}: every vertex buffer has colours and tangents")
        ob.hide_render = True

    for k, r, w in (("wagon_rear", W.WHEEL_REAR_R, W.WHEEL_W), ("wagon_front", W.WHEEL_FRONT_R, W.WHEEL_W),
                    ("cart_wheel", H.WHEEL_R, H.WHEEL_W)):
        _, lo, hi = m[k]
        c = (lo + hi) / 2
        size = hi - lo
        check(c.length < 0.05, f"{names[k]}: centre at origin {hk.fmt(c)}")
        check(abs(size.y - 2 * r) < 0.05 and abs(size.z - 2 * r) < 0.05,
              f"{names[k]}: diameter {size.y:.2f} x {size.z:.2f} = 2 x {r}")
        check(size.x < size.y, f"{names[k]}: axle along x (thickness {size.x:.2f} = hub {size.x:.2f}, tyre {w})")
        print(f"SPEC {names[k]} MeshSize: radius {r}, width {w} (hub reaches +-{size.x / 2:.2f})")

    # wheels at their mounts must reach the build's ground height
    for body, ground, wheels in (("wagon", W.GROUND, ((W.REAR_HUB_Y, W.WHEEL_REAR_R), (W.FRONT_HUB_Y, W.WHEEL_FRONT_R))),
                                 ("cart", H.GROUND, ((H.HUB_Y, H.WHEEL_R),))):
        for hub_y, r in wheels:
            check(abs(hub_y - r - ground) < 1e-6, f"{body}: wheel r {r} at hub y {hub_y} stands on ground {ground}")
    _, lo, hi = m["wagon_body"]
    check(lo.y > W.GROUND + 3.0, f"wagon body: lowest point y {lo.y:.2f}, {lo.y - W.GROUND:.2f} over the ground")
    bx = W.BOX
    print(f"INFO wagon body vs physics box {bx}: x {lo.x:.2f}..{hi.x:.2f} (axle ends), "
          f"y {lo.y:.2f}..{hi.y:.2f} (axles and bolsters hang under it), z {lo.z:.2f}..{hi.z:.2f}")
    check(hi.y <= bx[1] / 2 + 0.1, f"wagon body: cover top y {hi.y:.2f} inside the box top {bx[1] / 2}")
    _, lo, hi = m["cart_body"]
    check(lo.y >= H.GROUND + H.LEG_CLEAR - 0.15, f"cart body: lowest point y {lo.y:.2f} (rest legs), "
          f"{lo.y - H.GROUND:.2f} over the ground {H.GROUND}")

    wagon_tris = sum(hk.tris(m[k][0]) for k in ("wagon_body", "wagon_shafts")) + \
        2 * hk.tris(m["wagon_rear"][0]) + 2 * hk.tris(m["wagon_front"][0])
    cart_tris = hk.tris(m["cart_body"][0]) + hk.tris(m["cart_shafts"][0]) + 2 * hk.tris(m["cart_wheel"][0])
    check(3000 <= wagon_tris <= 8000, f"wagon with shafts and 4 wheels: {wagon_tris} tris (budget 3,000-8,000)")
    check(cart_tris <= 4000, f"hand cart with 2 wheels: {cart_tris} tris (budget 1,500-4,000; low end is fine)")

    # animals at the shaft seat: their feet (origin) at SHAFT_SEAT, facing +z
    seat = Vector(W.SHAFT_SEAT)
    segs = [(Vector((sx * x, y, z)), Vector((sx * x2, y2, z2)))
            for sx in (1, -1) for (x, y, z), (x2, y2, z2) in zip(W.SHAFT_PTS, W.SHAFT_PTS[1:])]
    for fname in ("pack_beast.mesh", "bull.mesh"):
        an = [o for o in kb.import_mesh(os.path.join(adir, fname), materials=False) if o.type == "MESH"][0]
        pts = [hk.b2g(an.matrix_world @ v.co) + seat for v in an.data.vertices]
        rear = min(p.z for p in pts)
        widest = max(abs(p.x) for p in pts)
        best = 1e9
        for p in pts:
            for s0, s1 in segs:
                d = s1 - s0
                t = max(0.0, min(1.0, (p - s0).dot(d) / d.length_squared))
                best = min(best, (p - (s0 + d * t)).length - W.SHAFT_T / 2)
        # widest point at the shafts' height band
        band = [abs(p.x) for p in pts if -6.0 <= p.y <= 0.0 and 20.0 <= p.z <= 45.0]
        wband = max(band) if band else 0.0
        print(f"FIT {fname}: rear z {rear:.2f} (swingletree at {W.SWINGLE_Z}), widest |x| {widest:.2f}, "
              f"widest |x| at shaft height {wband:.2f} (shaft inner face {W.SHAFT_X - W.SHAFT_T / 2:.2f}), "
              f"nearest vertex to a shaft {best:.2f} units")
        check(best > 0.3, f"{fname}: bind pose clears the shafts by {best:.2f} units")
        check(rear > W.SWINGLE_Z + 0.35 + 0.5, f"{fname}: rump {rear - W.SWINGLE_Z - 0.35:.2f} units ahead of the swingletree")
        if prev:
            an.location = hk.g2b(seat)
            an.hide_render = False
        else:
            bpy.data.objects.remove(an, do_unlink=True)

    if prev:
        render_previews(prev, m)

    print("CHECK " + ("PASS" if not FAILS else f"FAIL ({len(FAILS)}): " + "; ".join(FAILS)))


def place(ob, game_pos, mirrored=False):
    ob.location = hk.g2b(game_pos)
    if mirrored:
        ob.scale.x = -1


def render_previews(prev, m):
    """Workbench previews: assembled wagon with a Garru and a Bull in the shafts, and the
    hand cart. Dropped duplicates of the wheels at their mounts."""
    os.makedirs(prev, exist_ok=True)
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_WORKBENCH"
    scn.display.shading.light = "STUDIO"
    scn.display.shading.color_type = "MATERIAL"
    scn.render.resolution_x, scn.render.resolution_y = 1200, 800
    mats = {"MeitouHarnessTimber": (0.45, 0.30, 0.18, 1), "MeitouHarnessCanvas": (0.80, 0.74, 0.60, 1),
            "MeitouHarnessIron": (0.22, 0.22, 0.24, 1), "MeitouHarnessLeather": (0.35, 0.18, 0.10, 1)}
    for n, c in mats.items():
        if n in bpy.data.materials:
            bpy.data.materials[n].diffuse_color = c
    animals = [o for o in bpy.data.objects if o.type == "MESH" and not o.hide_render]

    def dup(ob):
        c = ob.copy()
        bpy.context.scene.collection.objects.link(c)
        c.hide_render = False
        return c

    def shot(name, objs, target, dist, elev, azim):
        for o in bpy.data.objects:
            if o.type == "MESH":
                o.hide_render = o not in objs
        cam_data = bpy.data.cameras.new("cam")
        cam_data.lens = 50
        cam = bpy.data.objects.new("cam", cam_data)
        scn.collection.objects.link(cam)
        t = hk.g2b(target)
        d = Vector((math.cos(elev) * math.sin(azim), -math.cos(elev) * math.cos(azim), math.sin(elev)))
        cam.location = t + d * dist
        cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        scn.camera = cam
        scn.render.filepath = os.path.join(prev, name)
        bpy.ops.render.render(write_still=True)
        print(f"PREVIEW {scn.render.filepath}")

    wagon = [dup(m["wagon_body"][0]), dup(m["wagon_shafts"][0])]
    for k, x, y, z in (("wagon_rear", W.REAR_X, W.REAR_HUB_Y, W.REAR_Z), ("wagon_front", W.FRONT_X, W.FRONT_HUB_Y, W.FRONT_Z)):
        for sx in (1, -1):
            c = dup(m[k][0])
            place(c, (sx * x, y, z), sx < 0)
            wagon.append(c)
    garru = [o for o in animals if o.name.startswith("pack_beast")]
    bull = [o for o in animals if o.name.startswith("bull")]
    shot("wagon_garru_34.png", wagon + garru, (0, -5, 12), 110, math.radians(25), math.radians(140))
    shot("wagon_garru_side.png", wagon + garru, (0, -5, 12), 100, math.radians(5), math.radians(90))
    shot("wagon_bull_top.png", wagon + bull, (0, -5, 15), 110, math.radians(85), math.radians(180))
    shot("wagon_rear_34.png", wagon, (0, -5, 0), 80, math.radians(20), math.radians(-40))
    cart = [dup(m["cart_body"][0]), dup(m["cart_shafts"][0])]
    for sx in (1, -1):
        c = dup(m["cart_wheel"][0])
        place(c, (sx * H.WHEEL_X, H.HUB_Y, H.AXLE_Z), sx < 0)
        cart.append(c)
    shot("handcart_34.png", cart, (0, -3, 5), 55, math.radians(25), math.radians(135))


if __name__ == "__main__":
    main()
