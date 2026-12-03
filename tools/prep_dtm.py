"""Everything Don't Touch Me needs, from Lob Corp's art (plain Python: Pillow, numpy):

    python tools/prep_dtm.py

  assets/dtm.mesh, dtm_button.mesh, dtm_albedo.png   the yellow box (its drawing on the front, plain sides) and the big
                                                     red BUTTON on top, apart so it can be pushed down
  assets/dtm_crack.png      a cracked screen, white lines on clear
  assets/dtm_crash.png      the screen it leaves you with at the very end
  assets/dtm_press.adpcm, dtm_crack.adpcm, dtm_crash.adpcm   a clunky press, breaking glass, a stuttering crash
"""
import math, os, struct, subprocess, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
REF, ASSETS = os.path.join(ROOT, "docs", "ref"), os.path.join(ROOT, "assets")
rng = np.random.default_rng(47)

# ---------------------------------------------------------------- the texture
box = Image.open(os.path.join(REF, "dtm_box.png")).convert("RGBA")
btn = Image.open(os.path.join(REF, "dtm_button.png")).convert("RGBA")
YELLOW = (250, 222, 20)
def on(im, bg):
    c = Image.new("RGBA", im.size, bg + (255,)); c.alpha_composite(im); return c.convert("RGB")

A = Image.new("RGB", (1024, 1024), YELLOW)
front = on(box.crop((2, 36, 149, 184)), YELLOW).resize((384, 384), Image.LANCZOS)
A.paste(front, (0, 0))
# the sides: the same, with the sign taken out of the black band
f = np.array(front)
dark = f.sum(2) < 150
band = np.where(dark[:, 8])[0]                                  # rows of the band at its left edge
side = f.copy()
if len(band):
    top, bot = band.min(), band.max()
    for y in range(top, bot + 1):
        if dark[y, 8]: side[y, 12:-12] = side[y, 8]
A.paste(Image.fromarray(side), (384, 0))
top = Image.new("RGB", (384, 384), YELLOW); ImageDraw.Draw(top).rectangle((0, 0, 383, 383), outline=(0, 0, 0), width=7)
A.paste(top, (0, 384))                                          # the top: plain, outlined like the drawing
# the button: its red side with BUTTON on it, and a red cap
bside = on(btn.crop((14, 26, 76, 66)), (200, 20, 20)).resize((512, 128), Image.LANCZOS)
A.paste(bside, (384, 384))
# the cap, as drawn: red, outlined, BUTTON across it in white
cap = Image.new("RGB", (256, 256), (225, 18, 18)); d = ImageDraw.Draw(cap)
d.ellipse((30, 40, 150, 120), fill=(250, 80, 70)); cap = cap.filter(ImageFilter.GaussianBlur(20)); d = ImageDraw.Draw(cap)
d.ellipse((2, 2, 253, 253), outline=(0, 0, 0), width=8)
_f = None
for n in ("arialbd.ttf", "segoeuib.ttf"):
    try: _f = ImageFont.truetype(os.path.join("C:/Windows/Fonts", n), 50); break
    except OSError: pass
d.text((128, 128), "BUTTON", font=_f, fill="white", anchor="mm", stroke_width=2, stroke_fill=(120, 0, 0))
A.paste(cap, (384, 512))
A.save(os.path.join(ASSETS, "dtm_albedo.png"))
def uvr(x, y, w, h):                     # a pixel rectangle of the atlas -> (u0, v0, u1, v1), v up
    return x / 1024, 1 - (y + h) / 1024, (x + w) / 1024, 1 - y / 1024

# ---------------------------------------------------------------- the meshes (Unity: y up, front +z)
W, H, D = 0.28, 0.29, 0.28
BR, BH = 0.085, 0.05

class M:
    def __init__(s): s.v, s.i = [], []
    def quad(s, ps, uvs, n=None, centre=None):
        ps = [np.array(p, float) for p in ps]
        if n is None: n = [np.cross(ps[1] - ps[0], ps[2] - ps[0])] * 4
        n = [np.array(x) / np.linalg.norm(x) for x in n]
        b = len(s.v)
        for p, uv, nn in zip(ps, uvs, n): s.v.append((p, nn, uv))
        for t in ((0, 1, 2), (0, 2, 3)):
            a_, b_, c_ = (ps[k] for k in t)
            out = (a_ + b_ + c_) / 3 - np.array(centre)
            if np.dot(np.cross(b_ - a_, c_ - a_), out) < 0: t = (t[0], t[2], t[1])
            s.i += [b + k for k in t]
    def save(s, name):
        with open(os.path.join(ASSETS, name + ".mesh"), "wb") as f:
            f.write(struct.pack("<ii", len(s.v), len(s.i)))
            for p, n, uv in s.v: f.write(struct.pack("<3f", *p))
            for p, n, uv in s.v: f.write(struct.pack("<3f", *n))
            for p, n, uv in s.v: f.write(struct.pack("<2f", *uv))
            f.write(struct.pack("<%di" % len(s.i), *s.i))

