"""We Can Change Anything's shape, shared by prep_maiden.py (its paint) and blender_maiden.py (its model).

Measured off its poster (docs/ref/maiden_poster.png), 305 px tall drawn, 1.8 m here: a semibot. A round head, 1.08 m
across, sits on a body that is narrower at its neck (0.59 m) and wider at its rounded foot (0.8 m). It is round seen
from above (a surface of revolution about the z axis), split down its front into two halves.
"""
import math

H = 1.8
HEAD_Z, HEAD_R, HEAD_RZ = 1.30, 0.54, 0.50     # the head's middle, its radius across, its radius up and down
BODY = [(0.0, 0.0), (0.0, 0.30), (0.04, 0.375), (0.12, 0.40), (0.30, 0.39), (0.50, 0.365), (0.66, 0.335), (0.80, 0.305), (0.92, 0.29)]
EYES, HEART = 1.33, 0.52                       # heights of the ^ ^ eyes and the heart
THICK = 0.035                                  # its walls

def head(z):
    q = (z - HEAD_Z) / HEAD_RZ
    return HEAD_R * math.sqrt(max(0.0, 1 - q * q))

def body(z):
    if z <= 0 or z > BODY[-1][0]: return 0.0
    for (z0, r0), (z1, r1) in zip(BODY, BODY[1:]):
        if z0 <= z <= z1 and z1 > z0:
            t = (z - z0) / (z1 - z0); t = t * t * (3 - 2 * t)
            return r0 + (r1 - r0) * t
    return 0.0

def radius(z):
    return max(head(z), body(z))

NECK = next(z / 1000 for z in range(800, 1000) if head(z / 1000) >= body(z / 1000))   # where the head meets the body
