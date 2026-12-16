"""像素小人头像生成器原型：部件可换，24x28 像素，放大输出。

用法：python3 avatar.py [输出目录]
输出 catalog.png（部件目录）和 roster.png（随机选手阵容）。
"""
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

W, H = 24, 29
TOP = 1  # 顶部留白，避免刺猬头被裁
SCALE = 12
OUTLINE = (28, 22, 34)
FONT = "/System/Library/Fonts/STHeiti Medium.ttc"

# ---------- 调色 ----------

def hexc(s):
    s = s.lstrip("#")
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))


def mix(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def shades(base):
    b = hexc(base)
    return {"l": mix(b, (255, 255, 255), 0.28), "m": b, "d": mix(b, (10, 8, 20), 0.38)}


SKINS = {
    "冷白": "#FBE7DC", "暖白": "#F8DCC4", "自然": "#EEC9A8",
    "小麦": "#D9A77E", "古铜": "#B57E57", "偏红": "#F0C2AE",
}
HAIR_COLORS = {
    "黑": "#2E2C38", "深棕": "#4A3226", "亚麻": "#9C7652", "蓝灰": "#5F8696",
    "银灰": "#B9BCC6", "酒红": "#7A2E3A", "金": "#D9B35A", "雾粉": "#D79AAE",
}
EYE_COLORS = {"黑": "#1C1622", "棕": "#5A3A28", "蓝": "#3A6FD0", "绿": "#3E9A6A", "红": "#C0394B", "金": "#D9A33A"}
BLUSH = {"无": None, "淡粉": "#F3A5B0", "红": "#E86C7C", "橘": "#F09A70"}
TEAM_COLORS = {
    "红白": ("#D8343F", "#F4F1EC"), "蓝金": ("#2F5DBE", "#E9B949"), "黑橙": ("#2B2A33", "#F07A2A"),
    "白绿": ("#EEF0EA", "#2E9E6B"), "紫粉": ("#6B3FA8", "#F08CB4"), "青黑": ("#2AA7B8", "#22202A"),
}

# ---------- 脸型：每行半宽（第 2 行起），中心在第 11/12 列之间 ----------

FACES = {
    "鹅蛋脸": [4, 6, 7, 8, 8, 8, 8, 8, 8, 8, 8, 7, 7, 6, 5, 3],
    "圆脸": [4, 6, 7, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 7, 6, 4],
    "方脸": [4, 6, 7, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 7, 5],
    "瓜子脸": [4, 6, 7, 8, 8, 8, 8, 8, 8, 8, 8, 7, 6, 5, 3, 2],
    "长脸": [4, 6, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 6, 6, 5, 4, 2],
}
FACE_TOP = 2

# ---------- 发型：h=前发 b=后发（画在脸后面） ----------

HAIRS = {
    "碎盖": [
        "........................",
        "......h..hh..h.h........",
        ".....hhhhhhhhhhhhhh.....",
        "....hhhhhhhhhhhhhhhh....",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhh.hhhh.hhh.hhhhh...",
        "...hh...h.h...h...hhh...",
        "...h..............hh....",
        "...h...............h....",
    ],
    "中分": [
        "........................",
        "........................",
        ".......hhhhhhhhhh.......",
        ".....hhhhhhhhhhhhhh.....",
        "....hhhhhhhhhhhhhhhh....",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhh..hhhhhhhh...",
        "...hhhhhhh....hhhhhhh...",
        "...hhhhhh......hhhhhh...",
        "...hhhh..........hhhh...",
        "...hhh............hhh...",
        "...hh..............hh...",
        "...hh..............hh...",
        "...h................h...",
    ],
    "寸头": [
        "........................",
        "........................",
        ".......hhhhhhhhhh.......",
        ".....hhhhhhhhhhhhhh.....",
        "....hhhhhhhhhhhhhhhh....",
        "....hhhhhhhhhhhhhhhh....",
        "....hh............hh....",
        "....h..............h....",
    ],
    "刺猬头": [
        ".....h....hh....h.......",
        ".....hh..hhh...hhh......",
        "....hhhhhhhhhhhhhhh.h...",
        "...hhhhhhhhhhhhhhhhhh...",
        "..hhhhhhhhhhhhhhhhhhhh..",
        "...hhhhhhhhhhhhhhhhhhh..",
        "..hhhhhhhhhhhhhhhhhhhh..",
        "...hhhhhhhhhhhhh.hhhhhh.",
        "..hhhh.hhhhhh.h...hhhh..",
        "...hh...hh.h......hhh...",
        "...h...............hh...",
        "..hh................h...",
    ],
    "侧分": [
        "........................",
        "........................",
        "......hhhhhhhhhhh.......",
        "....hhhhhhhhhhhhhhh.....",
        "...hhhhhhhhhhhhhhhhh....",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhh...hhhhhhhhhhhh...",
        "...hh......hhhhhhhhhh...",
        "...h..........hhhhhhh...",
        "...h.............hhhh...",
        "...................hh...",
    ],
    "背头": [
        "........................",
        ".......hhhhhhhhhh.......",
        ".....hhhhhhhhhhhhhh.....",
        "....hhhhhhhhhhhhhhhh....",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhh............hhh...",
        "...hh..............hh...",
        "...hh..............hh...",
        "....h..............h....",
    ],
    "狼尾": [
        "........................",
        "........................",
        "......hhhhhhhhhhh.......",
        "....hhhhhhhhhhhhhhh.....",
        "...hhhhhhhhhhhhhhhhh....",
        "...hhhhhhhhhhhhhhhhhh...",
        "..hhhhhhhhhhhhhhhhhhhh..",
        "..hhhhhhhhhhhhhhhhhhhh..",
        "..hhhhhh.hhhh.hhhhhhhh..",
        "..hhhh...hh.h....hhhhh..",
        "..hhh.............hhhh..",
        "..bhh..............hhb..",
        "..bbh..............hbb..",
        "..bbb..............bbb..",
        "..bbb..............bbb..",
        "...bb..............bb...",
        "...b................b...",
    ],
    "锅盖头": [
        "........................",
        "........................",
        ".......hhhhhhhhhh.......",
        ".....hhhhhhhhhhhhhh.....",
        "....hhhhhhhhhhhhhhhh....",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hhhhhhhhhhhhhhhhhh...",
        "...hh..............hh...",
        "...hh..............hh...",
    ],
}

# ---------- 五官：左眼图案（右眼镜像），d=深色 i=虹膜 w=高光 ----------

EYES = {
    "豆豆眼": [".d", ".i"],
    "亮眼": ["dd", "dw", "di"],  # 高光藏进瞳孔（方案 2，2026-11-17）
    "细长眼": ["..", "dd"],
    "下垂眼": ["dd", "d."],
    "上挑眼": ["d.", "dd"],
    "大圆眼": ["dd", "dw", "dd", "ii"],
}
BROWS = {"无": None, "平眉": ["dd"], "剑眉": ["d.", ".d"], "八字眉": [".d", "d."]}
MOUTHS = {"小嘴": [(11, 15), (12, 15)], "微笑": [(10, 14), (13, 14), (11, 15), (12, 15)], "张嘴": [(11, 14), (12, 14), (11, 15, "r"), (12, 15, "r")], "撇嘴": [(11, 15), (12, 15), (13, 14)]}
EYE_ROW, EYE_L, EYE_R = 11, 7, 15

JERSEY_CUTS = ["T恤", "长袖外套", "polo衫", "赛车服"]
PATTERNS = ["纯色", "竖条", "横条", "肩部撞色", "V字"]


def check_assets():
    for name, rows in HAIRS.items():
        for i, r in enumerate(rows):
            assert len(r) == W, f"发型 {name} 第 {i} 行长度 {len(r)}"


# ---------- 绘制 ----------

class Canvas:
    def __init__(self):
        self.px = [[None] * W for _ in range(H)]
        self.kind = [[None] * W for _ in range(H)]

    def set(self, x, y, c, kind=None):
        y += TOP
        if 0 <= x < W and 0 <= y < H and c is not None:
            self.px[y][x] = c
            if kind:
                self.kind[y][x] = kind


def face_mask(face):
    m = set()
    for i, hw in enumerate(FACES[face]):
        y = FACE_TOP + i
        for x in range(12 - hw, 12 + hw):
            m.add((x, y))
    return m


def draw_hair(cv, style, color, layer):
    rows = HAIRS[style]
    mask = {(x, y) for y, r in enumerate(rows) for x, ch in enumerate(r) if ch == layer}
    s = shades(color)
    for (x, y) in mask:
        c = s["m"]
        if (x, y + 1) not in mask:
            c = s["d"]
        elif (x, y - 1) not in mask and x <= 13:
            c = s["l"]
        elif y == 4 and 6 <= x <= 9:
            c = s["l"]
        elif layer == "b" or x >= 18:
            c = mix(s["m"], s["d"], 0.5)
        cv.set(x, y, c, "hair")


def draw_face(cv, a):
    skin = hexc(SKINS[a["skin"]])
    shadow = mix(skin, (150, 80, 70), 0.22)
    m = face_mask(a["face"])
    hair_front = {(x, y) for y, r in enumerate(HAIRS[a["hair"]]) for x, ch in enumerate(r) if ch == "h"}
    for (x, y) in m:
        c = skin
        if (x, y - 1) in hair_front or x >= 18 or (x, y + 1) not in m:
            c = shadow
        cv.set(x, y, c, "face")
    # 耳朵
    hw = FACES[a["face"]][EYE_ROW - FACE_TOP]
    for y in (EYE_ROW, EYE_ROW + 1):
        cv.set(12 - hw - 1, y, skin, "face")
        cv.set(11 + hw + 1, y, shadow, "face")
    # 脖子
    bottom = FACE_TOP + len(FACES[a["face"]])
    for x in (10, 11, 12, 13):
        cv.set(x, bottom, shadow, "face")
    return bottom


def stamp(cv, pattern, x0, y0, colors, mirror):
    for dy, row in enumerate(pattern):
        cells = row[::-1] if mirror else row
        for dx, ch in enumerate(cells):
            if ch in colors:
                cv.set(x0 + dx, y0 + dy, colors[ch])


def draw_features(cv, a):
    eye = hexc(EYE_COLORS[a["eye_color"]])
    hair_dark = shades(HAIR_COLORS[a["hair_color"]])["d"]
    ecols = {"d": OUTLINE, "i": eye if a["eyes"] != "豆豆眼" else mix(eye, OUTLINE, 0.4), "w": (255, 255, 255)}
    pat = EYES[a["eyes"]]
    y0 = EYE_ROW - (len(pat) - 2)
    stamp(cv, pat, EYE_L, y0, ecols, False)
    stamp(cv, pat, EYE_R, y0, ecols, True)
    if BROWS[a["brows"]]:
        b = BROWS[a["brows"]]
        by = y0 - 1 - len(b)
        stamp(cv, b, EYE_L, by, {"d": hair_dark}, False)
        stamp(cv, b, EYE_R, by, {"d": hair_dark}, True)
    if BLUSH[a["blush"]]:
        bc = hexc(BLUSH[a["blush"]])
        for x in (EYE_L - 1, EYE_L, EYE_R + 1, EYE_R + 2):
            cv.set(x, EYE_ROW + 2, bc)
    lip = (120, 50, 50)
    for p in MOUTHS[a["mouth"]]:
        cv.set(p[0], p[1], (200, 70, 80) if len(p) == 3 else lip)


def draw_body(cv, a, top):
    main, sub = (hexc(c) for c in TEAM_COLORS[a["team"]])
    cut, pat = a["cut"], a["pattern"]
    skin = hexc(SKINS[a["skin"]])
    skin_sh = mix(skin, (150, 80, 70), 0.22)
    white = (240, 240, 236)
    trim = white if sum(main) < 600 else sub
    y1 = top + 1
    widths = [5, 6, 7, 7, 7, 7, 7, 7, 7, 7]
    last = H - TOP - 1
    short = cut in ("T恤", "polo衫")
    cuff_y = y1 + 4 if short else last

    def arm(x, y):
        return y >= y1 + 2 and (x <= 7 or x >= 16)

    for i, hw in enumerate(widths):
        y = y1 + i
        if y > last:
            break
        for x in range(12 - hw, 12 + hw):
            c = main
            if arm(x, y):
                if pat == "肩部撞色":
                    c = sub
                if x in (7, 16):
                    c = mix(c, (10, 8, 20), 0.45)  # 手臂和身体的分界
                elif short and y > cuff_y:
                    c = skin if x <= 7 else skin_sh
                elif y == cuff_y:
                    c = trim
            else:
                if pat == "竖条" and x in (9, 14):
                    c = sub
                elif pat == "横条" and y in (y1 + 4, y1 + 6):
                    c = sub
                elif pat == "肩部撞色" and y <= y1 + 1:
                    c = sub
                elif pat == "V字" and 8 <= x <= 15 and abs(x - 11.5) - 0.5 == 4 - (y - y1):
                    c = sub
            if x >= 17 and c not in (skin, skin_sh):
                c = mix(c, (10, 8, 20), 0.22)
            elif x <= 5 and c not in (skin, skin_sh):
                c = mix(c, (255, 255, 255), 0.12)
            cv.set(x, y, c, "body")

    def logo():
        for (x, y) in [(8, y1 + 3), (9, y1 + 3), (8, y1 + 4), (9, y1 + 4)]:
            cv.set(x, y, sub if sub != main else white)

    if cut == "T恤":
        for x in (10, 13):
            cv.set(x, y1, trim)
        for x in (11, 12):
            cv.set(x, y1, skin_sh)
            cv.set(x, y1 + 1, trim)
        logo()
    elif cut == "polo衫":
        for (x, y) in [(9, y1), (10, y1), (10, y1 + 1), (13, y1), (14, y1), (13, y1 + 1)]:
            cv.set(x, y, trim)
        for x in (11, 12):
            cv.set(x, y1, skin_sh)
        for y in (y1 + 1, y1 + 2, y1 + 3):
            cv.set(11, y, mix(main, (10, 8, 20), 0.3))
            cv.set(12, y, mix(main, (10, 8, 20), 0.3))
        cv.set(11, y1 + 2, white)
        logo()
    elif cut == "长袖外套":
        for x in (8, 9, 14, 15):
            cv.set(x, y1 - 1, mix(sub, (10, 8, 20), 0.15), "body")  # 兜帽
        for y in range(y1, last + 1):
            cv.set(11, y, white), cv.set(12, y, white)
            cv.set(10, y, trim), cv.set(13, y, trim)
        cv.set(11, y1, skin_sh), cv.set(12, y1, skin_sh)
        for x in (8, 9, 14, 15):
            cv.set(x, y1 + 6, mix(main, (10, 8, 20), 0.35))  # 口袋
        logo()
    elif cut == "赛车服":
        for x in range(9, 15):
            cv.set(x, y1 - 1, sub, "body")
            cv.set(x, y1, sub)
        for y in range(y1 + 2, last + 1):
            cv.set(6, y, sub), cv.set(17, y, sub)
        for x in range(8, 16):
            cv.set(x, y1 + 7, sub)  # 腰带
        for (x, y) in [(13, y1 + 2), (14, y1 + 2)]:
            cv.set(x, y, white)
        for (x, y) in [(9, y1 + 2), (9, y1 + 4), (10, y1 + 4)]:
            cv.set(x, y, (240, 196, 60))
        cv.set(13, y1 + 4, white), cv.set(14, y1 + 4, (220, 60, 60))


def outline(cv):
    filled = {(x, y) for y in range(H) for x in range(W) if cv.px[y][x] is not None}
    edge = set()
    for (x, y) in filled:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            p = (x + dx, y + dy)
            if p not in filled and 0 <= p[0] < W and 0 <= p[1] < H:
                edge.add(p)
    for (x, y) in edge:
        cv.px[y][x] = OUTLINE
    # 下巴线
    for y in range(H - 1):
        for x in range(W):
            if cv.kind[y][x] == "face" and cv.kind[y + 1][x] == "body":
                cv.px[y + 1][x] = OUTLINE


def render(a):
    cv = Canvas()
    draw_hair(cv, a["hair"], HAIR_COLORS[a["hair_color"]], "b")
    bottom = FACE_TOP + len(FACES[a["face"]])
    draw_body(cv, a, bottom)
    draw_face(cv, a)
    draw_features(cv, a)
    draw_hair(cv, a["hair"], HAIR_COLORS[a["hair_color"]], "h")
    outline(cv)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for y in range(H):
        for x in range(W):
            if cv.px[y][x] is not None:
                img.putpixel((x, y), cv.px[y][x] + (255,))
    return img


# ---------- 排版 ----------

BG, GRID = (118, 178, 230), (132, 190, 238)


def tile(a, label, font):
    s = SCALE
    t = Image.new("RGB", (W * s, H * s + 30), BG)
    d = ImageDraw.Draw(t)
    for i in range(0, W * s, s // 2):
        d.line([(i, 0), (i, H * s)], fill=GRID)
    for j in range(0, H * s, s // 2):
        d.line([(0, j), (W * s, j)], fill=GRID)
    t.paste(render(a).resize((W * s, H * s), Image.NEAREST), (0, 0), render(a).resize((W * s, H * s), Image.NEAREST))
    d.rectangle([0, H * s, W * s, H * s + 30], fill=(250, 248, 244))
    d.text((W * s // 2, H * s + 15), label, fill=(40, 36, 48), font=font, anchor="mm")
    return t


def sheet(rows, title, font, tfont, cols):
    tw, th = W * SCALE, H * SCALE + 30
    gap = 10
    blocks = []
    for name, items in rows:
        n = (len(items) + cols - 1) // cols
        blocks.append((name, items, n))
    total_h = 60 + sum(40 + n * (th + gap) for _, _, n in blocks)
    img = Image.new("RGB", (cols * (tw + gap) + gap, total_h), (244, 240, 232))
    d = ImageDraw.Draw(img)
    d.text((gap, 18), title, fill=(30, 26, 36), font=tfont)
    y = 60
    for name, items, n in blocks:
        d.text((gap, y + 8), name, fill=(80, 70, 90), font=font)
        y += 40
        for i, (a, label) in enumerate(items):
            img.paste(tile(a, label, font), (gap + (i % cols) * (tw + gap), y + (i // cols) * (th + gap)))
        y += n * (th + gap)
    return img


BASE = dict(hair="碎盖", hair_color="黑", face="鹅蛋脸", skin="暖白", eyes="豆豆眼", eye_color="黑",
            brows="平眉", mouth="小嘴", blush="淡粉", team="红白", cut="T恤", pattern="纯色")


def variant(**kw):
    a = dict(BASE)
    a.update(kw)
    return a


NAMES = ["阿澈", "Kiro", "小鱼", "九歌", "Ace", "白昼", "老K", "一诺", "Moon", "青山", "阿北", "Zed"]


def main():
    check_assets()
    out = Path(sys.argv[1] if len(sys.argv) > 1 else Path(__file__).parent / "out")
    out.mkdir(parents=True, exist_ok=True)
    font = ImageFont.truetype(FONT, 16)
    tfont = ImageFont.truetype(FONT, 26)
    rows = [
        ("发型", [(variant(hair=h), h) for h in HAIRS]),
        ("发色", [(variant(hair_color=c, hair="刺猬头"), c) for c in HAIR_COLORS]),
        ("脸型", [(variant(face=f, hair="背头"), f) for f in FACES]),
        ("眼型", [(variant(eyes=e, eye_color="棕"), e) for e in EYES]),
        ("眼睛颜色（亮眼）", [(variant(eyes="亮眼", eye_color=c), c) for c in EYE_COLORS]),
        ("眉毛 / 嘴", [(variant(brows=b, hair="背头"), "眉·" + b) for b in BROWS] + [(variant(mouth=m), "嘴·" + m) for m in MOUTHS]),
        ("腮红 / 肤色", [(variant(blush=b), "腮红·" + b) for b in BLUSH] + [(variant(skin=s), "肤·" + s) for s in SKINS]),
        ("队服版型", [(variant(cut=c, team="蓝金"), c) for c in JERSEY_CUTS]),
        ("队服花纹 / 配色", [(variant(pattern=p, team="黑橙"), p) for p in PATTERNS] + [(variant(team=t, cut="polo衫"), t) for t in TEAM_COLORS]),
    ]
    sheet(rows, "像素小人部件目录（原型）", font, tfont, 8).save(out / "catalog.png")

    rng = random.Random(20261117)
    players = []
    for i, name in enumerate(NAMES):
        team = "红白" if i < 6 else "青黑"
        cut = "赛车服" if i < 6 else "polo衫"
        a = dict(hair=rng.choice(list(HAIRS)), hair_color=rng.choice(list(HAIR_COLORS)), face=rng.choice(list(FACES)),
                 skin=rng.choice(list(SKINS)), eyes=rng.choice(list(EYES)), eye_color=rng.choice(list(EYE_COLORS)),
                 brows=rng.choice(list(BROWS)), mouth=rng.choice(list(MOUTHS)), blush=rng.choice(list(BLUSH)),
                 team=team, cut=cut, pattern="纯色")
        players.append((a, name))
    sheet([("战队 A（红白·赛车服）", players[:6]), ("战队 B（青黑·polo衫）", players[6:])],
          "随机选手示例", font, tfont, 6).save(out / "roster.png")
    print("written", out / "catalog.png", out / "roster.png")


if __name__ == "__main__":
    main()
