"""Luminous Bracelet's sounds, from source/bracelet (Lobotomy Corporation's own, Project Moon):

    python tools/prep_bracelet_sfx.py

  assets/bracelet_equip.adpcm   put on or taken off       ("Kit_Equip", a tool abnormality being equipped)
  assets/bracelet_heal.adpcm    a wound closing           ("Bullet_Heal")
  assets/bracelet_death.adpcm   too much regeneration     ("Moon_AgentDead")
"""
import os, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source", "bracelet")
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

write("bracelet_equip", load("Kit_Equip"))
write("bracelet_heal", load("Bullet_Heal"))
write("bracelet_death", load("Moon_AgentDead"))
