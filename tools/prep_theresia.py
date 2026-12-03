"""Prepare Theresia's art for blender_theresia.py (plain Python with Pillow and numpy):

    python tools/prep_theresia.py

From Lob Corp's sprite sheet (docs/ref/theresia_2942.png):
  - the ballerina, stood upright and mirrored to face left as in the portrait, with how thick she is at each pixel:
    each part is given a round cross-section from its outline (the distance to the edge, and the width of the part
    around it), so arms and legs come out as rods and the torso rounder; written to source/theresia/dancer.npz
  - one texture for the whole model: the box's drawing on top, the ballerina under it (source/theresia/atlas.png)
"""
import os
import numpy as np
from PIL import Image, ImageFilter, ImageStat

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "theresia_2942.png")
OUT = os.path.join(HERE, "..", "source", "theresia")
os.makedirs(OUT, exist_ok=True)

sheet = Image.open(REF).convert("RGBA")

def filled(im):
    """The image on its own average colour, so nothing dark bleeds in at the edges of what's drawn."""
    rgb, a = im.convert("RGB"), im.getchannel("A")
    mean = tuple(int(v) for v in ImageStat.Stat(rgb, mask=a.point(lambda v: 255 if v > 200 else 0)).mean)
    bg = Image.new("RGB", im.size, mean); bg.paste(rgb, mask=a)
    return bg

# the box's front
box = filled(sheet.crop((40, 3, 340, 139))).resize((512, 232), Image.LANCZOS)

# the ballerina: drawn lying down on the sheet; stand her up, face her left, trim
dancer = sheet.crop((0, 140, 430, 480)).rotate(-90, expand=True).transpose(Image.FLIP_LEFT_RIGHT)
dancer = dancer.crop(dancer.getchannel("A").point(lambda v: 255 if v > 128 else 0).getbbox())
mask = dancer.getchannel("A").point(lambda v: 255 if v > 128 else 0)

# distance to the outline, in pixels: peel the shape a pixel at a time
m = np.array(mask) > 0
dist = np.zeros(m.shape, np.float32)
cur = mask
for i in range(1, 80):
    if not np.array(cur).any(): break
    dist += (np.array(cur) > 0)
    cur = cur.filter(ImageFilter.MinFilter(3))
# the local half-width of the part: the largest distance nearby
dimg = Image.fromarray(np.clip(dist, 0, 255).astype(np.uint8))
local = np.array(dimg.filter(ImageFilter.MaxFilter(15))).astype(np.float32)
local = np.maximum(local, dist)
# a round cross-section: at depth d into a part of half-width R, half its thickness is sqrt(d (2R - d))
half = np.sqrt(np.clip(dist * (2 * local - dist), 0, None))
half[~m] = 0

AW = 512
atlas = Image.new("RGB", (AW, 232 + dancer.size[1]), (0, 0, 0))
atlas.paste(box, (0, 0))
atlas.paste(filled(dancer), (0, 232))
# a square of tutu net for the round tutu (the drawn tutu is only a thin band): its inside, stacked, every other
# copy flipped so the joins match, beside the ballerina
band = filled(dancer).crop((30, 188, 170, 212)).filter(ImageFilter.GaussianBlur(1.5))   # 140 x 24, inside its outlines, softened
TUTU_AT, TUTU_SIZE = (350, 240), 140
tile = Image.new("RGB", (TUTU_SIZE, TUTU_SIZE))
for k in range(0, TUTU_SIZE, band.size[1]):
    tile.paste(band if (k // band.size[1]) % 2 == 0 else band.transpose(Image.FLIP_TOP_BOTTOM), (0, k))
atlas.paste(tile, TUTU_AT)
atlas.save(os.path.join(OUT, "atlas.png"))
from scipy.ndimage import distance_transform_edt
edt = distance_transform_edt(m).astype(np.float32)   # exact distance to the outline: the half-width of each part
np.savez(os.path.join(OUT, "dancer.npz"), half=half, dist=edt, mask=m, offset=np.array([0, 232]), tutu_at=np.array(TUTU_AT), tutu_size=TUTU_SIZE, atlas=np.array(atlas.size))
print("dancer", dancer.size, "max half-thickness px %.1f" % half.max(), "atlas", atlas.size)
