"""
generate_headset.py - procedurally builds a low-poly VR headset as a Wavefront OBJ + MTL.

Standard library only (Python 3.8+). Run:

    python generate_headset.py                       # writes into Assets/Models/VRHeadset/
    python generate_headset.py --out-dir some/folder # custom output folder
    python generate_headset.py --name MyHeadset      # custom file base name

Conventions of the generated model
----------------------------------
* Units are metres, Y is up.
* The origin (0, 0, 0) is the centre of the face opening, i.e. where the wearer's eyes are.
* The wearer looks toward +Z: the visor front faces +Z, lenses and face cushion face -Z,
  and the head strap loops around the back of the head toward -Z.
* Because OBJ is right-handed, the wearer's LEFT side is +X (Unity flips X on import,
  so in Unity the left parts end up at -X, which is again the wearer's left).
* Every part is a separate closed mesh ("o" object) with outward-facing normals and
  counter-clockwise winding seen from outside. Faces are triangles or quads only.
"""

import argparse
import math
import os

# ----------------------------------------------------------------------------------------
# Dimensions (metres). Tweak these and re-run the script.
# ----------------------------------------------------------------------------------------

# Visor shell: a rounded box. Overall visor = cushion back (z=0) .. front panel (z~0.10).
SHELL_HALF_W = 0.095          # half width  -> 0.19 m
SHELL_HALF_H = 0.055          # half height -> 0.11 m
SHELL_Z_BACK = 0.012          # rear face of the shell (cushion sits in front of the eyes)
SHELL_Z_FRONT = 0.092         # front face of the shell
SHELL_RADIUS = 0.022          # edge rounding radius
SHELL_ROUND_SEGS = 3          # segments per 45 degrees of rounding

# Front panel: glossy faceplate, curved around the vertical axis.
PANEL_HALF_W = 0.086
PANEL_HALF_H = 0.047
PANEL_CORNER_R = 0.020
PANEL_Z_BACK = 0.086          # sits partly inside the shell front
PANEL_Z_FRONT = 0.094         # front surface at the panel's left/right edges
PANEL_BULGE = 0.006           # extra forward bulge at the centre (-> ~0.10 total depth)
PANEL_BEVEL = 0.0025          # size of the bevel around the front edge

# Face cushion: a padded ring swept around the face opening.
CUSHION_HALF_W = 0.080        # centre-line half width of the ring
CUSHION_HALF_H = 0.042        # centre-line half height of the ring
CUSHION_SHAPE_EXP = 4.0       # superellipse exponent of the ring outline (2 = ellipse)
CUSHION_WIDTH = 0.016         # radial width of the padding
CUSHION_DEPTH = 0.024         # depth along Z (from z=0 to the shell)
CUSHION_NOSE_HEIGHT = 0.020   # how far the nose cut-out lifts the bottom of the ring
CUSHION_NOSE_HALF_W = 0.028   # half width of the nose cut-out
CUSHION_SEGS = 52             # samples around the ring
CUSHION_PROFILE_SEGS = 10     # samples around the padding cross-section

# Dark plate behind the cushion that the lenses are mounted on.
LENS_PLATE_HALF_W = 0.074
LENS_PLATE_HALF_H = 0.040
LENS_PLATE_Z = (0.008, 0.0125)

# Lenses (short cylinders with a slightly domed glass, pointing to -Z).
LENS_IPD = 0.063              # distance between lens centres
LENS_RADIUS = 0.021
LENS_Z_BACK = 0.0095          # where the lens body meets the plate
LENS_LENGTH = 0.0055          # body length toward the eyes
LENS_DOME = 0.0025            # extra bulge of the glass
LENS_SEGS = 24

# Tracking cameras on the front corners of the faceplate.
CAM_X = 0.068
CAM_Y = 0.031
CAM_RADIUS = 0.0065
CAM_HEIGHT = 0.0035
CAM_SEGS = 12

# Power button (left side of the shell) and status LED (front panel, bottom centre).
BUTTON_Y = 0.004
BUTTON_Z = 0.052
BUTTON_RADIUS = 0.0045
BUTTON_HEIGHT = 0.0022
LED_Y = -0.036
LED_RADIUS = 0.0022
LED_HEIGHT = 0.0018

