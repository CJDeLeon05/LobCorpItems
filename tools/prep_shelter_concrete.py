"""The shelter's concrete, made here (numpy): matte, tiling textures for the game to wrap round the room.

    python tools/prep_shelter_concrete.py

  assets/shelter_wall.png     cast concrete: formwork panel seams, tie holes, water streaks   (one tile: 2.4 m)
  assets/shelter_floor.png    poured floor: grime, scuffs, cracks, a control joint             (one tile: 3 m)
  assets/shelter_ceiling.png  dark, stained slab                                               (one tile: 3 m)
  assets/shelter_pillar.png   smooth cast concrete, weathered in vertical streaks             (once round, 1.75 m up)
"""
import math, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "assets")
S = 512
rng = np.random.default_rng(2703)

def noise(scale, aniso=(1.0, 1.0)):
    """tiling noise: white noise, low-passed in frequency (periodic, so it tiles)"""
    f = np.fft.fftfreq(S)
    fy, fx = np.meshgrid(f * aniso[0], f * aniso[1], indexing="ij")
    k = np.hypot(fx, fy) * S / scale
    spec = np.fft.fft2(rng.normal(0, 1, (S, S))) * np.exp(-k * k)
    n = np.real(np.fft.ifft2(spec)); n -= n.mean(); return n / (np.abs(n).max() + 1e-9)

def grain():
    return 0.5 * noise(140) + 0.3 * noise(60) + 0.2 * rng.normal(0, 0.35, (S, S))

def save(name, v, tint=(0.97, 0.98, 1.0)):
    v = np.clip(v, 0, 1)
    rgb = np.stack([v * tint[0], v * tint[1], v * tint[2]], -1)
    Image.fromarray((rgb * 255).astype(np.uint8), "RGB").save(os.path.join(ASSETS, name + ".png"), optimize=True)

yy, xx = np.mgrid[0:S, 0:S] / S

def streaks(strength, count, length):
    """dirty water run down from above: dark vertical streaks (v grows downwards in the picture)"""
    out = np.zeros((S, S))
    for _ in range(count):
        x0, y0, w = rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(0.004, 0.02)
        dx = np.minimum(np.abs(xx - x0), 1 - np.abs(xx - x0))
        dy = (yy - y0) % 1.0
        out += np.exp(-(dx / w) ** 2) * np.exp(-dy / length) * rng.uniform(0.3, 1.0)
    return -strength * np.clip(out, 0, 1.5) * (0.7 + 0.3 * noise(30, (1, 0.2)))

def cracks(n, strength):
    img = np.zeros((S, S))
    for _ in range(n):
        x, y = rng.uniform(0, S), rng.uniform(0, S); a = rng.uniform(0, 2 * math.pi)
        for _ in range(rng.integers(80, 260)):
            a += rng.normal(0, 0.35); x = (x + math.cos(a) * 1.5) % S; y = (y + math.sin(a) * 1.5) % S
            img[int(y), int(x)] = 1
            if rng.random() < 0.02:                                     # a branch
                b = a + rng.choice([-1, 1]) * rng.uniform(0.5, 1.2); bx, by = x, y
                for _ in range(rng.integers(10, 50)):
                    b += rng.normal(0, 0.3); bx = (bx + math.cos(b) * 1.5) % S; by = (by + math.sin(b) * 1.5) % S
                    img[int(by), int(bx)] = 0.7
    img = np.maximum(img, np.roll(img, 1, 0) * 0.5) ; img = np.maximum(img, np.roll(img, 1, 1) * 0.5)
    return -strength * img

def line(at, width, axis):
    d = np.abs((xx if axis == "x" else yy) - at); d = np.minimum(d, 1 - d)
    return np.exp(-(d / width) ** 2)

# walls: a formwork panel per tile (seams at its edges), tie holes in a grid, water streaks
wall = 0.47 + 0.05 * grain() + 0.07 * noise(8) + streaks(0.16, 40, 0.35)
wall -= 0.18 * (line(0, 0.004, "x") + line(0, 0.004, "y"))                 # the panel seams
wall += 0.04 * (line(0.0065, 0.004, "x") + line(0.0065, 0.004, "y"))       # their lit lip
for u in (0.25, 0.75):
    for v in (0.25, 0.75):
        d = np.hypot(np.minimum(np.abs(xx - u), 1 - np.abs(xx - u)), np.minimum(np.abs(yy - v), 1 - np.abs(yy - v)))
        wall -= 0.25 * np.exp(-(d / 0.012) ** 2) + 0.06 * np.exp(-(d / 0.03) ** 2)
save("shelter_wall", wall)

# floor: poured, worn, grimy, cracked, a saw-cut joint
floor = 0.5 + 0.05 * grain() + 0.10 * noise(6) - 0.06 * np.clip(noise(14), 0, 1) + cracks(7, 0.22)
floor -= 0.16 * (line(0, 0.003, "x") + line(0, 0.003, "y"))
floor += 0.05 * np.clip(noise(40, (1, 0.15)), 0, 1)                         # scuffs
save("shelter_floor", floor, (0.98, 0.97, 0.95))

# ceiling: darker, water stains spreading in rings
ceil = 0.34 + 0.05 * grain() + 0.08 * noise(5)
ring = noise(4); ceil -= 0.05 * np.exp(-((ring - 0.45) / 0.15) ** 2) + 0.07 * np.clip(ring, 0, 1)
save("shelter_ceiling", ceil)

# pillars: smooth casting, weathered in vertical streaks and a dirty foot (the bottom of the picture is the foot)
pil = 0.45 + 0.04 * grain() + 0.06 * noise(6, (0.3, 1.0)) + streaks(0.12, 30, 0.5)
pil -= 0.10 * np.clip((yy - 0.82) / 0.18, 0, 1) ** 1.5 * (0.7 + 0.3 * noise(20))
save("shelter_pillar", pil)
