"""
validate_monitor_keypad.py - parses Monitor.obj and Keypad.obj back and sanity-checks them.

    python Tools/Interactables/validate_monitor_keypad.py            # checks both models
    python Tools/Interactables/validate_monitor_keypad.py monitor    # or just one

Checks per model:
  * faces are triangles/quads, v / vn indices in range, materials defined in the MTL
  * the expected part names are present (and nothing else), triangle budget
  * per closed shell (connected component) of every part: closed and consistently wound
    (each directed edge once, its reverse once), positive signed volume, faces mostly
    pointing away from the shell centroid; written vertex normals agree with face normals
  * per-part bounding boxes match the target placeholders within 5 mm
  * model is mirror-symmetric in X (so Unity's X flip on import is harmless)
  * model-specific clearances (screen plane, text planes, power-button area, key openings)
Exits with code 1 if any check fails.
"""

import math
import os
import sys

TOL = 0.005
HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models"))

SPECS = {
    "monitor": {
        "path": os.path.join(MODELS, "Monitor", "Monitor.obj"),
        "budget": 1500,
        # part: (bbox min, bbox max) of the placeholder it replaces
        "parts": {
            "Base":   ((-0.12, 0.0, -0.05), (0.12, 0.015, 0.13)),
            "Neck":   ((-0.025, 0.01, 0.0375), (0.025, 0.23, 0.0625)),
            "Bezel":  ((-0.28, 0.17, 0.0025), (0.28, 0.55, 0.0375)),
            "Screen": ((-0.26, 0.235, 0.002), (0.26, 0.535, 0.002)),
        },
    },
    "keypad": {
        "path": os.path.join(MODELS, "Keypad", "Keypad.obj"),
        "budget": 2500,
        "parts": {
            # Housing box is 0.26 x 0.38 x 0.02 (z -0.01..+0.01); the raised display frame
            # reaches z = -0.0155, which is the stated limit for the display area.
            "Housing":      ((-0.13, -0.19, -0.0155), (0.13, 0.19, 0.01)),
            "DisplayGlass": ((-0.105, 0.11, -0.0145), (0.105, 0.17, -0.01)),
            "Accent":       None,
            "Screws":       None,
        },
    },
}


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


def bbox(points):
    return (tuple(min(p[i] for p in points) for i in range(3)),
            tuple(max(p[i] for p in points) for i in range(3)))


def components(faces):
    parent = {}

    def find(a):
        while parent.setdefault(a, a) != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for f in faces:
        for i in f[1:]:
            ra, rb = find(f[0]), find(i)
            if ra != rb:
                parent[ra] = rb
    groups = {}
    for fi, f in enumerate(faces):
        groups.setdefault(find(f[0]), []).append(fi)
    return list(groups.values())


def check_shell(verts, faces, raw_faces, norms):
    edges = {}
    for f in faces:
        for k in range(len(f)):
            e = (f[k], f[(k + 1) % len(f)])
            edges[e] = edges.get(e, 0) + 1
    closed = all(c == 1 and edges.get((b, a), 0) == 1 for (a, b), c in edges.items())
    used = sorted({i for f in faces for i in f})
    centroid = tuple(sum(verts[i][c] for i in used) / len(used) for c in range(3))
    volume, outward, area_total, vn_min = 0.0, 0.0, 0.0, 1.0
    for f, raw in zip(faces, raw_faces):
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
    return closed, volume, 100.0 * outward / max(area_total, 1e-18), vn_min


def check_symmetry(points):
    keyset = {(round(p[0], 5), round(p[1], 5), round(p[2], 5)) for p in points}
    bad = 0
    for p in keyset:
        q = (round(-p[0], 5) + 0.0, p[1], p[2])
        if q not in keyset and (round(-p[0] + 1e-5, 5), p[1], p[2]) not in keyset \
                and (round(-p[0] - 1e-5, 5), p[1], p[2]) not in keyset:
            bad += 1
    return bad