# Head strap. The head it wraps is ~0.16 m wide and ~0.20 m deep.
STRAP_SIDE_WIDTH = 0.030      # strap height (along Y) on the sides
STRAP_SIDE_THICK = 0.005
STRAP_BACK_WIDTH = 0.040      # the rear part is a bit wider and thicker
STRAP_BACK_THICK = 0.007
STRAP_DROP = 0.035            # the strap angles down toward the back of the head
STRAP_SAMPLES = 96            # samples along the whole side-back-side loop
STRAP_BACK_FRACTION = 0.40    # fraction of the loop that belongs to Strap_Back
# Strap centre-line control points (x, z) for the wearer's left half; mirrored for the right.
STRAP_POINTS_LEFT = [
    (0.0975, 0.062),          # anchored on the side of the shell
    (0.0975, 0.030),
    (0.0950, -0.010),
    (0.0890, -0.050),
    (0.0850, -0.100),
    (0.0760, -0.150),
    (0.0500, -0.193),
    (0.0000, -0.212),         # back of the head
]

STRAP_TOP_WIDTH = 0.026       # strap width along X
STRAP_TOP_THICK = 0.005
STRAP_TOP_SAMPLES = 32
# Top strap centre-line control points (y, z): from the top of the shell over the head.
STRAP_TOP_POINTS = [
    (0.0575, 0.058),
    (0.0600, 0.018),
    (0.0820, -0.030),
    (0.1120, -0.082),
    (0.1180, -0.120),
    (0.1000, -0.168),
    (0.0450, -0.207),
    (-0.015, -0.2155),        # tucks into the back strap
]

REAR_PAD_WIDTH = 0.052        # along Y
REAR_PAD_THICK = 0.012
REAR_PAD_SAMPLES = 24
REAR_PAD_FRACTION = 0.28      # fraction of the strap loop covered by the pad
REAR_PAD_PROFILE_SEGS = 12

# ----------------------------------------------------------------------------------------
# Materials: name -> (Kd diffuse, Ks specular, Ns shininess, Ke emissive or None)
# ----------------------------------------------------------------------------------------
MATERIALS = {
    "M_Shell_Plastic": ((0.86, 0.87, 0.88), (0.25, 0.25, 0.25), 60.0, None),
    "M_Front_Gloss":   ((0.03, 0.03, 0.035), (0.90, 0.90, 0.90), 250.0, None),
    "M_Fabric_Dark":   ((0.16, 0.16, 0.17), (0.03, 0.03, 0.03), 8.0, None),
    "M_Cushion_Foam":  ((0.11, 0.11, 0.12), (0.05, 0.05, 0.05), 12.0, None),
    "M_Inner_Dark":    ((0.06, 0.06, 0.065), (0.10, 0.10, 0.10), 30.0, None),
    "M_Lens_Glass":    ((0.02, 0.03, 0.05), (1.00, 1.00, 1.00), 400.0, None),
    "M_Camera_Lens":   ((0.01, 0.01, 0.012), (0.80, 0.80, 0.80), 300.0, None),
    "M_Button_Grey":   ((0.45, 0.46, 0.48), (0.30, 0.30, 0.30), 80.0, None),
    "M_LED_Green":     ((0.10, 0.90, 0.30), (0.50, 0.50, 0.50), 100.0, (0.10, 1.00, 0.30)),
}

# ----------------------------------------------------------------------------------------
# Small vector helpers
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


def length(a):
    return math.sqrt(dot(a, a))


def normalize(a):
    n = length(a)
    return (a[0] / n, a[1] / n, a[2] / n) if n > 1e-12 else (0.0, 0.0, 0.0)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3.0 - 2.0 * t)


# ----------------------------------------------------------------------------------------
# Mesh container
# ----------------------------------------------------------------------------------------


