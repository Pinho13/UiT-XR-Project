"""
generate_breakables.py - procedurally builds the three hammer-breakable props as Wavefront OBJ + MTL.

Standard library only (Python 3.8+). Run:

    python Tools/Interactables/generate_breakables.py                  # writes Assets/Models/Breakables/
    python Tools/Interactables/generate_breakables.py --out-dir folder  # custom output folder

Models written (one .obj + .mtl each):
    Crate.obj      parts: Frame, Panels      real size 0.5 x 0.5 x 0.5 m
    Plank.obj      parts: Board, Nails       real size 1.1 x 0.15 x 0.04 m (long along X, front = -Z)
    GlassPane.obj  parts: Glass              real size 0.9 x 1.2 x 0.015 m

UNIT-CUBE CONVENTION
--------------------
The breakable prefabs are a unit cube scaled on the root transform (crate 0.5,0.5,0.5;
plank 1.1,0.15,0.04; glass 0.9,1.2,0.015) and their BoxCollider / Breakable shatter logic is
sized to that unit cube. So every model is written to fit EXACTLY inside the cube -0.5..+0.5
on all three axes, touching all six faces. Geometry is designed in real-world metres around the
origin and then divided by the prefab root scale (ROOT_SCALE below) when written, so after
Unity applies the root scale the chamfers and thicknesses come out at their real sizes.

Other conventions (same as Tools/VRHeadset): Y up, one closed "o" object per named part
(a part may hold several closed convex pieces), outward normals, CCW winding seen from outside,
triangles and quads only, flat-shaded low-poly (s off). Normals are written for the stretched
unit-cube geometry, which is what Unity's inverse-transpose scaling expects.
"""

import argparse
import math
import os

# ----------------------------------------------------------------------------------------
# Palette (DESIGN.md section 2) and materials
# ----------------------------------------------------------------------------------------


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


# name -> (Kd diffuse, Ks specular, Ns shininess, d opacity)
MATERIALS = {
    "M_Prop_Wood":           (hex_rgb("#7A5A40"), (0.04, 0.04, 0.04), 12.0, 1.0),
    "M_Prop_WoodDark":       (hex_rgb("#5E4532"), (0.03, 0.03, 0.03), 10.0, 1.0),
    "M_Prop_NailDark":       (hex_rgb("#1B2129"), (0.35, 0.35, 0.35), 60.0, 1.0),
    "M_Prop_GlassMoonlight": (hex_rgb("#6F8FBF"), (0.80, 0.80, 0.80), 300.0, 0.35),
}

# ----------------------------------------------------------------------------------------
# Dimensions (metres, real world). Tweak and re-run.
# ----------------------------------------------------------------------------------------

# Crate ------------------------------------------------------------------------------------
CRATE_SIZE = 0.5               # real outer size (cube)
CRATE_FRAME_W = 0.06           # square cross-section of the 12 edge boards
CRATE_FRAME_CHAMFER = 0.007
CRATE_SLAT_COUNT = 3           # slats per face
CRATE_SLAT_GAP = 0.012         # gap between slats
CRATE_SLAT_RECESS = 0.018      # slat outer face sits this far behind the frame face
CRATE_SLAT_THICK = 0.02
CRATE_SLAT_CHAMFER = 0.005
CRATE_BRACE_W = 0.06           # diagonal brace on the four side faces
CRATE_BRACE_THICK = 0.015
CRATE_BRACE_PROUD_GAP = 0.003  # brace front stays this far behind the frame face
CRATE_BRACE_CHAMFER = 0.006

# Plank ------------------------------------------------------------------------------------
PLANK_SIZE = (1.1, 0.15, 0.04)
PLANK_CHAMFER = 0.005          # bevel on the front/back face edges
PLANK_CORNER_CUT = 0.006       # bevel on the edges running through the thickness
PLANK_NAIL_HEIGHT = 0.003      # nail heads stand this far proud of the front face (-Z)
PLANK_NAIL_RADIUS = 0.009
PLANK_NAIL_SIDES = 8
# Board outline in XY (convex, slightly irregular end cuts and a chipped corner).
PLANK_OUTLINE = [
    (-0.532, -0.075),
    (0.546, -0.075),
    (0.550, -0.030),
    (0.550, 0.035),
    (0.528, 0.075),           # chipped top-right corner
    (-0.545, 0.074),
    (-0.550, 0.010),          # rough, slightly pointed saw cut on the left end
]
# Nail head centres (x, y, rotation in degrees): two near each end, a little hand-placed.
PLANK_NAILS = [(-0.492, 0.036, 0.0), (-0.498, -0.035, 13.0), (0.487, 0.032, 7.0), (0.496, -0.037, 21.0)]

