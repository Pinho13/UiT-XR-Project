"""
validate_flashlight_hammer.py - parses the generated flashlight and hammer OBJs back and
sanity-checks them (stdlib only, adapted from Tools/VRHeadset/validate_headset.py).

    python Tools/Interactables/validate_flashlight_hammer.py

Checks per file:
  * faces are triangles or quads, all v / vn indices in range, every usemtl is defined
  * the expected part names are present (and nothing else)
  * triangle count under budget
  * every connected shell of every part is closed and consistently wound (each directed edge
    once, its reverse once) and has positive signed volume (outward normals)
  * written vertex normals agree with the geometric face normals
  * per-part bounding boxes match the prefab placeholder numbers within 5 mm
Exits with code 1 if any check fails.
"""

import math
import os
import sys

TOL = 0.005
HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models"))

# Expected bounds per part: axis -> (min, max); None = not checked.
FLASH = {
    "Body":    {"x": (-0.0175, 0.0175), "y": (-0.0175, None), "z": (-0.090, 0.090)},
    "Grip":    {"x": (-0.019, 0.019), "y": (-0.019, 0.019), "z": (-0.070, 0.030)},
    "Head":    {"x": (-0.025, 0.025), "y": (-0.025, 0.025), "z": (0.085, 0.135)},
    "Lens":    {"x": (-0.022, 0.022), "y": (-0.022, 0.022), "z": (None, 0.137)},
    "Switch":  {"x": (-0.005, 0.005), "y": (0.018, 0.024), "z": (0.031, 0.049)},
    "TailCap": {"x": (-0.0185, 0.0185), "y": (-0.0185, 0.0185), "z": (-0.098, None)},
}
HEAD = {"x": (-0.070, 0.070), "y": (-0.025, 0.025), "z": (-0.025, 0.025)}


def shifted(spec, dy):
    return {k: (v[0] + dy, v[1] + dy) if k == "y" else v for k, v in spec.items()}


JOBS = [
    ("Flashlight/Flashlight.obj", 2500, FLASH),
    ("Hammer/Hammer.obj", 2500, {
        # The handle reaches up through the head's eye (flush with its top, y 0.2235)
        # instead of stopping at the placeholder's y = 0.18 inside the head.
        "Handle": {"x": (-0.016, 0.016), "z": (-0.016, 0.016), "y": (-0.180, 0.2235)},
        "Grip":   {"x": (-0.021, 0.021), "z": (-0.021, 0.021), "y": (-0.180, -0.080)},
        "Head":   shifted(HEAD, 0.20),
    }),
    ("Hammer/HammerPiece_Head.obj", 1000, {"Head": HEAD}),
    ("Hammer/HammerPiece_Handle.obj", 1000,
     {"Handle": {"x": (-0.016, 0.016), "z": (-0.016, 0.016), "y": (-0.150, 0.150)}}),
    ("Hammer/HammerPiece_Grip.obj", 1500,
     {"Grip": {"x": (-0.021, 0.021), "z": (-0.021, 0.021), "y": (-0.050, 0.050)}}),
]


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


def shells(faces):
    """Splits faces (lists of vertex indices) into connected components."""
    parent = {}

    def find(i):
        while parent.setdefault(i, i) != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for f in faces:
        for i in f[1:]:
            parent[find(i)] = find(f[0])
    groups = {}
    for f in faces:
        groups.setdefault(find(f[0]), []).append(f)
    return list(groups.values())


