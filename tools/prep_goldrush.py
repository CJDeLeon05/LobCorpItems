"""Gold Rush's portal and sounds (Lobotomy Corporation and Library of Ruina, Project Moon).

    python tools/prep_goldrush.py

From docs/ref/goldrush/ruina and source/goldrush:
  assets/goldrush_portal0..2.png   Ruina's KingOfGreed_Portal rings (Portal_0 inner, _1 middle, _2 outer)
  assets/goldrush_ready.adpcm      King of Greed winding up her charge (Ruina, Greed_StrongAtk_Ready)
  assets/goldrush_charge.adpcm     the charge (Ruina, Greed_StrongAtk)
  assets/goldrush_warp.adpcm       her warp (Lob Corp, MagicalGirl2_Warp)
  assets/goldrush_hit.adpcm        a hit (Lob Corp, greed1_1)
The model (assets/goldrush.mesh and _albedo.png) comes from Z:/ModelPlayground/models/gold_rush via
tools/export_mesh.py.
"""
import os, shutil, subprocess, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "goldrush", "ruina")
SND = os.path.join(HERE, "..", "source", "goldrush")
ASSETS = os.path.join(HERE, "..", "assets")
SR = 24000

for i in range(3):
    shutil.copyfile(os.path.join(REF, f"Portal_{i}.png"), os.path.join(ASSETS, f"goldrush_portal{i}.png"))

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

sound("Greed_StrongAtk_Ready", "goldrush_ready")
sound("Greed_StrongAtk", "goldrush_charge")
sound("MagicalGirl2_Warp", "goldrush_warp")
sound("greed1_1", "goldrush_hit")
