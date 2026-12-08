"""
validate_breakables.py - parses the generated breakable OBJs back and sanity-checks them (stdlib only).

    python Tools/Interactables/validate_breakables.py [folder]   # default: Assets/Models/Breakables

Checks per model:
  * faces are triangles or quads, v / vn indices in range, every usemtl is defined in the MTL
  * the expected part names are present
  * triangle count is under the budget
  * bounding box is exactly -0.5..+0.5 on every axis (within 1 mm in unit-cube space)
  * per part: closed and consistently wound (every directed edge used once, its reverse once)
  * per connected piece: positive signed volume (outward normals) and, since every piece is
    convex, every face normal points away from the piece centroid
  * written vertex normals agree with the geometric face normals
  * thinnest piece, measured in real-world metres after the prefab root scale, is not paper-thin
Exits with code 1 if any check fails.
"""

import math
import os
import sys

MODELS = {
    # name: (parts, triangle budget, prefab root scale)
    "Crate": (("Frame", "Panels"), 1500, (0.5, 0.5, 0.5)),
    "Plank": (("Board", "Nails"), 800, (1.1, 0.15, 0.04)),
    "GlassPane": (("Glass",), 200, (0.9, 1.2, 0.015)),
}
BOUNDS_TOL = 0.001
MIN_REAL_THICKNESS = 0.0029     # metres; nail heads are 3 mm proud, everything else is thicker


def parse_obj(path):
    verts, norms, parts, mtllib, current = [], [], [], None, None
    with open(path) as f:
        for line in f:
            tok = line.split()
            if not tok or tok[0].startswith("#"):
                continue
            if tok[0] == "v":
                verts.append(tuple(float(t) for t in tok[1:4]))
            elif tok[0] == "vn":
                norms.append(tuple(float(t) for t in tok[1:4]))
            elif tok[0] == "o":
                current = {"name": tok[1], "faces": [], "materials": set()}
                parts.append(current)
            elif tok[0] == "usemtl":
                current["materials"].add(tok[1])
            elif tok[0] == "mtllib":
                mtllib = tok[1]
            elif tok[0] == "f":
                corners = []
                for c in tok[1:]:
                    bits = c.split("/")
                    corners.append((int(bits[0]), int(bits[2]) if len(bits) > 2 and bits[2] else None))
                current["faces"].append(corners)
    return verts, norms, parts, mtllib


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def newell(pts):
    n = [0.0, 0.0, 0.0]
    for k in range(len(pts)):
        a, b = pts[k], pts[(k + 1) % len(pts)]
        n[0] += (a[1] - b[1]) * (a[2] + b[2])
        n[1] += (a[2] - b[2]) * (a[0] + b[0])
        n[2] += (a[0] - b[0]) * (a[1] + b[1])
    return tuple(n)


def components(faces):
    """Groups faces into connected pieces (union-find over shared vertices)."""
    parent = {}

    def find(i):
        while parent.setdefault(i, i) != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for f in faces:
        for i in f[1:]:
            ra, rb = find(f[0]), find(i)
            if ra != rb:
                parent[ra] = rb
    groups = {}
    for f in faces:
        groups.setdefault(find(f[0]), []).append(f)
    return list(groups.values())


def min_width(points, normals):
    """Thinnest extent of a convex piece over its own face-normal directions."""
    best = 1e9
    for n in normals:
        proj = [dot(p, n) for p in points]
        best = min(best, max(proj) - min(proj))
    return best


