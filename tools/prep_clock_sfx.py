"""Backward Clock's sounds, from Lobotomy Corporation's own (Project Moon), in source/clock:

    python tools/prep_clock_sfx.py

  assets/clock_tick.adpcm     its idle ticking, looped                  (Clock_Default)
  assets/clock_light.adpcm    a tube lights as it is cranked             (WarpClock_On) + a ratchet
  assets/clock_start.adpcm    the fourth crank: it starts to wind back   (WarpClock_Skill_Start)
  assets/clock_loop.adpcm     the energy filling the room, looped        (WarpClock_Skill_Loop)
  assets/clock_rewind.adpcm   time running backwards                     (rewind)
  assets/clock_finish.adpcm   the moment everyone goes back              (WarpClock_Skill_Finish)
"""
import math, os, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source", "clock")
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

def ratchet(n):
    """a crank's pawl clicking over its teeth"""
    rng = np.random.default_rng(104); x = np.zeros(n)
    for k in range(7):
        at = int((0.02 + k * 0.06) * SR); m = int(0.025 * SR)
        t = np.arange(m) / SR
        x[at:at + m] += rng.normal(0, 1, m) * np.exp(-t / 0.004) + 0.6 * np.sin(2 * math.pi * 2200 * t) * np.exp(-t / 0.006)
    return x

write("clock_tick", load("Clock_Default"), 0.7)
light = load("WarpClock_On"); r = ratchet(len(light))
write("clock_light", light / np.abs(light).max() + 0.35 * r / np.abs(r).max())
write("clock_start", load("WarpClock_Skill_Start"))
write("clock_loop", load("WarpClock_Skill_Loop"))
write("clock_rewind", load("rewind"))
write("clock_finish", load("WarpClock_Skill_Finish"))
