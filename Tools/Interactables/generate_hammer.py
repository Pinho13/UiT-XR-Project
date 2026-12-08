"""
generate_hammer.py - procedurally builds the stylised low-poly claw hammer as OBJ + MTL:
the assembled hammer plus its three loose pieces (found separately, assembled at a table).

Standard library only (Python 3.8+). Run:

    python Tools/Interactables/generate_hammer.py                  # writes Assets/Models/Hammer/
    python Tools/Interactables/generate_hammer.py --out-dir folder

Files written (all share Hammer.mtl):
    Hammer.obj              parts Handle, Grip, Head (assembled)
    HammerPiece_Head.obj    part Head    (centred on its own origin)
    HammerPiece_Handle.obj  part Handle  (no grip, centred, y -0.15..+0.15)
    HammerPiece_Grip.obj    part Grip    (centred, 0.10 long)

Conventions (match the Hammer / HammerPiece_* prefab placeholders):
  * metres, Y up; the handle runs along +Y; origin of Hammer.obj at the middle of the handle
  * Head centred at y = +0.20: striking face toward +X, claw toward -X, about 0.14 x 0.05 x 0.05
  * Grip (rubber sleeve, diameter 0.042) from y = -0.18 to -0.08
  * Handle (wood, about 0.034 x 0.028 oval) from y = -0.176 up through the head's eye; its top
    end sits flush (1.5 mm recessed) with the top of the head at y = 0.2235, like a real hammer,
    instead of stopping at y = 0.18 inside a visible hole. The assembled bounds are unchanged.
  * Unity negates OBJ X on import. The head is the only part that is not symmetric about X, so
    it is written with the face at OBJ -X / claw at OBJ +X, which puts the striking face at +X
    and the claw at -X once imported into Unity (FACE_AT_UNITY_PLUS_X below).
"""

import argparse
import math
import os

from fh_meshkit import (Mesh, catmull_rom, chamfer_rect, finish, hex_rgb, loft, report, ring_loft,
                        superellipse, sweep, write_mtl, write_obj)

# ----------------------------------------------------------------------------------------
# Dimensions (metres)
# ----------------------------------------------------------------------------------------
HEAD_Y = 0.20                    # head centre in the assembled hammer
HEAD_HALF_H = 0.025              # head height 0.05 (Y)

# Eye block (the cheek that holds the handle): superellipse outline in XZ with an oval hole.
BLOCK_HALF = (0.027, 0.0195)     # half size X, Z
BLOCK_EXP = 5.0                  # superellipse exponent (higher = boxier)
EYE_HALF = (0.0172, 0.0141)      # hole half size X, Z (matches the handle's top end)
BLOCK_CHAMFER = 0.0016
BLOCK_SEGS = 24

# Striking face: octagonal neck along +X.
FACE_SEGS = 8
FACE_R = 0.027                   # octagon corner radius -> flats at 0.025 (50 mm across)
FACE_X = 0.0705                  # front of the (slightly domed) face

# Unity mirrors OBJ X on import; write the head mirrored so the face ends up at Unity +X.
FACE_AT_UNITY_PLUS_X = True

# Claw: two curved tines toward -X, curling down.
CLAW_PATH = [(-0.020, 0.0085), (-0.036, 0.0070), (-0.051, 0.0010), (-0.0615, -0.0085), (-0.068, -0.0195)]
CLAW_SAMPLES = 8
CLAW_THICK = (0.0125, 0.0030)    # half thickness (in the XY plane) root -> tip
CLAW_WIDTH = (0.0070, 0.0042)    # half width of one tine (Z) root -> tip
CLAW_Z = (0.0075, 0.0088)        # tine centre offset in Z root -> tip (opens the V notch)

# Handle (wood). Oval: X semi-axis = r, Z semi-axis = r * HANDLE_RATIO.
HANDLE_RATIO = 0.82
HANDLE_SEGS = 16
HANDLE_Y = (-0.176, HEAD_Y + HEAD_HALF_H - 0.0015)
LOOSE_HANDLE_Y = (-0.150, 0.150)
TENON = 0.050                    # length of the top end that sits in the head's eye

# Grip (rubber sleeve).
GRIP_Y = (-0.180, -0.080)
GRIP_R = 0.0205                  # X semi-axis of the sleeve; the butt flange is 0.021
GRIP_RATIO = 0.92
GRIP_SEGS = 20
GRIP_GROOVES = 5
GRIP_BORE = 0.0128               # sleeve bore (hidden in the assembled hammer)

