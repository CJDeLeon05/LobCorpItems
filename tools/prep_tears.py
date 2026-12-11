"""The Sword Sharpened with Tears' sounds (Lobotomy Corporation, Project Moon).

    python tools/prep_tears.py

From source/tears (Lob Corp's Weapons/rapier1 and rapier2, the weapon's own attack sounds):
  assets/tears_summon.adpcm    the copy appearing (rapier1)
  assets/tears_pierce.adpcm    the copy driving through (rapier2)
The model (assets/swordtears.mesh and _albedo.png) comes from Z:/ModelPlayground/models/sword_tears via
tools/export_mesh.py.
"""
import os, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SND = os.path.join(HERE, "..", "source", "tears")
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000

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

sound("rapier1", "tears_summon")
sound("rapier2", "tears_pierce")
