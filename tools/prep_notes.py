"""Notes from a Crazed Researcher: the page, as in the game's sprite (docs/ref/notes_*.png): off-white paper with lines
of cramped, scrawled handwriting that nobody can read, the hand getting worse further down. Writes docs/ref/notes_page.png
(three pages side by side, the top sheet, the one under it and the top sheet's back, seen from the front, their top edges at the top), which blender_notes.py maps onto the top sheet.
"""
import os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
W, H = 768, 1008                      # the page, 16 x 21 cm
PAPER = (232, 230, 220); INK = (52, 50, 54)
rng = np.random.default_rng(1777)

def page(first_y, gap):
    """one page of it; the next page starts its lines elsewhere, so they never run on from the page above"""
    global d
    img = Image.new("RGB", (W, H), PAPER)
    # the paper: a little uneven, yellowed towards the edges
    a = np.asarray(img).astype(float)
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)) / 60.0
    a *= (0.94 + 0.06 * np.clip(edge, 0, 1))[..., None]
    a *= (1 + 0.025 * rng.normal(0, 1, (H, W)))[..., None]
    a[..., 2] *= 0.985
    img = Image.fromarray(np.clip(a, 0, 255).astype("uint8"))
    d = ImageDraw.Draw(img)

    def scrawl(x0, y, length, size, mad):
        """a line of 'handwriting': cursive loops (a looped cycloid) along a wavering baseline, words with gaps"""
        x = x0
        while x < x0 + length:
            word = rng.uniform(40, 120) * size
            n = int(word / (7 * size)) * 14 + 2
            t = np.linspace(0, word / (7 * size) * 2 * np.pi, n)
            amp = size * (4 + 3 * np.sin(t * 0.37 + rng.uniform(0, 6)) + mad * rng.normal(0, 1.5, n).cumsum() * 0.15)
            tall = (rng.random(n // 14 + 2) < 0.18)[(t / (2 * np.pi)).astype(int)] * size * 7
            px = x + 7 * size * t / (2 * np.pi) - 3.2 * size * np.sin(t)
            py = y - (amp + tall) * (1 - np.cos(t)) / 2 + 2 * size * np.sin(0.013 * px) + mad * rng.normal(0, 1, n).cumsum() * 0.3
            d.line(list(zip(px, py)), fill=INK, width=max(2, int(round(1.4 * size))), joint="curve")
            x += word + size * rng.uniform(12, 26)

    y = first_y
    line = 0
    while y < H - 60:
        mad = min(1.0, line / 14)                                   # the hand gets worse
        size = 1.7 + 0.5 * mad
        x0 = 70 + rng.uniform(-10, 25) + (60 if rng.random() < 0.15 else 0)
        scrawl(x0, y, W - 110 - x0 + rng.uniform(-80, 0), size, mad)
        y += gap + rng.uniform(-6, 14) * (1 + mad)
        line += 1
    # a few short notes up the left margin, as in the sprite
    for k in range(4):
        yb = 160 + k * 210 + rng.uniform(-20, 20)
        d.line([(38 + 6 * math.sin(i * 1.7), yb + i * 9) for i in range(12)], fill=INK, width=3, joint="curve")
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    return img

# the top sheet, the page under its curled corner, and the top sheet's back (seen on the curl: written on too, a little
# darker, as the sprite's grey)
pages = [page(120, 78), page(158, 64), page(136, 72)]
pages[2] = Image.fromarray((np.asarray(pages[2]).astype(float) * 0.8).astype("uint8"))
img = Image.new("RGB", (3 * W, H))
for i, pg in enumerate(pages): img.paste(pg, (i * W, 0))
os.makedirs(os.path.join(HERE, "..", "docs", "ref"), exist_ok=True)
img.save(os.path.join(HERE, "..", "docs", "ref", "notes_page.png"))
print("notes page", img.size)
