"""
generate_flashlight.py - procedurally builds the stylised low-poly flashlight as OBJ + MTL.

Standard library only (Python 3.8+). Run:

    python Tools/Interactables/generate_flashlight.py                  # writes Assets/Models/Flashlight/
    python Tools/Interactables/generate_flashlight.py --out-dir folder

Conventions (match the Flashlight prefab's placeholder primitives so the model drops in):
  * metres, Y up; the beam points along +Z; origin (0, 0, 0) at the grip (hand) position
  * tail cap at z = -0.098, lens face at z = +0.137 (about 0.235 m long)
  * the switch sits on top (+Y) on the centreline (x = 0), so Unity's X mirror changes nothing
  * parts: Body, Grip, Head, Lens, Switch, TailCap - each a closed "o" object, outward normals.
    "Lens" is its own part so the game can swap its material (light on/off).
"""

import argparse
import os

from fh_meshkit import Mesh, finish, hex_rgb, loft, report, rounded_box, write_mtl, write_obj

# ----------------------------------------------------------------------------------------
# Dimensions (metres)
# ----------------------------------------------------------------------------------------
SEGS_SMALL = 24        # segments around the body, grip and tail cap
SEGS_HEAD = 28         # segments around the head and lens (largest silhouette)

BODY_R = 0.0175        # diameter 0.035
BODY_Z = (-0.090, 0.090)

GRIP_R = 0.019         # diameter 0.038
GRIP_Z = (-0.070, 0.030)
GRIP_GROOVES = 4       # shallow rings in the rubber sleeve
GRIP_GROOVE_DEPTH = 0.0011
GRIP_GROOVE_HALF = 0.0018

HEAD_R = 0.025         # diameter 0.05 at the front
HEAD_Z = (0.085, 0.135)

LENS_R = 0.022         # diameter 0.044
LENS_Z_FACE = 0.137

TAIL_R = 0.0185        # diameter 0.037
TAIL_Z = (-0.098, -0.087)

SWITCH_Z = 0.040
SWITCH_HALF = (0.005, 0.003, 0.009)     # 0.010 x 0.006 x 0.018
BOSS_HALF = (0.0075, 0.003, 0.0105)     # raised switch housing on the body

C = 0.0012             # default edge chamfer

# ----------------------------------------------------------------------------------------
# Materials (DESIGN.md palette): name -> (Kd, Ks, Ns, Ke)
# ----------------------------------------------------------------------------------------
MATERIALS = {
    "M_Flashlight_Body":   (hex_rgb("#1B2129"), (0.35, 0.35, 0.37), 60.0, None),
    "M_Flashlight_Head":   (hex_rgb("#2A323C"), (0.45, 0.45, 0.47), 70.0, None),
    "M_Flashlight_Grip":   (hex_rgb("#2B3138"), (0.04, 0.04, 0.04), 8.0, None),
    "M_Flashlight_Switch": (hex_rgb("#FFB347"), (0.20, 0.20, 0.20), 30.0, None),
    "M_Flashlight_Lens":   (hex_rgb("#FFC98A"), (0.60, 0.60, 0.60), 120.0, hex_rgb("#FFC98A")),
}


def build_body():
    z0, z1 = BODY_Z
    m = Mesh("Body", "M_Flashlight_Body")
    tube = Mesh("tube", "M_Flashlight_Body")
    loft(tube, (0, 0, 0), (0, 0, 1),
         [(0.0, z0), (BODY_R - C, z0), (BODY_R, z0 + C), (BODY_R, z1 - C), (BODY_R - C, z1), (0.0, z1)],
         [1, 2, 3, 4, 5], SEGS_SMALL)
    m.merge(finish(tube))
    # Raised housing under the switch: a chunky rounded pad on top of the body.
    boss = Mesh("boss", "M_Flashlight_Body")
    rounded_box(boss, (0.0, BODY_R - 0.0010, SWITCH_Z), BOSS_HALF, 0.0022, 1)
    m.merge(finish(boss))
    return m


