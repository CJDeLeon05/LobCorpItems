"""Paradise Lost's hit effect and sounds from Lobotomy Corporation (Project Moon).

    python tools/prep_paradiselost.py

From docs/ref/paradiselost and source/paradiselost:
  assets/paradiselost_fx1..3.png     DeathAngelWeaponeffect's three red bursts (weapon1/2/3), trimmed to what's drawn
  assets/paradiselost_hit1.adpcm     the first attack pattern's sound (DeathAngel1)
  assets/paradiselost_hit2.adpcm     the second's (DeathAngel2)
The model (assets/paradiselost.mesh and _albedo.png) comes from Z:/ModelPlayground/models/paradise_lost via
tools/export_mesh.py.
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "paradiselost")
SND = os.path.join(HERE, "..", "source", "paradiselost")
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000

for i, n in enumerate(("weapon1_Sprite_11028", "weapon2_Sprite_10828", "weapon3_Sprite_13009"), 1):
    im = Image.open(os.path.join(REF, n + ".png")).convert("RGBA")
    im = im.crop(im.split()[-1].point(lambda a: 255 if a > 8 else 0).getbbox())
    im.save(os.path.join(ASSETS, f"paradiselost_fx{i}.png"), optimize=True)
    print(f"fx{i}", im.size)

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
    print(dst, round(len(x) / SR, 2), "s")

sound("DeathAngel1", "paradiselost_hit1")
sound("DeathAngel2", "paradiselost_hit2")
