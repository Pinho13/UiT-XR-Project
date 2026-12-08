"""
monitor_keypad_common.py - shared mesh helpers for generate_monitor.py and generate_keypad.py.

Standard library only. Follows the conventions of Tools/VRHeadset/generate_headset.py:
metres, Y up, one closed "o" object per named part, outward normals, CCW winding,
triangles and quads only. Smoothing groups: 0 = flat shaded, >0 = smooth within the group.
"""

import math
import os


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


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


# ----------------------------------------------------------------------------------------
# Mesh container
# ----------------------------------------------------------------------------------------

class Mesh:
    """One named part (may hold several closed shells)."""

    def __init__(self, name, material):
        self.name = name
        self.material = material
        self.verts = []
        self.faces = []            # (indices tuple, smoothing group)

    def add_vert(self, p):
        self.verts.append(tuple(p))
        return len(self.verts) - 1

    def add_face(self, idx, group=1):
        clean = []
        for i in idx:
            if i not in clean:
                clean.append(i)
        if len(clean) >= 3:
            self.faces.append((tuple(clean), group))

    def face_normal(self, idx):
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
                vol += dot(a, cross(self.verts[idx[k]], self.verts[idx[k + 1]])) / 6.0
        return vol

    def triangle_count(self):
        return sum(len(idx) - 2 for idx, _ in self.faces)

    def merge_shell(self, shell):
        """Appends a closed shell, flipping it first if it is inside-out."""
        flip = shell.signed_volume() < 0.0
        off = len(self.verts)
        self.verts.extend(shell.verts)
        for idx, g in shell.faces:
            idx = tuple(reversed(idx)) if flip else idx
            self.faces.append((tuple(i + off for i in idx), g))

    def corner_normals(self):
        acc, fnorms = {}, []
        for idx, g in self.faces:
            fn = self.face_normal(idx)
            fnorms.append(fn)
            if g:
                for i in idx:
                    acc[(i, g)] = add(acc.get((i, g), (0.0, 0.0, 0.0)), fn)
        result = []
        for (idx, g), fn in zip(self.faces, fnorms):
            if g == 0:
                result.append([normalize(fn)] * len(idx))
            else:
                result.append([normalize(acc[(i, g)]) for i in idx])
        return result


# ----------------------------------------------------------------------------------------
# Outlines (2D, counter-clockwise) and builders
# ----------------------------------------------------------------------------------------

def rrect(cx, cy, hw, hh, r, segs=3):
    """Rounded rectangle outline centred on (cx, cy). Always 4 * (segs + 1) points, starting
    in the (+, +) corner, so outlines with the same segs correspond point by point."""
    r = max(0.0, min(r, hw, hh))
    pts = []
    corners = [(hw - r, hh - r, 0.0), (-(hw - r), hh - r, 90.0),
               (-(hw - r), -(hh - r), 180.0), (hw - r, -(hh - r), 270.0)]
    for ox, oy, start in corners:
        for k in range(segs + 1):
            a = math.radians(start + 90.0 * k / segs)
            pts.append((cx + ox + r * math.cos(a), cy + oy + r * math.sin(a)))
    return pts


def xy(pts2d, z):
    """2D outline in the XY plane at depth z."""
    return [(x, y, z) for x, y in pts2d]


def xz(pts2d, y):
    """2D outline (x, z) in the horizontal plane at height y."""
    return [(x, y, z) for x, z in pts2d]


def loft(part, rings, groups, closed=False, cap_group=0):
    """Connects rings (lists of 3D points with equal counts) into one closed shell.

    groups: smoothing group per band (len(rings) - 1, or len(rings) when closed); a band's
            entry may also be a list with one group per ring edge (crisp profile edges).
    Open lofts get flat fan caps at both ends (the rings must be convex there).
    The shell is oriented outward automatically and merged into `part`."""
    shell = Mesh(part.name, part.material)
    ids = [[shell.add_vert(p) for p in ring] for ring in rings]
    n = len(rings[0])
    bands = len(rings) if closed else len(rings) - 1
    for i in range(bands):
        r0, r1 = ids[i], ids[(i + 1) % len(ids)]
        for k in range(n):
            k1 = (k + 1) % n
            g = groups[i][k] if isinstance(groups[i], (list, tuple)) else groups[i]
            shell.add_face((r0[k], r0[k1], r1[k1], r1[k]), g)
    if not closed:
        for ring_pts, ring_ids, rev in ((rings[0], ids[0], True), (rings[-1], ids[-1], False)):
            c = tuple(sum(p[j] for p in ring_pts) / n for j in range(3))
            ci = shell.add_vert(c)
            for k in range(n):
                k1 = (k + 1) % n
                tri = (ci, ring_ids[k1], ring_ids[k]) if rev else (ci, ring_ids[k], ring_ids[k1])
                shell.add_face(tri, cap_group)
    part.merge_shell(shell)