# ----------------------------------------------------------------------------------------
# Materials (DESIGN.md palette): name -> (Kd, Ks, Ns, Ke)
# ----------------------------------------------------------------------------------------
MATERIALS = {
    "M_Hammer_Steel": (hex_rgb("#5B6470"), (0.55, 0.56, 0.58), 80.0, None),
    "M_Hammer_Face":  (hex_rgb("#434A54"), (0.70, 0.70, 0.72), 120.0, None),
    "M_Hammer_Wood":  (hex_rgb("#7A5A40"), (0.06, 0.05, 0.04), 12.0, None),
    "M_Hammer_Grip":  (hex_rgb("#FFB347"), (0.08, 0.07, 0.05), 10.0, None),
}

# ----------------------------------------------------------------------------------------
# Head (built around its own origin)
# ----------------------------------------------------------------------------------------


def eye_block():
    a, b = BLOCK_HALF
    ha, hb = EYE_HALF
    c = BLOCK_CHAMFER
    h = HEAD_HALF_H

    def ring(sa, sb, exp, y):
        pts = []
        for k in range(BLOCK_SEGS):
            t = 2.0 * math.pi * (k + 0.5) / BLOCK_SEGS
            x, z = superellipse(sa, sb, t, exp)
            pts.append((x, y, z))
        return pts

    rings = [ring(a - c, b - c, BLOCK_EXP, -h), ring(a, b, BLOCK_EXP, -h + c),
             ring(a, b, BLOCK_EXP, h - c), ring(a - c, b - c, BLOCK_EXP, h),
             ring(ha + c, hb + c, 2.0, h), ring(ha, hb, 2.0, h - c),
             ring(ha, hb, 2.0, -h + c), ring(ha + c, hb + c, 2.0, -h)]
    m = Mesh("block", "M_Hammer_Steel")
    ring_loft(m, rings, [1, 2, 3, 0, 4, 5, 6, 0])
    return finish(m)


def face_neck():
    x0 = EYE_HALF[0] + 0.0030
    R = FACE_R
    prof = [(0.0, x0), (0.0178, x0), (0.0178, 0.031), (0.0205, 0.042), (0.0245, 0.0515),
            (R, 0.0575), (R, FACE_X - 0.0045), (R - 0.0030, FACE_X - 0.0012), (0.0205, FACE_X), (0.0, FACE_X)]
    groups = [0, 1, 2, 2, 2, 3, 4, 5, 5]
    mats = ["M_Hammer_Steel"] * 6 + ["M_Hammer_Face"] * 3
    m = Mesh("neck", "M_Hammer_Steel")
    loft(m, (0, 0, 0), (1, 0, 0), prof, groups, FACE_SEGS, phase=math.pi / FACE_SEGS, materials=mats)
    return finish(m)


def claw_tine(side):
    path2 = catmull_rom(CLAW_PATH, CLAW_SAMPLES)
    n = len(path2) - 1
    path, sections = [], []
    for i, (x, y) in enumerate(path2):
        t = i / n
        thick = CLAW_THICK[0] + (CLAW_THICK[1] - CLAW_THICK[0]) * t ** 1.5
        width = CLAW_WIDTH[0] + (CLAW_WIDTH[1] - CLAW_WIDTH[0]) * t
        zc = CLAW_Z[0] + (CLAW_Z[1] - CLAW_Z[0]) * t
        path.append((x, y, side * zc))
        sections.append(chamfer_rect(thick, width, 0.0016 if t < 0.9 else 0.0009))
    m = Mesh("tine", "M_Hammer_Steel")
    sweep(m, path, sections, (0, 0))
    return finish(m)


def build_head(offset=(0.0, 0.0, 0.0)):
    m = Mesh("Head", "M_Hammer_Steel")
    for piece in (eye_block(), face_neck(), claw_tine(+1), claw_tine(-1)):
        m.merge(piece)
    if FACE_AT_UNITY_PLUS_X:
        m.verts = [(-v[0], v[1], v[2]) for v in m.verts]
        m.orient_outward()          # mirroring flipped every shell; flip them all back
    return m.translate(offset)


# ----------------------------------------------------------------------------------------
# Handle and grip
# ----------------------------------------------------------------------------------------


