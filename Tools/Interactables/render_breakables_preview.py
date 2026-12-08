"""
render_breakables_preview.py - tiny stdlib software rasteriser for the breakable props.

Each unit-cube OBJ is stretched by its prefab root scale first (vertices * scale, normals by the
inverse-transpose), so the preview shows the real-world shape the player sees. Writes a 2x2
grid of views per model into Tools/Interactables/previews/<Name>.png.

    python Tools/Interactables/render_breakables_preview.py [Crate|Plank|GlassPane ...]
"""

import math
import os
import struct
import sys
import zlib

W, H = 480, 360
BG_TOP, BG_BOTTOM = (0.16, 0.18, 0.22), (0.07, 0.08, 0.10)
LIGHT = (0.45, 0.70, -0.55)          # key light from above, front-left (front = -Z)
FILL = (-0.6, 0.2, 0.5)

ROOT_SCALE = {"Crate": (0.5, 0.5, 0.5), "Plank": (1.1, 0.15, 0.04), "GlassPane": (0.9, 1.2, 0.015)}


def norm(a):
    l = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


def load(obj_path, scale):
    verts, norms, tris = [], [], []
    mats, cur = {}, None
    base = os.path.dirname(obj_path)
    with open(obj_path) as f:
        for line in f:
            t = line.split()
            if not t:
                continue
            if t[0] == "v":
                verts.append(tuple(float(t[1 + i]) * scale[i] for i in range(3)))
            elif t[0] == "vn":
                norms.append(norm(tuple(float(t[1 + i]) / scale[i] for i in range(3))))
            elif t[0] == "mtllib":
                name = None
                with open(os.path.join(base, t[1])) as m:
                    for ml in m:
                        mt = ml.split()
                        if not mt:
                            continue
                        if mt[0] == "newmtl":
                            name = mt[1]
                            mats[name] = {"Kd": (0.8, 0.8, 0.8), "Ks": (0, 0, 0), "Ns": 10.0, "d": 1.0}
                        elif mt[0] in ("Kd", "Ks"):
                            mats[name][mt[0]] = tuple(map(float, mt[1:4]))
                        elif mt[0] in ("Ns", "d"):
                            mats[name][mt[0]] = float(mt[1])
            elif t[0] == "usemtl":
                cur = mats[t[1]]
            elif t[0] == "f":
                c = [(int(s.split("/")[0]) - 1, int(s.split("/")[2]) - 1) for s in t[1:]]
                for k in range(1, len(c) - 1):
                    tris.append((c[0], c[k], c[k + 1], cur))
    return verts, norms, tris


def background():
    img = []
    for y in range(H):
        t = y / (H - 1)
        col = tuple(BG_TOP[k] * (1 - t) + BG_BOTTOM[k] * t for k in range(3))
        img.extend([col] * W)
    return img


def render(verts, norms, tris, eye, target, fov=30.0):
    f = norm(tuple(target[i] - eye[i] for i in range(3)))
    r = norm((-f[2], 0.0, f[0]))                     # f x up(0,1,0)
    u = (r[1] * f[2] - r[2] * f[1], r[2] * f[0] - r[0] * f[2], r[0] * f[1] - r[1] * f[0])
    sc = (H / 2) / math.tan(math.radians(fov) / 2)
    proj = []
    for v in verts:
        d = (v[0] - eye[0], v[1] - eye[1], v[2] - eye[2])
        z = d[0] * f[0] + d[1] * f[1] + d[2] * f[2]
        x = d[0] * r[0] + d[1] * r[1] + d[2] * r[2]
        y = d[0] * u[0] + d[1] * u[1] + d[2] * u[2]
        zs = max(z, 1e-6)
        proj.append((W / 2 + sc * x / zs, H / 2 - sc * y / zs, z))
    zbuf = [1e9] * (W * H)
    img = background()
    light, fill = norm(LIGHT), norm(FILL)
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
        n = norms[na]                                 # flat shaded: one normal per face
        kd, ks, nsh = mat["Kd"], mat["Ks"], mat["Ns"]
        diff = max(0.0, n[0] * light[0] + n[1] * light[1] + n[2] * light[2])
        dfill = max(0.0, n[0] * fill[0] + n[1] * fill[1] + n[2] * fill[2])
        hv = norm((light[0] - f[0], light[1] - f[1], light[2] - f[2]))
        spec = max(0.0, n[0] * hv[0] + n[1] * hv[1] + n[2] * hv[2]) ** min(nsh, 200)
        col = tuple(min(1.0, kd[k] * (0.18 + 0.95 * diff + 0.25 * dfill) + ks[k] * spec * 0.6) for k in range(3))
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
                # perspective-correct depth: 1/z is linear in screen space
                z = 1.0 / (w0 / pa[2] + w1 / pb[2] + w2 / pc[2])
                i = y * W + x
                if z >= zbuf[i]:
                    continue
                zbuf[i] = z
                img[i] = col
    return img


def write_png(path, pixels, w, h):
    raw = b"".join(b"\x00" + bytes(int(255 * c) for p in pixels[y * w:(y + 1) * w] for c in p) for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def views_for(name, size):
    """Four camera (eye, target) pairs scaled to the object's real size. Front = -Z."""
    big = max(size)
    d = big * 2.4
    o = (0.0, 0.0, 0.0)
    if name == "Plank":
        d = big * 1.45
        end = (0.47, 0.0, 0.0)
        return [((0.75 * d, 0.45 * d, -1.25 * d), o),            # front three-quarter
                ((0.0, 0.0, -1.0 * d), o),                         # straight front
                ((0.62, 0.12, -0.30), end),                        # close-up of the +X end + nails
                ((-0.75 * d, 0.45 * d, 1.25 * d), o)]              # back three-quarter
    return [((0.55 * d, 0.40 * d, -0.75 * d), o),                  # front three-quarter
            ((0.0, 0.0, -1.0 * d), o),                             # straight front
            ((0.75 * d, 0.65 * d, 0.55 * d), o),                   # top-side from behind
            ((0.55 * size[0] + 0.25, 0.5 * size[1] + 0.22, -0.5 * size[2] - 0.32),
             (0.35 * size[0], 0.35 * size[1], -0.35 * size[2]))]  # close-up of the top front corner


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    folder = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Models", "Breakables"))
    out_dir = os.path.join(here, "previews")
    os.makedirs(out_dir, exist_ok=True)
    names = sys.argv[1:] or list(ROOT_SCALE)
    for name in names:
        scale = ROOT_SCALE[name]
        verts, norms, tris = load(os.path.join(folder, name + ".obj"), scale)
        imgs = [render(verts, norms, tris, e, t) for e, t in views_for(name, scale)]
        full = []
        for row in range(2):
            for y in range(H):
                for col in range(2):
                    full.extend(imgs[row * 2 + col][y * W:(y + 1) * W])
        out = os.path.join(out_dir, name + ".png")
        write_png(out, full, 2 * W, 2 * H)
        print("Wrote", out)


if __name__ == "__main__":
    main()
