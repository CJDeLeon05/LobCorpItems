"""The three bird eggs of Lobotomy Corporation's Apocalypse Bird (Project Moon): models, textures and popups.

    python tools/make_eggs.py

Reads docs/ref/eggs (made from the game's own files: each egg's Spine setup pose without its nest layers, the
arrival pictures and the story frame) and writes into assets/:
  egg_<big|long|small>.mesh + _albedo.png   the egg, its outline traced from the sprite (an ellipse across at every
                                            height), painted with the sprite from the front (mirrored on the back),
                                            sat in a nest of black twigs; Long Bird's feather tufts are flat cut-outs
  egg_<...|boss>_popup.png                       the arrival picture on its parchment, vignette and frame, with the
                                            bird's story line in Baskerville
Mesh format as Assets.LoadMesh reads it (metres, Unity axes: y up, front +z).
"""
import math, os, struct
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref", "eggs")
OUT = os.path.join(HERE, "..", "assets")

HEIGHT = 0.26            # the egg (without tufts), metres
DEPTH = 0.85             # front-to-back size against the width
NEST = (22, 18, 18)      # the nest's colour, from the sprite's fur
TEX = 512

STORY = {
    "big": ("BigBirdArrived_2223", "Big Bird, with its many eyes, decided to watch over the forest for intruders.\n"
            "For Big Bird's eyes could see very far, and see things we cannot see."),
    "long": ("LongBirdArrived_1918", "To keep the forest's peace, Long Bird weighed the sins of those who entered the forest.\n"
             "For Long Bird's scale was fair and just, and could weigh any and all kinds of sin."),
    "small": ("SmallBirdArrived_1879", "Small Bird decided to punish the creatures' wrongdoings with its beak."),
    "boss": ("BossBirdAppear_2288", "Then, in the middle of all the chaotic cries, someone shouted:\n"
             "“It's the beast! A big, scary monster lives in the black, dusky forest!”"),
}


class Mesh:
    def __init__(self): self.v, self.n, self.uv, self.tri = [], [], [], []

    def add(self, p, n, uv):
        self.v.append(p); self.n.append(n); self.uv.append(uv); return len(self.v) - 1

    def face(self, a, b, c, out):
        """A triangle whose front faces `out` (Unity: front = Cross(b - a, c - a))."""
        pa, pb, pc = (np.array(self.v[i]) for i in (a, b, c))
        if np.dot(np.cross(pb - pa, pc - pa), out) < 0: b, c = c, b
        self.tri += [a, b, c]

    def write(self, path):
        with open(path, "wb") as f:
            f.write(struct.pack("<ii", len(self.v), len(self.tri)))
            for p in self.v: f.write(struct.pack("<3f", *p))
            for n in self.n: f.write(struct.pack("<3f", *n))
            for t in self.uv: f.write(struct.pack("<2f", *t))
            for i in self.tri: f.write(struct.pack("<i", i))


def main_runs(alpha):
    """Every row's run of opaque pixels through the body's middle column (side bits, like tufts, left out)."""
    H, W = alpha.shape
    cols = np.where(alpha.any(axis=0))[0]
    mid = (cols[0] + cols[-1]) // 2
    runs = {}
    for y in range(H):
        if not alpha[y, mid]: continue
        l = mid
        while l > 0 and alpha[y, l - 1]: l -= 1
        r = mid
        while r < W - 1 and alpha[y, r + 1]: r += 1
        runs[y] = (l, r + 1)
    return runs


