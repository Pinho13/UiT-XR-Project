"""
render_flashlight_hammer.py - tiny stdlib software rasteriser (adapted from
Tools/VRHeadset/render_preview.py) that renders the flashlight and hammer OBJs from four
angles each into PNGs under Tools/Interactables/previews/. Views are shown as Unity sees the
model (OBJ X negated on import). Panels: 3/4 view from +X+Y+Z, 3/4 view from -X+Y-Z, side view
from +X, front view from +Z.

    python Tools/Interactables/render_flashlight_hammer.py            # all models
    python Tools/Interactables/render_flashlight_hammer.py model.obj out.png
"""

import math
import os
import struct
import sys
import zlib

W, H = 420, 320
BG = (0.30, 0.32, 0.35)
LIGHT = (0.45, 0.70, 0.55)
FOV = 30.0
UNITY_VIEW = True     # negate X (and fix winding) like Unity's OBJ importer does

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models"))
JOBS = [
    ("Flashlight/Flashlight.obj", "flashlight.png"),
    ("Hammer/Hammer.obj", "hammer.png"),
    ("Hammer/HammerPiece_Head.obj", "hammer_piece_head.png"),
    ("Hammer/HammerPiece_Handle.obj", "hammer_piece_handle.png"),
    ("Hammer/HammerPiece_Grip.obj", "hammer_piece_grip.png"),
]


def norm(a):
    l = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


def load(obj_path):
    verts, norms, tris = [], [], []
    mats, cur = {}, None
    base = os.path.dirname(obj_path)
    with open(obj_path) as f:
        for line in f:
            t = line.split()
            if not t:
                continue
            if t[0] in ("v", "vn"):
                x, y, z = map(float, t[1:4])
                (verts if t[0] == "v" else norms).append((-x if UNITY_VIEW else x, y, z))
            elif t[0] == "mtllib":
                name = None
                with open(os.path.join(base, t[1])) as m:
                    for ml in m:
                        mt = ml.split()
                        if not mt:
                            continue
                        if mt[0] == "newmtl":
                            name = mt[1]
                            mats[name] = {"Kd": (0.8, 0.8, 0.8), "Ks": (0, 0, 0), "Ke": (0, 0, 0), "Ns": 10}
                        elif mt[0] in ("Kd", "Ks", "Ke"):
                            mats[name][mt[0]] = tuple(map(float, mt[1:4]))
                        elif mt[0] == "Ns":
                            mats[name]["Ns"] = float(mt[1])
            elif t[0] == "usemtl":
                cur = mats[t[1]]
            elif t[0] == "f":
                c = [(int(s.split("/")[0]) - 1, int(s.split("/")[2]) - 1) for s in t[1:]]
                if UNITY_VIEW:
                    c.reverse()
                for k in range(1, len(c) - 1):
                    tris.append((c[0], c[k], c[k + 1], cur))
    return verts, norms, tris


def look_at(eye, target):
    f = norm(tuple(target[i] - eye[i] for i in range(3)))
    up = (0.0, 1.0, 0.0) if abs(f[1]) < 0.98 else (0.0, 0.0, -1.0)
    r = norm((f[1] * up[2] - f[2] * up[1], f[2] * up[0] - f[0] * up[2], f[0] * up[1] - f[1] * up[0]))
    u = (r[1] * f[2] - r[2] * f[1], r[2] * f[0] - r[0] * f[2], r[0] * f[1] - r[1] * f[0])
    return eye, r, u, f


