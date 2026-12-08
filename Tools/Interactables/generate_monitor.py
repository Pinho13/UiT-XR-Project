"""
generate_monitor.py - builds a stylised low-poly classroom PC monitor as a Wavefront OBJ + MTL.

Standard library only (Python 3.8+). Run:

    python Tools/Interactables/generate_monitor.py               # -> Assets/Models/Monitor/
    python Tools/Interactables/generate_monitor.py --out-dir X --name Y

Conventions of the generated model
----------------------------------
* Metres, Y up. Origin = desk surface directly under the stand.
* The SCREEN FACES -Z (the viewer stands at -Z). The stand is behind the display, toward +Z.
* Parts: Base, Neck, Bezel, Screen. Each is a closed mesh with outward normals.
* The model is symmetric in X, so Unity's X mirror on import changes nothing. The flat
  area kept free for the power-button prefab (Unity local (+0.22, 0.2025)) is at OBJ
  x = -0.22 on the bezel chin; it is flat because the whole chin is flat.
* Screen front surface is exactly z = 0.002, 1 mm behind the bezel frame face (z = 0.001),
  so world-space text placed at z = 0.001 is not occluded.
"""

import argparse
import os
import sys

sys.dont_write_bytecode = True  # keep Tools/ free of __pycache__
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from monitor_keypad_common import (Mesh, chamfer_rect_profile, hex_rgb, loft, rrect, sweep_straight,  # noqa: E402
                                   write_model, xy, xz)

# ----------------------------------------------------------------------------------------
# Dimensions (metres)
# ----------------------------------------------------------------------------------------
# Display housing (Bezel): 0.56 x 0.38, centred at y = 0.36, front ~z 0.001, back ~z 0.033.
BEZEL_CY = 0.36
BEZEL_HW, BEZEL_HH = 0.28, 0.19
BEZEL_CORNER_R = 0.016
BEZEL_Z_FRONT = 0.001          # frame face (screen sits 1 mm behind it)
BEZEL_Z_BACK = 0.034
BEZEL_FRONT_CHAMFER = 0.004
BEZEL_BACK_CHAMFER = 0.005
BEZEL_SEGS = 3                 # segments per rounded corner

# Screen opening in the bezel (slightly larger than the screen) and its chamfered lip.
OPEN_CY = 0.385
OPEN_HW, OPEN_HH = 0.263, 0.153
OPEN_CORNER_R = 0.004
OPEN_LIP = 0.003               # width of the 45-degree-ish chamfer into the opening
OPEN_FLOOR_Z = 0.003

# Back bulge (electronics hump) behind the display.
BULGE_CY = 0.345
BULGE_HW, BULGE_HH, BULGE_R = 0.20, 0.135, 0.03
BULGE_BACK_HW, BULGE_BACK_HH, BULGE_BACK_R = 0.165, 0.105, 0.02
BULGE_Z = (0.028, 0.034, 0.041)

# Screen: 0.52 x 0.30, front at exactly z = 0.002.
SCREEN_CY = 0.385
SCREEN_HW, SCREEN_HH = 0.26, 0.15
SCREEN_Z_FRONT, SCREEN_Z_BACK = 0.002, 0.0035

# Stand base (foot): 0.24 x 0.015 x 0.18 centred at (0, 0.0075, 0.04).
BASE_CZ = 0.04
BASE_HW, BASE_HD = 0.12, 0.09
BASE_CORNER_R = 0.045
BASE_H = 0.015
BASE_TOP_BEVEL = 0.012
BASE_SEGS = 5

# Stand neck: 0.05 wide x 0.025 deep, from y = 0.01 up to the hinge, leaning toward the display.
NECK_HALF_W, NECK_HALF_T = 0.025, 0.0125
NECK_CHAMFER = 0.004
NECK_BOTTOM = (0.0, 0.010, 0.053)
NECK_TOP = (0.0, 0.214, 0.046)
HINGE_C = (0.0, 0.2185, 0.047)  # horizontal hinge block that joins the display back
HINGE_HALF = (0.027, 0.0145, 0.0135)
HINGE_CHAMFER = 0.004

MATERIALS = {
    #                     Kd                     Ks                  Ns     Ke
    "M_Monitor_Body":   (hex_rgb("#1B2129"), (0.18, 0.18, 0.18), 40.0, None),
    "M_Monitor_Base":   (hex_rgb("#2A323C"), (0.15, 0.15, 0.15), 30.0, None),
    "M_Monitor_Screen": (hex_rgb("#0B0F14"), (0.60, 0.60, 0.60), 200.0, None),
}


