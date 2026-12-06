"""The bird eggs' sounds, from source/eggs (Lobotomy Corporation's own, Project Moon):

    python tools/prep_egg_sfx.py

  assets/egg_scream.adpcm   Apocalypse Bird's cry, heard across the level   ("BossBird_Birth")
  assets/egg_slam.adpcm     the slam that ends it                           ("BossBird_Attack1_Down")
"""
import os, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source", "eggs")
ASSETS = os.path.join(HERE, "..", "assets")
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

write("egg_scream", load("BossBird_Birth"))
write("egg_slam", load("BossBird_Attack1_Down"))
