"""Mirror of Adjustment (O-09-81): its paint, straightened out of the game's portrait (docs/ref/mirror_portrait.png,
Lobotomy Corporation, Project Moon), and its sounds.

    python tools/prep_mirror.py

The portrait draws the mirror leaning, in perspective: its frame is a skewed four-sided shape. This maps that shape back
to an upright rectangle, with a margin round it for the frame's curled corners and crest, and finds the frame's own
outline (light paint, ringed in black) to cut the model's shape from:
  docs/ref/mirror_front.png    the straightened mirror, transparent outside its outline (RGBA)
  docs/ref/mirror_mask.png     its outline, white inside
  docs/ref/mirror_outline.json the outline as a polygon (for blender_mirror.py)
  assets/mirror_face.adpcm     facing it             ("touch_glass")
  assets/mirror_change.adpcm   the change            ("Dreamy_Change")
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref")
SRC = os.path.join(HERE, "..", "source", "mirror")
ASSETS = os.path.join(HERE, "..", "assets")

# the frame's corners in the portrait (512 px), where its straight edges meet, ornaments aside
TL, TR, BR, BL = (119, 47), (333, 47), (427, 472), (183, 472)
W, H = 480, 900                     # the frame, straightened (about its proportions: 0.53 wide to 1 tall)
M = 0.07                            # margin, a fraction of each side, for what sticks out past the edges
OW, OH = int(W * (1 + 2 * M)), int(H * (1 + 2 * M))

def at(u, v):
    """the portrait's point for (u, v) in the frame, 0..1 each, bilinear over the four corners"""
    top = np.add(np.multiply(TL, 1 - u), np.multiply(TR, u)); bot = np.add(np.multiply(BL, 1 - u), np.multiply(BR, u))
    return top * (1 - v) + bot * v
q = [at(-M, -M), at(-M, 1 + M), at(1 + M, 1 + M), at(1 + M, -M)]          # PIL's QUAD: NW, SW, SE, NE
src = Image.open(os.path.join(REF, "mirror_portrait.png")).convert("RGB")
big = src.resize((src.width * 4, src.height * 4), Image.LANCZOS)
flat = big.transform((OW, OH), Image.QUAD, data=[c * 4 for p in q for c in p], resample=Image.BICUBIC)

# the outline: the frame is the light paint, not purple like the wall behind; it runs in a band round the edge (the
# glass's swirl inside it is light too, so only the band counts); fill what it rings, then add its black edge
a = np.array(flat).astype(float)
lum = a.mean(2)
yy, xx = np.mgrid[0:OH, 0:OW]
u = (xx / OW * (1 + 2 * M)) - M; v = (yy / OH * (1 + 2 * M)) - M
near = (u > -M * 0.95) & (u < 1 + M * 0.95) & (v > -M * 0.95) & (v < 1 + M * 0.95)
band = near & ~((u > 0.1) & (u < 0.9) & (v > 0.06) & (v < 0.94))
paint = (lum > 30) & (a[..., 2] < a[..., 1] + 4) & band
ring = ndimage.binary_closing(paint, iterations=6)
lab, n = ndimage.label(ring)
ring = lab == (np.argmax(np.bincount(lab.ravel())[1:]) + 1)
mask = ndimage.binary_fill_holes(ring | ((u > 0.02) & (u < 0.98) & (v > 0.015) & (v < 0.985)))   # the glass is inside, whatever the band missed
mask = ndimage.binary_opening(mask, iterations=3)
mask = ndimage.binary_dilation(mask, iterations=4)
rgba = np.dstack([a, np.where(mask, 255, 0)]).astype("uint8")
Image.fromarray(rgba, "RGBA").save(os.path.join(REF, "mirror_front.png"))
Image.fromarray((mask * 255).astype("uint8")).save(os.path.join(REF, "mirror_mask.png"))
# the outline as a polygon (metres-free: 0..1 across the image, y down), simplified, for blender_mirror.py
from skimage import measure
import json
c = max(measure.find_contours(mask.astype(float), 0.5), key=len)
c = measure.approximate_polygon(c, tolerance=1.2)
poly = [(float(x) / OW, float(y) / OH) for y, x in c]
json.dump({"outline": poly, "margin": M, "aspect": OW / OH}, open(os.path.join(REF, "mirror_outline.json"), "w"))
print("front", OW, OH, "outline points", len(poly))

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
write("mirror_face", load("touch_glass"))
write("mirror_change", load("Dreamy_Change"))
