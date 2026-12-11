"""Great Split: Horizontal's cut-in (Library of Ruina, Project Moon) for Mimicry: its pictures and sounds.

    python tools/prep_mimicry_cutin.py

From docs/ref/mimicry (pulled out of Library of Ruina's RedMist_SpecialAreaAtk) and source/mimicry/cutin:
  assets/mimicry_ci_streak.png, _speed.png   the red streak behind and its speed lines
  assets/mimicry_ci_eyes1..5.png             Mimicry, its eyes opening one by one
  assets/mimicry_ci_cut1..10.png             the cut, frame by frame
  assets/mimicry_arc.png                     the red-eye arc (slash_hori) unrolled into a strip for the 3D arc
  assets/mimicry_ci_start/_eyes/_cut.adpcm   its sounds (Kali_Special_Hori_Start, _Hori_Eyeon, _Cut)
  assets/mimicry_fin.adpcm                   the cut landing (Kali_Special_Hori_Fin)
  assets/mimicry_hit.adpcm                   a plain hit: Great Split: Vertical's (Kali_Special_Vert_Hit)
  assets/mimicry_hello/_goodbye.adpcm        Nothing There's voice (Lob Corp Nullthing_Skill1_casting, Ruina NothingThere_Goodbye)
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "mimicry")
SND = os.path.join(HERE, "..", "source", "mimicry", "cutin")
LC = os.path.join(HERE, "..", "source", "mimicry", "lobcorp")  # Lobotomy Corporation's Nothing There sounds
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000

def img(src, dst, width=None):
    im = Image.open(os.path.join(REF, src + ".png")).convert("RGBA")
    if width and im.width > width: im = im.resize((width, round(im.height * width / im.width)), Image.LANCZOS)
    im.save(os.path.join(ASSETS, dst + ".png"), optimize=True)

img("bg_streak", "mimicry_ci_streak")
img("speedlines", "mimicry_ci_speed")
# the cut itself: ten frames, each set on one 576x1024 canvas at its bottom centre (they grow up from their tip)
for i in range(1, 11):
    f = Image.open(os.path.join(REF, f"frame{i}.png")).convert("RGBA")
    c = Image.new("RGBA", (576, 1024), (0, 0, 0, 0)); c.paste(f, ((576 - f.width) // 2, 1024 - f.height))
    c.save(os.path.join(ASSETS, f"mimicry_ci_cut{i}.png"), optimize=True)

# the red-eye arc, unrolled into a straight strip (eyed head at u=0, wispy tail at u=1, outer edge on top) for the 3D arc
def arc_strip(cx=560, cy=310, rx=440, ry=190, a0=-5, a1=335, w=1024, h=256):
    a = np.asarray(Image.open(os.path.join(REF, "slash_hori.png")).convert("RGBA"))
    sc = np.linspace(1.25, 0.7, h)[:, None]; th = np.radians(np.linspace(a0, a1, w))[None, :]
    x = cx + rx * sc * np.cos(th); y = cy - ry * sc * np.sin(th)
    out = a[np.clip(y.round().astype(int), 0, a.shape[0] - 1), np.clip(x.round().astype(int), 0, a.shape[1] - 1)].copy()
    out[(x < 0) | (x >= a.shape[1]) | (y < 0) | (y >= a.shape[0])] = 0
    Image.fromarray(out).save(os.path.join(ASSETS, "mimicry_arc.png"), optimize=True)
arc_strip()
for i in range(1, 6): img(f"mimicry_eyes{i}", f"mimicry_ci_eyes{i}")

def sound(src, dst, folder=SND, end=None):
    w = wave.open(os.path.join(folder, src + ".wav"))
    ch, sr, n = w.getnchannels(), w.getframerate(), w.getnframes()
    x = np.frombuffer(w.readframes(n), "<i2").reshape(-1, ch).mean(1) / 32768.0
    if end:  # cut the quiet tail, with a short fade
        x = x[:int(end * sr)].copy(); f = int(0.1 * sr); x[-f:] *= np.linspace(1, 0, f)
    t = np.arange(int(len(x) * SR / sr)) * sr / SR
    x = np.interp(t, np.arange(len(x)), x)
    x = np.clip(x / max(1e-6, np.abs(x).max()) * 0.9, -1, 1)
    pcm = os.path.join(ASSETS, dst + ".pcm")
    (x * 32000).astype("<i2").tofile(pcm)
    subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)

sound("Kali_Special_Hori_Start", "mimicry_ci_start")
sound("Kali_Special_Hori_Eyeon", "mimicry_ci_eyes")
sound("Kali_Special_Cut", "mimicry_ci_cut")
sound("Kali_Special_Hori_Fin", "mimicry_fin")
sound("Kali_Special_Vert_Hit", "mimicry_hit")
# Ruina's Hello has Nothing There's swing baked in, so its voice comes from Lob Corp (Skill 1 cast)
sound("Nullthing_Skill1_casting", "mimicry_hello", LC, end=0.6)
sound("NothingThere_Goodbye", "mimicry_goodbye")
