"""Everything You're Bald needs, from Lob Corp's art (plain Python: Pillow, numpy, scipy; ffmpeg for the sound):

    python tools/prep_bald.py

  assets/bald.mesh                  an orb, its front half showing the face and its back half the back of the head
  assets/bald_{bald,balding,notbald}.png   its three faces (front | back), from docs/ref/bald_*.png
  assets/bald_sparkle.png, bald_glow.png   the shine: a four-pointed twinkle (as on its portrait) and a soft glow
  assets/bald_special.adpcm         the sound it makes when it takes someone's hair (source/bald/Bald_Special.wav)
"""
import math, os, struct, subprocess, sys
import numpy as np
from PIL import Image, ImageFilter
from scipy.ndimage import grey_opening

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
REF, ASSETS = os.path.join(ROOT, "docs", "ref"), os.path.join(ROOT, "assets")
RADIUS = 0.17                     # metres
C, R_IN = 444, 412                # the drawn orb: its centre, and the radius inside its outline rings (pixels)
HALF = 512                        # each half of a face texture

def face(name):
    """The drawing inside its outline, as a square, and the same with the face rubbed out (for the back)."""
    a = np.array(Image.open(os.path.join(REF, name + ".png")).convert("L")).astype(np.float32)
    sq = a[C - R_IN:C + R_IN, C - R_IN:C + R_IN]
    # outside the circle: carry the rim's colour outwards, so filtering at the edge doesn't pull in black
    yy, xx = np.mgrid[0:sq.shape[0], 0:sq.shape[1]] - R_IN + 0.5
    rr = np.hypot(xx, yy)
    k = np.clip(R_IN - 3, 0, None) / np.maximum(rr, 1)
    out = rr > R_IN - 3
    sy = np.clip((yy * k + R_IN).astype(int), 0, sq.shape[0] - 1); sx = np.clip((xx * k + R_IN).astype(int), 0, sq.shape[1] - 1)
    sq = np.where(out, sq[sy, sx], sq)
    front = Image.fromarray(sq.astype(np.uint8)).resize((HALF, HALF), Image.LANCZOS)
    # the back: only the big black areas (hair) stay; thin strokes (the face) go white
    f = np.array(front).astype(np.float32)
    hair = grey_opening(f < 100, size=(27, 27))
    back = np.where(hair, f, 255).astype(np.uint8)
    back = Image.fromarray(back).filter(ImageFilter.GaussianBlur(0.6)).transpose(Image.FLIP_LEFT_RIGHT)   # seen from behind
    img = Image.new("RGB", (2 * HALF, HALF))
    img.paste(front.convert("RGB"), (0, 0)); img.paste(back.convert("RGB"), (HALF, 0))
    img.save(os.path.join(ASSETS, name + ".png"))

for n in ("bald_bald", "bald_balding", "bald_notbald"): face(n)

# The orb: two hemispheres, front (+z, Unity's forward) and back, each a cap of rings round the z axis. The drawing
# is laid on straight from the front (and the back), as if pressed onto it: what you see face-on is the drawing.
NT, NP = 32, 96
verts, idx = [], []
for side in (1, -1):
    base = len(verts)
    for i in range(NT + 1):
        t = (math.pi / 2) * i / NT
        for j in range(NP + 1):
            p = 2 * math.pi * j / NP
            x, y, z = math.sin(t) * math.cos(p), math.sin(t) * math.sin(p), math.cos(t) * side
            u = 0.25 - 0.25 * 0.995 * x if side > 0 else 0.75 + 0.25 * 0.995 * x   # facing +z, Unity's +x is the viewer's left
            v = 0.5 + 0.5 * y * 0.995
            verts.append(((x * RADIUS, y * RADIUS + RADIUS, z * RADIUS), (x, y, z), (u, v)))
    W = NP + 1
    for i in range(NT):
        for j in range(NP):
            a, b, c, d = base + i * W + j, base + i * W + j + 1, base + (i + 1) * W + j + 1, base + (i + 1) * W + j
            tri = [(a, b, c), (a, c, d)] if side < 0 else [(a, c, b), (a, d, c)]
            for t_ in tri: idx += t_
# Unity draws a triangle's side where cross(b - a, c - a) points: make every one face outwards
P = np.array([v[0] for v in verts]); I = np.array(idx).reshape(-1, 3)
n = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
out = (n * (P[I].mean(1) - [0, RADIUS, 0])).sum(1)
I[out < 0] = I[out < 0][:, [0, 2, 1]]
idx = I.ravel().tolist()
with open(os.path.join(ASSETS, "bald.mesh"), "wb") as f:
    f.write(struct.pack("<ii", len(verts), len(idx)))
    for v in verts: f.write(struct.pack("<3f", *v[0]))
    for v in verts: f.write(struct.pack("<3f", *v[1]))
    for v in verts: f.write(struct.pack("<2f", *v[2]))
    f.write(struct.pack("<%di" % len(idx), *idx))

# the twinkle: a thin four-pointed star with a warm glow, as drawn on its portrait
S = 128
yy, xx = (np.mgrid[0:S, 0:S] - S / 2 + 0.5) / (S / 2)
star = np.exp(-np.abs(xx) * 28) * np.clip(1 - np.abs(yy), 0, 1) ** 2 + np.exp(-np.abs(yy) * 28) * np.clip(1 - np.abs(xx), 0, 1) ** 2
core = np.exp(-(xx ** 2 + yy ** 2) * 40)
a = np.clip(star + core * 1.2, 0, 1)
rgb = np.stack([np.ones_like(a), 0.95 - 0.1 * (1 - a), 0.55 + 0.45 * a], -1)
Image.fromarray((np.dstack([rgb, a[..., None]]) * 255).astype(np.uint8), "RGBA").save(os.path.join(ASSETS, "bald_sparkle.png"))
g = np.exp(-(xx ** 2 + yy ** 2) * 4.5) * np.clip(1 - np.hypot(xx, yy), 0, 1)
Image.fromarray((np.dstack([np.ones_like(g), np.full_like(g, 0.96), np.full_like(g, 0.78), g]) * 255).astype(np.uint8), "RGBA").save(os.path.join(ASSETS, "bald_glow.png"))

# the sound: 24 kHz mono, then squeezed
pcm = os.path.join(ASSETS, "bald_special.pcm")
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", os.path.join(ROOT, "source", "bald", "Bald_Special.wav"),
                "-ac", "1", "-ar", "24000", "-f", "s16le", pcm], check=True)
subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)
print("orb verts", len(verts), "tris", len(idx) // 3)