# Glass pane -------------------------------------------------------------------------------
GLASS_SIZE = (0.9, 1.2, 0.015)
GLASS_CHAMFER = 0.003

# Prefab root scales (real size of the unit cube for each model).
ROOT_SCALE = {
    "Crate": (CRATE_SIZE, CRATE_SIZE, CRATE_SIZE),
    "Plank": PLANK_SIZE,
    "GlassPane": GLASS_SIZE,
}

# ----------------------------------------------------------------------------------------
# Vector helpers
# ----------------------------------------------------------------------------------------


def add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def mul(a, s):
    return (a[0] * s, a[1] * s, a[2] * s)


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def normalize(a):
    n = math.sqrt(dot(a, a))
    return (a[0] / n, a[1] / n, a[2] / n) if n > 1e-12 else (0.0, 0.0, 0.0)


def newell(pts):
    n = [0.0, 0.0, 0.0]
    for k in range(len(pts)):
        a, b = pts[k], pts[(k + 1) % len(pts)]
        n[0] += (a[1] - b[1]) * (a[2] + b[2])
        n[1] += (a[2] - b[2]) * (a[0] + b[0])
        n[2] += (a[0] - b[0]) * (a[1] + b[1])
    return tuple(n)


def frame_point(origin, axes, local):
    """origin + local[0]*axes[0] + local[1]*axes[1] + local[2]*axes[2]."""
    p = origin
    for k in range(3):
        p = add(p, mul(axes[k], local[k]))
    return p


AXES = ((1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0))

# ----------------------------------------------------------------------------------------
# Mesh container: one named part made of closed convex pieces
# ----------------------------------------------------------------------------------------


class Part:
    def __init__(self, name, material):
        self.name = name
        self.material = material
        self.verts = []        # real-world metres
        self.faces = []        # tuples of vertex indices

    def add_convex_piece(self, points, faces):
        """Adds a closed convex piece. Each face is wound so its normal points away from
        the piece centroid, which for a convex solid means outward (CCW seen from outside)."""
        base = len(self.verts)
        self.verts.extend(points)
        c = mul((sum(p[0] for p in points), sum(p[1] for p in points), sum(p[2] for p in points)),
                1.0 / len(points))
        for f in faces:
            pts = [points[i] for i in f]
            fc = mul((sum(p[0] for p in pts), sum(p[1] for p in pts), sum(p[2] for p in pts)), 1.0 / len(pts))
            if dot(newell(pts), sub(fc, c)) < 0.0:
                f = tuple(reversed(f))
            if len(f) <= 4:
                self.faces.append(tuple(base + i for i in f))
            else:                                   # convex n-gon: fan into triangles
                for k in range(1, len(f) - 1):
                    self.faces.append((base + f[0], base + f[k], base + f[k + 1]))

    def triangle_count(self):
        return sum(len(f) - 2 for f in self.faces)


# ----------------------------------------------------------------------------------------
# Convex primitive builders (all in real-world metres)
# ----------------------------------------------------------------------------------------


