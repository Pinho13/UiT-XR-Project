"""
fh_meshkit.py - small mesh toolkit shared by generate_flashlight.py and generate_hammer.py.

Standard library only. Adapted from Tools/VRHeadset/generate_headset.py, with two additions:
  * a face can carry its own material (one "o" part may use several usemtl blocks);
  * several closed shells can be merged into one part (each shell is oriented on its own).

Conventions: metres, Y up, triangles/quads only, every shell closed, CCW winding seen from
outside (outward normals). Faces carry a smoothing group: 0 = flat shaded, >0 = smooth
(normals averaged only across faces of the same group, so group borders stay crisp).
"""

import math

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


def length(a):
    return math.sqrt(dot(a, a))


def normalize(a):
    n = length(a)
    return (a[0] / n, a[1] / n, a[2] / n) if n > 1e-12 else (0.0, 0.0, 0.0)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


# ----------------------------------------------------------------------------------------
# Mesh container
# ----------------------------------------------------------------------------------------


class Mesh:
    """One named part (an OBJ "o" object). `material` is the default for new faces."""

    def __init__(self, name, material):
        self.name = name
        self.material = material
        self.verts = []
        self.faces = []           # (indices tuple, smoothing group, material)

    def add_vert(self, p):
        self.verts.append(tuple(p))
        return len(self.verts) - 1

    def add_face(self, idx, group=1, material=None):
        clean = []
        for i in idx:
            if i not in clean:
                clean.append(i)
        if len(clean) >= 3:
            self.faces.append((tuple(clean), group, material or self.material))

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
        for idx, _, _ in self.faces:
            a = self.verts[idx[0]]
            for k in range(1, len(idx) - 1):
                vol += dot(a, cross(self.verts[idx[k]], self.verts[idx[k + 1]])) / 6.0
        return vol

    def orient_outward(self):
        if self.signed_volume() < 0.0:
            self.faces = [(tuple(reversed(idx)), g, m) for idx, g, m in self.faces]

    def merge(self, other, offset=(0.0, 0.0, 0.0)):
        """Appends another (already oriented) shell to this part."""
        base = len(self.verts)
        for v in other.verts:
            self.verts.append(add(v, offset))
        for idx, g, m in other.faces:
            # shells share no vertices, so their smoothing groups never mix
            self.faces.append((tuple(i + base for i in idx), g, m))

    def translate(self, offset):
        self.verts = [add(v, offset) for v in self.verts]
        return self

    def triangle_count(self):
        return sum(len(idx) - 2 for idx, _, _ in self.faces)

    def corner_normals(self):
        acc, fnorms = {}, []
        for idx, g, _ in self.faces:
            fn = self.face_normal(idx)
            fnorms.append(fn)
            if g:
                for i in idx:
                    acc[(i, g)] = add(acc.get((i, g), (0.0, 0.0, 0.0)), normalize(fn))
        out = []
        for (idx, g, _), fn in zip(self.faces, fnorms):
            if g == 0:
                out.append([normalize(fn)] * len(idx))
            else:
                out.append([normalize(acc[(i, g)]) for i in idx])
        return out


def shell(name="shell", material=None):
    return Mesh(name, material)


def finish(mesh):
    mesh.orient_outward()
    return mesh


# ----------------------------------------------------------------------------------------
# Builders (all produce closed shells; call finish() / merge them into a part)
# ----------------------------------------------------------------------------------------


def axis_frame(axis):
    """Right-handed (u, v, axis) frame. For +Z: u=+X, v=+Y. For +Y: u=+Z, v=+X. For +X: u=+Y, v=+Z."""
    axis = normalize(axis)
    table = {(0.0, 0.0, 1.0): ((1, 0, 0), (0, 1, 0)), (0.0, 1.0, 0.0): ((0, 0, 1), (1, 0, 0)),
             (1.0, 0.0, 0.0): ((0, 1, 0), (0, 0, 1))}
    key = tuple(float(round(c)) for c in axis)
    if key in table:
        u, v = table[key]
        return tuple(map(float, u)), tuple(map(float, v)), axis
    helper = (0.0, 1.0, 0.0) if abs(axis[1]) < 0.9 else (1.0, 0.0, 0.0)
    u = normalize(cross(helper, axis))
    return u, cross(axis, u), axis


