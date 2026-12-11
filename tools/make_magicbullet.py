"""Magic Bullet (Der Freischütz's E.G.O., Lobotomy Corporation, Project Moon) as a REPO gun: the model and its texture.

    python tools/make_magicbullet.py

Reads Z:/ModelPlayground/models/magic_bullet/magic_bullet.glb (Eljomarc's "Lobotomy Corp - E.G.O. Weapon Magic
Bullet" from Sketchfab, CC BY-NC 4.0: https://sketchfab.com/3d-models/lobotomy-corp-ego-weapon-magic-bullet-ee691ecc61a3496ea147737d777b7de9,
reshaped there to Lob Corp's slim gunmetal-gray barrel and cut to ~15k triangles) and writes assets/magicbullet.mesh
(Assets.LoadMesh's format: metres, Unity axes, the muzzle along +z, up +y, the trigger at the origin) and
assets/magicbullet_albedo.jpg.
"""
import json, os, struct
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
GLB = r"Z:\ModelPlayground\models\magic_bullet\magic_bullet.glb"
ALBEDO = r"Z:\ModelPlayground\models\magic_bullet\textures\magic_bullet_albedo.png"
OUT = os.path.join(HERE, "..", "assets")
LENGTH = float(os.environ.get("MAGICBULLET_LENGTH", 1.3))   # metres, muzzle to butt
TEX = 2048

b = open(GLB, "rb").read()
jl = struct.unpack_from("<I", b, 12)[0]
g = json.loads(b[20:20 + jl]); B = b[20 + jl + 8:]

def acc(i):
    a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]
    n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
    dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[a["componentType"]]
    return np.frombuffer(B, dt, a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(a["count"], n)

V, N, UV, I = [], [], [], []
for prim in g["meshes"][0]["primitives"]:
    base = sum(len(v) for v in V)
    V.append(acc(prim["attributes"]["POSITION"]).astype(float)); N.append(acc(prim["attributes"]["NORMAL"]).astype(float))
    UV.append(acc(prim["attributes"]["TEXCOORD_0"]).astype(float)); I.append(acc(prim["indices"]).astype(int).reshape(-1) + base)
P, Nr, UV, I = np.concatenate(V), np.concatenate(N), np.concatenate(UV), np.concatenate(I)

# glTF (+y up, the gun along x, muzzle at -x, butt at +x) to Unity (muzzle +z, up +y): X = -z, Y = y, Z = -x
s = LENGTH / (P[:, 0].max() - P[:, 0].min())
TRIGGER = 0.496 / 1.5 * (P[:, 0].max() - P[:, 0].min()) / 1.0   # the trigger along glTF x (from the reshape: 0.496 of 1.5 m)
near = P[np.abs(P[:, 0] - TRIGGER) < 0.03]
ty = (near[:, 1].min() + near[:, 1].max()) / 2 if len(near) else 0.0
Vu = np.stack([-P[:, 2], P[:, 1] - ty, -(P[:, 0] - TRIGGER)], 1) * s
Nu = np.stack([-Nr[:, 2], Nr[:, 1], -Nr[:, 0]], 1)
Nu /= np.linalg.norm(Nu, axis=1, keepdims=True).clip(1e-9)
UVu = np.stack([UV[:, 0], 1 - UV[:, 1]], 1)

with open(os.path.join(OUT, "magicbullet.mesh"), "wb") as f:
    f.write(struct.pack("<ii", len(Vu), len(I)))
    f.write(Vu.astype("<f4").tobytes()); f.write(Nu.astype("<f4").tobytes()); f.write(UVu.astype("<f4").tobytes())
    f.write(I.astype("<i4").tobytes())
print("mesh", len(Vu), "verts", len(I) // 3, "tris; bounds", Vu.min(0).round(3), Vu.max(0).round(3))

im = Image.open(ALBEDO).convert("RGB").resize((TEX, TEX), Image.LANCZOS)
p = os.path.join(OUT, "magicbullet_albedo.jpg"); im.save(p, quality=90)
print("magicbullet_albedo.jpg", TEX, os.path.getsize(p) // 1024, "KB")
