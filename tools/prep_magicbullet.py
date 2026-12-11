"""Magic Bullet's effects from Library of Ruina (Project Moon): Der Freischütz's magic circle and its shots.

    python tools/prep_magicbullet.py

From docs/ref/magicbullet/ruina and source/magicbullet:
  assets/magicbullet_circle.png       the blue magic circle (Ruina's 포탈, drawn squashed in perspective: made round)
  assets/magicbullet_shot.adpcm       a shot (Matan_NormalShot)
  assets/magicbullet_final.adpcm      the seventh bullet (Matan_FinalShot)
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "magicbullet", "ruina")
SND = os.path.join(HERE, "..", "source", "magicbullet")
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000

im = Image.open(os.path.join(REF, "포탈.png")).convert("RGBA")
x0, x1, y0, y1 = 119, 923, 71, 294         # the ring itself (alpha > 180); its glow reaches further
m = 44; my = round(m * (y1 - y0) / (x1 - x0))  # the same margin, squashed as the ring is
im = im.crop((x0 - m, y0 - my, x1 + m, y1 + my))
im = np.asarray(im.resize((768, 768), Image.LANCZOS)).astype(np.float32)
# the glow reaches past the crop: fade it out in a circle before the edges (or it shows as a square), and soften it
yy, xx = np.mgrid[0:768, 0:768]
r = np.hypot(xx - 383.5, yy - 383.5) / 384
fade = np.clip((0.97 - r) / 0.12, 0, 1)
a = im[..., 3] / 255
# the ring's lines (Ruina's own, blue) over a bluish-white glow blurred out from them; Ruina's flat haze goes
lines = np.where(a >= 0.75, a, 0)
from PIL import ImageFilter
halo = np.asarray(Image.fromarray((lines * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9))).astype(np.float32) / 255
halo = np.clip(halo * 1.6, 0, 0.85)
glow = np.array([205, 228, 255], np.float32)
out = np.zeros_like(im)
for i in range(3): out[..., i] = (im[..., i] * lines + glow[i] * halo * (1 - lines)) / np.maximum(1e-4, lines + halo * (1 - lines))
out[..., 3] = np.clip((lines + halo * (1 - lines)) * fade, 0, 1) * 255
im = out
Image.fromarray(im.round().astype(np.uint8)).save(os.path.join(ASSETS, "magicbullet_circle.png"), optimize=True)

def sound(src, dst):
    w = wave.open(os.path.join(SND, src + ".wav"))
    ch, sr, n = w.getnchannels(), w.getframerate(), w.getnframes()
    x = np.frombuffer(w.readframes(n), "<i2").reshape(-1, ch).mean(1) / 32768.0
    t = np.arange(int(len(x) * SR / sr)) * sr / SR
    x = np.interp(t, np.arange(len(x)), x)
    x = np.clip(x / max(1e-6, np.abs(x).max()) * 0.9, -1, 1)
    pcm = os.path.join(ASSETS, dst + ".pcm")
    (x * 32000).astype("<i2").tofile(pcm)
    subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)

sound("Matan_NormalShot", "magicbullet_shot")
sound("Matan_FinalShot", "magicbullet_final")