def superellipse(a, b, t, exponent):
    c, s = math.cos(t), math.sin(t)
    e = 2.0 / exponent
    return (a * math.copysign(abs(c) ** e, c), b * math.copysign(abs(s) ** e, s))


def loft(mesh, base, axis, profile, groups, segs, ratio=1.0, phase=0.0, exponent=2.0,
         materials=None):
    """Surface of revolution (generalised): cross-sections are ellipses / superellipses.

    profile: list of (r, h) from one pole to the other, h measured along `axis` from `base`.
             The section's semi-axis along the frame's u is r, along v it is r * ratio.
    groups:  smoothing group per profile segment; materials: optional material per segment.
    A point with r == 0 becomes a single pole vertex (triangle fan)."""
    u, v, ax = axis_frame(axis)
    rings = []
    for r, h in profile:
        c = add(base, mul(ax, h))
        if r < 1e-12:
            rings.append([mesh.add_vert(c)] * segs)
            continue
        ring = []
        for k in range(segs):
            t = phase + 2.0 * math.pi * k / segs
            a, b = superellipse(r, r * ratio, t, exponent)
            ring.append(mesh.add_vert(add(c, add(mul(u, a), mul(v, b)))))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        mat = materials[i] if materials else None
        for k in range(segs):
            k1 = (k + 1) % segs
            mesh.add_face((r0[k], r0[k1], r1[k1], r1[k]), groups[i], mat)
    return mesh


def ring_loft(mesh, rings, groups):
    """Connects a cyclic list of equal-length 3D point loops into a closed torus-like shell
    (e.g. a block with a hole through it). groups: one per ring pair (len(rings))."""
    ids = [[mesh.add_vert(p) for p in ring] for ring in rings]
    n = len(ids[0])
    for i in range(len(ids)):
        r0, r1 = ids[i], ids[(i + 1) % len(ids)]
        for k in range(n):
            k1 = (k + 1) % n
            mesh.add_face((r0[k], r0[k1], r1[k1], r1[k]), groups[i])
    return mesh


def rounded_box(mesh, center, half, radius, segs, group=1):
    """Box with all edges and corners rounded (cube-sphere construction, from the headset)."""
    def axis_samples(h):
        inner = h - radius
        out = []
        for k in range(segs + 1):
            out.append((-inner, math.tan(math.radians(-45.0 + 45.0 * k / segs))))
        for k in range(segs + 1):
            out.append((inner, math.tan(math.radians(45.0 * k / segs))))
        return out

    samples = [axis_samples(h) for h in half]
    weld = {}

    def vert(inner, tang):
        p = add(center, add(inner, mul(normalize(tang), radius)))
        key = tuple(round(c, 9) for c in p)
        if key not in weld:
            weld[key] = mesh.add_vert(p)
        return weld[key]

    faces = [(0, 1, 1, 2), (0, -1, 2, 1), (1, 1, 2, 0), (1, -1, 0, 2), (2, 1, 0, 1), (2, -1, 1, 0)]
    for ax, sign, ua, va in faces:
        su, sv = samples[ua], samples[va]
        grid = []
        for inner_u, tan_u in su:
            row = []
            for inner_v, tan_v in sv:
                inner, tang = [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]
                inner[ax], tang[ax] = sign * (half[ax] - radius), float(sign)
                inner[ua], tang[ua] = inner_u, tan_u
                inner[va], tang[va] = inner_v, tan_v
                row.append(vert(tuple(inner), tuple(tang)))
            grid.append(row)
        for iu in range(len(su) - 1):
            for iv in range(len(sv) - 1):
                mesh.add_face((grid[iu][iv], grid[iu + 1][iv], grid[iu + 1][iv + 1], grid[iu][iv + 1]), group)
    return mesh


