"""Mimicry (Lobotomy Corporation / Library of Ruina, Project Moon), as a REPO sword: the model and its textures.

    python tools/make_mimicry.py

Reads source/mimicry (ItaMunMoon's "Mimicry Sword" from Sketchfab, CC BY-NC 4.0:
https://sketchfab.com/3d-models/mimicry-sword-10150cec6c8e4a78b59d15d096bb1034; design by Project Moon) and writes
assets/mimicry.mesh (Assets.LoadMesh's format: metres, Unity axes, the blade up +y, the grip's end at y = 0) and
assets/mimicry_albedo.jpg, mimicry_emission.png and mimicry_normal.jpg.
"""
import json, os, struct, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "source", "mimicry")
OUT = os.path.join(HERE, "..", "assets")
LENGTH = float(os.environ.get("MIMICRY_LENGTH", 1.45))   # metres, tip to the grip's end (REPO's sword is about 1.1)
TEX = 2048

g = json.load(open(os.path.join(SRC, "scene.gltf")))
bin_ = open(os.path.join(SRC, g["buffers"][0]["uri"]), "rb").read()

def acc(i):
    a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]
    n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[a["componentType"]]
    off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = v.get("byteStride", 0) or n * np.dtype(dt).itemsize
    raw = np.frombuffer(bin_, dtype=np.uint8, count=stride * (a["count"] - 1) + n * np.dtype(dt).itemsize, offset=off)
    out = np.lib.stride_tricks.as_strided(raw.view(np.uint8), shape=(a["count"], n * np.dtype(dt).itemsize), strides=(stride, 1))
    return np.ascontiguousarray(out).view(dt).reshape(a["count"], n)

prim = g["meshes"][0]["primitives"][0]
P = acc(prim["attributes"]["POSITION"]).astype(float)
N = acc(prim["attributes"]["NORMAL"]).astype(float)
UV = acc(prim["attributes"]["TEXCOORD_0"]).astype(float)
I = acc(prim["indices"]).astype(int).reshape(-1)

if "--probe" in sys.argv:
    # how wide is it along its length (x)? the grip is the thin end
    x = P[:, 0]; bins = np.linspace(x.min(), x.max(), 21)
    for a, b in zip(bins[:-1], bins[1:]):
        s = P[(x >= a) & (x < b)]
        if len(s): print(f"x {a:6.2f}..{b:6.2f}  y {s[:,1].min():6.2f}..{s[:,1].max():6.2f}  z {s[:,2].min():6.2f}..{s[:,2].max():6.2f}  n={len(s)}")
    sys.exit()

# glTF (right-handed, +y up; the model lies along x, the grip at +x, the blade's flat across y) to Unity
# (left-handed, +y up): the blade up +y, its width across x, its thickness z. Each triangle's corners are
# reversed so it faces out in Unity (as it was, every face pointed in and REPO drew the sword inside out).
grip_lo, grip_hi = -0.35, 0.20                      # the grip, along the model's x (see --probe)
s = LENGTH / (P[:, 0].max() - P[:, 0].min())
centre = (grip_lo + grip_hi) / 2                     # the hand goes here: the mesh's origin
V = np.stack([P[:, 1], -(P[:, 0] - centre), -P[:, 2]], 1) * s
Nn = np.stack([N[:, 1], -N[:, 0], -N[:, 2]], 1)
Nn /= np.linalg.norm(Nn, axis=1, keepdims=True).clip(1e-9)
# the blade's flat centred on x and z
V[:, 0] -= (V[:, 0].min() + V[:, 0].max()) / 2 * 0     # keep the grip on the axis; just report the offset
UVu = np.stack([UV[:, 0], 1 - UV[:, 1]], 1)

with open(os.path.join(OUT, "mimicry.mesh"), "wb") as f:
    f.write(struct.pack("<ii", len(V), len(I)))
    f.write(V.astype("<f4").tobytes()); f.write(Nn.astype("<f4").tobytes()); f.write(UVu.astype("<f4").tobytes())
    f.write(I.reshape(-1, 3)[:, ::-1].astype("<i4").tobytes())
print("mesh", len(V), "verts", len(I) // 3, "tris; bounds", V.min(0).round(3), V.max(0).round(3), "scale", round(s, 4))
print("grip from y", round((grip_hi - centre) * -s, 3), "to", round((grip_lo - centre) * -s, 3), "; pommel end", round(-(P[:,0].max()-centre)*s, 3))

def tex(name, out, size, mode="RGB"):
    im = Image.open(os.path.join(SRC, "textures", f"Material.002_{name}.png")).convert(mode).resize((size, size), Image.LANCZOS)
    p = os.path.join(OUT, out)
    if out.endswith(".jpg"): im.save(p, quality=90)
    else: im.save(p, optimize=True)
    print(out, size, os.path.getsize(p) // 1024, "KB")
if os.path.exists(os.path.join(OUT, "mimicry_albedo.png")): os.remove(os.path.join(OUT, "mimicry_albedo.png"))
tex("baseColor", "mimicry_albedo.jpg", TEX)
tex("emissive", "mimicry_emission.png", 512)
tex("normal", "mimicry_normal.jpg", 1024)
