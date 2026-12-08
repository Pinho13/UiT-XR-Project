"""
render_monitor_keypad.py - tiny stdlib software rasteriser (based on Tools/VRHeadset/render_preview.py)
that renders Monitor.obj and Keypad.obj from four angles each into PNGs.

    python Tools/Interactables/render_monitor_keypad.py            # both
    python Tools/Interactables/render_monitor_keypad.py keypad     # one

Output: Tools/Interactables/previews/monitor_preview.png, keypad_preview.png.

Note on handedness: the renderer is right-handed like the OBJ. A camera at -Z looking at the
front sees OBJ -X on the right of the image, which is exactly where Unity (X mirrored on import,
left-handed) shows it, so a front view here matches the front view in Unity.
The colours are exposed brighter than in-game (dark palette colours on a mid background) so
the shapes are readable.
"""

import math
import os
import struct
import sys
import zlib

W, H = 480, 360
BG_TOP, BG_BOTTOM = (0.30, 0.33, 0.38), (0.18, 0.20, 0.24)
EXPOSURE = 2.4
HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models"))
OUT_DIR = os.path.join(HERE, "previews")


def norm(a):
    l = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


def crossv(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def load(obj_path, overrides=None):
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
                for k, v in (overrides or {}).items():
                    mats[k] = dict(mats[k], **v)
            elif t[0] == "usemtl":
                cur = mats[t[1]]
            elif t[0] == "f":
                c = [(int(s.split("/")[0]) - 1, int(s.split("/")[2]) - 1) for s in t[1:]]
                for k in range(1, len(c) - 1):
                    tris.append((c[0], c[k], c[k + 1], cur))
    return verts, norms, tris


def render(verts, norms, tris, eye, target, fov=30.0):
    f = norm(tuple(target[i] - eye[i] for i in range(3)))
    r = norm(crossv(f, (0.0, 1.0, 0.0)))
    u = crossv(r, f)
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
    img = []
    for y in range(H):
        t = y / (H - 1)
        img.extend([tuple(BG_TOP[k] + (BG_BOTTOM[k] - BG_TOP[k]) * t for k in range(3))] * W)
    # key light from above, slightly to the camera's left; fill from the camera
    key = norm(tuple(-f[i] * 0.6 + u[i] * 0.7 - r[i] * 0.4 for i in range(3)))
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
                diff = max(0.0, n[0] * key[0] + n[1] * key[1] + n[2] * key[2])
                fill = max(0.0, -(n[0] * f[0] + n[1] * f[1] + n[2] * f[2]))
                hv = norm((key[0] - f[0], key[1] - f[1], key[2] - f[2]))
                spec = max(0.0, n[0] * hv[0] + n[1] * hv[1] + n[2] * hv[2]) ** min(nsh, 200)
                img[i] = tuple(min(1.0, EXPOSURE * kd[k] * (0.15 + 0.75 * diff + 0.25 * fill)
                                   + ks[k] * spec * 0.35 + ke[k]) for k in range(3))
    return img


def write_png(path, pixels, w, h):
    raw = b"".join(b"\x00" + bytes(int(255 * c) for p in pixels[y * w:(y + 1) * w] for c in p) for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xffffffff)

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def grid(imgs):
    full = []
    for row in range(2):
        for y in range(H):
            for col in range(2):
                full.extend(imgs[row * 2 + col][y * W:(y + 1) * W])
    return full


SCREEN_ON = {"Kd": (0.02, 0.03, 0.04), "Ke": (0.24, 0.45, 0.58)}   # Screen #8FD8FF glow, dimmed


def render_monitor():
    obj = os.path.join(MODELS, "Monitor", "Monitor.obj")
    off = load(obj)
    on = load(obj, {"M_Monitor_Screen": SCREEN_ON})
    t = (0.0, 0.29, 0.03)
    views = [(off, (-0.85, 0.62, -1.20), t),          # front three-quarter (Unity +X side on the right)
             (on, (0.0, 0.30, -1.35), (0.0, 0.29, 0.0)),  # straight front, screen "on"
             (off, (0.90, 0.62, 1.10), t),             # back three-quarter
             (off, (-1.45, 0.40, -0.25), (0.0, 0.28, 0.03))]  # side
    imgs = [render(m[0], m[1], m[2], e, tg) for m, e, tg in views]
    out = os.path.join(OUT_DIR, "monitor_preview.png")
    write_png(out, grid(imgs), 2 * W, 2 * H)
    print("Wrote", out)


def render_keypad():
    obj = os.path.join(MODELS, "Keypad", "Keypad.obj")
    m = load(obj)
    views = [((-0.42, 0.25, -0.75), (0.0, 0.0, 0.0)),     # front three-quarter
             ((0.0, 0.0, -0.95), (0.0, 0.0, 0.0)),        # straight front
             ((-0.55, -0.20, -0.38), (0.0, -0.02, 0.0)),  # low side three-quarter: relief depth
             ((0.16, 0.30, -0.30), (0.0, 0.10, 0.0))]     # close-up of display + top keys
    imgs = [render(m[0], m[1], m[2], e, tg) for e, tg in views]
    out = os.path.join(OUT_DIR, "keypad_preview.png")
    write_png(out, grid(imgs), 2 * W, 2 * H)
    print("Wrote", out)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    which = [a.lower() for a in sys.argv[1:]] or ["monitor", "keypad"]
    if "monitor" in which:
        render_monitor()
    if "keypad" in which:
        render_keypad()


if __name__ == "__main__":
    main()