def build_grip():
    z0, z1 = GRIP_Z
    r, d, w = GRIP_R, GRIP_GROOVE_DEPTH, GRIP_GROOVE_HALF
    prof = [(0.0, z0), (r - 0.0016, z0), (r, z0 + 0.0016)]
    groups = [1, 2]
    span = (z1 - z0 - 0.012)
    for i in range(GRIP_GROOVES):
        zc = z0 + 0.006 + span * (i + 0.5) / GRIP_GROOVES
        prof += [(r, zc - w), (r - d, zc), (r, zc + w)]
        groups += [3, 4, 5]
    prof += [(r, z1 - 0.0016), (r - 0.0016, z1), (0.0, z1)]
    groups += [3, 6, 7]
    m = Mesh("Grip", "M_Flashlight_Grip")
    loft(m, (0, 0, 0), (0, 0, 1), prof, groups, SEGS_SMALL)
    return finish(m)


def build_head():
    z0, z1 = HEAD_Z
    R = HEAD_R
    prof = [
        (0.0, z0),
        (0.0170, z0),
        (0.0186, z0 + 0.0016),          # back chamfer
        (0.0186, 0.0915),
        (0.0176, 0.0930),               # ring groove on the neck
        (0.0186, 0.0945),
        (0.0186, 0.0975),
        (0.0196, 0.1030),               # flare (smooth)
        (0.0214, 0.1095),
        (0.0236, 0.1160),
        (R, 0.1215),
        (R, z1 - 0.0022),               # front band
        (R - 0.0018, z1),               # front chamfer
        (LENS_R + 0.0008, z1),          # bezel top
        (LENS_R + 0.0004, z1 - 0.0016), # inner lip
        (0.0, z1 - 0.0016),
    ]
    groups = [1, 2, 3, 4, 5, 6, 7, 7, 7, 7, 8, 9, 10, 11, 12]
    m = Mesh("Head", "M_Flashlight_Head")
    loft(m, (0, 0, 0), (0, 0, 1), prof, groups, SEGS_HEAD)
    return finish(m)


def build_lens():
    zf = LENS_Z_FACE
    prof = [(0.0, zf - 0.0042), (LENS_R, zf - 0.0042), (LENS_R, zf - 0.0010),
            (LENS_R - 0.0012, zf - 0.0002), (0.0110, zf), (0.0, zf)]
    m = Mesh("Lens", "M_Flashlight_Lens")
    loft(m, (0, 0, 0), (0, 0, 1), prof, [1, 2, 3, 4, 4], SEGS_HEAD)
    return finish(m)


def build_switch():
    m = Mesh("Switch", "M_Flashlight_Switch")
    top_of_boss = BODY_R - 0.0010 + BOSS_HALF[1]
    rounded_box(m, (0.0, top_of_boss + SWITCH_HALF[1] - 0.0012, SWITCH_Z), SWITCH_HALF, 0.0024, 1)
    return finish(m)


def build_tailcap():
    z0, z1 = TAIL_Z
    R = TAIL_R
    prof = [(0.0, z0), (0.0140, z0), (R - 0.0010, z0 + 0.0008), (R, z0 + 0.0026),
            (R, z1 - 0.0014), (R - 0.0012, z1), (0.0, z1)]
    m = Mesh("TailCap", "M_Flashlight_Body")
    loft(m, (0, 0, 0), (0, 0, 1), prof, [1, 2, 2, 3, 4, 5], SEGS_SMALL)
    return finish(m)


def build_flashlight():
    return [build_body(), build_grip(), build_head(), build_lens(), build_switch(), build_tailcap()]


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "Flashlight"))
    ap = argparse.ArgumentParser(description="Generate the low-poly flashlight OBJ/MTL.")
    ap.add_argument("--out-dir", default=default_out)
    args = ap.parse_args()
    os.makedirs(args.out_dir, exist_ok=True)
    parts = build_flashlight()
    obj_path = os.path.join(args.out_dir, "Flashlight.obj")
    write_mtl(os.path.join(args.out_dir, "Flashlight.mtl"), MATERIALS,
              "Flashlight materials (generated by Tools/Interactables/generate_flashlight.py)")
    write_obj(obj_path, "Flashlight.mtl", parts, [
        "Low-poly flashlight (generated by Tools/Interactables/generate_flashlight.py)",
        "Units: metres, Y up. Origin = grip. Beam along +Z (lens face z=0.137, tail z=-0.098).",
        "Parts: Body, Grip, Head, Lens, Switch (top, +Y), TailCap."])
    report(parts, obj_path)


if __name__ == "__main__":
    main()