def build(name):
    img = Image.open(os.path.join(REF, f"{name}_body.png")).convert("RGBA")
    W, H = img.size
    alpha = np.array(img)[:, :, 3] > 100
    runs = main_runs(alpha)
    # a wisp of fur sticking out of the top or bottom isn't the egg: start where it's a quarter of its width
    widest = max(r - l for l, r in runs.values())
    runs = {y: lr for y, lr in runs.items() if lr[1] - lr[0] > widest * 0.25}
    top, bottom = min(runs), max(runs)
    # the fur makes the edge ragged: smooth each side's line over the height (the egg's outline, not its fuzz)
    ys_ = np.arange(top, bottom + 1)
    near = lambda y: runs.get(y) or runs[min(runs, key=lambda k: abs(k - y))]
    Ls = np.array([near(y)[0] for y in ys_], float); Rs = np.array([near(y)[1] for y in ys_], float)
    k = np.hanning(41); k /= k.sum()
    pad = lambda a: np.concatenate([np.full(20, a[0]), a, np.full(20, a[-1])])
    Ls = np.convolve(pad(Ls), k, "valid"); Rs = np.convolve(pad(Rs), k, "valid")
    smooth = {int(y): (Ls[i], Rs[i]) for i, y in enumerate(ys_)}
    scale = HEIGHT / (bottom - top)                     # metres a pixel
    cx = np.mean([(l + r) / 2 for l, r in runs.values()])

    # texture: the sprite over black, square, with a strip of nest colour at the bottom
    tex = Image.new("RGBA", (W, H), (0, 0, 0, 255)); tex.alpha_composite(img)
    side = max(W, H); sq = Image.new("RGB", (side, side), NEST); sq.paste(tex.convert("RGB"), ((side - W) // 2, 0))
    ox = (side - W) // 2
    sq = sq.resize((TEX, TEX), Image.LANCZOS)
    ImageDraw.Draw(sq).rectangle((0, TEX - 6, 10, TEX), fill=NEST)
    nest_uv = (5 / TEX, 3 / TEX)
    def uv(px, py): return ((px + ox) / side, 1 - py / side)

    m = Mesh()
    rings, around = 40, 48
    ys = np.linspace(top, bottom, rings + 1)
    grid = []
    for i, y in enumerate(ys):
        l, r = smooth[int(round(min(max(y, top), bottom)))]
        # round the very top and bottom off into poles
        a = (r - l) / 2; c = (l + r) / 2
        e = min(i, rings - i)                              # rows from the nearer pole: round it off, no point
        if e < 4: a *= math.sqrt(max(0.0, 1 - (1 - e / 4) ** 2))
        row = []
        for j in range(around):
            t = 2 * math.pi * j / around
            px = c + a * math.cos(t)
            X = (px - cx) * scale; Z = a * DEPTH * math.sin(t) * scale; Y = (bottom - y) * scale
            nx, nz = math.cos(t), math.sin(t) / DEPTH
            k = math.hypot(nx, nz) or 1
            row.append(m.add((X, Y, Z), (nx / k, 0, nz / k), uv(px, y)))
        grid.append(row)
    # normals from the surface itself (the rows' slope too)
    V = np.array(m.v)
    for i in range(rings + 1):
        for j in range(around):
            p = V[grid[i][j]]
            up = V[grid[max(i - 1, 0)][j]] - V[grid[min(i + 1, rings)][j]]
            ar = V[grid[i][(j + 1) % around]] - V[grid[i][j - 1]]
            n = np.cross(ar, up)
            centre = np.array([0, p[1], 0])
            if np.linalg.norm(n) < 1e-9: n = np.array([0, 1 if i == 0 else -1, 0])
            if np.dot(n, p - centre) < 0 and 0 < i < rings: n = -n
            if i == 0: n = np.array([0, 1, 0])
            if i == rings: n = np.array([0, -1, 0])
            m.n[grid[i][j]] = tuple(n / np.linalg.norm(n))
    mid = np.array([0, HEIGHT / 2, 0])
    for i in range(rings):
        for j in range(around):
            a, b = grid[i][j], grid[i][(j + 1) % around]
            c, d = grid[i + 1][j], grid[i + 1][(j + 1) % around]
            out = np.mean([m.v[a], m.v[d]], axis=0) - mid
            if i > 0: m.face(a, b, d, out)
            if i < rings - 1: m.face(a, d, c, out)

    # side cut-outs (Long Bird's tufts): flat, both faces, from the mask outside the body
    side_mask = alpha.copy() if name == "long" else np.zeros_like(alpha)
    for y, (l, r) in runs.items(): side_mask[y, l:r] = False
    cell = 6
    for y0 in range(0, H - cell, cell):
        for x0 in range(0, W - cell, cell):
            if side_mask[y0:y0 + cell, x0:x0 + cell].mean() < 0.5: continue
            for zs in (1, -1):
                q = []
                for px, py in ((x0, y0), (x0 + cell, y0), (x0 + cell, y0 + cell), (x0, y0 + cell)):
                    q.append(m.add(((px - cx) * scale, (bottom - py) * scale, zs * 0.003), (0, 0, zs), uv(px, py)))
                m.face(q[0], q[1], q[2], (0, 0, zs)); m.face(q[0], q[2], q[3], (0, 0, zs))

    # the nest: black twigs laid round the egg's foot, give or take (as in the README picture)
    import random
    rnd = random.Random(name)
    for _ in range(140):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(0.1, 0.17); h = rnd.uniform(0.01, 0.075) * (0.6 + 0.4 * (r - 0.1) / 0.07)
        L = rnd.uniform(0.09, 0.16); rr = rnd.uniform(0.003, 0.006)
        yaw = a + math.pi / 2 + rnd.uniform(-0.45, 0.45); pitch = rnd.uniform(-0.35, 0.35)
        d = np.array([math.cos(yaw) * math.cos(pitch), math.sin(pitch), math.sin(yaw) * math.cos(pitch)])
        c = np.array([r * math.cos(a), h, r * math.sin(a)])
        c[1] = max(c[1], abs(d[1]) * L / 2 + rr + 0.002)       # nothing under the floor
        u = np.cross(d, [0, 1, 0]); u /= np.linalg.norm(u); w = np.cross(d, u)
        ends = []
        for e in (-0.5, 0.5):
            ring = []
            for k in range(5):
                t = 2 * math.pi * k / 5
                n = u * math.cos(t) + w * math.sin(t)
                ring.append(m.add(tuple(c + d * L * e + n * rr), tuple(n), nest_uv))
            ends.append(ring)
        for k in range(5):
            a0, b0 = ends[0][k], ends[0][(k + 1) % 5]
            a1, b1 = ends[1][k], ends[1][(k + 1) % 5]
            out = np.array(m.n[a0]) + np.array(m.n[b0])
            m.face(a0, b0, b1, out); m.face(a0, b1, a1, out)

    m.write(os.path.join(OUT, f"egg_{name}.mesh"))
    sq.save(os.path.join(OUT, f"egg_{name}_albedo.png"))
    V = np.array(m.v)
    print(name, len(m.v), "verts", len(m.tri) // 3, "tris", "bounds", V.min(0).round(3), V.max(0).round(3))


def popup(name):
    pic, line = STORY[name]
    L = lambda n: Image.open(os.path.join(REF, n + ".png")).convert("RGBA")
    c = Image.new("RGBA", (1690, 1080), (0, 0, 0, 255))
    for n in ("Background_3825", pic, "BackGroundFoward_3462", "FrameUpper_971"): c.alpha_composite(L(n))
    d = ImageDraw.Draw(c)
    size = 52
    font = ImageFont.truetype("C:/Windows/Fonts/BASKVILL.TTF", size)
    while max(d.textlength(t, font=font) for t in line.split("\n")) > 1600:
        size -= 2; font = ImageFont.truetype("C:/Windows/Fonts/BASKVILL.TTF", size)
    d.multiline_text((845, 985), line, font=font, fill=(236, 230, 220), anchor="mm", align="center", spacing=10)
    c.convert("RGB").resize((1280, 818), Image.LANCZOS).save(os.path.join(OUT, f"egg_{name}_popup.png"), optimize=True)


for n in ("big", "long", "small"):
    build(n)
    popup(n)
popup("boss")                  # after the third: Apocalypse Bird itself
