"""T-09-94 You Must Be Happy: its paint and sounds, from Lobotomy Corporation's own (Project Moon): the portrait
(docs/ref/happy_portrait.png: its riveted screen, "NO" glowing on it) and source/happy/*.wav.

    python tools/prep_happy.py

  docs/ref/happy_panel.png   the riveted panel round its screen, the screen blanked (the game draws the words)
  assets/happy_yes.png       "YES" and "NO" as the game shows them: blocky dark capitals, YES glowing blue, NO red
  assets/happy_no.png
  assets/happy_start.adpcm   it starts                    ("Youmust_Start")
  assets/happy_change.adpcm  the answer changes           ("Youmust_Change")
  assets/happy_yes.adpcm     stopped on YES               ("Youmust_Success")
  assets/happy_no.adpcm      stopped on NO                ("Youmust_Fail")
  assets/happy_burst.adpcm   the sixth time               ("MustSee_Atk1")
"""
import os, subprocess, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref")
SRC = os.path.join(HERE, "..", "source", "happy")
ASSETS = os.path.join(HERE, "..", "assets")

# the panel: the portrait's screen and its frame, the glass inside painted black
p = Image.open(os.path.join(REF, "happy_portrait.png")).convert("RGB")
panel = p.crop((14, 120, 498, 420)).copy()
d = ImageDraw.Draw(panel)
d.rectangle([60, 50, 424, 270], fill=(6, 6, 7))
panel.save(os.path.join(REF, "happy_panel.png"))

# the letters: the portrait's are 7 px-ish blocks with serifs; these are drawn on the same grid
GLYPH = {
    "Y": ["X...X", "X...X", ".X.X.", "..X..", "..X..", "..X..", ".XXX."],
    "E": ["XXXXX", "X....", "X....", "XXXX.", "X....", "X....", "XXXXX"],
    "S": [".XXXX", "X....", "X....", ".XXX.", "....X", "....X", "XXXX."],
    "N": ["XX..X", "XX..X", "X.X.X", "X.X.X", "X..XX", "X..XX", "X...X"],
    "O": [".XXX.", "X...X", "X...X", "X...X", "X...X", "X...X", ".XXX."],
}
def word(text, haze, edge, W=512, H=256, cell=22):
    w = len(text) * 6 * cell - cell; h = 7 * cell
    x0, y0 = (W - w) // 2, (H - h) // 2
    shape = Image.new("L", (W, H), 0); ds = ImageDraw.Draw(shape)
    for i, ch in enumerate(text):
        for r, row in enumerate(GLYPH[ch]):
            for c, v in enumerate(row):
                if v == "X":
                    x, y = x0 + (i * 6 + c) * cell, y0 + r * cell
                    ds.rectangle([x, y, x + cell - 1, y + cell - 1], fill=255)
    glow = shape.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(14))
    rim = shape.filter(ImageFilter.MaxFilter(7))
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    out.paste(haze + (255,), (0, 0), glow.point(lambda v: min(255, v * 2)))          # the haze
    out.paste(edge + (255,), (0, 0), rim)                                            # the bright edge
    out.paste((26, 22, 22, 255), (0, 0), shape)                                      # the dark letters
    return out
word("YES", (30, 80, 250), (40, 110, 255)).save(os.path.join(ASSETS, "happy_yes.png"))
word("NO", (240, 30, 30), (255, 40, 36)).save(os.path.join(ASSETS, "happy_no.png"))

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
for a, b in (("happy_start", "Youmust_Start"), ("happy_change", "Youmust_Change"), ("happy_yes", "Youmust_Success"),
             ("happy_no", "Youmust_Fail"), ("happy_burst", "MustSee_Atk1")):
    write(a, load(b))