def validate(key):
    spec = SPECS[key]
    path = os.path.normpath(spec["path"])
    verts, norms, parts, mtllib = parse_obj(path)
    errors = []
    print("=" * 78)
    print("%s: %s" % (key.upper(), path))

    defined = set()
    if mtllib:
        with open(os.path.join(os.path.dirname(path), mtllib)) as f:
            defined = {l.split()[1] for l in f if l.startswith("newmtl")}
    tris = 0
    for p in parts:
        for m in p["materials"] - defined:
            errors.append("%s uses undefined material %s" % (p["name"], m))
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
        return errors

    names = [p["name"] for p in parts]
    if sorted(names) != sorted(spec["parts"]):
        errors.append("part names %s != expected %s" % (names, sorted(spec["parts"])))
    print("Parts: %s" % ", ".join(names))
    print("Vertices: %d, normals: %d, triangles: %d (budget %d)" % (len(verts), len(norms), tris, spec["budget"]))
    if tris >= spec["budget"]:
        errors.append("triangle count %d is not under budget %d" % (tris, spec["budget"]))

    print("\n%-13s %5s %6s %7s %10s %9s %8s" % ("part", "tris", "shells", "closed", "vol_cm3", "outward%", "vn_min"))
    by_name = {}
    for p in parts:
        idx_faces = [[vi - 1 for vi, _ in f] for f in p["faces"]]
        by_name[p["name"]] = [verts[i] for f in idx_faces for i in f]
        comps = components(idx_faces)
        all_closed, vol_sum, worst_out, worst_vn = True, 0.0, 100.0, 1.0
        for comp in comps:
            closed, vol, frac, vn_min = check_shell(verts, [idx_faces[i] for i in comp],
                                                    [p["faces"][i] for i in comp], norms)
            all_closed &= closed
            vol_sum += vol
            worst_out = min(worst_out, frac)
            worst_vn = min(worst_vn, vn_min)
            if not closed:
                errors.append("%s: a shell is not closed / consistently wound" % p["name"])
            if vol <= 0.0:
                errors.append("%s: a shell is inside-out (volume %.3g)" % (p["name"], vol))
            if frac < 60.0:
                errors.append("%s: a shell has only %.1f%% of its area facing outward" % (p["name"], frac))
            if vn_min <= 0.0:
                errors.append("%s: a vertex normal points against its face" % p["name"])
        print("%-13s %5d %6d %7s %10.2f %8.1f%% %8.3f" % (p["name"], sum(len(f) - 2 for f in idx_faces),
                                                     len(comps), all_closed, vol_sum * 1e6, worst_out, worst_vn))

    print("\nBounding boxes (target from the placeholder, tolerance %.0f mm):" % (TOL * 1000))
    for name, target in spec["parts"].items():
        if name not in by_name:
            continue
        lo, hi = bbox(by_name[name])
        line = "  %-13s min (%.4f, %.4f, %.4f) max (%.4f, %.4f, %.4f)" % ((name,) + lo + hi)
        if target:
            dev = max(max(abs(lo[i] - target[0][i]), abs(hi[i] - target[1][i])) for i in range(3))
            line += "   max dev %.1f mm" % (dev * 1000)
            if dev > TOL:
                errors.append("%s bbox deviates %.1f mm from target" % (name, dev * 1000))
        print(line)

    all_pts = [q for pts in by_name.values() for q in pts]
    asym = check_symmetry(all_pts)
    print("\nX-mirror symmetry: %s" % ("OK" if asym == 0 else "%d unmatched vertices" % asym))
    if asym:
        errors.append("model is not symmetric in X (%d vertices); Unity's X mirror would change it" % asym)

    print("\nClearances:")
    if key == "monitor":
        sp = by_name.get("Screen", [])
        zf = min(p[2] for p in sp)
        print("  Screen front z = %.5f (want 0.002)" % zf)
        if abs(zf - 0.002) > 1e-4:
            errors.append("Screen front is at z=%.5f, not 0.002" % zf)
        # Nothing from other parts in front of the screen rectangle.
        blockers = [p for n, pts in by_name.items() if n != "Screen" for p in pts
                    if abs(p[0]) < 0.26 and 0.235 < p[1] < 0.535 and p[2] < 0.002 - 1e-6]
        print("  Vertices of other parts in front of the screen area: %d" % len(blockers))
        if blockers:
            errors.append("%d vertices stick out in front of the screen" % len(blockers))
        # Flat area for the power button: Unity (+0.22, 0.2025) = OBJ (-0.22, 0.2025).
        bz = [p[2] for pts in by_name.values() for p in pts
              if math.hypot(p[0] + 0.22, p[1] - 0.2025) < 0.025 and p[2] < 0.01]
        front = min(bz) if bz else None
        print("  Power-button area (OBJ x=-0.22, y=0.2025, r=25 mm): front z values %s"
              % (sorted(set(round(z, 4) for z in bz)) or "none (flat face, no vertices)"))
        if front is not None and front < 0.001 - 1e-6:
            errors.append("geometry pokes out in the power-button area (z=%.4f)" % front)
    else:
        g = by_name.get("DisplayGlass", [])
        zf = min(p[2] for p in g)
        print("  DisplayGlass front z = %.5f (want -0.0145)" % zf)
        if abs(zf + 0.0145) > 1e-4:
            errors.append("DisplayGlass front is at z=%.5f, not -0.0145" % zf)
        inside = [p for pts in by_name.values() for p in pts
                  if abs(p[0]) <= 0.12 and 0.10 <= p[1] <= 0.18 and p[2] < -0.0155 - 1e-6]
        print("  Vertices past z=-0.0155 around the display: %d" % len(inside))
        if inside:
            errors.append("%d vertices stick out past z=-0.0155 around the display" % len(inside))
        front_all = min(p[2] for p in all_pts)
        print("  Frontmost point of the whole keypad: z = %.4f (text plane -0.016)" % front_all)
        for kx in (-0.07, 0.0, 0.07):
            for ky in (0.06, -0.01, -0.08, -0.15):
                hits = [p for pts in by_name.values() for p in pts
                        if math.hypot(p[0] - kx, p[1] - ky) < 0.026 and p[2] < -0.0101]
                if hits:
                    errors.append("geometry in the key opening at (%.2f, %.2f)" % (kx, ky))
        print("  Key openings (r < 26 mm, in front of z=-0.0101) clear: %s"
              % ("yes" if not any("key opening" in e for e in errors) else "NO"))
    return errors


def main():
    keys = [a.lower() for a in sys.argv[1:]] or list(SPECS)
    errors = []
    for k in keys:
        errors += ["[%s] %s" % (k, e) for e in validate(k)]
    print("=" * 78)
    if errors:
        print("FAILED:\n  " + "\n  ".join(errors))
        sys.exit(1)
    print("All checks passed.")


if __name__ == "__main__":
    main()