def rect(m, corners, r, centre, flip=False):
    u0, v0, u1, v1 = r
    uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    if flip: uvs = [(u1, v0), (u0, v0), (u0, v1), (u1, v1)]
    m.quad(corners, uvs, centre=centre)

bx = M(); c = (0, H / 2, 0); x, z = W / 2, D / 2
FRONT, SIDE, TOP = uvr(0, 0, 384, 384), uvr(384, 0, 384, 384), uvr(0, 384, 384, 384)
# corners counter-clockwise as seen from outside, from bottom left; Unity's +x is the viewer's left from the front
rect(bx, [(x, 0, z), (-x, 0, z), (-x, H, z), (x, H, z)], FRONT, c)          # front, facing +z
rect(bx, [(-x, 0, -z), (x, 0, -z), (x, H, -z), (-x, H, -z)], SIDE, c)       # back
rect(bx, [(x, 0, -z), (x, 0, z), (x, H, z), (x, H, -z)], SIDE, c)           # +x side
rect(bx, [(-x, 0, z), (-x, 0, -z), (-x, H, -z), (-x, H, z)], SIDE, c)       # -x side
rect(bx, [(x, H, z), (-x, H, z), (-x, H, -z), (x, H, -z)], TOP, c)          # top
rect(bx, [(x, 0, -z), (-x, 0, -z), (-x, 0, z), (x, 0, z)], TOP, c)          # bottom
bx.save("dtm")

bt = M(); N = 48
SU0, SV0, SU1, SV1 = uvr(384, 384, 512, 128)
CU0, CV0, CU1, CV1 = uvr(384, 512, 256, 256)
cc = (0, H + BH / 2, 0)
for k in range(N):
    a0, a1 = 2 * math.pi * k / N, 2 * math.pi * (k + 1) / N
    # the BUTTON label goes round twice; the first one faces the front
    t0, t1 = (k / N * 2) % 1, ((k + 1) / N * 2) % 1 or 1.0
    u0, u1 = SU0 + (SU1 - SU0) * t0, SU0 + (SU1 - SU0) * t1
    q0, q1 = (BR * math.sin(-a0), H, BR * math.cos(a0)), (BR * math.sin(-a1), H, BR * math.cos(a1))
    r0, r1 = (q0[0], H + BH, q0[2]), (q1[0], H + BH, q1[2])
    n0, n1 = (q0[0], 0, q0[2]), (q1[0], 0, q1[2])
    bt.quad([q0, q1, r1, r0], [(u0, SV0), (u1, SV0), (u1, SV1), (u0, SV1)], n=[n0, n1, n1, n0], centre=cc)
    # the cap: a fan, as thin quads to the middle
    mid = (0, H + BH, 0)
    cu = lambda q: (CU0 + (CU1 - CU0) * (0.5 - q[0] / BR * 0.48), CV0 + (CV1 - CV0) * (0.5 - q[2] / BR * 0.48))
    bt.quad([r0, r1, mid, mid], [cu(r0), cu(r1), cu(mid), cu(mid)], n=[(0, 1, 0)] * 4, centre=(0, H, 0))
bt.save("dtm_button")

# ---------------------------------------------------------------- the cracked screen
SW, SH = 1600, 900
img = Image.new("L", (SW * 2, SH * 2), 0); d = ImageDraw.Draw(img)
cx, cy = SW * 2 * 0.42, SH * 2 * 0.46
def crack(x, y, ang, length, width, depth):
    pts = [(x, y)]
    for _ in range(int(length / 30)):
        ang += rng.normal(0, 0.18)
        x += math.cos(ang) * 30; y += math.sin(ang) * 30
        pts.append((x, y))
        if depth < 3 and rng.random() < 0.06:
            crack(x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.4, 1.0), length * rng.uniform(0.2, 0.45), max(1, width - 1), depth + 1)
    d.line(pts, fill=255, width=width)
