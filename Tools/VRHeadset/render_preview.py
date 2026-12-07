"""
render_preview.py - tiny software rasteriser (stdlib only) that renders the OBJ from four
angles into a PNG so the shape can be checked without Blender or Unity.

    python render_preview.py [model.obj] [out.png]
"""

import math
import os
import struct
import sys
import zlib

W, H = 480, 360           # size of one view
BG = (0.20, 0.22, 0.25)
LIGHT = (0.45, 0.70, 0.55)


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
            if t[0] == "v":
                verts.append(tuple(map(float, t[1:4])))
            elif t[0] == "vn":
                norms.append(tuple(map(float, t[1:4])))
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
                for k in range(1, len(c) - 1):
                    tris.append((c[0], c[k], c[k + 1], cur))
    return verts, norms, tris


def look_at(eye, target):
    f = norm(tuple(target[i] - eye[i] for i in range(3)))
    r = norm((f[1] * 0 - f[2] * 1, f[2] * 0 - f[0] * 0, f[0] * 1 - f[1] * 0))  # f x up
    u = (r[1] * f[2] - r[2] * f[1], r[2] * f[0] - r[0] * f[2], r[0] * f[1] - r[1] * f[0])
    return eye, r, u, f


def render(verts, norms, tris, eye, target, fov=32.0):
    eye, r, u, f = look_at(eye, target)
    scale = (H / 2) / math.tan(math.radians(fov) / 2)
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
        if min(pa[2], pb[2], pc[2]) < 0.01:   # crude near-plane clip: skip triangles behind the camera
            continue
        area = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pb[1] - pa[1]) * (pc[0] - pa[0])
        if area >= 0:          # back-face culling (CCW seen from camera has negative area in screen y-down)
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
                img[i] = tuple(min(1.0, kd[k] * (0.25 + 0.85 * diff) + ks[k] * spec * 0.6 + rim + ke[k])
                               for k in range(3))
    return img


def write_png(path, pixels, w, h):
    raw = b"".join(b"\x00" + bytes(int(255 * c) for p in pixels[y * w:(y + 1) * w] for c in p) for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    obj = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "..", "Assets", "Models", "VRHeadset", "VRHeadset.obj")
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(here, "preview.png")
    verts, norms, tris = load(os.path.normpath(obj))
    target = (0.0, 0.01, -0.05)
    views = [((0.32, 0.18, 0.45), target),     # front three-quarter
             ((-0.38, 0.22, -0.48), target),   # back three-quarter
             ((0.0, 0.02, 0.62), target),      # straight front
             ((0.03, -0.02, -0.15), (0.0, 0.0, 0.03))]  # from inside the head loop: lenses, cushion
    imgs = [render(verts, norms, tris, e, t) for e, t in views]
    full = []
    for row in range(2):
        for y in range(H):
            for col in range(2):
                full.extend(imgs[row * 2 + col][y * W:(y + 1) * W])
    write_png(out, full, 2 * W, 2 * H)
    print("Wrote", os.path.normpath(out))


if __name__ == "__main__":
    main()