def check_model(folder, name, expected_parts, budget, scale):
    errors = []
    path = os.path.join(folder, name + ".obj")
    if not os.path.isfile(path):
        return ["%s missing" % path]
    verts, norms, parts, mtllib = parse_obj(path)

    defined = set()
    if mtllib and os.path.isfile(os.path.join(folder, mtllib)):
        with open(os.path.join(folder, mtllib)) as f:
            defined = {l.split()[1] for l in f if l.startswith("newmtl")}
    else:
        errors.append("%s: MTL file %s missing" % (name, mtllib))
    names = [p["name"] for p in parts]
    if tuple(names) != tuple(expected_parts):
        errors.append("%s: parts %s, expected %s" % (name, names, list(expected_parts)))

    tris = 0
    for p in parts:
        for m in p["materials"] - defined:
            errors.append("%s/%s uses undefined material %s" % (name, p["name"], m))
        for face in p["faces"]:
            if len(face) not in (3, 4):
                errors.append("%s/%s has a %d-gon" % (name, p["name"], len(face)))
            for vi, ni in face:
                if not 1 <= vi <= len(verts):
                    errors.append("%s/%s vertex index %d out of range" % (name, p["name"], vi))
                if ni is None or not 1 <= ni <= len(norms):
                    errors.append("%s/%s normal index %s out of range" % (name, p["name"], ni))
            tris += len(face) - 2
    if errors:
        return errors

    used = [verts[vi - 1] for p in parts for f in p["faces"] for vi, _ in f]
    lo = tuple(min(v[i] for v in used) for i in range(3))
    hi = tuple(max(v[i] for v in used) for i in range(3))
    print("\n== %s  (%s)" % (name, path))
    print("triangles %d / budget %d   bbox min (%.4f, %.4f, %.4f) max (%.4f, %.4f, %.4f)"
          % ((tris, budget) + lo + hi))
    print("real size at root scale %s: %.3f x %.3f x %.3f m"
          % ((scale,) + tuple((hi[i] - lo[i]) * scale[i] for i in range(3))))
    if tris > budget:
        errors.append("%s: %d triangles exceeds budget %d" % (name, tris, budget))
    for i, ax in enumerate("XYZ"):
        if abs(lo[i] + 0.5) > BOUNDS_TOL or abs(hi[i] - 0.5) > BOUNDS_TOL:
            errors.append("%s: %s bounds %.4f..%.4f are not -0.5..0.5" % (name, ax, lo[i], hi[i]))

    print("%-8s %5s %6s %7s %9s %8s %10s" % ("part", "tris", "pieces", "closed", "outward", "vn_dot", "thin_mm"))
    for p in parts:
        faces = [[vi - 1 for vi, _ in f] for f in p["faces"]]
        edges = {}
        for f in faces:
            for k in range(len(f)):
                e = (f[k], f[(k + 1) % len(f)])
                edges[e] = edges.get(e, 0) + 1
        closed = all(c == 1 and edges.get((b, a), 0) == 1 for (a, b), c in edges.items())

        vn_min = 1.0
        for raw in p["faces"]:
            pts = [verts[vi - 1] for vi, _ in raw]
            n = newell(pts)
            ln = math.sqrt(dot(n, n))
            if ln < 1e-14:
                errors.append("%s/%s has a degenerate face" % (name, p["name"]))
                continue
            for _, ni in raw:
                vn = norms[ni - 1]
                vn_min = min(vn_min, dot(vn, n) / (ln * max(1e-12, math.sqrt(dot(vn, vn)))))

        pieces = components(faces)
        all_out, thin = True, 1e9
        for piece in pieces:
            idx = sorted({i for f in piece for i in f})
            # Work in real-world metres for the thickness test.
            real = {i: tuple(verts[i][c] * scale[c] for c in range(3)) for i in idx}
            centroid = tuple(sum(real[i][c] for i in idx) / len(idx) for c in range(3))
            vol, nrms = 0.0, []
            for f in piece:
                pts = [real[i] for i in f]
                for k in range(1, len(pts) - 1):
                    vol += dot(pts[0], cross(pts[k], pts[k + 1])) / 6.0
                n = newell(pts)
                ln = math.sqrt(dot(n, n))
                if ln < 1e-14:
                    continue
                nu = tuple(c / ln for c in n)
                nrms.append(nu)
                fc = tuple(sum(q[c] for q in pts) / len(pts) for c in range(3))
                if dot(nu, sub(fc, centroid)) <= 0.0:
                    all_out = False
            if vol <= 0.0:
                all_out = False
            thin = min(thin, min_width(list(real.values()), nrms))
        print("%-8s %5d %6d %7s %9s %8.3f %10.1f"
              % (p["name"], sum(len(f) - 2 for f in faces), len(pieces), closed, all_out, vn_min, thin * 1000))
        if not closed:
            errors.append("%s/%s is not closed / consistently wound" % (name, p["name"]))
        if not all_out:
            errors.append("%s/%s has inward-facing faces" % (name, p["name"]))
        if vn_min < 0.999:
            errors.append("%s/%s: a vertex normal disagrees with its face (%.3f)" % (name, p["name"], vn_min))
        if thin < MIN_REAL_THICKNESS:
            errors.append("%s/%s: a piece is only %.1f mm thick in real scale" % (name, p["name"], thin * 1000))
    return errors


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default = os.path.join(here, "..", "..", "Assets", "Models", "Breakables")
    folder = os.path.normpath(sys.argv[1] if len(sys.argv) > 1 else default)
    errors = []
    for name, (parts, budget, scale) in MODELS.items():
        errors += check_model(folder, name, parts, budget, scale)
    if errors:
        print("\nFAILED:\n  " + "\n  ".join(errors))
        sys.exit(1)
    print("\nAll checks passed.")


if __name__ == "__main__":
    main()
