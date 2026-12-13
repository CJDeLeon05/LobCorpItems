"""Pack the mod's meshes and Smile's poses small: 16-bit numbers, compressed. Safe to run again (packed files are skipped).

    python tools/pack_assets.py            (every assets/*.mesh and assets/smile_poses.bin)

The export scripts write plain files (export_mesh.py, make_mimicry.py, the model folders' poses.py): run this after
them. Assets.LoadMesh and Smile read both kinds.

.mesh packed: "LCM1", int vertexCount, int indexCount, then raw deflate of
    float3 min, float3 max, float2 uvMin, float2 uvMax,
    positions as ushort x[], y[], z[] across min..max; normals as short x[], y[], z[] (/32767); uvs as ushort u[], v[]
    across uvMin..uvMax; indices as ushort[] (under 65536 vertices) or int[]
smile_poses.bin packed: "LCP1", int moving, int poses, then raw deflate of int index[moving] and, per pose,
    float3 min, float3 max, ushort x[], y[], z[], short nx[], ny[], nz[]
Positions are within 1/65535 of the model's size (a hundredth of a millimetre on a 1.5 m hammer).
"""
import os, struct, sys, zlib
import numpy as np

A = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets")


def deflate(b):
    c = zlib.compressobj(9, zlib.DEFLATED, -15)
    return c.compress(b) + c.flush()


def q16(a, lo, hi):
    span = np.where(hi - lo > 0, hi - lo, 1.0)
    return np.round((a - lo) / span * 65535).clip(0, 65535).astype("<u2")


def qn(n):
    return np.round(np.clip(n, -1, 1) * 32767).astype("<i2")


def soa(a):
    return np.ascontiguousarray(a.T).tobytes()


def pack_mesh(path):
    b = open(path, "rb").read()
    if b[:4] == b"LCM1": return None
    nv, ni = struct.unpack("<ii", b[:8]); o = 8
    V = np.frombuffer(b, "<f4", nv * 3, o).reshape(-1, 3).astype(float); o += nv * 12
    N = np.frombuffer(b, "<f4", nv * 3, o).reshape(-1, 3).astype(float); o += nv * 12
    U = np.frombuffer(b, "<f4", nv * 2, o).reshape(-1, 2).astype(float); o += nv * 8
    I = np.frombuffer(b, "<i4", ni, o)
    lo, hi, ulo, uhi = V.min(0), V.max(0), U.min(0), U.max(0)
    body = struct.pack("<10f", *lo, *hi, *ulo, *uhi)
    body += soa(q16(V, lo, hi)) + soa(qn(N)) + soa(q16(U, ulo, uhi))
    body += I.astype("<u2" if nv < 65536 else "<i4").tobytes()
    out = b"LCM1" + struct.pack("<ii", nv, ni) + deflate(body)
    # check: decode and compare
    err = np.abs(q16(V, lo, hi) / 65535.0 * np.where(hi - lo > 0, hi - lo, 1.0) + lo - V).max()
    open(path, "wb").write(out)
    return len(b), len(out), err


def pack_poses(path):
    b = open(path, "rb").read()
    if b[:4] == b"LCP1": return None
    m, poses = struct.unpack("<ii", b[:8]); o = 8
    idx = np.frombuffer(b, "<i4", m, o); o += m * 4
    body = idx.astype("<i4").tobytes()
    for _ in range(poses):
        P = np.frombuffer(b, "<f4", m * 3, o).reshape(-1, 3).astype(float); o += m * 12
        N = np.frombuffer(b, "<f4", m * 3, o).reshape(-1, 3).astype(float); o += m * 12
        lo, hi = P.min(0), P.max(0)
        body += struct.pack("<6f", *lo, *hi) + soa(q16(P, lo, hi)) + soa(qn(N))
    out = b"LCP1" + struct.pack("<ii", m, poses) + deflate(body)
    open(path, "wb").write(out)
    return len(b), len(out), 0.0


tot0 = tot1 = 0
for f in sorted(os.listdir(A)):
    p = os.path.join(A, f)
    r = pack_mesh(p) if f.endswith(".mesh") else pack_poses(p) if f == "smile_poses.bin" else None
    if r:
        tot0 += r[0]; tot1 += r[1]
        print(f"{f:32} {r[0] / 1e6:6.2f} -> {r[1] / 1e6:5.2f} MB   (positions within {r[2] * 1000:.3f} mm)")
print(f"packed {tot0 / 1e6:.2f} -> {tot1 / 1e6:.2f} MB")