for k in range(17):
    crack(cx, cy, 2 * math.pi * k / 17 + rng.normal(0, 0.12), rng.uniform(1200, 2600), 4, 0)
for r in (90, 190, 330, 520):           # the rings round where it hit
    pts = []
    for k in range(40):
        a = 2 * math.pi * k / 40
        rr = r * rng.uniform(0.85, 1.15)
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr * 0.9))
    for k in range(40):
        if rng.random() < 0.7: d.line([pts[k], pts[(k + 1) % 40]], fill=200, width=3)
d.ellipse((cx - 40, cy - 40, cx + 40, cy + 40), fill=150)
alpha = img.resize((SW, SH), Image.LANCZOS)
alpha = Image.fromarray(np.maximum(np.array(alpha), np.array(alpha.filter(ImageFilter.GaussianBlur(3))) // 3).astype(np.uint8))
crackimg = Image.merge("RGBA", (Image.new("L", (SW, SH), 235), Image.new("L", (SW, SH), 240), Image.new("L", (SW, SH), 245), alpha))
crackimg.save(os.path.join(ASSETS, "dtm_crack.png"))

# ---------------------------------------------------------------- the last screen
def font(size, bold=False):
    for n in (("segoeuib.ttf" if bold else "segoeui.ttf"), "arial.ttf"):
        try: return ImageFont.truetype(os.path.join("C:/Windows/Fonts", n), size)
        except OSError: pass
    return ImageFont.load_default()
crash = Image.new("RGB", (1280, 720), (16, 88, 196)); d = ImageDraw.Draw(crash)
d.text((120, 110), ":(", font=font(170), fill="white")
d.text((120, 340), "Your facility ran into a problem it couldn't handle,\nbecause someone pressed the button.", font=font(38), fill="white", spacing=10)
d.text((120, 470), "We told you not to touch it.", font=font(30), fill="white")
d.text((120, 600), "Stop code: DONT_TOUCH_ME  (O-05-47)", font=font(24), fill=(200, 220, 255))
crash.save(os.path.join(ASSETS, "dtm_crash.png"))

# ---------------------------------------------------------------- sounds (synthesised, 24 kHz)
SR = 24000
def write(name, x):
    x = np.clip(x, -1, 1)
    pcm = os.path.join(ASSETS, name + ".pcm")
    (x * 32000).astype("<i2").tofile(pcm)
    subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)
def env(n, a, r): t = np.arange(n) / SR; return np.minimum(t / a, 1) * np.exp(-t / r)
# the press: a heavy plastic clunk, then a spring
n = int(0.35 * SR); t = np.arange(n) / SR
press = (np.sin(2 * math.pi * 110 * t) * env(n, 0.002, 0.04) * 0.9 + rng.normal(0, 1, n) * env(n, 0.001, 0.012) * 0.6
         + np.sin(2 * math.pi * 900 * t) * env(n, 0.001, 0.02) * 0.25)
write("dtm_press", press)
# glass: a crack, then tinkling shards
n = int(1.4 * SR); t = np.arange(n) / SR
glass = rng.normal(0, 1, n) * env(n, 0.001, 0.05) * 0.9
for k in range(40):
    at = int(rng.uniform(0.02, 1.0) * SR); m = int(0.12 * SR); f0 = rng.uniform(2500, 7000)
    seg = np.sin(2 * math.pi * f0 * np.arange(m) / SR) * env(m, 0.0005, rng.uniform(0.01, 0.04)) * rng.uniform(0.1, 0.35)
    glass[at:at + m] += seg[:max(0, min(m, n - at))]
write("dtm_crack", glass)
# the crash: the last half-second of sound stuck on repeat, a buzz, then nothing
n = int(3.2 * SR); t = np.arange(n) / SR
crashs = np.zeros(n)
grain = (np.sign(np.sin(2 * math.pi * 230 * t[:int(0.09 * SR)])) * 0.5 + rng.normal(0, 0.3, int(0.09 * SR))) * 0.7
pos = 0
while pos < int(2.7 * SR):
    g = grain * rng.uniform(0.7, 1.0)
    crashs[pos:pos + len(g)] += g[:max(0, min(len(g), n - pos))]
    pos += len(g) + int(rng.integers(0, 200))
crashs[:int(2.7 * SR)] += np.sin(2 * math.pi * 60 * t[:int(2.7 * SR)]) * 0.35
write("dtm_crash", crashs * 0.8)
print("box verts", len(bx.v), "button verts", len(bt.v))
