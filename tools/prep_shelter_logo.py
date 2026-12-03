"""Company P's mark, as painted on the shelter's supply chests in Lobotomy Corporation's portrait
(docs/ref/shelter_portrait.png, Project Moon), cut out round for the game to lay on the chests and the door:

    python tools/prep_shelter_logo.py      -> assets/shelter_logo.png
"""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
im = Image.open(os.path.join(HERE, "..", "docs", "ref", "shelter_portrait.png")).convert("RGB")
crop = np.asarray(im.crop((470, 280, 536, 346)), float)
lum = crop.mean(-1); blue = crop[..., 2] - crop[..., 0]
disc = (lum > 110) | (blue > 40)                      # the pale disc and the blue P on it
ys, xs = np.nonzero(disc)
cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
r = max(xs.max() - xs.min(), ys.max() - ys.min()) / 2 + 0.5
x0, y0 = 470 + cx - r, 280 + cy - r
logo = im.crop((int(round(x0)), int(round(y0)), int(round(x0 + 2 * r)), int(round(y0 + 2 * r)))).resize((128, 128), Image.LANCZOS)
yy, xx = np.mgrid[0:128, 0:128]
d = np.hypot(xx - 63.5, yy - 63.5)
alpha = np.clip((63.5 - d) / 1.5, 0, 1)               # round, with a soft edge
rgba = np.dstack([np.asarray(logo, float) / 255, alpha])
Image.fromarray((rgba * 255).astype(np.uint8), "RGBA").save(os.path.join(HERE, "..", "assets", "shelter_logo.png"), optimize=True)
print("disc centre", 470 + cx, 280 + cy, "radius", r)