class Mesh:
    """One named part. Faces carry a smoothing group: 0 = flat shaded, >0 = smooth
    (normals averaged only across faces of the same group, so group borders stay crisp)."""

    def __init__(self, name, material):
        self.name = name
        self.material = material
        self.verts = []           # list of (x, y, z)
        self.faces = []           # list of (indices tuple, group)
        self.fixed_normals = {}   # optional exact normals: vertex index -> normal

    def add_vert(self, p, normal=None):
        self.verts.append(tuple(p))
        if normal is not None:
            self.fixed_normals[len(self.verts) - 1] = normalize(normal)
        return len(self.verts) - 1

    def add_face(self, idx, group=1):
        # Drop degenerate corners (repeated indices), keep tris and quads only.
        clean = []
        for i in idx:
            if i not in clean:
                clean.append(i)
        if len(clean) >= 3:
            self.faces.append((tuple(clean), group))

    # --- geometry queries -----------------------------------------------------------
    def face_normal(self, idx):
        """Newell normal (unnormalised, length = 2 * area)."""
        n = [0.0, 0.0, 0.0]
        for k in range(len(idx)):
            a = self.verts[idx[k]]
            b = self.verts[idx[(k + 1) % len(idx)]]
            n[0] += (a[1] - b[1]) * (a[2] + b[2])
            n[1] += (a[2] - b[2]) * (a[0] + b[0])
            n[2] += (a[0] - b[0]) * (a[1] + b[1])
        return tuple(n)

    def signed_volume(self):
        vol = 0.0
        for idx, _ in self.faces:
            a = self.verts[idx[0]]
            for k in range(1, len(idx) - 1):
                b, c = self.verts[idx[k]], self.verts[idx[k + 1]]
                vol += dot(a, cross(b, c)) / 6.0
        return vol

    def orient_outward(self):
        """Safety net for closed meshes: if the whole shell is inside-out, flip it."""
        if self.signed_volume() < 0.0:
            self.faces = [(tuple(reversed(idx)), g) for idx, g in self.faces]
            self.fixed_normals = {}  # explicit normals would now be wrong; recompute

    def triangle_count(self):
        return sum(len(idx) - 2 for idx, _ in self.faces)

    # --- normals ----------------------------------------------------------------------
    def corner_normals(self):
        """Returns, per face, a list of normals (one per corner)."""
        acc = {}
        fnorms = []
        for idx, g in self.faces:
            fn = self.face_normal(idx)
            fnorms.append(fn)
            if g:
                for i in idx:
                    key = (i, g)
                    s = acc.get(key, (0.0, 0.0, 0.0))
                    acc[key] = add(s, fn)
        result = []
        for (idx, g), fn in zip(self.faces, fnorms):
            if g == 0:
                n = normalize(fn)
                result.append([n] * len(idx))
            else:
                corners = []
                for i in idx:
                    if i in self.fixed_normals:
                        corners.append(self.fixed_normals[i])
                    else:
                        corners.append(normalize(acc[(i, g)]))
                result.append(corners)
        return result


# ----------------------------------------------------------------------------------------
# Primitive builders
# ----------------------------------------------------------------------------------------


def rounded_box(mesh, center, half, radius, segs, group=1):
    """Box with all edges and corners rounded (cube-sphere construction).

    Each axis is sampled as (inner offset, tangent) pairs: an arc on the negative side,
    a flat span, an arc on the positive side. A vertex is
        inner_corner + radius * normalize(tangent vector)
    so neighbouring cube faces meet exactly at the seams and normals are exact."""
    def axis_samples(h):
        inner = h - radius
        out = []
        for k in range(segs + 1):                      # -45deg .. 0deg on the negative side
            ang = math.radians(-45.0 + 45.0 * k / segs)
            out.append((-inner, math.tan(ang)))
        for k in range(segs + 1):                      # 0deg .. +45deg on the positive side
            ang = math.radians(45.0 * k / segs)
            out.append((inner, math.tan(ang)))
        return out

    samples = [axis_samples(h) for h in half]
    weld = {}

    def vert(inner, tang):
        n = normalize(tang)
        p = add(center, add(inner, mul(n, radius)))
        key = tuple(round(c, 9) for c in p)
        if key not in weld:
            weld[key] = mesh.add_vert(p, n)
        return weld[key]

    # (normal axis, sign, u axis, v axis) chosen so that u x v points outward.
    faces = [(0, 1, 1, 2), (0, -1, 2, 1), (1, 1, 2, 0), (1, -1, 0, 2), (2, 1, 0, 1), (2, -1, 1, 0)]
    for ax, sign, ua, va in faces:
        su, sv = samples[ua], samples[va]
        grid = []
        for iu, (inner_u, tan_u) in enumerate(su):
            row = []
            for iv, (inner_v, tan_v) in enumerate(sv):
                inner = [0.0, 0.0, 0.0]
                tang = [0.0, 0.0, 0.0]
                inner[ax] = sign * (half[ax] - radius)
                tang[ax] = float(sign)
                inner[ua], tang[ua] = inner_u, tan_u
                inner[va], tang[va] = inner_v, tan_v
                row.append(vert(tuple(inner), tuple(tang)))
            grid.append(row)
        for iu in range(len(su) - 1):
            for iv in range(len(sv) - 1):
                mesh.add_face((grid[iu][iv], grid[iu + 1][iv], grid[iu + 1][iv + 1], grid[iu][iv + 1]), group)


