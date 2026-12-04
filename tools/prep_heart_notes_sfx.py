"""The Heart of Aspiration's and the Notes from a Crazed Researcher's sounds, from source/heart_notes and source/sap
(Lobotomy Corporation's own, Project Moon). Neither tool has its own sound in the game, so these are the nearest:

    python tools/prep_heart_notes_sfx.py

  assets/heart_beat.adpcm     the heart beating                     ("Nullthing_Heartbeat")
  assets/notes_page.adpcm     a page turned                         ("movepage")
  assets/sap_drink.adpcm      the sap drunk                          ("Scarecrow_Drink")
  assets/sap_burst.adpcm      a drinker bursting                     ("MagicalGirl_Snake_DeadBoom")
"""
import os, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source")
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

write("heart_beat", load("heart_notes/Nullthing_Heartbeat"), peak=0.3)    # a dense, loud sound: kept well down
write("notes_page", load("heart_notes/movepage"))
write("sap_drink", load("sap/Scarecrow_Drink"))
write("sap_burst", load("sap/MagicalGirl_Snake_DeadBoom"))
