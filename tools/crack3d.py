"""A cracked phone/monitor screen that reads as glass: shards that catch the light differently, crack edges with a lit
side and a shadow side, a crushed spot where it hit, little chips along the cracks and a faint rainbow fringe."""
import math, sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

def make(SW=1600, SH=900, seed=4705):
    rc = np.random.default_rng(seed)
    S = 2                                                   # drawn at twice the size, then shrunk (smooth lines)
    W, H = SW * S, SH * S
    cx, cy = W * 0.42, H * 0.46
    line = Image.new("L", (W, H), 0); d = ImageDraw.Draw(line)

    def jag(x, y, ang, length, width, depth, step=26):
        pts = [(x, y)]
        for _ in range(int(length / step)):
            ang += rc.normal(0, 0.025) + (rc.choice([-1, 1]) * rc.uniform(0.15, 0.4) if rc.random() < 0.06 else 0)
            x += math.cos(ang) * step; y += math.sin(ang) * step
            pts.append((x, y))
            if depth < 2 and rc.random() < 0.035:
                jag(x, y, ang + rc.choice([-1, 1]) * rc.uniform(0.35, 0.9), length * rc.uniform(0.15, 0.4), max(2, width - 1), depth + 1, step)
        d.line(pts, fill=255, width=width, joint="curve")
        return pts

    # the cracks running out from where it hit
    K = 19
    angs = np.sort((np.arange(K) / K * 2 * math.pi) + rc.normal(0, 0.1, K))
    spokes = []
    for a in angs:
        spokes.append(jag(cx, cy, a, rc.uniform(1400, 3400), int(rc.integers(3, 5)), 0))

    # rings between neighbouring spokes: they cut the glass into shards
    def point_at(pts, r):
        for p in pts:
            if math.hypot(p[0] - cx, p[1] - cy) >= r: return p
        return None
    for r in (70, 140, 230, 340, 480, 660, 900):
        for k in range(K):
            if rc.random() > (0.95 if r < 300 else 0.75 if r < 600 else 0.45): continue
            rr = r * rc.uniform(0.85, 1.15)
            p0, p1 = point_at(spokes[k], rr), point_at(spokes[(k + 1) % K], rr * rc.uniform(0.9, 1.1))
            if not p0 or not p1: continue
            mid = ((p0[0] + p1[0]) / 2 + rc.normal(0, 12), (p0[1] + p1[1]) / 2 + rc.normal(0, 12))
            # bow it outwards a little, like a real ring crack
            ox, oy = mid[0] - cx, mid[1] - cy; L = math.hypot(ox, oy) or 1
            mid = (mid[0] + ox / L * rr * 0.08, mid[1] + oy / L * rr * 0.08)
            d.line([p0, mid, p1], fill=255, width=2 if r > 300 else 3, joint="curve")

    # the crushed middle: lots of short cracks every which way
    for _ in range(150):
        a = rc.uniform(0, 2 * math.pi); r0 = abs(rc.normal(0, 55))
        x, y = cx + math.cos(a) * r0, cy + math.sin(a) * r0
        b = rc.uniform(0, 2 * math.pi); l = rc.uniform(15, 70)
        d.line([(x, y), (x + math.cos(b) * l, y + math.sin(b) * l)], fill=255, width=2)

    hi = np.array(line) > 0
    # shards: the pieces between the cracks
    lab, n = ndimage.label(~hi)
    sizes = ndimage.sum(np.ones_like(lab), lab, index=np.arange(n + 1))
    biggest = int(np.argmax(sizes[1:]) + 1)
    com = ndimage.center_of_mass(np.ones_like(lab), lab, index=np.arange(n + 1))
    tilt = np.zeros((n + 1, 2))
    for i in range(1, n + 1):
        if i == biggest: continue                           # the unbroken glass round the edge stays flat
        cyi, cxi = com[i]
        near = math.exp(-math.hypot(cxi - cx, cyi - cy) / 900)
        tilt[i] = rc.normal(0, 1, 2) * (0.25 + 0.75 * near)
    lx, ly = -0.6, -0.8                                     # light from the upper left
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    tx, ty = tilt[lab, 0], tilt[lab, 1]
    facing = tx * lx + ty * ly                              # how much each piece faces the light
    # a sheen across each piece, as if its surface was a little curved/tilted
    sheen = np.sin(((xs - cx) * tx + (ys - cy) * ty) * 0.004 + lab * 1.7) * np.hypot(tx, ty)
    face = np.clip(facing * 0.6 + sheen * 0.35, -1, 1)
    face[hi] = 0

    def shrink(a): return np.array(Image.fromarray(a.astype(np.float32), "F").resize((SW, SH), Image.LANCZOS))
    face = shrink(face); hif = shrink(hi.astype(np.float32))
    xs, ys = np.mgrid[0:SH, 0:SW][::-1].astype(np.float32); cx, cy = cx / S, cy / S
    dist = np.hypot(xs - cx, ys - cy)

    # the cracks themselves, bevelled: one side catches the light, the other is in shadow
    h = ndimage.gaussian_filter(hif, 1.3)
    gy, gx = np.gradient(h)
    bevel = -(gx * lx + gy * ly); bevel /= (np.abs(bevel).max() + 1e-6); bevel = np.clip(bevel * 1.8, -1, 1)
    glow = ndimage.gaussian_filter(hif, 5) * 0.6            # broken glass scatters light round a crack

    # building the layer: straight-alpha "over"
    C = np.zeros((SH, SW, 3), np.float32); A = np.zeros((SH, SW), np.float32)
    def over(col, a):
        nonlocal C, A
        a = np.clip(a, 0, 1)[..., None]; col = np.broadcast_to(np.array(col, np.float32), C.shape) if np.ndim(col) == 1 else col
        out_a = a[..., 0] + A * (1 - a[..., 0])
        C = (col * a + C * (A * (1 - a[..., 0]))[..., None]) / np.maximum(out_a, 1e-6)[..., None]
        A = out_a
    tint = 1 - np.exp(-dist / 500) * 0.2                    # faint where the glass is still whole
    over((1.0, 1.0, 1.0), np.clip(face, 0, 1) * 0.2)       # pieces turned to the light
    over((0.0, 0.0, 0.0), np.clip(-face, 0, 1) * 0.28)      # pieces turned away
    over((0.92, 0.96, 1.0), glow * 0.35)
    over((0.0, 0.0, 0.0), np.clip(-bevel, 0, 1) * 0.75)     # the shadow side
    over((1.0, 1.0, 1.0), np.clip(bevel, 0, 1) * 0.9)       # the lit side
    over((0.85, 0.92, 1.0), hif * 0.55 * (0.6 + 0.4 * rc.random((SH, SW)).astype(np.float32)))   # the broken face inside a crack

    # a thin rainbow where light splits on the edges
    edge = np.clip(bevel, 0, 1)
    over((1.0, 0.25, 0.2), np.roll(edge, 2, axis=1) * 0.18 * (1 - edge))
    over((0.2, 0.45, 1.0), np.roll(edge, -2, axis=1) * 0.18 * (1 - edge))

    # chips knocked off along the cracks
    on = np.argwhere(hif > 0.5); pick = on[rc.choice(len(on), 260, replace=False)]
    chip = Image.new("L", (SW, SH), 0); cd = ImageDraw.Draw(chip)
    for y, x in pick:
        r = rc.uniform(0.7, 1.8) * (2.2 if math.hypot(x - cx, y - cy) < 120 else 1)
        pts = [(x + math.cos(t) * r * rc.uniform(0.5, 1.3), y + math.sin(t) * r * rc.uniform(0.5, 1.3)) for t in np.linspace(0, 2 * math.pi, 6)[:-1]]
        cd.polygon(pts, fill=int(rc.uniform(120, 255)))
    over((1.0, 1.0, 1.0), np.array(chip, np.float32) / 255 * 0.8)

    # where it hit: crushed, frosted glass and a dark pit
    frost = np.exp(-(dist / 45) ** 2) * (0.55 + 0.45 * ndimage.gaussian_filter(rc.random((SH, SW)).astype(np.float32), 1.2) * 2 - 0.45)
    over((0.95, 0.97, 1.0), np.clip(frost, 0, 1) * 0.85)
    over((0.0, 0.0, 0.0), np.exp(-(dist / 9) ** 2) * 0.8)

    rgba = np.dstack([np.clip(C, 0, 1) * 255, np.clip(A, 0, 1) * 255]).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA")