def lathe(mesh, base, axis, profile, groups, segs):
    """Surface of revolution around `axis` starting at `base`.

    profile: list of (radius, height) going from the bottom pole to the top pole.
    groups:  smoothing group for each profile segment (len(profile) - 1 entries).
    Points with radius 0 become single pole vertices (triangle fans)."""
    axis = normalize(axis)
    helper = (0.0, 1.0, 0.0) if abs(axis[1]) < 0.9 else (1.0, 0.0, 0.0)
    u = normalize(cross(helper, axis))
    v = cross(axis, u)                     # (u, v, axis) is right-handed
    rings = []
    for r, h in profile:
        c = add(base, mul(axis, h))
        if r < 1e-12:
            rings.append([mesh.add_vert(c)] * segs)
        else:
            ring = []
            for k in range(segs):
                a = 2.0 * math.pi * k / segs
                ring.append(mesh.add_vert(add(c, add(mul(u, r * math.cos(a)), mul(v, r * math.sin(a))))))
            rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(segs):
            k1 = (k + 1) % segs
            # Profile goes upward along the axis, angle increases counter-clockwise
            # around it, so (r0[k], r0[k1], r1[k1], r1[k]) faces outward.
            mesh.add_face((r0[k], r0[k1], r1[k1], r1[k]), groups[i])


def rounded_rect_outline(half_w, half_h, corner_r, segs_per_corner=6):
    """Counter-clockwise (seen from +Z) rounded rectangle outline in XY."""
    pts = []
    corners = [(half_w - corner_r, half_h - corner_r, 0.0),
               (-(half_w - corner_r), half_h - corner_r, 90.0),
               (-(half_w - corner_r), -(half_h - corner_r), 180.0),
               (half_w - corner_r, -(half_h - corner_r), 270.0)]
    for cx, cy, start in corners:
        for k in range(segs_per_corner + 1):
            a = math.radians(start + 90.0 * k / segs_per_corner)
            pts.append((cx + corner_r * math.cos(a), cy + corner_r * math.sin(a)))
    return pts


def slab(mesh, outline, z_back, z_front_fn, bevel, cap_rings=4, groups=(1, 2, 3, 4)):
    """Extrudes a convex CCW outline (XY) along +Z into a closed slab.

    z_front_fn(x, y) gives the (possibly curved) front surface. The front edge gets a
    small bevel. The front cap is built from concentric rings so curvature is visible.
    groups = (front cap, bevel, side wall, back cap) smoothing groups."""
    n = len(outline)
    cx = sum(p[0] for p in outline) / n
    cy = sum(p[1] for p in outline) / n

    def scaled(s, inset=0.0):
        out = []
        for x, y in outline:
            dx, dy = x - cx, y - cy
            d = math.hypot(dx, dy)
            k = s * max(0.0, d - inset) / d if d > 1e-12 else 0.0
            out.append((cx + dx * k, cy + dy * k))
        return out

    def ring(points2d, zfn):
        return [mesh.add_vert((x, y, zfn(x, y))) for x, y in points2d]

    back = ring(outline, lambda x, y: z_back)
    side_top = ring(outline, lambda x, y: z_front_fn(x, y) - bevel)
    front_rings = []
    for k in range(cap_rings):
        s = 1.0 - k / cap_rings
        front_rings.append(ring(scaled(s, bevel), z_front_fn))
    front_center = mesh.add_vert((cx, cy, z_front_fn(cx, cy)))
    back_center = mesh.add_vert((cx, cy, z_back))

    g_front, g_bevel, g_side, g_back = groups
    for i in range(n):
        j = (i + 1) % n
        # side wall: outline is CCW seen from +Z, wall goes from back (low z) to front
        mesh.add_face((back[i], back[j], side_top[j], side_top[i]), g_side)
        mesh.add_face((side_top[i], side_top[j], front_rings[0][j], front_rings[0][i]), g_bevel)
        for k in range(cap_rings - 1):
            a, b = front_rings[k], front_rings[k + 1]
            mesh.add_face((a[i], a[j], b[j], b[i]), g_front)
        mesh.add_face((front_rings[-1][i], front_rings[-1][j], front_center), g_front)
        mesh.add_face((back[j], back[i], back_center), g_back)


