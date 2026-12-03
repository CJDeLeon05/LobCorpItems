"""Backward Clock's textures:

    python tools/prep_clock.py

  assets/clock_d0..d9.png   the glowing tube digits, cut from Lobotomy Corporation's own sheet (docs/ref/clock_digits.png)
  assets/clock_streak.png   one golden streak of its energy, for the particles that swirl round it
  assets/clock_flash.png    the screen as everyone goes back: golden streaks across faint clock faces
"""
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref")
ASSETS = os.path.join(HERE, "..", "assets")
rng = np.random.default_rng(104)

def save(name, a):
    Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(ASSETS, name + ".png"), optimize=True)

def premult(a):
    a = a.copy(); a[..., :3] *= a[..., 3:4]; return a

# the digits: Unity rects (from the bottom) of sprites ReverseClockNumber_0..9, showing 1..9 then 0
sheet = Image.open(os.path.join(REF, "clock_digits.png")).convert("RGBA"); H = sheet.height
RECTS = [(13, 221, 139, 198), (152, 221, 135, 198), (287, 208, 159, 211), (462, 217, 124, 196), (605, 217, 121, 196),
         (743, 222, 117, 189), (868, 216, 134, 199), (23, 0, 119, 216), (167, 19, 119, 179), (304, 12, 136, 189)]
for k, (x, y, w, h) in enumerate(RECTS):
    d = (k + 1) % 10
    crop = sheet.crop((x, H - y - h, x + w, H - y))
    canvas = Image.new("RGBA", (96, 128), (0, 0, 0, 0))
    s = min(88 / w, 120 / h); crop = crop.resize((int(w * s), int(h * s)), Image.LANCZOS)
    canvas.paste(crop, ((96 - crop.width) // 2, (128 - crop.height) // 2), crop)
    save(f"clock_d{d}", premult(np.asarray(canvas, float) / 255))

# a streak: a long thin golden wisp, bright at its core, fading at both ends
W, Hs = 256, 64
u = np.linspace(-1, 1, W)[None, :]; v = np.linspace(-1, 1, Hs)[:, None]
bend = 0.25 * np.sin(u * 2.2)
core = np.exp(-((v - bend) / 0.16) ** 2) * (1 - u ** 2) ** 1.5
glow = np.exp(-((v - bend) / 0.45) ** 2) * (1 - u ** 2) ** 2 * 0.35
a = np.clip(core + glow, 0, 1)
col = np.stack([np.ones_like(a), 0.78 + 0.2 * core, 0.42 + 0.5 * core], -1)
save("clock_streak", premult(np.concatenate([col, a[..., None]], -1)))

# the flash: faint clock faces, golden streaks sweeping across them
S = 256
img = Image.new("RGBA", (S, S), (0, 0, 0, 0)); dr = ImageDraw.Draw(img)
for _ in range(9):
    cx, cy, r = rng.uniform(0, S), rng.uniform(0, S), rng.uniform(25, 60)
    dr.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(230, 200, 150, 110), width=2)
    for h in range(12):
        t = h / 12 * 2 * math.pi
        dr.line((cx + 0.82 * r * math.sin(t), cy - 0.82 * r * math.cos(t), cx + 0.94 * r * math.sin(t), cy - 0.94 * r * math.cos(t)),
                fill=(230, 200, 150, 120), width=2)
    for L, ang in ((0.5, rng.uniform(0, 6.3)), (0.75, rng.uniform(0, 6.3))):
        dr.line((cx, cy, cx + L * r * math.sin(ang), cy - L * r * math.cos(ang)), fill=(230, 200, 150, 120), width=2)
faces = np.asarray(img.filter(ImageFilter.GaussianBlur(1.2)), float) / 255
yy, xx = np.mgrid[0:S, 0:S] / S
streaks = np.zeros((S, S))
for _ in range(26):
    a0, ph, f, w = rng.uniform(-0.6, 0.6), rng.uniform(0, 6.3), rng.uniform(4, 10), rng.uniform(0.006, 0.02)
    y0 = rng.uniform(0, 1)
    line = y0 + a0 * (xx - 0.5) + 0.05 * np.sin(xx * f + ph)
    d = (yy - line) % 1.0; d = np.minimum(d, 1 - d)
    streaks += np.exp(-(d / w) ** 2) * rng.uniform(0.4, 1.0) * (0.5 + 0.5 * np.sin(xx * 3 + ph))
streaks = np.clip(streaks, 0, 1.4)
gold = np.stack([np.ones_like(streaks), 0.8 + 0.15 * np.minimum(streaks, 1), 0.45 + 0.4 * np.minimum(streaks, 1)], -1)
alpha = np.clip(streaks * 0.85 + faces[..., 3] * 0.6, 0, 1)
rgb = (gold * np.minimum(streaks, 1)[..., None] * 0.85 + faces[..., :3] * faces[..., 3:4] * 0.6) / np.maximum(alpha[..., None], 1e-3)
save("clock_flash", np.concatenate([np.clip(rgb, 0, 1), alpha[..., None]], -1))