def build_handle(y0, y1):
    """Wooden handle from y0 (butt) to y1 (top). Slim waist, swelled butt, and a tenon at the
    top that fills the head's eye."""
    L = y1 - y0
    tx = EYE_HALF[0] - 0.0002
    prof = [(0.0, y0), (0.0150, y0), (0.0172, y0 + 0.0025),       # butt chamfer
            (0.0176, y0 + 0.012), (0.0170, y0 + 0.035),           # swelled butt
            (0.0156, y0 + 0.45 * L), (0.0150, y1 - TENON - 0.040),  # slim waist
            (0.0160, y1 - TENON - 0.008),                         # shoulder below the head
            (tx, y1 - TENON + 0.004), (tx, y1 - 0.0020),         # tenon
            (tx - 0.0018, y1), (0.0, y1)]
    groups = [0, 1, 2, 2, 2, 2, 2, 2, 3, 4, 0]
    m = Mesh("Handle", "M_Hammer_Wood")
    loft(m, (0, 0, 0), (0, 1, 0), prof, groups, HANDLE_SEGS, ratio=HANDLE_RATIO)
    # The loft frame for +Y is (u, v) = (Z, X): swap X and Z so r is the X semi-axis.
    m.verts = [(v[2], v[1], v[0]) for v in m.verts]
    return finish(m)


def build_grip(y0, y1):
    """Rubber sleeve: butt flange, grooved rings, a top collar and an open bore."""
    def at(f):
        return y0 + f * (y1 - y0)

    r = GRIP_R
    prof = [(0.0, y0), (0.0180, y0), (0.0210, y0 + 0.0018), (0.0210, y0 + 0.0085),
            (r, y0 + 0.0115)]
    groups = [0, 1, 2, 3]
    # rings of shallow V grooves along the sleeve
    for i in range(GRIP_GROOVES):
        yc = at(0.20 + 0.56 * i / (GRIP_GROOVES - 1))
        prof += [(r, yc - 0.0018), (r - 0.0012, yc), (r, yc + 0.0018)]
        groups += [4, 5, 6]
    prof += [(r, y1 - 0.013), (0.0207, y1 - 0.0105), (0.0207, y1 - 0.0022), (0.0188, y1),
             (GRIP_BORE + 0.0016, y1), (GRIP_BORE, y1 - 0.0016), (GRIP_BORE, y0 + 0.012), (0.0, y0 + 0.012)]
    groups += [4, 5, 6, 7, 0, 8, 9, 0]
    m = Mesh("Grip", "M_Hammer_Grip")
    loft(m, (0, 0, 0), (0, 1, 0), prof, groups, GRIP_SEGS, ratio=GRIP_RATIO)
    m.verts = [(v[2], v[1], v[0]) for v in m.verts]
    return finish(m)


# ----------------------------------------------------------------------------------------
# Output
# ----------------------------------------------------------------------------------------

HEADER = "Low-poly claw hammer (generated by Tools/Interactables/generate_hammer.py)"


def outputs():
    gy0, gy1 = GRIP_Y
    gc = 0.5 * (gy0 + gy1)
    return {
        "Hammer": ([build_handle(*HANDLE_Y), build_grip(gy0, gy1), build_head((0.0, HEAD_Y, 0.0))],
                   "Origin = middle of the handle. Handle along +Y, head at y=0.20, face +X, claw -X."),
        "HammerPiece_Head": ([build_head()], "Origin = centre of the head. Face +X, claw -X, eye along Y."),
        "HammerPiece_Handle": ([build_handle(*LOOSE_HANDLE_Y)], "Origin = middle of the handle, y -0.15..+0.15."),
        "HammerPiece_Grip": ([build_grip(gy0 - gc, gy1 - gc)], "Origin = middle of the grip, y -0.05..+0.05."),
    }


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "Hammer"))
    ap = argparse.ArgumentParser(description="Generate the low-poly hammer OBJs/MTL.")
    ap.add_argument("--out-dir", default=default_out)
    args = ap.parse_args()
    os.makedirs(args.out_dir, exist_ok=True)
    write_mtl(os.path.join(args.out_dir, "Hammer.mtl"), MATERIALS,
              "Hammer materials (generated by Tools/Interactables/generate_hammer.py)")
    for name, (parts, note) in outputs().items():
        path = os.path.join(args.out_dir, name + ".obj")
        write_obj(path, "Hammer.mtl", parts, [HEADER, "Units: metres, Y up. " + note])
        report(parts, path)


if __name__ == "__main__":
    main()