def catmull_rom(points, samples):
    """Uniform Catmull-Rom spline through 3D points (ends clamped). Returns `samples` points."""
    pts = [points[0]] + list(points) + [points[-1]]
    segs = len(points) - 1
    out = []
    for s in range(samples):
        t = s / (samples - 1) * segs
        i = min(int(t), segs - 1)
        u = t - i
        p0, p1, p2, p3 = pts[i], pts[i + 1], pts[i + 2], pts[i + 3]
        out.append(tuple(
            0.5 * (2 * p1[c] + (-p0[c] + p2[c]) * u + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * u * u
                   + (-p0[c] + 3 * p1[c] - 3 * p2[c] + p3[c]) * u * u * u)
            for c in range(3)))
    return out


def path_frames(path, width_ref):
    """Per-point (tangent, thickness axis, width axis). width_ref is a vector roughly along
    the strap's width; it is made perpendicular to the tangent at each point."""
    frames = []
    for i in range(len(path)):
        a = path[max(i - 1, 0)]
        b = path[min(i + 1, len(path) - 1)]
        t = normalize(sub(b, a))
        w = normalize(sub(width_ref, mul(t, dot(width_ref, t))))
        n = cross(t, w)
        frames.append((t, n, w))
    return frames


def sweep(mesh, path, frames, profile, closed_path=False, scale_fn=None, profile_groups=None):
    """Sweeps a closed 2D profile [(thick, width)] along a 3D path.

    Open paths get flat fan caps at both ends, so the result is always a closed mesh.
    profile_groups: smoothing group per profile edge (default: all smooth, group 1)."""
    m = len(profile)
    if profile_groups is None:
        profile_groups = [1] * m
    rings = []
    for i, (p, (t, n, w)) in enumerate(zip(path, frames)):
        s = scale_fn(i / (len(path) - 1)) if scale_fn else 1.0
        rings.append([mesh.add_vert(add(p, add(mul(n, a * s), mul(w, b * s)))) for a, b in profile])
    count = len(rings) if closed_path else len(rings) - 1
    for i in range(count):
        r0, r1 = rings[i], rings[(i + 1) % len(rings)]
        for j in range(m):
            j1 = (j + 1) % m
            mesh.add_face((r0[j], r0[j1], r1[j1], r1[j]), profile_groups[j])
    if not closed_path:
        first, last = rings[0], rings[-1]
        c0 = mesh.add_vert(path[0])
        c1 = mesh.add_vert(path[-1])
        for j in range(m):
            j1 = (j + 1) % m
            mesh.add_face((c0, first[j1], first[j]), 0)
            mesh.add_face((c1, last[j], last[j1]), 0)


def rounded_profile(half_a, half_b, segs, exponent=4.0):
    """Superellipse cross-section (counter-clockwise in the (a, b) plane)."""
    pts = []
    for k in range(segs):
        ang = 2.0 * math.pi * k / segs + math.pi / segs
        c, s = math.cos(ang), math.sin(ang)
        pts.append((half_a * math.copysign(abs(c) ** (2.0 / exponent), c),
                    half_b * math.copysign(abs(s) ** (2.0 / exponent), s)))
    return pts


def chamfer_rect_profile(half_a, half_b, chamfer):
    """Rectangle with chamfered corners (8 points, counter-clockwise)."""
    a, b, c = half_a, half_b, chamfer
    return [(a, -b + c), (a, b - c), (a - c, b), (-a + c, b),
            (-a, b - c), (-a, -b + c), (-a + c, -b), (a - c, -b)]


def chamfer_groups():
    # long sides smooth along the strap, chamfers their own group -> crisp but soft edges
    return [1, 2, 3, 4, 5, 6, 7, 8]


# ----------------------------------------------------------------------------------------
# Headset parts
# ----------------------------------------------------------------------------------------