def chamfer_rect_profile(half_a, half_b, c):
    a, b = half_a, half_b
    return [(a, -b + c), (a, b - c), (a - c, b), (-a + c, b),
            (-a, b - c), (-a, -b + c), (-a + c, -b), (a - c, -b)]


def sweep_straight(part, p0, p1, width_axis, profile, edge_groups=None):
    """Straight extrusion of a 2D profile [(a = thickness, b = width)] from p0 to p1."""
    t = normalize(sub(p1, p0))
    w = normalize(sub(width_axis, mul(t, dot(width_axis, t))))
    nrm = cross(t, w)
    rings = [[add(p, add(mul(nrm, a), mul(w, b))) for a, b in profile] for p in (p0, p1)]
    loft(part, rings, [edge_groups or 1])


def lathe_closed(part, center, axis, profile, segs, groups=None):
    """Revolves a closed (radius, height) profile loop around `axis` -> ring/torus shell."""
    axis = normalize(axis)
    helper = (0.0, 1.0, 0.0) if abs(axis[1]) < 0.9 else (1.0, 0.0, 0.0)
    u = normalize(cross(helper, axis))
    v = cross(axis, u)
    rings = []
    for k in range(segs):
        a = 2.0 * math.pi * k / segs
        d = add(mul(u, math.cos(a)), mul(v, math.sin(a)))
        rings.append([add(center, add(mul(d, r), mul(axis, h))) for r, h in profile])
    # rings run around the axis; each ring holds the profile loop
    edge_groups = groups or [i + 1 for i in range(len(profile))]
    loft(part, rings, [edge_groups] * segs, closed=True)


def lathe_solid(part, center, axis, profile, segs, groups):
    """Revolves an open (radius, height) profile; first and last points are capped flat."""
    axis = normalize(axis)
    helper = (0.0, 1.0, 0.0) if abs(axis[1]) < 0.9 else (1.0, 0.0, 0.0)
    u = normalize(cross(helper, axis))
    v = cross(axis, u)
    rings = []
    for r, h in profile:
        c = add(center, mul(axis, h))
        rings.append([add(c, add(mul(u, r * math.cos(2.0 * math.pi * k / segs)),
                                 mul(v, r * math.sin(2.0 * math.pi * k / segs)))) for k in range(segs)])
    loft(part, rings, groups)


# ----------------------------------------------------------------------------------------
# Writers
# ----------------------------------------------------------------------------------------

def write_mtl(path, materials, title):
    with open(path, "w", newline="\n") as f:
        f.write("# %s materials (generated)\n" % title)
        for name, (kd, ks, ns, ke) in materials.items():
            f.write("\nnewmtl %s\n" % name)
            f.write("Ka 0.000 0.000 0.000\n")
            f.write("Kd %.3f %.3f %.3f\n" % kd)
            f.write("Ks %.3f %.3f %.3f\n" % ks)
            f.write("Ns %.1f\n" % ns)
            if ke:
                f.write("Ke %.3f %.3f %.3f\n" % ke)
            f.write("d 1.0\nillum 2\n")


def write_obj(path, mtl_name, parts, header_lines):
    v_off, n_off = 1, 1
    with open(path, "w", newline="\n") as f:
        for line in header_lines:
            f.write("# %s\n" % line)
        f.write("mtllib %s\n" % mtl_name)
        for part in parts:
            f.write("\no %s\ng %s\n" % (part.name, part.name))
            for v in part.verts:
                f.write("v %.6f %.6f %.6f\n" % v)
            nindex, nlist, face_nidx = {}, [], []
            for corners in part.corner_normals():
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


def write_model(out_dir, name, parts, materials, header_lines):
    os.makedirs(out_dir, exist_ok=True)
    obj_path = os.path.join(out_dir, name + ".obj")
    mtl_path = os.path.join(out_dir, name + ".mtl")
    write_mtl(mtl_path, materials, name)
    write_obj(obj_path, os.path.basename(mtl_path), parts, header_lines)
    total = 0
    for p in parts:
        total += p.triangle_count()
        print("  %-14s %5d tris" % (p.name, p.triangle_count()))
    print("Wrote %s (%d parts, %d triangles)" % (os.path.normpath(obj_path), len(parts), total))
    print("Wrote %s" % os.path.normpath(mtl_path))
    return obj_path
