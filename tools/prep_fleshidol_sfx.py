"""Flesh Idol's sounds, synthesised (plain Python: numpy):

    python tools/prep_fleshidol_sfx.py

  assets/fleshidol_heart.adpcm    a slow, wet heartbeat, two beats, to loop while someone prays (the game speeds it up)
  assets/fleshidol_squelch.adpcm  the flesh closing over its worshipper
"""
import math, os, subprocess, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000
rng = np.random.default_rng(79)

def write(name, x):
    x = np.clip(x / max(1e-6, np.abs(x).max()) * 0.9, -1, 1)
    pcm = os.path.join(ASSETS, name + ".pcm")
    (x * 32000).astype("<i2").tofile(pcm)
    subprocess.run([sys.executable, os.path.join(HERE, "pcm_to_adpcm.py"), pcm], check=True)

def thump(n, f, decay, at):
    t = np.arange(n) / SR - at
    t = np.where(t < 0, 0, t)
    on = (np.arange(n) / SR >= at)
    return on * np.sin(2 * math.pi * f * t * (1 - 0.3 * np.minimum(t / decay, 1))) * np.exp(-t / decay) * np.minimum(t / 0.004, 1)

def lowpass(x, k):
    return np.convolve(x, np.ones(k) / k, mode="same")

# the heartbeat: lub-dub, a wet slosh under it
n = int(1.6 * SR)
heart = thump(n, 48, 0.09, 0.02) + 0.7 * thump(n, 58, 0.07, 0.30)
slosh = lowpass(rng.normal(0, 1, n), 40) * (thump(n, 1, 0.18, 0.02) ** 2 + thump(n, 1, 0.15, 0.30) ** 2)
write("fleshidol_heart", heart + 2.5 * slosh)

# the squelch: a long wet tearing, then a low thud
n = int(1.8 * SR); t = np.arange(n) / SR
wet = lowpass(rng.normal(0, 1, n), 12) * np.exp(-((t - 0.45) / 0.35) ** 2)
wet *= 1 + 0.8 * np.sin(2 * math.pi * 23 * t) * np.sin(2 * math.pi * 3 * t)
write("fleshidol_squelch", wet + 0.8 * thump(n, 40, 0.3, 0.9))
