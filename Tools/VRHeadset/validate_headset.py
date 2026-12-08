"""
validate_headset.py - parses the generated OBJ back and sanity-checks it (stdlib only).

    python validate_headset.py [path/to/VRHeadset.obj]

Checks:
  * every face is a triangle or quad and all v / vn indices are in range
  * every usemtl refers to a material defined in the MTL file
  * total triangle count is below the budget
  * bounding box of the visor matches the intended real-world size, origin at the eyes
  * per part: the mesh is closed and consistently wound (each edge used exactly once in
    each direction), its signed volume is positive (normals point outward), and the
    "face normal . (face centroid - part centroid)" test is mostly positive
  * the written vertex normals (vn) agree with the geometric face normals
Exits with code 1 if any check fails.
"""

import math
import os
import sys

TRI_BUDGET = 6000
VISOR_SIZE = (0.19, 0.11, 0.10)     # expected visor width, height, depth (m)
SIZE_TOLERANCE = 0.05                # 5 %
STRAP_PARTS = ("Strap_", "Rear_Pad")


def parse_obj(path):
    verts, norms, parts, mtllib = [], [], [], None
    current = None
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
                    vi = int(bits[0])
                    ni = int(bits[2]) if len(bits) > 2 and bits[2] else None
                    corners.append((vi, ni))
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


def bbox(points):
    lo = tuple(min(p[i] for p in points) for i in range(3))
    hi = tuple(max(p[i] for p in points) for i in range(3))
    return lo, hi


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    default = os.path.join(here, "..", "..", "Assets", "Models", "VRHeadset", "VRHeadset.obj")
    path = os.path.normpath(sys.argv[1] if len(sys.argv) > 1 else default)
    verts, norms, parts, mtllib = parse_obj(path)
    errors = []

    # --- materials --------------------------------------------------------------------
    defined = set()
    if mtllib:
        with open(os.path.join(os.path.dirname(path), mtllib)) as f:
            defined = {l.split()[1] for l in f if l.startswith("newmtl")}
    for p in parts:
        for m in p["materials"] - defined:
            errors.append("%s uses undefined material %s" % (p["name"], m))

    # --- indices / face sizes ---------------------------------------------------------
    tris = 0
    for p in parts:
        for face in p["faces"]:
            if len(face) not in (3, 4):
                errors.append("%s has a %d-gon" % (p["name"], len(face)))
            for vi, ni in face:
                if not 1 <= vi <= len(verts):
                    errors.append("%s: vertex index %d out of range" % (p["name"], vi))
                if ni is None or not 1 <= ni <= len(norms):
                    errors.append("%s: normal index %s out of range" % (p["name"], ni))
            tris += len(face) - 2
    if errors:
        print("\n".join(errors))
        sys.exit(1)

    print("File: %s" % path)
    print("Parts: %d, vertices: %d, normals: %d, triangles: %d (budget %d)"
          % (len(parts), len(verts), len(norms), tris, TRI_BUDGET))
    if tris > TRI_BUDGET:
        errors.append("triangle count %d exceeds budget %d" % (tris, TRI_BUDGET))

    # --- per-part checks --------------------------------------------------------------
    print("\n%-16s %6s %7s %9s %9s %9s" % ("part", "tris", "closed", "volume_cm3", "outward%", "vn_min_dot"))
    for p in parts:
        idx_faces = [[vi - 1 for vi, _ in f] for f in p["faces"]]
        used = sorted({i for f in idx_faces for i in f})
        centroid = tuple(sum(verts[i][c] for i in used) / len(used) for c in range(3))

        # closed + consistently wound: each directed edge once, and its reverse once
        edges = {}
        for f in idx_faces:
            for k in range(len(f)):
                e = (f[k], f[(k + 1) % len(f)])
                edges[e] = edges.get(e, 0) + 1
        closed = all(c == 1 and edges.get((b, a), 0) == 1 for (a, b), c in edges.items())

        volume, outward, area_total, vn_min = 0.0, 0.0, 0.0, 1.0
        for f, raw in zip(idx_faces, p["faces"]):
            pts = [verts[i] for i in f]
            for k in range(1, len(pts) - 1):
                volume += dot(pts[0], cross(pts[k], pts[k + 1])) / 6.0
            n = newell(pts)
            area = math.sqrt(dot(n, n)) / 2.0
            if area < 1e-14:
                continue
            nu = tuple(c / (2.0 * area) for c in n)
            fc = tuple(sum(q[c] for q in pts) / len(pts) for c in range(3))
            if dot(nu, sub(fc, centroid)) > 0.0:
                outward += area
            area_total += area
            for _, ni in raw:
                vn = norms[ni - 1]
                vn_min = min(vn_min, dot(vn, nu) / max(1e-12, math.sqrt(dot(vn, vn))))
        frac = 100.0 * outward / area_total
        print("%-16s %6d %7s %9.2f %8.1f%% %9.3f"
              % (p["name"], sum(len(f) - 2 for f in idx_faces), closed, volume * 1e6, frac, vn_min))
        if not closed:
            errors.append("%s is not closed / consistently wound" % p["name"])
        if volume <= 0.0:
            errors.append("%s is inside-out (negative volume)" % p["name"])
        # Curved straps wrap around their own centroid, so the centroid test is only a
        # soft signal for them; the signed-volume test above is the strict one.
        if frac < 50.0 and not p["name"].startswith(STRAP_PARTS):
            errors.append("%s: only %.1f%% of the area faces away from the centroid" % (p["name"], frac))
        if vn_min <= 0.0:
            errors.append("%s: a vertex normal points against its face (%.3f)" % (p["name"], vn_min))

    # --- bounding boxes ---------------------------------------------------------------
    def part_points(pred):
        return [verts[vi - 1] for p in parts if pred(p["name"]) for f in p["faces"] for vi, _ in f]

    lo, hi = bbox(verts)
    print("\nFull bbox  min (%.4f, %.4f, %.4f)  max (%.4f, %.4f, %.4f)" % (lo + hi))
    print("Full size  %.4f x %.4f x %.4f m" % tuple(hi[i] - lo[i] for i in range(3)))
    vlo, vhi = bbox(part_points(lambda n: not n.startswith(STRAP_PARTS)))
    size = tuple(vhi[i] - vlo[i] for i in range(3))
    print("Visor bbox min (%.4f, %.4f, %.4f)  max (%.4f, %.4f, %.4f)" % (vlo + vhi))
    print("Visor size %.4f x %.4f x %.4f m (target %.2f x %.2f x %.2f)" % (size + VISOR_SIZE))
    for axis, got, want in zip("XYZ", size, VISOR_SIZE):
        if abs(got - want) > SIZE_TOLERANCE * want:
            errors.append("visor %s size %.4f differs from %.4f by more than 5%%" % (axis, got, want))
    if abs(vlo[2]) > 0.002 or abs(vlo[0] + vhi[0]) > 0.005 or abs(vlo[1] + vhi[1]) > 0.005:
        errors.append("origin is not at the centre of the face opening")
    if not lo[2] < -0.15:
        errors.append("strap does not reach behind the head (-Z)")

    if errors:
        print("\nFAILED:\n  " + "\n  ".join(errors))
        sys.exit(1)
    print("\nAll checks passed.")


if __name__ == "__main__":
    main()