def check_file(rel, budget, expect):
    path = os.path.join(MODELS, rel)
    errors = []
    if not os.path.exists(path):
        return ["%s missing" % rel]
    verts, norms, parts, mtllib = parse_obj(path)
    defined = set()
    if mtllib:
        with open(os.path.join(os.path.dirname(path), mtllib)) as f:
            defined = {l.split()[1] for l in f if l.startswith("newmtl")}
    names = [p["name"] for p in parts]
    if sorted(names) != sorted(expect):
        errors.append("parts %s, expected %s" % (names, sorted(expect)))
    tris = 0
    for p in parts:
        for m in p["materials"] - defined:
            errors.append("%s uses undefined material %s" % (p["name"], m))
        for face in p["faces"]:
            if len(face) not in (3, 4):
                errors.append("%s has a %d-gon" % (p["name"], len(face)))
            for vi, ni in face:
                if not 1 <= vi <= len(verts) or ni is None or not 1 <= ni <= len(norms):
                    errors.append("%s: index out of range" % p["name"])
                    return errors
            tris += len(face) - 2
    print("\n%s: %d parts, %d triangles (budget %d)" % (rel, len(parts), tris, budget))
    if tris > budget:
        errors.append("%s: %d triangles exceed budget %d" % (rel, tris, budget))

    print("  %-8s %5s %6s %6s %8s %7s  %s" % ("part", "tris", "shells", "closed", "vol_cm3", "vn_min", "bbox min .. max (m)"))
    for p in parts:
        idx_faces = [[vi - 1 for vi, _ in f] for f in p["faces"]]
        comps = shells(idx_faces)
        closed, vol_ok, total_vol = True, True, 0.0
        for comp in comps:
            edges = {}
            for f in comp:
                for k in range(len(f)):
                    e = (f[k], f[(k + 1) % len(f)])
                    edges[e] = edges.get(e, 0) + 1
            if not all(c == 1 and edges.get((b, a), 0) == 1 for (a, b), c in edges.items()):
                closed = False
            vol = 0.0
            for f in comp:
                pts = [verts[i] for i in f]
                for k in range(1, len(pts) - 1):
                    vol += dot(pts[0], cross(pts[k], pts[k + 1])) / 6.0
            vol_ok = vol_ok and vol > 0.0
            total_vol += vol
        vn_min = 1.0
        for f, raw in zip(idx_faces, p["faces"]):
            n = newell([verts[i] for i in f])
            ln = math.sqrt(dot(n, n))
            if ln < 1e-14:
                continue
            for _, ni in raw:
                vn = norms[ni - 1]
                vn_min = min(vn_min, dot(vn, n) / ln / max(1e-12, math.sqrt(dot(vn, vn))))
        used = [verts[i] for f in idx_faces for i in f]
        lo = [min(v[k] for v in used) for k in range(3)]
        hi = [max(v[k] for v in used) for k in range(3)]
        print("  %-8s %5d %6d %6s %8.2f %7.3f  (%.4f %.4f %.4f) .. (%.4f %.4f %.4f)"
              % (p["name"], sum(len(f) - 2 for f in idx_faces), len(comps), closed, total_vol * 1e6, vn_min,
                 lo[0], lo[1], lo[2], hi[0], hi[1], hi[2]))
        if not closed:
            errors.append("%s/%s is not closed / consistently wound" % (rel, p["name"]))
        if not vol_ok:
            errors.append("%s/%s has an inside-out shell" % (rel, p["name"]))
        if vn_min <= 0.0:
            errors.append("%s/%s: a vertex normal points against its face" % (rel, p["name"]))
        for axis, (want_lo, want_hi) in expect.get(p["name"], {}).items():
            k = "xyz".index(axis)
            if want_lo is not None and abs(lo[k] - want_lo) > TOL:
                errors.append("%s/%s: %s min %.4f, expected %.4f" % (rel, p["name"], axis, lo[k], want_lo))
            if want_hi is not None and abs(hi[k] - want_hi) > TOL:
                errors.append("%s/%s: %s max %.4f, expected %.4f" % (rel, p["name"], axis, hi[k], want_hi))
    lo = [min(v[k] for v in verts) for k in range(3)]
    hi = [max(v[k] for v in verts) for k in range(3)]
    print("  overall size %.4f x %.4f x %.4f m" % tuple(hi[k] - lo[k] for k in range(3)))
    return errors


def main():
    errors = []
    for rel, budget, expect in JOBS:
        errors += check_file(rel, budget, expect)
    if errors:
        print("\nFAILED:\n  " + "\n  ".join(errors))
        sys.exit(1)
    print("\nAll checks passed.")


if __name__ == "__main__":
    main()