# ----------------------------------------------------------------------------------------
# Parts
# ----------------------------------------------------------------------------------------

def outer(d):
    return rrect(0.0, BEZEL_CY, BEZEL_HW - d, BEZEL_HH - d, BEZEL_CORNER_R - d, BEZEL_SEGS)


def opening(d):
    return rrect(0.0, OPEN_CY, OPEN_HW + d, OPEN_HH + d, OPEN_CORNER_R + d, BEZEL_SEGS)


def build_bezel():
    m = Mesh("Bezel", "M_Monitor_Body")
    fc, bc = BEZEL_FRONT_CHAMFER, BEZEL_BACK_CHAMFER
    # Profile from the back cap, around the outer edge, across the frame face, into the
    # recessed screen opening. Each band is its own smoothing group -> crisp chamfers.
    rings = [
        xy(outer(bc), BEZEL_Z_BACK),
        xy(outer(0.0), BEZEL_Z_BACK - bc),
        xy(outer(0.0), BEZEL_Z_FRONT + fc),
        xy(outer(fc), BEZEL_Z_FRONT),
        xy(opening(OPEN_LIP), BEZEL_Z_FRONT),
        xy(opening(0.0), BEZEL_Z_FRONT + 0.0015),
        xy(opening(0.0), OPEN_FLOOR_Z),
    ]
    loft(m, rings, [1, 2, 3, 4, 5, 6])
    # Back bulge with a wide sloped bevel.
    z0, z1, z2 = BULGE_Z
    b_front = rrect(0.0, BULGE_CY, BULGE_HW, BULGE_HH, BULGE_R, BEZEL_SEGS)
    b_back = rrect(0.0, BULGE_CY + 0.008, BULGE_BACK_HW, BULGE_BACK_HH, BULGE_BACK_R, BEZEL_SEGS)
    loft(m, [xy(b_front, z0), xy(b_front, z1), xy(b_back, z2)], [1, 2])
    return m


def build_screen():
    m = Mesh("Screen", "M_Monitor_Screen")
    outline = rrect(0.0, SCREEN_CY, SCREEN_HW, SCREEN_HH, 0.002, 1)
    loft(m, [xy(outline, SCREEN_Z_FRONT), xy(outline, SCREEN_Z_BACK)], [1])
    return m


def build_base():
    m = Mesh("Base", "M_Monitor_Base")

    def foot(d):
        return rrect(0.0, BASE_CZ, BASE_HW - d, BASE_HD - d, BASE_CORNER_R - d, BASE_SEGS)

    rings = [
        xz(foot(0.002), 0.0),
        xz(foot(0.0), 0.002),
        xz(foot(0.0), 0.006),
        xz(foot(BASE_TOP_BEVEL), BASE_H),
    ]
    loft(m, rings, [1, 2, 3])
    return m


def build_neck():
    m = Mesh("Neck", "M_Monitor_Body")
    prof = chamfer_rect_profile(NECK_HALF_T, NECK_HALF_W, NECK_CHAMFER)
    sweep_straight(m, NECK_BOTTOM, NECK_TOP, (1.0, 0.0, 0.0), prof, [1, 2, 3, 4, 5, 6, 7, 8])
    # Hinge block: chamfered box along X, overlapping the neck top and the display back.
    cx, cy, cz = HINGE_C
    hx, hy, hz = HINGE_HALF
    prof = chamfer_rect_profile(hy, hz, HINGE_CHAMFER)          # a = Y, b = Z
    sweep_straight(m, (-hx + cx, cy, cz), (hx + cx, cy, cz), (0.0, 0.0, 1.0), prof, [1, 2, 3, 4, 5, 6, 7, 8])
    return m


def build_monitor():
    return [build_base(), build_neck(), build_bezel(), build_screen()]


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "Monitor"))
    ap = argparse.ArgumentParser(description="Generate a low-poly PC monitor OBJ/MTL.")
    ap.add_argument("--out-dir", default=default_out)
    ap.add_argument("--name", default="Monitor")
    args = ap.parse_args()
    header = ["Low-poly classroom PC monitor (generated by Tools/Interactables/generate_monitor.py)",
              "Units: metres, Y up. Origin = desk surface under the stand.",
              "Screen faces -Z; screen front surface at z = 0.002. Symmetric in X."]
    write_model(args.out_dir, args.name, build_monitor(), MATERIALS, header)


if __name__ == "__main__":
    main()
