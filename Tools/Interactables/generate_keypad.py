"""
generate_keypad.py - builds a stylised low-poly wall-mounted door code keypad (OBJ + MTL).

Standard library only (Python 3.8+). Run:

    python Tools/Interactables/generate_keypad.py               # -> Assets/Models/Keypad/
    python Tools/Interactables/generate_keypad.py --out-dir X --name Y

Conventions of the generated model
----------------------------------
* Metres, Y up. Origin = centre of the backplate (housing box centre).
* The FRONT FACES -Z. The back face (z = +0.01) goes against the wall.
* Parts: Housing (box + display frame + 12 key bezels), DisplayGlass, Accent, Screws.
* The model is symmetric in X (key columns at -0.07, 0, +0.07), so Unity's X mirror on
  import changes nothing; key k at OBJ (x, y) lands at Unity (-x, y), which is the same set.
* Nothing in front of z = -0.0155 inside the display area: the frame face is at -0.0155,
  the glass at -0.0145; the game draws its text at z = -0.016.
* The keys themselves are separate poke-button prefabs at z = -0.01; the housing only has
  raised round bezels around each key position (open in the middle).
"""

import argparse
import os
import sys

sys.dont_write_bytecode = True  # keep Tools/ free of __pycache__
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from monitor_keypad_common import (Mesh, hex_rgb, lathe_closed, lathe_solid, loft, rrect,  # noqa: E402
                                   write_model, xy)

# ----------------------------------------------------------------------------------------
# Dimensions (metres)
# ----------------------------------------------------------------------------------------
HOUSING_HW, HOUSING_HH = 0.13, 0.19
HOUSING_Z_BACK, HOUSING_Z_FRONT = 0.01, -0.01
HOUSING_CORNER_R = 0.012
HOUSING_FRONT_CHAMFER = 0.004
HOUSING_BACK_CHAMFER = 0.0015
HOUSING_SEGS = 3

# Display: glass 0.21 x 0.06 at (0, 0.14); raised frame around it.
DISPLAY_CY = 0.14
GLASS_HW, GLASS_HH = 0.105, 0.03
GLASS_Z_FRONT = -0.0145
FRAME_GAP = 0.001             # opening is this much bigger than the glass on each side
FRAME_WIDTH = 0.0065
FRAME_Z_FRONT = -0.0155       # must not go past -0.0155
FRAME_CHAMFER = 0.0012
EMBED_Z = -0.008              # raised details start inside the housing front (-0.01)

# Keys: 3 x 4 grid. Round bezel ring around each key position.
KEY_COLS = (-0.07, 0.0, 0.07)
KEY_ROWS = (0.06, -0.01, -0.08, -0.15)
RING_R_IN, RING_R_OUT = 0.0265, 0.031
RING_Z_FRONT = -0.0128
RING_CHAMFER = 0.0012
RING_SEGS = 16

# Amber status strip between the display and the keys.
ACCENT_CY = 0.097
ACCENT_HW, ACCENT_HH = 0.075, 0.0026
ACCENT_Z_FRONT = -0.0115

# Corner screws.
SCREW_X, SCREW_Y = 0.118, 0.177
SCREW_R = 0.0042
SCREW_H = 0.0016
SCREW_SEGS = 6

MATERIALS = {
    #                      Kd                    Ks                  Ns     Ke
    "M_Keypad_Housing": (hex_rgb("#2A323C"), (0.45, 0.45, 0.45), 70.0, None),
    "M_Keypad_Glass":   (hex_rgb("#0B0F14"), (0.70, 0.70, 0.70), 250.0, None),
    "M_Accent_Amber":   (hex_rgb("#FFB347"), (0.30, 0.30, 0.30), 40.0, hex_rgb("#FFB347")),
    "M_Keypad_Screw":   (hex_rgb("#8A96A3"), (0.60, 0.60, 0.60), 120.0, None),
}


# ----------------------------------------------------------------------------------------
# Parts
# ----------------------------------------------------------------------------------------