def build_visor_shell():
    m = Mesh("Visor_Shell", "M_Shell_Plastic")
    zc = 0.5 * (SHELL_Z_BACK + SHELL_Z_FRONT)
    half = (SHELL_HALF_W, SHELL_HALF_H, 0.5 * (SHELL_Z_FRONT - SHELL_Z_BACK))
    rounded_box(m, (0.0, 0.0, zc), half, SHELL_RADIUS, SHELL_ROUND_SEGS)
    return m


def panel_front_z(x, y):
    """Front surface of the faceplate: curved horizontally, gently vertically."""
    fx = (x / PANEL_HALF_W) ** 2
    fy = (y / PANEL_HALF_H) ** 2
    return PANEL_Z_FRONT + PANEL_BULGE * (1.0 - fx) * (1.0 - 0.25 * fy)


def build_front_panel():
    m = Mesh("Front_Panel", "M_Front_Gloss")
    outline = rounded_rect_outline(PANEL_HALF_W, PANEL_HALF_H, PANEL_CORNER_R, 6)
    slab(m, outline, PANEL_Z_BACK, panel_front_z, PANEL_BEVEL, cap_rings=4)
    return m


def cushion_path():
    """Superellipse ring around the eyes, lifted at the bottom centre for the nose."""
    pts = []
    n = CUSHION_SEGS
    e = 2.0 / CUSHION_SHAPE_EXP
    for k in range(n):
        a = 2.0 * math.pi * k / n
        c, s = math.cos(a), math.sin(a)
        x = CUSHION_HALF_W * math.copysign(abs(c) ** e, c)
        y = CUSHION_HALF_H * math.copysign(abs(s) ** e, s)
        if y < 0.0 and abs(x) < CUSHION_NOSE_HALF_W:
            y += CUSHION_NOSE_HEIGHT * math.cos(0.5 * math.pi * x / CUSHION_NOSE_HALF_W) ** 2
        pts.append((x, y, 0.5 * CUSHION_DEPTH))
    return pts


def build_face_cushion():
    m = Mesh("Face_Cushion", "M_Cushion_Foam")
    path = cushion_path()
    n = len(path)
    frames = []
    for i in range(n):
        t = normalize(sub(path[(i + 1) % n], path[i - 1]))
        w = (0.0, 0.0, 1.0)                       # profile 'b' axis = depth (Z)
        frames.append((t, cross(t, w), w))        # profile 'a' axis = radial (outward)
    profile = rounded_profile(0.5 * CUSHION_WIDTH, 0.5 * CUSHION_DEPTH, CUSHION_PROFILE_SEGS, 3.0)
    sweep(m, path, frames, profile, closed_path=True)
    return m


def build_lens_plate():
    m = Mesh("Lens_Plate", "M_Inner_Dark")
    outline = rounded_rect_outline(LENS_PLATE_HALF_W, LENS_PLATE_HALF_H, 0.025, 5)
    z0, z1 = LENS_PLATE_Z
    slab(m, outline, z0, lambda x, y: z1, 0.0008, cap_rings=1)
    return m


def build_lens(name, x):
    m = Mesh(name, "M_Lens_Glass")
    r, L, d = LENS_RADIUS, LENS_LENGTH, LENS_DOME
    # Lathe along -Z (toward the eyes), starting at the plate.
    profile = [(0.0, 0.0), (r, 0.0), (r, L - 0.001), (r - 0.0012, L),
               (r * 0.75, L + d * 0.55), (r * 0.40, L + d * 0.92), (0.0, L + d)]
    groups = [0, 1, 2, 3, 3, 3]
    lathe(m, (x, 0.0, LENS_Z_BACK), (0.0, 0.0, -1.0), profile, groups, LENS_SEGS)
    return m


def build_tracking_camera(name, x, y):
    m = Mesh(name, "M_Camera_Lens")
    r, h = CAM_RADIUS, CAM_HEIGHT
    z0 = panel_front_z(x, y) - 0.002
    profile = [(0.0, 0.0), (r, 0.0), (r, h - 0.0008), (r - 0.0008, h), (r * 0.5, h + 0.0006), (0.0, h + 0.0008)]
    lathe(m, (x, y, z0), (0.0, 0.0, 1.0), profile, [0, 1, 2, 3, 3], CAM_SEGS)
    return m


