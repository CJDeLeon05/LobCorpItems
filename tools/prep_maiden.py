"""We Can Change Anything (the iron maiden): its textures and sounds, from Lobotomy
Corporation's own (Project Moon): the poster (docs/ref/maiden_poster.png), the parts sheet (docs/ref/maiden_parts.png)
and source/maiden/*.wav.

    python tools/prep_maiden.py

  docs/ref/maiden_atlas.png         its paint, which blender_maiden.py maps onto it:
                                      left half   the outside seen from the front: white, the ^ ^ eyes, the heart, the
                                                  rivets, an outline round it and a line at its neck; a black square
                                                  (the cut edges) and a white one (the back)
                                      right half  the inside, unrolled: dark iron studded with spikes, as the parts sheet
  docs/ref/maiden_atlas_bloody.png  the same once someone has died in it: the inside red with blood, as the parts sheet
  assets/maiden_start.adpcm         the doors shut on someone    ("Iron_Start")
  assets/maiden_tick.adpcm          each turn of the screws      ("Iron_Generate")
  assets/maiden_gas.adpcm           the red mist                 ("Iron_Gas")
  assets/maiden_end.adpcm           done; the doors open         ("Iron_End")
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref")
SRC = os.path.join(HERE, "..", "source", "maiden")
ASSETS = os.path.join(HERE, "..", "assets")
rng = np.random.default_rng(1211)

# ---------------------------------------------------------------- the model's measures (blender_maiden.py uses the same)
H, HALF_W = 1.8, 0.6                # the outside's front view: x -0.6..0.6, z 0..1.8
TW, TH = 512, 768                   # each half of the atlas
def px(x, z): return (x + HALF_W) / (2 * HALF_W) * TW, (1 - z / H) * TH

sys.path.insert(0, HERE)
import blender_maiden_profile as P

parts = Image.open(os.path.join(REF, "maiden_parts.png")).convert("RGBA")
def sprite(box):
    """a red pixel-art piece of the parts sheet, only its red"""
    a = np.array(parts.crop(box)).astype(int)
    keep = (a[..., 0] > 160) & (a[..., 1] < 100) & (a[..., 2] < 100) & (a[..., 3] > 100)
    out = np.zeros_like(a); out[keep] = (226, 22, 22, 255)
    im = Image.fromarray(out.astype("uint8"), "RGBA")
    return im.crop(im.getbbox())

# ---------------------------------------------------------------- the outside
out = Image.new("RGBA", (TW, TH), (246, 246, 244, 255))
d = ImageDraw.Draw(out)
# the line round its neck, where the head sits on the body
zn = P.NECK
x0, y0 = px(-P.radius(zn), zn); x1, _ = px(P.radius(zn), zn)
d.line([(x0, y0), (x1, y0)], fill=(20, 18, 18, 255), width=3)
# the eyes, ^ ^, and the heart: the sprite's own pixels, nearest-neighbour
def put(im, x, z, w):
    s = w / (2 * HALF_W) * TW / im.width
    im2 = im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.NEAREST)
    cx, cy = px(x, z)
    out.alpha_composite(im2, (int(cx - im2.width / 2), int(cy - im2.height / 2)))
eye = sprite((778, 51, 826, 86)); eye2 = sprite((877, 51, 925, 86))
put(eye, -0.22, P.EYES, 0.16); put(eye2, 0.22, P.EYES, 0.16)
put(sprite((1885, 177, 1948, 239)), 0.0, P.HEART, 0.24)
# rivets at its foot, two either side of the seam (the poster's dots)
for x in (-0.2, -0.12, 0.12, 0.2):
    cx, cy = px(x, 0.12); d.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], fill=(30, 26, 26, 255))
# the swatches: black for the cut edges, plain white for the back
d.rectangle([0, 0, 23, 23], fill=(20, 18, 18, 255))
d.rectangle([TW - 24, 0, TW - 1, 23], fill=(246, 246, 244, 255))

# ---------------------------------------------------------------- the inside: dark iron and spikes, unrolled
def iron():
    base = np.full((TH, TW, 3), (74, 70, 68), float)
    base += rng.normal(0, 5, (TH, TW, 1))
    im = Image.fromarray(np.clip(base, 0, 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.2)).convert("RGBA")
    d = ImageDraw.Draw(im)
    # the plates' seams: the sprite's long dark lines across the inside
    for k in range(1, 6):
        y = k * TH / 6 + rng.normal(0, 6)
        pts = [(x, y + 8 * np.sin(x / 90 + k)) for x in range(0, TW + 1, 16)]
        d.line(pts, fill=(28, 26, 26, 255), width=3)
    # the spikes as the sprite draws them: little pale teardrops, outlined dark, pointing every way
    for _ in range(420):
        x, y = rng.uniform(0, TW), rng.uniform(0, TH)
        a = rng.uniform(0, 2 * np.pi); L = rng.uniform(7, 11); W = L * 0.45
        tip = (x + L * np.cos(a), y + L * np.sin(a))
        b1 = (x + W * np.cos(a + 2.2), y + W * np.sin(a + 2.2)); b2 = (x + W * np.cos(a - 2.2), y + W * np.sin(a - 2.2))
        d.polygon([tip, b1, b2], fill=(176, 170, 166, 255), outline=(30, 28, 28, 255))
    return im

inside = iron()

def bloody(im):
    """the parts sheet's bloody inside: red smeared over the iron, clots darker, the spikes still showing through"""
    a = np.array(im).astype(float)
    yy, xx = np.mgrid[0:TH, 0:TW]
    n = np.zeros((TH, TW))
    for f, w in ((18, 1.0), (40, 0.6), (90, 0.4)):
        g = rng.normal(0, 1, (TH // f + 2, TW // f + 2))
        n += w * np.array(Image.fromarray(g.astype("float32")).resize((TW, TH), Image.BICUBIC))
    cover = np.clip((n + 0.6) * 0.9, 0, 1)[..., None]
    red = np.array([196, 20, 22], float); clot = np.array([110, 8, 12], float)
    dark = np.clip((n - 0.8) * 1.5, 0, 1)[..., None]
    col = red * (1 - dark) + clot * dark
    a[..., :3] = a[..., :3] * (1 - 0.85 * cover) + col * 0.85 * cover
    out = Image.fromarray(np.clip(a, 0, 255).astype("uint8"), "RGBA")
    d = ImageDraw.Draw(out)
    for _ in range(60):                 # drips and gobbets
        x, y = rng.uniform(0, TW), rng.uniform(0, TH); r = rng.uniform(3, 9)
        d.ellipse([x - r, y - r * 0.8, x + r, y + r * 0.8], fill=(150, 12, 16, 255))
        d.line([(x, y), (x + rng.normal(0, 2), y + rng.uniform(10, 40))], fill=(170, 14, 18, 255), width=max(1, int(r / 2)))
    return out

for name, ins in (("maiden_atlas", inside), ("maiden_atlas_bloody", bloody(inside))):
    atlas = Image.new("RGBA", (2 * TW, TH)); atlas.paste(out, (0, 0)); atlas.paste(ins, (TW, 0))
    atlas.save(os.path.join(REF, name + ".png")); print("wrote", name)

# ---------------------------------------------------------------- sounds
SR = 24000
def load(name):
    w = wave.open(os.path.join(SRC, name + ".wav"))
    ch, sr, n = w.getnchannels(), w.getframerate(), w.getnframes()
    x = np.frombuffer(w.readframes(n), "<i2").reshape(-1, ch).mean(1) / 32768.0
    t = np.arange(int(len(x) * SR / sr)) * sr / SR
    return np.interp(t, np.arange(len(x)), x)
def write(name, x, peak=0.9):
    x = np.clip(x / max(1e-6, np.abs(x).max()) * peak, -1, 1)
    pcm = os.path.join(ASSETS, name + ".pcm")
    (x * 32000).astype("<i2").tofile(pcm)
    subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)
for a, b in (("maiden_start", "Iron_Start"), ("maiden_tick", "Iron_Generate"), ("maiden_gas", "Iron_Gas"), ("maiden_end", "Iron_End")):
    write(a, load(b))
