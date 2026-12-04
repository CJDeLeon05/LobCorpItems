"""T-09-94 You Must Be Happy: the machine's own sprite, out of Lobotomy Corporation (Project Moon), to paint the model.

    python tools/prep_happy_body.py "<LobotomyCorp>/LobotomyCorp_Data/resources.assets"

In the game it is a Spine skeleton, "chungBaek" (on the YouMustHappy object): one big region, "body", holds the whole
machine (stored on its side in the atlas): a half-dome with the screen's window, hung from a column with rails, and
the low box it stands on; the claw arms and springs' tips are their own small regions (not used here).
  docs/ref/happy_body.png    "body" stood upright, as the skeleton places it (1 px = 1 skeleton unit; its centre is
                             at skeleton (BODY_CX, BODY_CY), y up)
  docs/ref/happy_paint.png   the paint: the dome and column (skeleton y DOME_Y0..top) over the box (y BOX_Y0..BOX_Y1),
                             the gap between left out, upscaled 2x (Real-ESRGAN, anime model, then halved from 4x);
                             transparent edges filled outward so nothing bleeds in at the outline
"""
import json, os, subprocess, sys, tempfile
import UnityPy
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REF = os.path.join(HERE, "..", "docs", "ref")
ESR = "Z:/Tools/realesrgan/realesrgan-ncnn-vulkan.exe"
BODY_CX, BODY_CY = 0.53, 698.98 - 299.76    # bone16 (0, 698.98) + the attachment's (0.53, -299.76)
DOME_Y0, BOX_Y0, BOX_Y1 = 380, -15, 95
SCALE = 2

env = UnityPy.load(sys.argv[1])
sheet = atlas = None
for o in env.objects:
    if o.type.name not in ("Texture2D", "TextAsset"): continue
    try: n = o.peek_name()
    except Exception: continue
    if n == "chungBaek" and o.type.name == "Texture2D": sheet = o.read().image.convert("RGBA")
    if n == "chungBaek.atlas": s = o.read().m_Script; atlas = s if isinstance(s, str) else bytes(s).decode("utf-8")
regions, cur = {}, None
for line in atlas.splitlines()[5:]:
    if not line.strip(): continue
    if not line.startswith(" "): cur = line.strip(); regions[cur] = {}; continue
    k, v = line.strip().split(":", 1); regions[cur][k] = v.strip()
r = regions["body"]
x, y = map(int, r["xy"].split(",")); w, h = map(int, r["size"].split(","))
body = sheet.crop((x, y, x + h, y + w)).rotate(-90, expand=True)      # stored on its side: stand it up
assert body.size == (w, h), body.size
body.save(os.path.join(REF, "happy_body.png"))

# the two pieces, the gap between them left out
H = body.height
row = lambda sy: round(BODY_CY + H / 2 - sy)                        # skeleton y -> image row
dome = body.crop((0, 0, body.width, row(DOME_Y0)))
box = body.crop((0, row(BOX_Y1), body.width, row(BOX_Y0)))
both = Image.new("RGBA", (body.width, dome.height + box.height), (0, 0, 0, 0))
both.paste(dome, (0, 0)); both.paste(box, (0, dome.height))

# fill the see-through outward (several px) from the painted colours, so the outline doesn't pick up the background
a = both.getchannel("A")
rgb = both.convert("RGB")
fill = rgb.copy(); mask = a.point(lambda v: 255 if v > 128 else 0)
for _ in range(12):
    grown = mask.filter(ImageFilter.MaxFilter(3))
    spread = Image.composite(fill, fill.filter(ImageFilter.MaxFilter(3)), mask)
    fill = Image.composite(fill, spread, mask); mask = grown
tmp = tempfile.mkdtemp()
fill.save(os.path.join(tmp, "in.png"))
subprocess.run([ESR, "-i", os.path.join(tmp, "in.png"), "-o", os.path.join(tmp, "out.png"), "-n", "realesrgan-x4plus-anime", "-s", "4", "-f", "png"],
               check=True, capture_output=True)
up = Image.open(os.path.join(tmp, "out.png")).convert("RGB").resize((both.width * SCALE, both.height * SCALE), Image.LANCZOS)
up.save(os.path.join(REF, "happy_paint.png"))
print("body", body.size, "dome rows", dome.height, "box rows", box.height, "paint", up.size)
print(json.dumps({"BODY_CX": BODY_CX, "BODY_CY": BODY_CY, "W": body.width, "H": H, "DOME_Y0": DOME_Y0, "BOX_Y0": BOX_Y0, "BOX_Y1": BOX_Y1}))