def catmull_rom(points, samples):
    """Uniform Catmull-Rom through 2D/3D points, `samples` + 1 output points."""
    pts = [points[0]] + list(points) + [points[-1]]
    n = len(points) - 1
    out = []
    for s in range(samples + 1):
        t = s * n / samples
        i = min(int(t), n - 1)
        f = t - i
        p0, p1, p2, p3 = pts[i], pts[i + 1], pts[i + 2], pts[i + 3]
        out.append(tuple(0.5 * (2 * p1[k] + (-p0[k] + p2[k]) * f + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * f * f
                                + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * f ** 3) for k in range(len(p1))))
    return out


def chamfer_rect(half_a, half_b, chamfer):
    """Octagon-like chamfered rectangle, CCW in (a, b)."""
    c = min(chamfer, 0.45 * half_a, 0.45 * half_b)
    return [(half_a, -half_b + c), (half_a, half_b - c), (half_a - c, half_b), (-half_a + c, half_b),
            (-half_a, half_b - c), (-half_a, -half_b + c), (-half_a + c, -half_b), (half_a - c, -half_b)]


def sweep(mesh, path, sections, groups):
    """Sweeps 2D sections along a 3D path. sections[i] is a list of (a, b) points for path[i]
    in the (normal, binormal) plane. The binormal is fixed to +Z (paths lie in the XY plane).
    Both ends are capped with fans. groups = (side group, cap group)."""
    bz = (0.0, 0.0, 1.0)
    rings = []
    for i, p in enumerate(path):
        t = normalize(sub(path[min(i + 1, len(path) - 1)], path[max(i - 1, 0)]))
        nrm = normalize(cross(bz, t))
        rings.append([mesh.add_vert(add(p, add(mul(nrm, a), mul(bz, b)))) for a, b in sections[i]])
    n = len(rings[0])
    for i in range(len(rings) - 1):
        for k in range(n):
            k1 = (k + 1) % n
            mesh.add_face((rings[i][k], rings[i][k1], rings[i + 1][k1], rings[i + 1][k]), groups[0])
    for ring, rev in ((rings[0], True), (rings[-1], False)):
        c = mesh.add_vert(tuple(sum(mesh.verts[j][k] for j in ring) / n for k in range(3)))
        for k in range(n):
            a, b = ring[k], ring[(k + 1) % n]
            mesh.add_face((c, b, a) if rev else (c, a, b), groups[1])
    return mesh


# ----------------------------------------------------------------------------------------
# Writers
# ----------------------------------------------------------------------------------------


def write_mtl(path, materials, header):
    """materials: name -> (Kd, Ks, Ns, Ke or None)"""
    with open(path, "w", newline="\n") as f:
        f.write("# %s\n" % header)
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
            # group faces by material so each part has one usemtl block per material
            order = []
            for _, _, m in part.faces:
                if m not in order:
                    order.append(m)
            for mat in order:
                f.write("usemtl %s\n" % mat)
                current_s = None
                for (idx, g, m), nids in zip(part.faces, face_nidx):
                    if m != mat:
                        continue
                    s = "off" if g == 0 else "1"
                    if s != current_s:
                        f.write("s %s\n" % s)
                        current_s = s
                    f.write("f " + " ".join("%d//%d" % (i + v_off, n + n_off) for i, n in zip(idx, nids)) + "\n")
            v_off += len(part.verts)
            n_off += len(nlist)


def report(parts, path):
    total = 0
    for p in parts:
        total += p.triangle_count()
        print("  %-10s %5d tris" % (p.name, p.triangle_count()))
    print("Wrote %s (%d parts, %d triangles)" % (path, len(parts), total))
    return total
