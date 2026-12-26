"""Build the Meitou Harness draft wagon: rigid VehicleFramework parts, original art.

Run (headless):
  "$BLENDER_EXE" --background --factory-startup \
      --python tools/blender/build_wagon.py -- <out dir>
Writes to <out dir>:
  meitou_harness_wagon_body.mesh        bed, sides, chassis, axles, canvas cover, bench
  meitou_harness_wagon_wheel_rear.mesh  wheel, radius WHEEL_REAR_R, width WHEEL_W
  meitou_harness_wagon_wheel_front.mesh wheel, radius WHEEL_FRONT_R, width WHEEL_W
  meitou_harness_wagon_shafts.mesh      two shafts, swingletree, traces, pole stub
  meitou_harness.material
All in game vehicle space (10 units per metre; x across, +x left; y up; z forward), with
the origin at the middle of the physics box BOX. The shafts part has the same origin as
the body, so it is a second VehiclePart with no offset that can be shown or hidden with
the fitted harness component. Wheels have the hub centre at the origin, axle along x.

The numbers the code side needs (box size, ground height, wheel mounts, seat feet
positions) are printed as "SPEC ..." lines; check_meshes.py prints the wheels' MeshSize.

Shafts fit a Garru (pack_beast.mesh: 17.4 wide, 30.3 long, 27.9 tall, units) and a Bull
(bull.mesh: 13.6 wide, 34.9 long, 23.7 tall) standing with its origin (its feet) at
SHAFT_SEAT. check_meshes.py measures the real clearance against copies of both meshes.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import harness_kit as hk  # noqa: E402
from harness_kit import TIMBER, CANVAS, IRON, LEATHER  # noqa: E402

NAME = hk.PREFIX + "_wagon"

# ---- layout, game units -----------------------------------------------------------
BOX = (18.0, 12.0, 30.0)            # physics box (VF Size): x -9..9, y -6..6, z -15..15
GROUND = -13.0                      # ground under the wagon at rest (wheels on it)
BED_HW, BED_Z0, BED_Z1 = 8.5, -15.0, 15.0
FLOOR_Y0, FLOOR_Y1 = -6.0, -5.0     # deck boards; top of the deck is FLOOR_Y1
SIDE_TOP = -1.5                     # top of the side boards (0.35 m over the deck)
SIDE_T = 0.6
STAKE_Z = (-14.0, -7.0, 0.0, 5.0)    # none beside the front wheels

WHEEL_W = 1.0
WHEEL_REAR_R, WHEEL_FRONT_R = 5.0, 4.0
REAR_X, FRONT_X = 10.0, 11.0        # hub centres at x = +-these (outside the bed; the front
                                    # ones wider so they clear the stakes when steered ~20 deg)
REAR_Z, FRONT_Z = -10.0, 10.0       # axle lines
REAR_HUB_Y = GROUND + WHEEL_REAR_R  # -8
FRONT_HUB_Y = GROUND + WHEEL_FRONT_R  # -9

COVER_Z0, COVER_Z1 = -14.6, 6.0     # canvas over the back two thirds; bench in front
COVER_HW, COVER_SPRING, COVER_RISE = 8.3, 0.5, 5.4   # top at 5.9 (inside the box)
BOW_Z = (-14.3, -7.5, -0.7, 5.7)

BENCH_Z0, BENCH_Z1, BENCH_TOP = 8.8, 11.2, -0.5     # cushion 4.5 over the deck
COACH_FEET = (0.0, FLOOR_Y1, 12.6)

# shafts: animal origin (feet) here; the shafts' inner faces stay SHAFT_X - SHAFT_T/2 out
SHAFT_SEAT = (0.0, GROUND, 35.0)
SHAFT_X, SHAFT_T = 11.0, 0.7
SWINGLE_Z, SWINGLE_Y = 17.0, -7.2
SHAFT_PTS = [(7.0, FRONT_HUB_Y + 0.2, FRONT_Z + 0.6), (10.4, -8.0, 16.0), (SHAFT_X, -5.2, 21.0),
             (SHAFT_X, -2.6, 32.0), (10.8, -1.6, 44.0)]
TUG_Z = 31.0


def body():
    p = hk.Part(NAME + "_body")
    # deck: five boards along z with small gaps
    n = 5
    w = 2 * BED_HW / n
    for i in range(n):
        x0 = -BED_HW + i * w
        p.box((x0 + 0.05, FLOOR_Y0, BED_Z0), (x0 + w - 0.05, FLOOR_Y1, BED_Z1), TIMBER)
    # side boards (two each) and the tail and front boards
    mid = (FLOOR_Y1 + SIDE_TOP) / 2
    for sx in (1, -1):
        xo, xi = sx * BED_HW, sx * (BED_HW - SIDE_T)
        for y0, y1 in ((FLOOR_Y1, mid - 0.08), (mid + 0.08, SIDE_TOP)):
            p.box((min(xo, xi), y0, BED_Z0), (max(xo, xi), y1, BED_Z1), TIMBER)
        for z in STAKE_Z:     # stakes on the outside, iron-capped
            xs = sx * (BED_HW + 0.3)
            p.box((xs - 0.3, FLOOR_Y0 - 0.6, z - 0.35), (xs + 0.3, SIDE_TOP + 0.4, z + 0.35), TIMBER)
            p.box((xs - 0.34, SIDE_TOP + 0.4, z - 0.39), (xs + 0.34, SIDE_TOP + 0.7, z + 0.39), IRON)
    for z0, z1, top in ((BED_Z0, BED_Z0 + SIDE_T, SIDE_TOP), (BED_Z1 - SIDE_T, BED_Z1, FLOOR_Y1 + 2.0)):
        p.box((-BED_HW + SIDE_T, FLOOR_Y1, z0), (BED_HW - SIDE_T, top, z1), TIMBER)
    # iron corner straps
    for sx in (1, -1):
        for z in (BED_Z0 + 0.3, BED_Z1 - 0.3):
            p.box((sx * BED_HW - 0.35, FLOOR_Y1 - 0.2, z - 0.35), (sx * BED_HW + 0.35, SIDE_TOP + 0.1, z + 0.35), IRON)
    # chassis: two rails, bolsters, axle beams and a turntable block at the front
    for sx in (1, -1):
        p.box((sx * 5.0 - 0.5, FLOOR_Y0 - 1.0, BED_Z0 + 0.5), (sx * 5.0 + 0.5, FLOOR_Y0, BED_Z1 + 0.6), TIMBER)
    p.box((-7.5, REAR_HUB_Y + 0.4, REAR_Z - 0.6), (7.5, FLOOR_Y0 - 1.0, REAR_Z + 0.6), TIMBER)     # rear bolster
    p.beam((-REAR_X - 0.6, REAR_HUB_Y, REAR_Z), (REAR_X + 0.6, REAR_HUB_Y, REAR_Z), 0.8, IRON)
    p.box((-6.0, FRONT_HUB_Y + 0.4, FRONT_Z - 1.0), (6.0, FLOOR_Y0 - 1.0, FRONT_Z + 1.0), TIMBER)  # turntable
    p.beam((-FRONT_X - 0.6, FRONT_HUB_Y, FRONT_Z), (FRONT_X + 0.6, FRONT_HUB_Y, FRONT_Z), 0.8, IRON)
    # coachman's bench on two trestles, with a backrest
    p.box((-6.2, BENCH_TOP - 0.5, BENCH_Z0), (6.2, BENCH_TOP, BENCH_Z1), TIMBER)
    for sx in (1, -1):
        p.box((sx * 5.0 - 0.4, FLOOR_Y1, BENCH_Z0 + 0.3), (sx * 5.0 + 0.4, BENCH_TOP - 0.5, BENCH_Z1 - 0.3), TIMBER)
    p.box((-6.0, BENCH_TOP - 0.2, BENCH_Z0 - 0.5), (6.0, BENCH_TOP + 1.6, BENCH_Z0), TIMBER)          # backrest
    # canvas cover and its bows
    p.arch_shell(COVER_Z0, COVER_Z1, COVER_HW, SIDE_TOP - 0.3, COVER_SPRING, COVER_RISE, 12, 0.18, CANVAS)
    for z in BOW_Z:
        p.arch_shell(z - 0.25, z + 0.25, COVER_HW + 0.12, SIDE_TOP - 0.5, COVER_SPRING, COVER_RISE + 0.12,
                     12, 0.3, TIMBER)
    # lashed load at the back: two sacks and a crate (silhouette inside the cover)
    p.box((-6.5, FLOOR_Y1, -13.8), (-1.5, FLOOR_Y1 + 3.6, -9.8), TIMBER)
    p.beam((0.5, FLOOR_Y1 + 1.2, -13.5), (5.5, FLOOR_Y1 + 1.2, -13.5), (2.4, 2.4), CANVAS)
    p.beam((0.8, FLOOR_Y1 + 1.1, -11.0), (5.8, FLOOR_Y1 + 1.1, -11.0), (2.2, 2.2), CANVAS)
    return p.to_object()


def shafts(name=NAME + "_shafts", lift=0.0, root=SHAFT_PTS[:1], pole=(FRONT_HUB_Y + 0.8, FRONT_Z + 1.0)):
    """Shafts, swingletree and traces for an animal at SHAFT_SEAT, the ground `lift` above the
    wagon's. `root` replaces the first shaft point and `pole` is where the swingletree's pole
    starts (y, z): both already lifted, on the body that carries them."""
    p = hk.Part(name)
    swingle_y = SWINGLE_Y + lift
    spread = SHAFT_PTS[1:]
    for sx in (1, -1):
        pts = [(sx * x, y, z) for x, y, z in list(root) + [(x, y + lift, z) for x, y, z in spread]]
        p.polyline(pts, SHAFT_T, TIMBER)
        tx, ty, tz = pts[-1]
        p.beam((tx, ty, tz - 0.9), (tx, ty, tz + 0.5), 0.9, IRON)              # tip ferrule
        # tug loop (iron) hanging under the shaft where the traces end
        top, low = -3.0 + lift, -4.3 + lift
        p.beam((sx * SHAFT_X, top, TUG_Z - 0.6), (sx * SHAFT_X, low, TUG_Z - 0.6), 0.3, IRON)
        p.beam((sx * SHAFT_X, top, TUG_Z + 0.6), (sx * SHAFT_X, low, TUG_Z + 0.6), 0.3, IRON)
        p.beam((sx * SHAFT_X, low, TUG_Z - 0.75), (sx * SHAFT_X, low, TUG_Z + 0.75), 0.3, IRON)
        # leather trace from the swingletree end, along the inside of the shaft, to the tug
        p.beam((sx * 9.6, swingle_y, SWINGLE_Z + 0.3), (sx * (SHAFT_X - 0.6), -4.1 + lift, TUG_Z), (0.18, 0.5), LEATHER)
    # swingletree behind the animal, hung from a short pole on the front turntable
    p.beam((-10.0, swingle_y, SWINGLE_Z), (10.0, swingle_y, SWINGLE_Z), 0.7, TIMBER)
    for sx in (1, -1):
        p.beam((sx * 9.6, swingle_y, SWINGLE_Z), (sx * 10.0, swingle_y, SWINGLE_Z), 0.85, IRON)
    p.beam((0.0, pole[0], pole[1]), (0.0, swingle_y, SWINGLE_Z - 0.3), 0.8, TIMBER)
    # cross brace between the shafts' roots (in front of the bed, under the swingletree)
    p.beam((-10.4, -8.0 + lift, 16.0), (10.4, -8.0 + lift, 16.0), 0.6, TIMBER)
    return p.to_object()


def main():
    out = os.path.abspath(hk.args(1, __doc__)[0])
    hk.start()
    b = body()
    s = shafts()
    rear = hk.spoked_wheel(NAME + "_wheel_rear", WHEEL_REAR_R, WHEEL_W, 12, 20)
    front = hk.spoked_wheel(NAME + "_wheel_front", WHEEL_FRONT_R, WHEEL_W, 10, 16)
    for ob in (b, s, rear, front):
        hk.export(os.path.join(out, ob.name + ".mesh"), [ob])
    hk.write_material_script(out)
    print(f"SPEC wagon box Size {BOX}; ground y {GROUND}")
    print(f"SPEC wagon rear wheels hub ({REAR_X}, {REAR_HUB_Y}, {REAR_Z}) radius {WHEEL_REAR_R} width {WHEEL_W}")
    print(f"SPEC wagon front wheels hub ({FRONT_X}, {FRONT_HUB_Y}, {FRONT_Z}) radius {WHEEL_FRONT_R} width {WHEEL_W}")
    print(f"SPEC wagon coachman feet {COACH_FEET}; bench top {BENCH_TOP}; deck top {FLOOR_Y1}")
    print(f"SPEC wagon shaft seat feet {SHAFT_SEAT}; shaft inner x +-{SHAFT_X - SHAFT_T / 2}; swingletree z {SWINGLE_Z}")
    print("BUILD OK")


if __name__ == "__main__":
    main()
