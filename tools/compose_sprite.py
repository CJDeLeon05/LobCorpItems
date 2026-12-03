import sys, UnityPy
from PIL import Image, ImageOps
env = UnityPy.load(sys.argv[1]); out = sys.argv[2]
sprites = {}
for o in env.objects:
    if o.type.name == 'Sprite':
        d = o.read()
        if d.m_Name in ('머리', 'ㅇㅇ', '턱', '해골스프라이트_6'): sprites[d.m_Name] = d
PPU = 55.351
def full(name):
    """The sprite at its full rect size: UnityPy gives the trimmed image; put it back at its offset."""
    sp = sprites[name]
    img = sp.image.convert('RGBA')
    W, H = round(sp.m_Rect.width), round(sp.m_Rect.height)
    rd = sp.m_RD
    off = rd.textureRectOffset
    print(name, 'rect', W, H, 'img', img.size, 'offset', round(off.x,1), round(off.y,1))
    canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    canvas.alpha_composite(img, (round(off.x), H - round(off.y) - img.height))
    return ImageOps.mirror(canvas)                      # every renderer here has flipX on
# (name, centre x, centre y in OneBad_old local units, scale), back to front
parts = [('ㅇㅇ', 0.0, -3.45, (1, 1)), ('해골스프라이트_6', 0.012 + 0.39, -3.114 + 0.09, (1.034, 1.093)),
         ('턱', 0.012, -3.114, (1, 1)), ('머리', 0.0, 0.0, (1, 1))]
S = 900; cx, cy = S // 2, 330
for bgname, bg in (('onesin_assembled.png', (70, 70, 74, 255)), ('onesin_assembled_alpha.png', (0, 0, 0, 0))):
    canvas = Image.new('RGBA', (S, S), bg)
    for name, x, y, (sx, sy) in parts:
        im = full(name)
        im = im.resize((max(1, round(im.width * sx)), max(1, round(im.height * sy))), Image.LANCZOS)
        px, py = cx + x * PPU, cy - y * PPU
        canvas.alpha_composite(im, (round(px - im.width / 2), round(py - im.height / 2)))
    bb = canvas.getchannel('A').getbbox() if bg[3] == 0 else None
    canvas.save(f'{out}/{bgname}')
