"""Shelter from the 27th of March's blood: Lobotomy Corporation's own splatter sprites (source/shelter/blood, Project
Moon), darkened from their bright red to old, dried blood, for the game to lay on the shelter's walls, floor and pillars.

    python tools/prep_shelter.py

  assets/shelter_blood0..4.png   splatters (walls, pillars, crates)
  assets/shelter_pool0..4.png    pools (the floor); drawn foreshortened, so stretched back to round
"""
import glob, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source", "shelter", "blood")
ASSETS = os.path.join(HERE, "..", "assets")
DRIED = np.array([92, 10, 12]) / 255.0

def dry(path, out, stretch=1.0):
    im = Image.open(path).convert("RGBA")
    if stretch != 1.0:
        bbox = im.getbbox() or (0, 0, im.width, im.height)
        im = im.crop(bbox); im = im.resize((128, int(min(128, im.height * 128 / im.width * stretch))), Image.LANCZOS)
        canvas = Image.new("RGBA", (128, 128), (0, 0, 0, 0)); canvas.paste(im, (0, (128 - im.height) // 2)); im = canvas
    else:
        im = im.resize((128, 128), Image.LANCZOS)
    a = np.asarray(im, float) / 255
    lum = a[..., :3].max(-1, keepdims=True)                       # how deep the red is: darker where it pools
    rgb = DRIED * (0.55 + 0.6 * lum) * (1 - 0.25 * a[..., 3:4])
    out_a = np.clip(a[..., 3:4] * 1.1, 0, 1) * 0.92
    Image.fromarray((np.concatenate([np.clip(rgb, 0, 1), out_a], -1) * 255).astype(np.uint8), "RGBA").save(os.path.join(ASSETS, out + ".png"), optimize=True)

for i, f in enumerate(sorted(glob.glob(os.path.join(SRC, "blood_wall_*.png")))): dry(f, f"shelter_blood{i}")
for i, f in enumerate(sorted(glob.glob(os.path.join(SRC, "blood_ground_*.png")))): dry(f, f"shelter_pool{i}", 2.2)