def render(verts, norms, tris, eye, target):
    eye, r, u, f = look_at(eye, target)
    scale = (H / 2) / math.tan(math.radians(FOV) / 2)
    proj = []
    for v in verts:
        d = (v[0] - eye[0], v[1] - eye[1], v[2] - eye[2])
        z = d[0] * f[0] + d[1] * f[1] + d[2] * f[2]
        x = d[0] * r[0] + d[1] * r[1] + d[2] * r[2]
        y = d[0] * u[0] + d[1] * u[1] + d[2] * u[2]
        zs = max(z, 1e-6)
        proj.append((W / 2 + scale * x / zs, H / 2 - scale * y / zs, z))
    zbuf = [1e9] * (W * H)
    img = [BG] * (W * H)
    light = norm(LIGHT)
    for (a, na), (b, nb), (c, nc), mat in tris:
        pa, pb, pc = proj[a], proj[b], proj[c]
        if min(pa[2], pb[2], pc[2]) < 0.01:
            continue
        area = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])
        if area >= 0:
            continue
        x0, x1 = max(int(min(pa[0], pb[0], pc[0])), 0), min(int(max(pa[0], pb[0], pc[0])) + 1, W - 1)
        y0, y1 = max(int(min(pa[1], pb[1], pc[1])), 0), min(int(max(pa[1], pb[1], pc[1])) + 1, H - 1)
        if x0 > x1 or y0 > y1:
            continue
        ns = (norms[na], norms[nb], norms[nc])
        kd, ks, ke, nsh = mat["Kd"], mat["Ks"], mat["Ke"], mat["Ns"]
        inv = 1.0 / area
        for y in range(y0, y1 + 1):
            py = y + 0.5
            for x in range(x0, x1 + 1):
                px = x + 0.5
                w0 = ((pb[0] - px) * (pc[1] - py) - (pb[1] - py) * (pc[0] - px)) * inv
                w1 = ((pc[0] - px) * (pa[1] - py) - (pc[1] - py) * (pa[0] - px)) * inv
                w2 = 1.0 - w0 - w1
                if w0 < 0 or w1 < 0 or w2 < 0:
                    continue
                z = w0 * pa[2] + w1 * pb[2] + w2 * pc[2]
                i = y * W + x
                if z >= zbuf[i]:
                    continue
                zbuf[i] = z
                n = norm(tuple(w0 * ns[0][k] + w1 * ns[1][k] + w2 * ns[2][k] for k in range(3)))
                diff = max(0.0, n[0] * light[0] + n[1] * light[1] + n[2] * light[2])
                hv = norm((light[0] - f[0], light[1] - f[1], light[2] - f[2]))
                spec = max(0.0, n[0] * hv[0] + n[1] * hv[1] + n[2] * hv[2]) ** min(nsh, 200)
                rim = 0.12 * (1 - abs(n[0] * f[0] + n[1] * f[1] + n[2] * f[2]))
                img[i] = tuple(min(1.0, kd[k] * (0.25 + 0.85 * diff) + ks[k] * spec * 0.6 + rim + 0.6 * ke[k])
                               for k in range(3))
    return img


def write_png(path, pixels, w, h):
    raw = b"".join(b"\x00" + bytes(int(255 * c) for p in pixels[y * w:(y + 1) * w] for c in p) for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def render_model(obj, out):
    verts, norms, tris = load(obj)
    lo = [min(v[i] for v in verts) for i in range(3)]
    hi = [max(v[i] for v in verts) for i in range(3)]
    target = tuple(0.5 * (lo[i] + hi[i]) for i in range(3))
    radius = 0.5 * math.sqrt(sum((hi[i] - lo[i]) ** 2 for i in range(3)))
    dist = 0.95 * radius / math.sin(math.radians(FOV) / 2)
    dirs = [(0.55, 0.40, 0.73),      # three-quarter from +X +Y +Z
            (-0.60, 0.45, -0.66),    # three-quarter from -X +Y -Z
            (1.0, 0.05, 0.02),       # side (+X)
            (0.03, 0.08, 1.0)]       # front (+Z)
    imgs = []
    for d in dirs:
        d = norm(d)
        imgs.append(render(verts, norms, tris, tuple(target[i] + d[i] * dist for i in range(3)), target))
    full = []
    for row in range(2):
        for y in range(H):
            for col in range(2):
                full.extend(imgs[row * 2 + col][y * W:(y + 1) * W])
    write_png(out, full, 2 * W, 2 * H)
    print("Wrote", os.path.normpath(out))


def main():
    if len(sys.argv) > 2:
        render_model(sys.argv[1], sys.argv[2])
        return
    out_dir = os.path.join(HERE, "previews")
    os.makedirs(out_dir, exist_ok=True)
    for rel, png in JOBS:
        obj = os.path.join(MODELS, rel)
        if os.path.exists(obj):
            render_model(obj, os.path.join(out_dir, png))


if __name__ == "__main__":
    main()