def build_power_button():
    m = Mesh("Power_Button", "M_Button_Grey")
    r, h = BUTTON_RADIUS, BUTTON_HEIGHT
    profile = [(0.0, 0.0), (r, 0.0), (r, h - 0.0007), (r - 0.0007, h), (0.0, h)]
    # On the wearer's left (+X) side of the shell, sticking out along +X.
    lathe(m, (SHELL_HALF_W - 0.001, BUTTON_Y, BUTTON_Z), (1.0, 0.0, 0.0), profile, [0, 1, 2, 0], 16)
    return m


def build_status_led():
    m = Mesh("Status_LED", "M_LED_Green")
    r, h = LED_RADIUS, LED_HEIGHT
    z0 = panel_front_z(0.0, LED_Y) - 0.0012
    profile = [(0.0, 0.0), (r, 0.0), (r, h * 0.5), (r * 0.7, h * 0.9), (0.0, h)]
    lathe(m, (0.0, LED_Y, z0), (0.0, 0.0, 1.0), profile, [0, 1, 2, 2], 12)
    return m


def strap_loop():
    """Full strap centre-line: left front -> back of head -> right front (3D points)."""
    ctrl2d = STRAP_POINTS_LEFT + [(-x, z) for x, z in reversed(STRAP_POINTS_LEFT[:-1])]
    z_front, z_back = STRAP_POINTS_LEFT[0][1], STRAP_POINTS_LEFT[-1][1]

    def y_at(z):
        return -STRAP_DROP * smoothstep(0.02, z_back, z)

    ctrl = [(x, y_at(z), z) for x, z in ctrl2d]
    pts = catmull_rom(ctrl, STRAP_SAMPLES)
    # Re-apply the drop on the sampled points so it is smooth along the curve.
    return [(p[0], y_at(p[2]), p[2]) for p in pts]


def strap_pieces():
    loop = strap_loop()
    n = len(loop)
    a = int(round(n * (1.0 - STRAP_BACK_FRACTION) / 2.0))   # samples per side strap
    # Pieces share their boundary point so they meet without a gap (symmetric split).
    return loop, loop[:a + 1], loop[a:n - a], loop[n - 1 - a:]


def build_strap(name, path, width, thick, material="M_Fabric_Dark"):
    m = Mesh(name, material)
    frames = path_frames(path, (0.0, 1.0, 0.0))
    profile = chamfer_rect_profile(0.5 * thick, 0.5 * width, min(0.0015, 0.3 * thick))
    sweep(m, path, frames, profile, closed_path=False, profile_groups=chamfer_groups())
    return m


def build_strap_top():
    ctrl = [(0.0, y, z) for y, z in STRAP_TOP_POINTS]
    path = catmull_rom(ctrl, STRAP_TOP_SAMPLES)
    m = Mesh("Strap_Top", "M_Fabric_Dark")
    frames = path_frames(path, (1.0, 0.0, 0.0))
    profile = chamfer_rect_profile(0.5 * STRAP_TOP_THICK, 0.5 * STRAP_TOP_WIDTH, 0.0015)
    sweep(m, path, frames, profile, closed_path=False, profile_groups=chamfer_groups())
    return m


def build_rear_pad(loop):
    """Soft pad on the inside of the back strap, tapered at both ends."""
    n = len(loop)
    pad_n = int(round(n * REAR_PAD_FRACTION))
    a = (n - pad_n) // 2
    section = loop[a:a + pad_n + 1]
    frames = path_frames(section, (0.0, 1.0, 0.0))
    offset = 0.5 * STRAP_BACK_THICK + 0.5 * REAR_PAD_THICK - 0.001
    # The frame's thickness axis points away from the head; move the pad toward the head.
    raw = [sub(p, mul(f[1], offset)) for p, f in zip(section, frames)]
    path = catmull_rom(raw, REAR_PAD_SAMPLES)
    frames = path_frames(path, (0.0, 1.0, 0.0))
    m = Mesh("Rear_Pad", "M_Cushion_Foam")
    profile = rounded_profile(0.5 * REAR_PAD_THICK, 0.5 * REAR_PAD_WIDTH, REAR_PAD_PROFILE_SEGS, 3.0)

    def taper(t):
        return 0.35 + 0.65 * math.sin(math.pi * t) ** 0.4

    sweep(m, path, frames, profile, closed_path=False, scale_fn=taper)
    return m


