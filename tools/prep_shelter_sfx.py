"""Shelter from the 27th of March's sounds, in source/shelter (Lobotomy Corporation's own, Project Moon) and one made here:

    python tools/prep_shelter_sfx.py

  assets/shelter_open.adpcm    the heavy door opening          ("open door")
  assets/shelter_close.adpcm   and shutting behind you         ("door close")
  assets/shelter_alarm.adpcm   outside, everything breaks out  ("alarm")
  assets/shelter_hum.adpcm     the shelter's still air: a low ventilation hum, looped (synthesised)
"""
import math, os, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source", "shelter")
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

write("shelter_open", load("open door"))
write("shelter_close", load("door close"))
write("shelter_alarm", load("alarm"))
# the hum: 4 s that loop seamlessly (whole cycles only), mains hum and a breath of filtered air
n = 4 * SR; t = np.arange(n) / SR
rng = np.random.default_rng(2703)
air = np.fft.irfft(np.fft.rfft(rng.normal(0, 1, n)) * (np.arange(n // 2 + 1) < 400 * 4), n)
hum = 0.5 * np.sin(2 * math.pi * 50 * t) + 0.25 * np.sin(2 * math.pi * 100 * t) + 0.1 * np.sin(2 * math.pi * 150 * t)
write("shelter_hum", hum + 2.5 * air / np.abs(air).max(), 0.5)
