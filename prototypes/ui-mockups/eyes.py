"""眼睛高光在小图下的可读性对比：现状 vs 三种方案。"""
import importlib.util, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
here = Path(__file__).parent
spec = importlib.util.spec_from_file_location("av", here.parent / "pixel-avatar" / "avatar.py")
av = importlib.util.module_from_spec(spec); spec.loader.exec_module(av)
FONT = ImageFont.truetype(av.FONT, 18); SMALL = ImageFont.truetype(av.FONT, 14)

CUR = {"亮眼": ["wd", "di"], "大圆眼": ["dd", "wd", "di"]}
OPTIONS = [
    ("现状", CUR, False),
    ("方案1 小图自动去高光", CUR, True),
    ("方案2 高光藏进瞳孔里", {"亮眼": ["dd", "dw", "di"], "大圆眼": ["dd", "dw", "dd", "ii"]}, False),
    ("方案3 眼白外圈加深色", {"亮眼": ["dd", "wd", "dd"], "大圆眼": [".dd", "dwd", "ddi"]}, False),
]
faces = [dict(av.BASE, eyes="亮眼", eye_color="棕", hair="碎盖"), dict(av.BASE, eyes="大圆眼", eye_color="黑", hair="中分", skin="冷白")]

def render(a, eyes, lod):
    saved = dict(av.EYES)
    av.EYES.update({k: [r.replace("w", "d") for r in v] if lod else v for k, v in eyes.items()})
    try: return av.render(a)
    finally: av.EYES.clear(); av.EYES.update(saved)

rows = []
W0 = 260
cell_small, cell_big = av.W * 2 + 20, av.W * 5 + 20
width = W0 + len(faces) * (cell_small + cell_big) + 20
height = 60 + len(OPTIONS) * (av.H * 5 + 30)
img = Image.new("RGB", (width, height), (32, 38, 52)); d = ImageDraw.Draw(img)
d.text((20, 18), "眼睛高光对比：每组左边是卡片上的 2 倍小图，右边是整容界面的 5 倍大图", fill=(230, 234, 242), font=FONT)
y = 60
for name, eyes, lod in OPTIONS:
    d.text((20, y + av.H * 5 // 2 - 10), name, fill=(240, 190, 80), font=FONT)
    x = W0
    for a in faces:
        for scale in (2, 5):
            sp = render(a, eyes, lod and scale == 2)
            bg = Image.new("RGB", (av.W * scale, av.H * scale), (118, 178, 230))
            big = sp.resize((av.W * scale, av.H * scale), Image.NEAREST)
            bg.paste(big, (0, 0), big)
            img.paste(bg, (x, y + (av.H * 5 - av.H * scale) // 2))
            x += av.W * scale + 20
    y += av.H * 5 + 30
img.save(here / "eyes-options.png"); print("ok")