def build_headset():
    parts = [build_visor_shell(), build_front_panel(), build_face_cushion(), build_lens_plate(),
             build_lens("Lens_L", +0.5 * LENS_IPD), build_lens("Lens_R", -0.5 * LENS_IPD)]
    # Corner tracking cameras (L = wearer's left = +X).
    for label, sx, sy in (("TL", 1, 1), ("TR", -1, 1), ("BL", 1, -1), ("BR", -1, -1)):
        parts.append(build_tracking_camera("Tracking_Cam_" + label, sx * CAM_X, sy * CAM_Y))
    parts += [build_power_button(), build_status_led()]
    loop, side_l, back, side_r = strap_pieces()
    parts += [build_strap("Strap_Side_L", side_l, STRAP_SIDE_WIDTH, STRAP_SIDE_THICK),
              build_strap("Strap_Back", back, STRAP_BACK_WIDTH, STRAP_BACK_THICK),
              build_strap("Strap_Side_R", side_r, STRAP_SIDE_WIDTH, STRAP_SIDE_THICK),
              build_strap_top(), build_rear_pad(loop)]
    for p in parts:
        p.orient_outward()
    return parts


# ----------------------------------------------------------------------------------------
# Writers
# ----------------------------------------------------------------------------------------


def write_mtl(path):
    with open(path, "w", newline="\n") as f:
        f.write("# VR headset materials (generated by generate_headset.py)\n")
        for name, (kd, ks, ns, ke) in MATERIALS.items():
            f.write("\nnewmtl %s\n" % name)
            f.write("Ka 0.000 0.000 0.000\n")
            f.write("Kd %.3f %.3f %.3f\n" % kd)
            f.write("Ks %.3f %.3f %.3f\n" % ks)
            f.write("Ns %.1f\n" % ns)
            if ke:
                f.write("Ke %.3f %.3f %.3f\n" % ke)
            f.write("d 1.0\nillum %d\n" % (2 if ns < 200 else 3))


def write_obj(path, mtl_name, parts):
    v_off, n_off = 1, 1
    with open(path, "w", newline="\n") as f:
        f.write("# Low-poly VR headset (generated by generate_headset.py)\n")
        f.write("# Units: metres, Y up. Origin = centre of the face opening (eyes).\n")
        f.write("# Face opening/lenses point to -Z, visor front faces +Z. Wearer's left = +X.\n")
        f.write("mtllib %s\n" % mtl_name)
        for part in parts:
            f.write("\no %s\n" % part.name)
            for v in part.verts:
                f.write("v %.6f %.6f %.6f\n" % v)
            corner_normals = part.corner_normals()
            # de-duplicate normals within the part
            nindex, nlist = {}, []
            face_nidx = []
            for corners in corner_normals:
                ids = []
                for nrm in corners:
                    key = tuple(round(c, 5) for c in nrm)
                    if key not in nindex:
                        nindex[key] = len(nlist)
                        nlist.append(key)
                    ids.append(nindex[key])
                face_nidx.append(ids)
            for nrm in nlist:
                f.write("vn %.5f %.5f %.5f\n" % nrm)
            f.write("usemtl %s\n" % part.material)
            current_s = None
            for (idx, g), nids in zip(part.faces, face_nidx):
                s = "off" if g == 0 else "1"
                if s != current_s:
                    f.write("s %s\n" % s)
                    current_s = s
                f.write("f " + " ".join("%d//%d" % (i + v_off, n + n_off) for i, n in zip(idx, nids)) + "\n")
            v_off += len(part.verts)
            n_off += len(nlist)


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default_out = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "VRHeadset"))
    ap = argparse.ArgumentParser(description="Generate a low-poly VR headset OBJ/MTL.")
    ap.add_argument("--out-dir", default=default_out, help="output folder (default: %(default)s)")
    ap.add_argument("--name", default="VRHeadset", help="base file name (default: %(default)s)")
    args = ap.parse_args()

    os.makedirs(args.out_dir, exist_ok=True)
    parts = build_headset()
    obj_path = os.path.join(args.out_dir, args.name + ".obj")
    mtl_path = os.path.join(args.out_dir, args.name + ".mtl")
    write_mtl(mtl_path)
    write_obj(obj_path, os.path.basename(mtl_path), parts)

    total = 0
    for p in parts:
        total += p.triangle_count()
        print("  %-16s %5d tris" % (p.name, p.triangle_count()))
    print("Wrote %s (%d parts, %d triangles)" % (obj_path, len(parts), total))
    print("Wrote %s" % mtl_path)


if __name__ == "__main__":
    main()
