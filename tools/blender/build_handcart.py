"""Build the Meitou Harness draft cart: a two-wheeled cart, rigid VehicleFramework parts.

Run (headless):
  "$BLENDER_EXE" --background --factory-startup \
      --python tools/blender/build_handcart.py -- <out dir>
Writes to <out dir>:
  meitou_harness_handcart_body.mesh    tray, axle, two runners under the floor, two rest legs
  meitou_harness_handcart_shafts.mesh  the wagon's shafts for this lower bed, from the runners
  meitou_harness_handcart_wheel.mesh   wheel, radius WHEEL_R, width WHEEL_W
  meitou_harness.material
Game vehicle space (10 units per metre; x across, +x left; y up; z forward), origin at the
middle of the physics box BOX. The wheel has its hub centre at the origin, axle along x.

The animal stands at the wagon's SHAFT_SEAT (z) on this cart's ground; the shafts keep the
wagon's width and height over the ground. The two rest legs under the front reach to
LEG_CLEAR over the ground: they are drawn only: VF still has to keep a two-wheeled cart
level (code side).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import harness_kit as hk  # noqa: E402
import build_wagon as W  # noqa: E402
from harness_kit import TIMBER, CANVAS, IRON, LEATHER  # noqa: E402

NAME = hk.PREFIX + "_handcart"

BOX = (10.0, 6.0, 12.0)             # x -5..5, y -3..3, z -6..6
WHEEL_R, WHEEL_W = 4.0, 0.8
HUB_Y = -3.5
GROUND = HUB_Y - WHEEL_R            # -7.5
WHEEL_X, AXLE_Z = 5.6, -0.5
TRAY_HW, TRAY_Z0, TRAY_Z1 = 4.5, -6.0, 6.0
FLOOR_Y0, FLOOR_Y1, SIDE_TOP = -3.0, -2.4, 2.4
SIDE_T = 0.45
RUNNER_X, RUNNER_Y = 3.9, -3.3      # under the floor, out to the shafts' roots
LEG_Z = 5.0
LEG_CLEAR = 0.6


def body():
    p = hk.Part(NAME + "_body")
    n = 4
    w = 2 * TRAY_HW / n
    for i in range(n):          # floor boards along z
        x0 = -TRAY_HW + i * w
        p.box((x0 + 0.05, FLOOR_Y0, TRAY_Z0), (x0 + w - 0.05, FLOOR_Y1, TRAY_Z1), TIMBER)
    mid = (FLOOR_Y1 + SIDE_TOP) / 2
    for sx in (1, -1):          # side boards, two each, flared stakes
        xo, xi = sx * TRAY_HW, sx * (TRAY_HW - SIDE_T)
        for y0, y1 in ((FLOOR_Y1, mid - 0.06), (mid + 0.06, SIDE_TOP)):
            p.box((min(xo, xi), y0, TRAY_Z0), (max(xo, xi), y1, TRAY_Z1), TIMBER)
        for z in (TRAY_Z0 + 0.4, 0.0, TRAY_Z1 - 0.4):
            xs = sx * (TRAY_HW + 0.22)
            p.box((xs - 0.22, FLOOR_Y0 - 0.3, z - 0.3), (xs + 0.22, SIDE_TOP + 0.3, z + 0.3), TIMBER)
        p.box((sx * TRAY_HW - 0.3, SIDE_TOP - 0.25, TRAY_Z0), (sx * TRAY_HW + 0.3, SIDE_TOP + 0.05, TRAY_Z1), IRON)
    for z0, z1 in ((TRAY_Z0, TRAY_Z0 + SIDE_T), (TRAY_Z1 - SIDE_T, TRAY_Z1)):   # end boards
        p.box((-TRAY_HW + SIDE_T, FLOOR_Y1, z0), (TRAY_HW - SIDE_T, SIDE_TOP - 0.8, z1), TIMBER)
    # axle and its two blocks under the floor
    p.beam((-WHEEL_X - 0.5, HUB_Y, AXLE_Z), (WHEEL_X + 0.5, HUB_Y, AXLE_Z), 0.6, IRON)
    for sx in (1, -1):
        p.box((sx * 3.0 - 0.5, HUB_Y + 0.2, AXLE_Z - 0.6), (sx * 3.0 + 0.5, FLOOR_Y0, AXLE_Z + 0.6), TIMBER)
    # runners under the floor, from the back to the front board where the shafts start
    for sx in (1, -1):
        p.beam((sx * RUNNER_X, RUNNER_Y, TRAY_Z0 + 1.0), (sx * RUNNER_X, RUNNER_Y, TRAY_Z1), 0.55, TIMBER)
        # rest leg under the front, a little splayed
        p.beam((sx * RUNNER_X, -3.3, LEG_Z), (sx * (RUNNER_X + 0.3), GROUND + LEG_CLEAR, LEG_Z + 0.4), 0.45, TIMBER)
        p.beam((sx * (RUNNER_X + 0.3), GROUND + LEG_CLEAR, LEG_Z + 0.4),
               (sx * (RUNNER_X + 0.3), GROUND + LEG_CLEAR + 0.3, LEG_Z + 0.4), 0.6, IRON)
    # a rolled tarp and a sack in the tray
    p.beam((-3.6, FLOOR_Y1 + 0.8, -4.6), (3.6, FLOOR_Y1 + 0.8, -4.6), (1.6, 1.6), CANVAS)
    p.box((-3.4, FLOOR_Y1, -2.6), (0.4, FLOOR_Y1 + 2.4, 1.4), CANVAS)
    return p.to_object()


def shafts():
    return W.shafts(NAME + "_shafts", lift=GROUND - W.GROUND,
                    root=[(RUNNER_X, RUNNER_Y, TRAY_Z1 - 1.0), (RUNNER_X, RUNNER_Y, TRAY_Z1)],
                    pole=(FLOOR_Y0 + 0.2, TRAY_Z1 - 0.5))


def main():
    out = os.path.abspath(hk.args(1, __doc__)[0])
    hk.start()
    b = body()
    s = shafts()
    wheel = hk.spoked_wheel(NAME + "_wheel", WHEEL_R, WHEEL_W, 10, 16)
    for ob in (b, s, wheel):
        hk.export(os.path.join(out, ob.name + ".mesh"), [ob])
    hk.write_material_script(out)
    print(f"SPEC handcart box Size {BOX}; ground y {GROUND}")
    print(f"SPEC handcart wheels hub ({WHEEL_X}, {HUB_Y}, {AXLE_Z}) radius {WHEEL_R} width {WHEEL_W}")
    print(f"SPEC handcart rest legs at z {LEG_Z + 0.4}, x +-{RUNNER_X + 0.3}, {LEG_CLEAR} over the ground")
    print("BUILD OK")


if __name__ == "__main__":
    main()