def build_housing():
    m = Mesh("Housing", "M_Keypad_Housing")

    def body(d):
        return rrect(0.0, 0.0, HOUSING_HW - d, HOUSING_HH - d, HOUSING_CORNER_R - d, HOUSING_SEGS)

    fc, bc = HOUSING_FRONT_CHAMFER, HOUSING_BACK_CHAMFER
    loft(m, [xy(body(bc), HOUSING_Z_BACK),
             xy(body(0.0), HOUSING_Z_BACK - bc),
             xy(body(0.0), HOUSING_Z_FRONT + fc),
             xy(body(fc), HOUSING_Z_FRONT)], [1, 2, 3])

    # Display frame: a rectangular ring, chamfered on its outer and inner front edges.
    def frame(d):
        return rrect(0.0, DISPLAY_CY, GLASS_HW + FRAME_GAP + d, GLASS_HH + FRAME_GAP + d, 0.002 + d, 2)

    w, c = FRAME_WIDTH, FRAME_CHAMFER
    rings = [xy(frame(w), EMBED_Z),
             xy(frame(w), FRAME_Z_FRONT + c),
             xy(frame(w - c), FRAME_Z_FRONT),
             xy(frame(c), FRAME_Z_FRONT),
             xy(frame(0.0), FRAME_Z_FRONT + c),
             xy(frame(0.0), EMBED_Z)]
    loft(m, rings, [1, 2, 3, 4, 5, 6], closed=True)

    # Key bezels: (radius, z) profile loop revolved around the key axis (-Z = front).
    rc = RING_CHAMFER
    profile = [(RING_R_IN, EMBED_Z), (RING_R_OUT, EMBED_Z), (RING_R_OUT, RING_Z_FRONT + rc),
               (RING_R_OUT - rc, RING_Z_FRONT), (RING_R_IN, RING_Z_FRONT)]
    # lathe height h runs along the axis; axis = +Z so h is the z coordinate.
    for y in KEY_ROWS:
        for x in KEY_COLS:
            lathe_closed(m, (x, y, 0.0), (0.0, 0.0, 1.0), profile, RING_SEGS, [1, 2, 3, 4, 5])
    return m


def build_display_glass():
    m = Mesh("DisplayGlass", "M_Keypad_Glass")
    outline = rrect(0.0, DISPLAY_CY, GLASS_HW, GLASS_HH, 0.0015, 1)
    loft(m, [xy(outline, GLASS_Z_FRONT), xy(outline, EMBED_Z)], [1])
    return m


def build_accent():
    m = Mesh("Accent", "M_Accent_Amber")
    c = 0.0008
    o = rrect(0.0, ACCENT_CY, ACCENT_HW, ACCENT_HH, 0.9 * ACCENT_HH, 1)
    i = rrect(0.0, ACCENT_CY, ACCENT_HW - c, ACCENT_HH - c, 0.9 * (ACCENT_HH - c), 1)
    loft(m, [xy(o, EMBED_Z), xy(o, ACCENT_Z_FRONT + c), xy(i, ACCENT_Z_FRONT)], [1, 2])
    return m


def build_screws():
    m = Mesh("Screws", "M_Keypad_Screw")
    r, h = SCREW_R, SCREW_H
    profile = [(r, 0.0), (r, h * 0.45), (r * 0.72, h), (r * 0.25, h * 1.12)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            # Axis -Z (out of the front face), starting just inside the housing front.
            lathe_solid(m, (sx * SCREW_X, sy * SCREW_Y, HOUSING_Z_FRONT + 0.0006), (0.0, 0.0, -1.0),
                        profile, SCREW_SEGS, [1, 2, 3])
    return m


def build_keypad():
    return [build_housing(), build_display_glass(), build_accent(), build_screws()]


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "Keypad"))
    ap = argparse.ArgumentParser(description="Generate a low-poly door keypad OBJ/MTL.")
    ap.add_argument("--out-dir", default=default_out)
    ap.add_argument("--name", default="Keypad")
    args = ap.parse_args()
    header = ["Low-poly wall door keypad (generated by Tools/Interactables/generate_keypad.py)",
              "Units: metres, Y up. Origin = centre of the backplate.",
              "Front faces -Z, back face at z = +0.01 against the wall. Symmetric in X."]
    write_model(args.out_dir, args.name, build_keypad(), MATERIALS, header)


if __name__ == "__main__":
    main()
