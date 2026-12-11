"""In the Name of Love and Hate's bolt and sound (Lobotomy Corporation, Project Moon).

    python tools/prep_lovehate.py

From docs/ref/lovehate and source/lovehate:
  assets/lovehate_star.png      the bolt's star (Lob Corp's CFX2_T_Star, additive black turned into clear)
  assets/lovehate_glow.png      a soft round glow under it (made here)
  assets/lovehate_shot.adpcm    the wand's attack sound (Lob Corp, Weapons/magicalgirl)
The model (assets/lovehate.mesh and _albedo.png) comes from Z:/ModelPlayground/models/love_and_hate via
tools/export_mesh.py.
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "lovehate")
SND = os.path.join(HERE, "..", "source", "lovehate")
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000

star = np.asarray(Image.open(os.path.join(REF, "fx_CFX2_T_Star.png")).convert("L")).astype(np.float32)
out = np.zeros(star.shape + (4,), np.uint8); out[..., :3] = 255; out[..., 3] = star.clip(0, 255).astype(np.uint8)
Image.fromarray(out).resize((128, 128), Image.LANCZOS).save(os.path.join(ASSETS, "lovehate_star.png"))

n = 64; yy, xx = np.mgrid[:n, :n]; d = np.hypot(xx - (n - 1) / 2, yy - (n - 1) / 2) / (n / 2)
glow = np.zeros((n, n, 4), np.uint8); glow[..., :3] = 255; glow[..., 3] = (np.clip(1 - d, 0, 1) ** 2 * 255).astype(np.uint8)
Image.fromarray(glow).save(os.path.join(ASSETS, "lovehate_glow.png"))

def sound(src, dst):
    w = wave.open(os.path.join(SND, src + ".wav"))
    ch, sr, n, sw = w.getnchannels(), w.getframerate(), w.getnframes(), w.getsampwidth()
    raw = w.readframes(n)
    x = (np.frombuffer(raw, "<i2") / 32768.0) if sw == 2 else ((np.frombuffer(raw, "u1").astype(float) - 128) / 128.0)
    x = x.reshape(-1, ch).mean(1)
    t = np.arange(int(len(x) * SR / sr)) * sr / SR
    x = np.interp(t, np.arange(len(x)), x)
    x = np.clip(x / max(1e-6, np.abs(x).max()) * 0.9, -1, 1)
    pcm = os.path.join(ASSETS, dst + ".pcm")
    (x * 32000).astype("<i2").tofile(pcm)
    subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)
    print(dst, round(len(x) / SR, 2), "s")

sound("magicalGirl", "lovehate_shot")