def chamfered_box(part, center, half, chamfer, axes=AXES):
    """Box with every edge and corner chamfered: 6 faces, 12 edge bevels, 8 corner triangles
    (44 triangles). Vertex V(s, a) is the corner with signs s, pushed in by the chamfer on the
    two axes other than a."""
    c = chamfer
    index, pts = {}, []
    signs = [(sx, sy, sz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    for s in signs:
        for a in range(3):
            local = [s[k] * (half[k] if k == a else half[k] - c) for k in range(3)]
            index[(s, a)] = len(pts)
            pts.append(frame_point(center, axes, local))
    faces = []
    cyc = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    for a in range(3):
        b, d = [k for k in range(3) if k != a]
        for sa in (-1, 1):                                     # main faces
            ring = []
            for sb, sd in cyc:
                s = [0, 0, 0]
                s[a], s[b], s[d] = sa, sb, sd
                ring.append(index[(tuple(s), a)])
            faces.append(tuple(ring))
        for sb, sd in cyc:                                     # edge bevels along axis a
            sm, sp = [0, 0, 0], [0, 0, 0]
            sm[a], sm[b], sm[d] = -1, sb, sd
            sp[a], sp[b], sp[d] = 1, sb, sd
            sm, sp = tuple(sm), tuple(sp)
            faces.append((index[(sm, b)], index[(sm, d)], index[(sp, d)], index[(sp, b)]))
    for s in signs:                                            # corner triangles
        faces.append((index[(s, 0)], index[(s, 1)], index[(s, 2)]))
    part.add_convex_piece(pts, faces)


def front_chamfered_box(part, center, half, chamfer, axes=AXES):
    """Box whose +axes[2] face has its four edges chamfered; the hidden sides and back stay
    square (20 triangles). Used for slats and braces that sit against the crate core."""
    c = chamfer
    corners = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    pts = []
    for su, sv in corners:
        pts.append(frame_point(center, axes, (su * half[0], sv * half[1], -half[2])))          # back
    for su, sv in corners:
        pts.append(frame_point(center, axes, (su * half[0], sv * half[1], half[2] - c)))       # mid
    for su, sv in corners:
        pts.append(frame_point(center, axes, (su * (half[0] - c), sv * (half[1] - c), half[2])))  # front
    faces = [(0, 1, 2, 3), (8, 9, 10, 11)]
    for k in range(4):
        k1 = (k + 1) % 4
        faces.append((k, k1, 4 + k1, 4 + k))
        faces.append((4 + k, 4 + k1, 8 + k1, 8 + k))
    part.add_convex_piece(pts, faces)


def plain_box(part, center, half):
    pts = [(center[0] + sx * half[0], center[1] + sy * half[1], center[2] + sz * half[2])
           for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    faces = [(0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)]
    part.add_convex_piece(pts, faces)


def cut_corners(poly, cut):
    """Replaces each corner of a convex 2D polygon by two points `cut` along its edges."""
    out = []
    n = len(poly)
    for i in range(n):
        p, prev, nxt = poly[i], poly[i - 1], poly[(i + 1) % n]
        for q in (prev, nxt):
            dx, dy = q[0] - p[0], q[1] - p[1]
            l = math.hypot(dx, dy)
            out.append((p[0] + dx / l * cut, p[1] + dy / l * cut))
    return out


def inset_polygon(poly, d):
    """Offsets every edge of a convex CCW 2D polygon inward by d and re-intersects them."""
    n = len(poly)
    lines = []
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy)
        nx, ny = -dy / l, dx / l                     # left normal = inward for CCW
        lines.append(((a[0] + nx * d, a[1] + ny * d), (dx, dy)))
    out = []
    for i in range(n):
        (p1, d1), (p2, d2) = lines[i - 1], lines[i]
        den = d1[0] * d2[1] - d1[1] * d2[0]
        t = ((p2[0] - p1[0]) * d2[1] - (p2[1] - p1[1]) * d2[0]) / den
        out.append((p1[0] + d1[0] * t, p1[1] + d1[1] * t))
    return out


def polygon_area(poly):
    return 0.5 * sum(poly[i - 1][0] * poly[i][1] - poly[i][0] * poly[i - 1][1] for i in range(len(poly)))


def chamfered_prism(part, outline, z0, z1, chamfer, corner_cut):
    """Extrudes a convex XY outline from z0 to z1. Edges through the thickness are cut by
    corner_cut, and both face outlines are bevelled by chamfer."""
    poly = list(outline)
    if polygon_area(poly) < 0:
        poly.reverse()
    full = cut_corners(poly, corner_cut)
    inner = inset_polygon(full, chamfer)
    n = len(full)
    rings = [(inner, z0), (full, z0 + chamfer), (full, z1 - chamfer), (inner, z1)]
    pts = [(x, y, z) for ring, z in rings for x, y in ring]
    faces = [tuple(range(n)), tuple(range(3 * n, 4 * n))]
    for r in range(3):
        for i in range(n):
            i1 = (i + 1) % n
            faces.append((r * n + i, r * n + i1, (r + 1) * n + i1, (r + 1) * n + i))
    part.add_convex_piece(pts, faces)


def nail_head(part, x, y, z_face, height, radius, sides, rot_deg):
    """Low faceted nail head on the -Z face: a short prism sunk 2 mm into the board with a
    chamfered top whose outer face sits at z_face - height."""
    top = z_face - height
    profile = [(radius, z_face + 0.002), (radius, top + 0.0012), (radius * 0.68, top)]
    pts = []
    for r, z in profile:
        for k in range(sides):
            a = math.radians(rot_deg) + 2.0 * math.pi * k / sides
            pts.append((x + r * math.cos(a), y + r * math.sin(a), z))
    faces = [tuple(range(sides)), tuple(range(2 * sides, 3 * sides))]
    for r in range(2):
        for k in range(sides):
            k1 = (k + 1) % sides
            faces.append((r * sides + k, r * sides + k1, (r + 1) * sides + k1, (r + 1) * sides + k))
    part.add_convex_piece(pts, faces)


# ----------------------------------------------------------------------------------------
# Models
# ----------------------------------------------------------------------------------------


def build_crate():
    h = 0.5 * CRATE_SIZE
    w = CRATE_FRAME_W
    frame = Part("Frame", "M_Prop_Wood")
    panels = Part("Panels", "M_Prop_WoodDark")

    # Frame: 4 full-height corner posts, 8 rails fitted between them (no interpenetration).
    hp = 0.5 * w
    for sx in (-1, 1):
        for sz in (-1, 1):
            chamfered_box(frame, (sx * (h - hp), 0.0, sz * (h - hp)), (hp, h, hp), CRATE_FRAME_CHAMFER)
    inner = h - w
    for sy in (-1, 1):
        for s in (-1, 1):
            chamfered_box(frame, (0.0, sy * (h - hp), s * (h - hp)), (inner, hp, hp), CRATE_FRAME_CHAMFER)
            chamfered_box(frame, (s * (h - hp), sy * (h - hp), 0.0), (hp, hp, inner), CRATE_FRAME_CHAMFER)

    # Dark core that shows through the slat gaps.
    slat_out = h - CRATE_SLAT_RECESS
    slat_in = slat_out - CRATE_SLAT_THICK
    plain_box(panels, (0.0, 0.0, 0.0), (slat_in, slat_in, slat_in))

    # Slats: three per face inside the frame opening, ends tucked 2 mm into the frame.
    opening = 2.0 * inner
    slat_w = (opening - (CRATE_SLAT_COUNT - 1) * CRATE_SLAT_GAP) / CRATE_SLAT_COUNT
    half_len = inner + 0.002
    # (normal axis, long axis, stack axis) for each face pair: sides run horizontally.
    layouts = ((0, 2, 1), (2, 0, 1), (1, 0, 2))
    for n_ax, l_ax, s_ax in layouts:
        for sn in (-1, 1):
            for i in range(CRATE_SLAT_COUNT):
                off = -inner + slat_w * (i + 0.5) + CRATE_SLAT_GAP * i
                center = [0.0, 0.0, 0.0]
                center[n_ax] = sn * 0.5 * (slat_out + slat_in)
                center[s_ax] = off
                axes = [None, None, None]
                axes[0] = AXES[l_ax]
                axes[1] = AXES[s_ax]
                axes[2] = mul(AXES[n_ax], sn)
                front_chamfered_box(panels, tuple(center),
                                    (half_len, 0.5 * slat_w, 0.5 * CRATE_SLAT_THICK),
                                    CRATE_SLAT_CHAMFER, axes)

    # Diagonal brace across each of the four side faces, its ends hidden in the frame.
    b_out = h - CRATE_BRACE_PROUD_GAP
    b_in = slat_out - 0.001
    b_len = opening * math.sqrt(2.0)
    for k, (n_ax, t_ax) in enumerate(((0, 2), (2, 0), (0, 2), (2, 0))):
        sn = 1 if k < 2 else -1
        flip = 1 if k % 2 == 0 else -1
        normal = mul(AXES[n_ax], sn)
        along = normalize(add(mul(AXES[t_ax], flip), AXES[1]))
        across = cross(normal, along)
        center = mul(normal, 0.5 * (b_out + b_in))
        front_chamfered_box(frame, center, (0.5 * b_len, 0.5 * CRATE_BRACE_W, 0.5 * (b_out - b_in)),
                            CRATE_BRACE_CHAMFER, (along, across, normal))
    return [frame, panels]


def build_plank():
    hx, hy, hz = (0.5 * s for s in PLANK_SIZE)
    board = Part("Board", "M_Prop_Wood")
    nails = Part("Nails", "M_Prop_NailDark")
    front = -hz + PLANK_NAIL_HEIGHT           # board front face; nail tops reach -hz exactly
    chamfered_prism(board, PLANK_OUTLINE, front, hz, PLANK_CHAMFER, PLANK_CORNER_CUT)
    for x, y, rot in PLANK_NAILS:
        nail_head(nails, x, y, front, PLANK_NAIL_HEIGHT, PLANK_NAIL_RADIUS, PLANK_NAIL_SIDES, rot)
    return [board, nails]


def build_glass():
    glass = Part("Glass", "M_Prop_GlassMoonlight")
    chamfered_box(glass, (0.0, 0.0, 0.0), tuple(0.5 * s for s in GLASS_SIZE), GLASS_CHAMFER)
    return [glass]


MODELS = {
    "Crate": build_crate,
    "Plank": build_plank,
    "GlassPane": build_glass,
}

# ----------------------------------------------------------------------------------------
# Writers
# ----------------------------------------------------------------------------------------


def write_mtl(path, model_name, used):
    with open(path, "w", newline="\n") as f:
        f.write("# %s materials (generated by generate_breakables.py)\n" % model_name)
        for name in used:
            kd, ks, ns, d = MATERIALS[name]
            f.write("\nnewmtl %s\n" % name)
            f.write("Ka 0.000 0.000 0.000\n")
            f.write("Kd %.4f %.4f %.4f\n" % kd)
            f.write("Ks %.3f %.3f %.3f\n" % ks)
            f.write("Ns %.1f\n" % ns)
            f.write("d %.2f\n" % d)
            f.write("illum 2\n")


def write_obj(path, mtl_name, model_name, parts, scale):
    real = "x".join("%g" % s for s in scale)
    v_off, n_off = 1, 1
    with open(path, "w", newline="\n") as f:
        f.write("# %s - breakable prop (generated by generate_breakables.py)\n" % model_name)
        f.write("# Unit-cube convention: fits exactly in -0.5..+0.5 on every axis.\n")
        f.write("# Prefab root scale %s gives the real size in metres. Y up, front = -Z.\n" % real)
        f.write("mtllib %s\n" % mtl_name)
        for part in parts:
            verts = [(v[0] / scale[0], v[1] / scale[1], v[2] / scale[2]) for v in part.verts]
            f.write("\no %s\ng %s\n" % (part.name, part.name))
            for v in verts:
                f.write("v %.6f %.6f %.6f\n" % tuple(0.0 if abs(c) < 5e-7 else c for c in v))
            nindex, nlist, fn = {}, [], []
            for face in part.faces:
                key = tuple(round(c, 5) + 0.0 for c in normalize(newell([verts[i] for i in face])))
                if key not in nindex:
                    nindex[key] = len(nlist)
                    nlist.append(key)
                fn.append(nindex[key])
            for nrm in nlist:
                f.write("vn %.5f %.5f %.5f\n" % nrm)
            f.write("usemtl %s\ns off\n" % part.material)
            for face, ni in zip(part.faces, fn):
                f.write("f " + " ".join("%d//%d" % (i + v_off, ni + n_off) for i in face) + "\n")
            v_off += len(verts)
            n_off += len(nlist)


def fit_to_bounds(parts, size):
    """Snaps the model's bounding box exactly onto -size/2..+size/2 per axis. Corner cuts can
    leave an extreme a fraction of a millimetre short; this tiny per-axis stretch closes it so
    the silhouette touches all six faces of the unit cube."""
    pts = [v for p in parts for v in p.verts]
    lo = [min(v[i] for v in pts) for i in range(3)]
    hi = [max(v[i] for v in pts) for i in range(3)]
    for p in parts:
        p.verts = [tuple(-0.5 * size[i] + (v[i] - lo[i]) * size[i] / (hi[i] - lo[i]) for i in range(3))
                   for v in p.verts]


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "Breakables"))
    ap = argparse.ArgumentParser(description="Generate the breakable crate, plank and glass pane OBJ/MTL files.")
    ap.add_argument("--out-dir", default=default_out, help="output folder (default: %(default)s)")
    args = ap.parse_args()
    os.makedirs(args.out_dir, exist_ok=True)

    for name, builder in MODELS.items():
        parts = builder()
        fit_to_bounds(parts, ROOT_SCALE[name])
        used = []
        for p in parts:
            if p.material not in used:
                used.append(p.material)
        obj_path = os.path.join(args.out_dir, name + ".obj")
        mtl_path = os.path.join(args.out_dir, name + ".mtl")
        write_mtl(mtl_path, name, used)
        write_obj(obj_path, os.path.basename(mtl_path), name, parts, ROOT_SCALE[name])
        total = sum(p.triangle_count() for p in parts)
        print("%s: %d triangles (%s)" % (obj_path, total,
                                          ", ".join("%s %d" % (p.name, p.triangle_count()) for p in parts)))


if __name__ == "__main__":
    main()
