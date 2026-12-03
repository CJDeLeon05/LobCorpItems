"""One Sin's halo: a soft glowing ring (our own, drawn here), and a preview of the pulse over a render.
The pulse copies the game's aura: one ring a second, each living 6 s, growing from nothing to full size fast at first
then slowing, pale gold, added on top (additive), fully bright for the first third then fading out by the end.

python make_halo.py <out ring.png> [render.png preview.gif]"""
import sys, math
import numpy as np
from PIL import Image

def ring(n=256):
    y, x = np.mgrid[0:n, 0:n] + 0.5
    r = np.hypot(x - n / 2, y - n / 2) / (n / 2)            # 0 at the centre, 1 at the edge
    # bright band from 0.55 to 1, soft on both sides, brightest toward the outer edge
    a = np.clip((r - 0.5) / 0.25, 0, 1) ** 1.5 * np.clip((1.0 - r) / 0.08, 0, 1)
    a = a * (0.55 + 0.45 * np.clip((r - 0.55) / 0.4, 0, 1))
    img = np.zeros((n, n, 4), np.uint8)
    img[..., :3] = 255
    img[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(img, "RGBA")

LIFE, RATE, GOLD = 6.0, 1.0, np.array([1.0, 0.99, 0.58])
def size_at(t):                                   # the game's curve: 0 -> 0.73 by 48% of its life -> 1
    u = t / LIFE
    return 0.73 * u / 0.48 if u < 0.48 else 0.73 + 0.27 * (u - 0.48) / 0.52
def alpha_at(t):                                  # 1 until 29%, 0.69 at 66%, 0 at 98%
    u = t / LIFE
    if u < 0.29: return 1.0
    if u < 0.66: return 1.0 - 0.31 * (u - 0.29) / 0.37
    return max(0.0, 0.69 * (1 - (u - 0.66) / 0.32))

if __name__ == "__main__":
    tex = ring(); tex.save(sys.argv[1])
    if len(sys.argv) > 3:
        base = np.asarray(Image.open(sys.argv[2]).convert("RGB"), np.float32) / 255
        H, W = base.shape[:2]
        cx, cy, full = W * 0.5, H * 0.43, W * 0.75          # centred on his face; full size about his whole width
        T = np.asarray(tex, np.float32)[..., 3] / 255
        frames = []
        for f in range(60):                               # 6 s loop at 10 fps
            t = f / 10
            img = base.copy()
            for k in range(6):
                age = (t - k) % LIFE
                d = size_at(age) * full
                if d < 4: continue
                tr = np.asarray(Image.fromarray((T * 255).astype(np.uint8)).resize((int(d), int(d)), Image.BILINEAR), np.float32) / 255
                x0, y0 = int(cx - d / 2), int(cy - d / 2)
                xs, ys = max(0, x0), max(0, y0); xe, ye = min(W, x0 + int(d)), min(H, y0 + int(d))
                img[ys:ye, xs:xe] += tr[ys - y0:ye - y0, xs - x0:xe - x0, None] * GOLD * 0.38 * alpha_at(age)
            frames.append(Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).resize((W // 2, H // 2)))
        frames[0].save(sys.argv[3], save_all=True, append_images=frames[1:], duration=100, loop=0)
