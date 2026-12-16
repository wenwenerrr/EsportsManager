"""
Face scoring prototype (throwaway): layered 2D vector portraits + part scores + harmony.
Writes gallery.html next to this file. Run: python3 faces.py
Every part score comes from the same parameters that draw the part, so the number and the picture cannot disagree.
"""
import math, os, html

W, H, CX = 240, 280, 120

# ------------------------------------------------------------------ part libraries
# sharp: -1 soft/cute .. +1 sharp/cool (style coherence uses it)
FACES = {
    "oval":    dict(name="鹅蛋脸", tW=50, cW=53, jW=42, chW=15, top=50, chin=212, score=84, sharp=0.0),
    "v":       dict(name="瓜子脸", tW=50, cW=53, jW=36, chW=9,  top=50, chin=214, score=88, sharp=0.4),
    "square":  dict(name="方脸",   tW=52, cW=55, jW=52, chW=27, top=50, chin=206, score=62, sharp=0.8),
    "round":   dict(name="圆脸",   tW=54, cW=60, jW=50, chW=22, top=54, chin=204, score=52, sharp=-0.7),
    "long":    dict(name="长脸",   tW=45, cW=47, jW=39, chW=16, top=40, chin=226, score=46, sharp=0.2),
    "wide":    dict(name="宽大脸", tW=60, cW=65, jW=60, chW=32, top=52, chin=206, score=32, sharp=0.0),
    "diamond": dict(name="菱形脸", tW=44, cW=57, jW=37, chW=11, top=50, chin=212, score=64, sharp=0.5),
}
SKIN_TONES = {  # tone carries NO score (only complexion does)
    "fair": ("白皙", "#F7DCCB"), "light": ("自然", "#EEC4A3"), "medium": ("小麦", "#DDA77F"),
    "tan": ("健康", "#C48862"), "brown": ("古铜", "#9C6648"), "deep": ("深棕", "#6B4431"),
}
COMPLEXION = {"rough": ("暗沉粗糙", 30), "normal": ("普通", 60), "clear": ("光洁", 86)}
BROWS = {
    "sword":    dict(name="剑眉",   score=84, sharp=0.8),
    "straight": dict(name="平眉",   score=78, sharp=-0.2),
    "arched":   dict(name="弯眉",   score=62, sharp=-0.6),
    "bushy":    dict(name="粗浓眉", score=70, sharp=0.6),
    "sparse":   dict(name="稀疏淡眉", score=40, sharp=-0.3),
    "droopy":   dict(name="八字眉", score=38, sharp=-0.5),
    "messy":    dict(name="杂乱连心眉", score=25, sharp=0.3),
}
EYE_SHAPES = {  # w, h, tilt (deg, outer corner up +)
    "almond":  dict(name="杏眼",   w=18, h=8,  tilt=0,   bonus=10, sharp=0.0),
    "peach":   dict(name="桃花眼", w=18, h=8,  tilt=6,   bonus=12, sharp=-0.3),
    "round":   dict(name="圆眼",   w=16, h=11, tilt=0,   bonus=4,  sharp=-0.8),
    "phoenix": dict(name="丹凤眼", w=19, h=6,  tilt=12,  bonus=8,  sharp=0.8),
    "droopy":  dict(name="下垂眼", w=17, h=8,  tilt=-10, bonus=-2, sharp=-0.6),
    "narrow":  dict(name="眯眯眼", w=14, h=4,  tilt=0,   bonus=-12, sharp=0.2),
}
EYE_LIDS = {"single": ("单眼皮", 0), "inner": ("内双", 4), "double": ("双眼皮", 8)}
EYE_SIZES = {"small": ("小", 0.82, -10), "mid": ("中", 1.0, 0), "large": ("大", 1.16, 6)}
NOSE_BRIDGE = {"low": ("低鼻梁", -12, -0.5), "mid": ("适中", 0, 0.0), "high": ("高鼻梁", 8, 0.6)}
NOSE_WING = {"wide": ("宽鼻翼", 15, -10), "mid": ("适中", 11.5, 0), "narrow": ("窄鼻翼", 9, 5)}
LIP_FULL = {"thin": ("薄唇", 2.6, 3.5, -6), "mid": ("适中", 3.8, 5.2, 4), "full": ("丰唇", 5.0, 7.0, 6)}
LIP_CORNER = {"down": ("嘴角下垂", 3, -8), "flat": ("平", 0, 0), "smile": ("微笑唇", -3, 8)}
LIP_WIDTH = {"narrow": ("小嘴", 13, -4), "mid": ("适中", 16.5, 0), "wide": ("大嘴", 20, -2)}
HAIRS = {
    "buzz":     dict(name="寸头",     score=62, sharp=0.8,  trendy=False),
    "crew":     dict(name="清爽短发", score=76, sharp=0.3,  trendy=True),
    "fringe":   dict(name="刘海碎发", score=84, sharp=-0.5, trendy=True),
    "middle":   dict(name="中分",     score=82, sharp=0.0,  trendy=True),
    "slick":    dict(name="背头",     score=80, sharp=0.7,  trendy=True),
    "bowl":     dict(name="锅盖头",   score=42, sharp=-0.6, trendy=False),
    "unkempt":  dict(name="蓬乱长发", score=45, sharp=-0.2, trendy=False),
    "thinning": dict(name="稀疏发顶", score=18, sharp=0.0,  trendy=False),
}
HAIR_COLORS = {  # bonus, fashion color?
    "black": ("黑", "#1E1B1B", 0, False), "darkbrown": ("深棕", "#3B2A20", 1, False), "chestnut": ("栗棕", "#6B4A33", 2, False),
    "flaxen": ("亚麻金", "#C9A66B", 2, True), "silver": ("银灰", "#BCC0C6", 3, True), "wine": ("酒红", "#6E2430", 1, True),
    "mistblue": ("雾蓝", "#5B7FA6", 1, True), "neonpink": ("荧光粉", "#E86AA6", 0, True),
}
WEIGHTS = dict(face=0.18, eyes=0.22, nose=0.12, mouth=0.10, brows=0.08, hair=0.16, skin=0.14)
NAMES = dict(face="脸型", eyes="眼睛", nose="鼻子", mouth="嘴巴", brows="眉毛", hair="发型", skin="皮肤")

# surgery price list (wan yuan) — the user's categories
PRICES = {"瘦脸": 15, "美白嫩肤": 3, "造型": 0.5, "染发": 0.3, "双眼皮": 2, "眼综合": 8,
          "增高鼻梁": 4, "缩鼻翼": 3, "鼻综合": 10, "微笑唇": 2, "丰唇": 2, "修眉": 0.3}


def clamp(v, lo=0, hi=100): return max(lo, min(hi, v))


def lum(hexc):
    r, g, b = (int(hexc[i:i + 2], 16) / 255 for i in (1, 3, 5))
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def darken(hexc, f):
    r, g, b = (int(hexc[i:i + 2], 16) for i in (1, 3, 5))
    return "#%02X%02X%02X" % tuple(int(c * f) for c in (r, g, b))


def mix(a, b, t):
    ca = [int(a[i:i + 2], 16) for i in (1, 3, 5)]; cb = [int(b[i:i + 2], 16) for i in (1, 3, 5)]
    return "#%02X%02X%02X" % tuple(int(x + (y - x) * t) for x, y in zip(ca, cb))


# ------------------------------------------------------------------ scoring
def part_scores(f):
    eye = EYE_SHAPES[f["eye"]]
    s = {}
    s["face"] = FACES[f["face"]]["score"]
    s["eyes"] = clamp(58 + eye["bonus"] + EYE_LIDS[f["lid"]][1] + EYE_SIZES[f["esize"]][2])
    s["nose"] = clamp(62 + NOSE_BRIDGE[f["bridge"]][1] + NOSE_WING[f["wing"]][2])
    s["mouth"] = clamp(62 + LIP_FULL[f["lips"]][3] + LIP_CORNER[f["corner"]][2] + LIP_WIDTH[f["mwidth"]][2])
    s["brows"] = BROWS[f["brow"]]["score"]
    s["hair"] = clamp(HAIRS[f["hair"]]["score"] + HAIR_COLORS[f["hcolor"]][2])
    s["skin"] = COMPLEXION[f["complexion"]][1]
    return s


def harmony(f):
    """List of (points, reason). Every rule reads something visible in the picture."""
    out = []
    fc, hr = f["face"], f["hair"]
    # 1 style coherence (soft vs sharp) over face, brows, eyes, nose, hair
    vals = [FACES[fc]["sharp"], BROWS[f["brow"]]["sharp"], EYE_SHAPES[f["eye"]]["sharp"], NOSE_BRIDGE[f["bridge"]][2], HAIRS[hr]["sharp"]]
    m = sum(vals) / len(vals)
    sd = math.sqrt(sum((v - m) ** 2 for v in vals) / len(vals))
    pts = round(6 - 18 * sd)
    pts = max(-9, min(6, pts))
    if pts >= 3: out.append((pts, "五官风格统一（%s）" % ("偏硬朗" if m > 0.25 else "偏柔和" if m < -0.25 else "中性")))
    elif pts <= -2: out.append((pts, "五官风格打架（有的硬朗、有的软萌）"))
    elif pts != 0: out.append((pts, "五官风格基本统一"))
    # 2 face x hair
    rules = {("long", "slick"): (-6, "长脸配背头，额头全露，脸显得更长"), ("long", "fringe"): (4, "长脸配刘海，遮住额头，比例变好"),
             ("long", "middle"): (2, "长脸配中分，两侧有量感"), ("round", "bowl"): (-6, "圆脸配锅盖头，脸更圆更显小孩气"),
             ("round", "middle"): (3, "圆脸配中分，竖向线条拉长脸型"), ("round", "slick"): (3, "圆脸配背头，头顶加高显脸小"),
             ("wide", "middle"): (3, "宽脸配中分，遮住两侧"), ("wide", "buzz"): (-5, "宽脸配寸头，脸部面积全暴露"),
             ("square", "buzz"): (-3, "方脸配寸头，棱角太硬"), ("square", "fringe"): (3, "方脸配碎发，柔化棱角"),
             ("diamond", "fringe"): (3, "菱形脸配碎发，补足额头宽度")}
    if (fc, hr) in rules: out.append(rules[(fc, hr)])
    # 3 hair color x skin / style
    hc = HAIR_COLORS[f["hcolor"]]
    skin_hex = SKIN_TONES[f["tone"]][1]
    contrast = abs(lum(hc[1]) - lum(skin_hex))
    if contrast < 0.18: out.append((-4, "发色和肤色太接近，整张脸糊成一片"))
    if hc[3] and HAIRS[hr]["trendy"]: out.append((2, "潮色配潮流发型"))
    if hc[3] and not HAIRS[hr]["trendy"]: out.append((-5, "%s配%s，有点杀马特" % (hc[0], HAIRS[hr]["name"])))
    if f["hcolor"] == "neonpink" and f["complexion"] == "rough": out.append((-3, "荧光色把暗沉皮肤衬得更差"))
    # 4 proportions
    if f["esize"] == "small" and fc in ("wide", "round", "square"): out.append((-4, "大脸配小眼睛，五官显得挤在中间"))
    if f["esize"] == "large" and fc in ("v", "oval", "diamond"): out.append((2, "小脸大眼，比例舒服"))
    if f["wing"] == "wide" and f["mwidth"] == "narrow": out.append((-3, "鼻翼比嘴还宽，下半张脸失衡"))
    if f["brow"] in ("sword", "bushy") and f["eye"] in ("round",) and f["esize"] == "large": out.append((-2, "粗硬的眉压着圆圆的大眼，表情凶萌混杂"))
    if f["corner"] == "smile" and f["eye"] in ("peach", "round", "almond"): out.append((2, "笑眼配微笑唇，有亲和力"))
    return out


def looks(f):
    s = part_scores(f)
    base = sum(WEIGHTS[k] * v for k, v in s.items())
    hs = harmony(f)
    h = sum(p for p, _ in hs)
    h = max(-15, min(12, h))
    return s, base, hs, h, clamp(round(base + h))


# ------------------------------------------------------------------ drawing
def catmull(points, closed=True, t=0.5):
    n = len(points)
    d = "M %.1f %.1f " % points[0]
    rng = range(n) if closed else range(n - 1)
    for i in rng:
        p0 = points[(i - 1) % n]; p1 = points[i]; p2 = points[(i + 1) % n]; p3 = points[(i + 2) % n]
        c1 = (p1[0] + (p2[0] - p0[0]) * t / 3, p1[1] + (p2[1] - p0[1]) * t / 3)
        c2 = (p2[0] - (p3[0] - p1[0]) * t / 3, p2[1] - (p3[1] - p1[1]) * t / 3)
        d += "C %.1f %.1f %.1f %.1f %.1f %.1f " % (c1 + c2 + p2)
    return d + ("Z" if closed else "")


def head_points(fc):
    F = FACES[fc]
    right = [(CX + F["tW"] * 0.72, F["top"] + 7), (CX + F["tW"], 92), (CX + F["cW"], 138), (CX + F["jW"], 180),
             (CX + F["chW"], F["chin"] - 5)]
    left = [(2 * CX - x, y) for x, y in reversed(right)]
    return [(CX, F["top"])] + right + [(CX, F["chin"])] + left


def mirror(d_points):
    return [(2 * CX - x, y) for x, y in d_points]


def draw_hair_back(f, col):
    F = FACES[f["face"]]; hr = f["hair"]; t = F["top"]
    if hr == "unkempt":
        pts = [(CX, t - 16), (CX + F["tW"] + 14, t + 10), (CX + F["cW"] + 16, 120), (CX + F["cW"] + 20, 165), (CX + F["cW"] + 6, 182),
               (CX - F["cW"] - 6, 182), (CX - F["cW"] - 20, 165), (CX - F["cW"] - 16, 120), (CX - F["tW"] - 14, t + 10)]
        return '<path d="%s" fill="%s"/>' % (catmull(pts), col)
    if hr in ("middle", "fringe"):
        pts = [(CX, t - 12), (CX + F["tW"] + 9, t + 8), (CX + F["cW"] + 7, 118), (CX + F["cW"] + 3, 132),
               (CX - F["cW"] - 3, 132), (CX - F["cW"] - 7, 118), (CX - F["tW"] - 9, t + 8)]
        return '<path d="%s" fill="%s"/>' % (catmull(pts), col)
    return ""


def draw_hair_front(f, col):
    F = FACES[f["face"]]; hr = f["hair"]; t = F["top"]; tw = F["tW"]
    hi = mix(col, "#FFFFFF", 0.25)
    if hr == "buzz":
        pts = [(CX, t - 2), (CX + tw * 0.8, t + 5), (CX + tw + 2, 88), (CX + tw - 4, 96), (CX + tw * 0.55, 80), (CX, 77),
               (CX - tw * 0.55, 80), (CX - tw + 4, 96), (CX - tw - 2, 88), (CX - tw * 0.8, t + 5)]
        return '<path d="%s" fill="%s" opacity="0.85"/>' % (catmull(pts), col)
    if hr == "crew":
        pts = [(CX, t - 13), (CX + tw * 0.85, t - 4), (CX + tw + 4, 86), (CX + tw - 3, 100), (CX + tw * 0.6, 84), (CX + 8, 80),
               (CX - tw * 0.6, 83), (CX - tw + 3, 100), (CX - tw - 4, 86), (CX - tw * 0.85, t - 4)]
        return '<path d="%s" fill="%s"/><path d="M %d %d q 14 -8 30 -4" stroke="%s" stroke-width="3" fill="none" opacity=".6"/>' % (
            catmull(pts), col, CX - 20, t - 2, hi)
    if hr == "fringe":
        pts = [(CX, t - 15), (CX + tw * 0.9, t - 6), (CX + tw + 6, 90), (CX + tw + 2, 112), (CX + tw - 6, 104), (CX + tw * 0.62, 108),
               (CX + tw * 0.42, 100), (CX + tw * 0.2, 109), (CX, 101), (CX - tw * 0.22, 110), (CX - tw * 0.45, 100), (CX - tw * 0.65, 108),
               (CX - tw + 6, 103), (CX - tw - 2, 112), (CX - tw - 6, 90), (CX - tw * 0.9, t - 6)]
        return '<path d="%s" fill="%s"/><path d="M %d %d q 16 -10 34 -6" stroke="%s" stroke-width="3" fill="none" opacity=".55"/>' % (
            catmull(pts, t=0.35), col, CX - 22, t, hi)
    if hr == "middle":
        r = [(CX + 2, t - 12), (CX + tw * 0.9, t - 4), (CX + tw + 7, 92), (CX + tw + 4, 120), (CX + tw - 5, 108), (CX + tw * 0.5, 90), (CX + 3, 80)]
        l = mirror(r)
        return '<path d="%s" fill="%s"/><path d="%s" fill="%s"/>' % (catmull(r), col, catmull(l), col)
    if hr == "slick":
        pts = [(CX, t - 24), (CX + tw * 0.9, t - 13), (CX + tw + 4, 80), (CX + tw - 1, 98), (CX + tw * 0.55, 74), (CX, 70),
               (CX - tw * 0.55, 74), (CX - tw + 1, 98), (CX - tw - 4, 80), (CX - tw * 0.9, t - 13)]
        return ('<path d="%s" fill="%s"/>' % (catmull(pts), col) +
                ''.join('<path d="M %d %d q 14 -14 34 -12" stroke="%s" stroke-width="2.2" fill="none" opacity=".55"/>' % (CX - 30 + 14 * i, t - 6 + 4 * i, hi) for i in range(3)))
    if hr == "bowl":
        pts = [(CX, t - 12), (CX + tw + 4, t + 6), (CX + tw + 8, 96), (CX + tw + 6, 104), (CX - tw - 6, 104), (CX - tw - 8, 96), (CX - tw - 4, t + 6)]
        return '<path d="%s" fill="%s"/>' % (catmull(pts, t=0.3), col)
    if hr == "unkempt":
        pts = [(CX, t - 17), (CX + tw * 0.9, t - 6), (CX + tw + 10, 96), (CX + tw + 4, 116), (CX + tw * 0.5, 96), (CX + tw * 0.25, 108),
               (CX, 94), (CX - tw * 0.3, 110), (CX - tw * 0.55, 95), (CX - tw - 4, 116), (CX - tw - 10, 96), (CX - tw * 0.9, t - 6)]
        spikes = ''.join('<path d="M %d %d l %d %d" stroke="%s" stroke-width="3" stroke-linecap="round"/>' % (x, y, dx, dy, col)
                         for x, y, dx, dy in [(CX - 40, t + 2, -12, -10), (CX + 38, t, 14, -9), (CX - 10, t - 14, -4, -12), (CX + 14, t - 14, 6, -11)])
        return '<path d="%s" fill="%s"/>' % (catmull(pts, t=0.35), col) + spikes
    if hr == "thinning":
        side = [(CX + tw - 2, 86), (CX + tw + 5, 100), (CX + tw + 3, 122), (CX + tw - 3, 120), (CX + tw - 5, 100)]
        strands = ''.join('<path d="M %d %d q %d -8 %d -2" stroke="%s" stroke-width="1.3" fill="none" opacity=".7"/>' % (CX - 18 + 9 * i, t + 12, 4, 10, col) for i in range(4))
        return '<path d="%s" fill="%s"/><path d="%s" fill="%s"/>%s' % (catmull(side), col, catmull(mirror(side)), col, strands)
    return ""


def eye_svg(cx, cy, f, side, col_iris="#3A2A22"):
    e = EYE_SHAPES[f["eye"]]; s = EYE_SIZES[f["esize"]][1]
    w, h = e["w"] * s * 1.35, e["h"] * s * 1.35
    tilt = e["tilt"] * (1 if side > 0 else -1)
    lid = f["lid"]
    up = h * (0.95 if lid != "single" else 0.75)
    d_white = "M %.1f %.1f Q %.1f %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f Z" % (
        cx - w / 2, cy, cx, cy - up * 1.25, cx + w / 2, cy, cx, cy + h * 0.9, cx - w / 2, cy)
    r_iris = min(h * 0.62, w * 0.3) + 1.2
    iris_y = cy + (0.8 if lid == "single" else 0)
    g = ['<g transform="rotate(%.1f %.1f %.1f)">' % (-tilt, cx, cy)]
    clip = "clip%d_%d" % (int(cx * 10), int(cy))
    g.append('<clipPath id="%s"><path d="%s"/></clipPath>' % (clip, d_white))
    g.append('<path d="%s" fill="#FBFBF8"/>' % d_white)
    g.append('<g clip-path="url(#%s)"><circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s"/><circle cx="%.1f" cy="%.1f" r="%.1f" fill="#120D0B"/>'
             '<circle cx="%.1f" cy="%.1f" r="%.1f" fill="#fff" opacity=".9"/></g>' % (
                 clip, cx, iris_y, r_iris, col_iris, cx, iris_y, r_iris * 0.5, cx + r_iris * 0.35, iris_y - r_iris * 0.4, max(1.1, r_iris * 0.28)))
    g.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="#1A1312" stroke-width="%.1f" fill="none" stroke-linecap="round"/>' % (
        cx - w / 2 - 0.5, cy + 0.3, cx, cy - up * 1.25, cx + w / 2 + 0.5, cy - 0.2, 2.4 if lid == "single" else 2.0))
    if lid == "double":
        g.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="#7A4E3E" stroke-width="1.1" fill="none" opacity=".75"/>' % (
            cx - w / 2 + 2, cy - 2.5, cx, cy - up * 1.25 - 4.2, cx + w / 2, cy - 2.8))
    elif lid == "inner":
        g.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="#7A4E3E" stroke-width="1" fill="none" opacity=".6"/>' % (
            cx, cy - up * 1.25 - 2.5, cx + w * 0.3, cy - up * 1.1 - 2.8, cx + w / 2, cy - 2))
    g.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="#8A5A48" stroke-width=".8" fill="none" opacity=".5"/>' % (
        cx - w / 2 + 2, cy + 1.5, cx, cy + h * 0.95, cx + w / 2 - 1, cy + 1.2))
    g.append("</g>")
    if side < 0:  # mirror the left eye's crease / tilt handled by rotation sign
        pass
    return "".join(g)


def brow_svg(cx, cy, f, side, col):
    b = f["brow"]; sgn = side
    # inner (toward nose) -> outer points, top & bottom lines
    shapes = {
        "sword":    ([(-12, 1), (0, -3), (13, -7)], [(13, -5), (0, 0), (-12, 4)], 1.0),
        "straight": ([(-12, 0), (0, -2), (13, -1)], [(13, 1), (0, 1.5), (-12, 3.5)], 1.0),
        "arched":   ([(-12, 1), (2, -5), (13, 1)], [(13, 2.5), (2, -2.5), (-12, 3)], 1.0),
        "bushy":    ([(-12, -1), (0, -4), (14, -3)], [(14, 2), (0, 2.5), (-12, 4.5)], 1.0),
        "sparse":   ([(-10, 0), (0, -2), (11, -1)], [(11, 0), (0, -0.5), (-10, 1.5)], 0.45),
        "droopy":   ([(-12, -4), (0, -2), (13, 4)], [(13, 6), (0, 0.5), (-12, -1)], 1.0),
        "messy":    ([(-18, 1), (-6, -4), (2, -2), (13, -5)], [(13, 1), (2, 3), (-6, 2), (-18, 5)], 1.0),
    }
    top, bot, op = shapes[b]
    pts = [(cx + sgn * x, cy + y) for x, y in top + bot]
    d = "M " + " L ".join("%.1f %.1f" % p for p in pts) + " Z"
    extra = ""
    if b == "messy":
        extra = ''.join('<path d="M %.1f %.1f l %.1f %.1f" stroke="%s" stroke-width="1.2"/>' % (cx + sgn * x, cy + y, sgn * 2, -3, col)
                        for x, y in [(-14, -1), (-4, -3), (6, -4), (10, -6)])
    return '<path d="%s" fill="%s" opacity="%.2f" stroke="%s" stroke-width="1.2" stroke-linejoin="round"/>%s' % (d, col, op, col, extra)


def portrait(f, jersey="#3B6FD8"):
    F = FACES[f["face"]]
    skin = SKIN_TONES[f["tone"]][1]
    shade = darken(skin, 0.86)
    hcol = HAIR_COLORS[f["hcolor"]][1]
    brow_col = mix(hcol, "#1E1B1B", 0.55) if f["hcolor"] in ("neonpink", "mistblue", "silver") else darken(hcol, 0.9)
    o = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d">' % (W, H, W, H)]
    o.append('<defs><linearGradient id="bg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#DDEFFF"/><stop offset="1" stop-color="#BFE3D2"/></linearGradient></defs>')
    o.append('<rect width="%d" height="%d" rx="18" fill="url(#bg)"/>' % (W, H))
    o.append(draw_hair_back(f, hcol))
    # neck + jersey
    o.append('<path d="M %d %d L %d 250 L %d 250 L %d %d Z" fill="%s"/>' % (CX - 22, F["chin"] - 30, CX - 24, CX + 24, CX + 22, F["chin"] - 30, shade))
    o.append('<path d="M 14 %d C 24 246, 70 236, 96 232 Q %d 248 144 232 C 170 236, 216 246, 226 %d Z" fill="%s"/>' % (H, CX, H, jersey))
    o.append('<path d="M 96 232 Q %d 250 144 232" stroke="%s" stroke-width="4" fill="none"/>' % (CX, darken(jersey, 0.7)))
    o.append('<ellipse cx="%d" cy="%d" rx="22" ry="6" fill="%s" opacity=".22"/>' % (CX, F["chin"] + 1, darken(skin, 0.6)))
    # ears
    for sgn in (1, -1):
        o.append('<ellipse cx="%.1f" cy="138" rx="9" ry="15" fill="%s"/>' % (CX + sgn * (F["cW"] + 1), shade))
    # head
    o.append('<path d="%s" fill="%s"/>' % (catmull(head_points(f["face"])), skin))
    # complexion
    cpx = f["complexion"]
    if cpx == "clear":
        o.append('<ellipse cx="%d" cy="74" rx="18" ry="7" fill="#fff" opacity=".22"/>' % CX)
        for sgn in (1, -1):
            o.append('<ellipse cx="%d" cy="152" rx="11" ry="6" fill="#F08A8A" opacity=".18"/>' % (CX + sgn * 30))
            o.append('<ellipse cx="%d" cy="142" rx="8" ry="4" fill="#fff" opacity=".2"/>' % (CX + sgn * 30))
    elif cpx == "rough":
        o.append('<path d="%s" fill="#6B6A55" opacity=".16"/>' % catmull(head_points(f["face"])))
        for x, y in [(CX - 34, 150), (CX - 28, 158), (CX + 30, 152), (CX + 37, 160), (CX - 8, 82), (CX + 24, 166), (CX - 38, 166)]:
            o.append('<circle cx="%d" cy="%d" r="1.6" fill="%s" opacity=".7"/>' % (x, y, darken(skin, 0.6)))
        for sgn in (1, -1):
            o.append('<path d="M %d 146 q 6 3 12 0" stroke="%s" stroke-width="1" fill="none" opacity=".5"/>' % (CX + sgn * 16 - 6, darken(skin, 0.6)))
    # brows / eyes
    ey = 132
    for sgn in (1, -1):
        o.append(brow_svg(CX + sgn * 26, 110, f, sgn, brow_col))
        o.append(eye_svg(CX + sgn * 25, ey, f, sgn))
    # nose
    br = f["bridge"]; wing = NOSE_WING[f["wing"]][1]
    blen = {"low": 6, "mid": 13, "high": 20}[br]
    nb = 162
    o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="1.6" fill="none" opacity="%.2f"/>' % (
        CX - 5, nb - 8 - blen, CX - 7, nb - 10, CX - wing + 2, nb - 3, darken(skin, 0.7), 0.35 + blen / 50))
    if br == "high":
        o.append('<path d="M %d %d L %d %d" stroke="#fff" stroke-width="2.4" opacity=".28" stroke-linecap="round"/>' % (CX + 1, nb - 26, CX + 1, nb - 8))
    o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="1.6" fill="none"/>' % (
        CX - wing, nb - 4, CX - wing - 2.5, nb + 3, CX - wing * 0.45, nb + 2.5, CX, nb + 6, CX + wing * 0.45, nb + 2.5,
        CX + wing + 2.5, nb + 3, CX + wing, nb - 4, darken(skin, 0.62)))
    for sgn in (1, -1):
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="1.6" fill="%s" opacity=".7"/>' % (CX + sgn * wing * 0.48, nb + 2.2, max(2.2, wing * 0.22), darken(skin, 0.45)))
    # mouth
    up, lo, _ = LIP_FULL[f["lips"]][1:4]
    dy = LIP_CORNER[f["corner"]][1]
    mw = LIP_WIDTH[f["mwidth"]][1] * 1.15
    my = nb + 18 + (F["chin"] - 212) * 0.35
    lip = mix(darken(skin, 0.85), "#C2575A", 0.45)
    o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f Z" fill="%s"/>' % (
        CX - mw, my + dy, CX - mw * 0.4, my - up - 0.5, CX, my - up * 0.6, CX + mw * 0.4, my - up - 0.5, CX + mw, my + dy, CX, my + 0.5, CX - mw, my + dy, lip))
    o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f Z" fill="%s"/>' % (CX - mw + 1.5, my + dy, CX, my + lo * 1.9, CX + mw - 1.5, my + dy, darken(lip, 0.95)))
    o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="1.4" fill="none" stroke-linecap="round"/>' % (
        CX - mw, my + dy, CX, my + 1.4 - dy * 0.3, CX + mw, my + dy, darken(lip, 0.55)))
    o.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="1.2" fill="#fff" opacity=".22"/>' % (CX, my + lo * 0.8, mw * 0.35))
    o.append(draw_hair_front(f, hcol))
    o.append("</svg>")
    return "".join(o)


# ------------------------------------------------------------------ surgery
def surgery(before, after):
    ops = []
    if before["face"] != after["face"]: ops.append("瘦脸")
    if before["complexion"] != after["complexion"] or before["tone"] != after["tone"]: ops.append("美白嫩肤")
    if before["hair"] != after["hair"]: ops.append("造型")
    if before["hcolor"] != after["hcolor"]: ops.append("染发")
    eye_changes = [k for k in ("lid", "eye", "esize") if before[k] != after[k]]
    if eye_changes == ["lid"]: ops.append("双眼皮")
    elif len(eye_changes) >= 2 or eye_changes: ops.append("眼综合")
    nose_changes = [k for k in ("bridge", "wing") if before[k] != after[k]]
    if nose_changes == ["bridge"]: ops.append("增高鼻梁")
    elif nose_changes == ["wing"]: ops.append("缩鼻翼")
    elif len(nose_changes) >= 2: ops.append("鼻综合")
    if before["corner"] != after["corner"]: ops.append("微笑唇")
    if before["lips"] != after["lips"]: ops.append("丰唇")
    if before["brow"] != after["brow"]: ops.append("修眉")
    return ops, sum(PRICES[o] for o in ops)


def F(**kw):
    base = dict(face="oval", tone="light", complexion="normal", brow="straight", eye="almond", lid="inner", esize="mid",
                bridge="mid", wing="mid", lips="mid", corner="flat", mwidth="mid", hair="crew", hcolor="black")
    base.update(kw)
    return base


EXAMPLES = [
    ("顶级帅哥", F(face="v", tone="fair", complexion="clear", brow="straight", eye="almond", lid="double", esize="large", bridge="high", wing="narrow", lips="mid", corner="smile", hair="middle", hcolor="darkbrown")),
    ("阳光少年", F(face="oval", complexion="clear", brow="straight", eye="peach", lid="double", esize="large", corner="smile", hair="fringe", hcolor="chestnut")),
    ("冷峻单眼皮", F(face="square", tone="medium", brow="sword", eye="phoenix", lid="single", bridge="high", wing="narrow", lips="thin", hair="slick")),
    ("深肤色型男", F(face="diamond", tone="deep", complexion="clear", brow="sword", eye="almond", lid="double", esize="large", bridge="high", wing="mid", lips="full", corner="smile", hair="buzz")),
    ("普通路人", F(face="round", brow="straight", eye="almond", lid="inner", hair="crew")),
    ("部件都不错但不协调", F(face="v", tone="fair", complexion="clear", brow="sword", eye="round", lid="double", esize="large", bridge="high", wing="narrow", hair="fringe", hcolor="flaxen")),
    ("部件一般但很协调（软萌）", F(face="round", tone="light", brow="arched", eye="round", lid="single", esize="mid", bridge="low", lips="full", corner="smile", hair="fringe", hcolor="chestnut")),
    ("长脸配背头", F(face="long", complexion="clear", brow="sword", eye="almond", lid="double", bridge="high", wing="narrow", hair="slick")),
    ("锅盖宅男", F(face="round", brow="sparse", eye="narrow", lid="single", esize="mid", bridge="low", corner="flat", hair="bowl")),
    ("杀马特", F(face="long", complexion="rough", brow="droopy", eye="droopy", lid="single", esize="small", wing="wide", lips="thin", hair="unkempt", hcolor="neonpink")),
    ("真·丑", F(face="wide", tone="light", complexion="rough", brow="messy", eye="narrow", lid="single", esize="small", bridge="low", wing="wide", lips="thin", corner="down", mwidth="narrow", hair="thinning")),
]
BEFORE_AFTER = ("普通路人 → 整容后", F(face="round", brow="straight", eye="almond", lid="inner", hair="crew"),
                F(face="round", brow="sword", eye="almond", lid="double", esize="large", bridge="high", wing="narrow", corner="smile", hair="middle", hcolor="darkbrown", complexion="clear"))


def card(title, f, extra=""):
    s, base, hs, h, total = looks(f)
    desc = "，".join([FACES[f["face"]]["name"], SKIN_TONES[f["tone"]][0] + "/" + COMPLEXION[f["complexion"]][0], BROWS[f["brow"]]["name"],
                     EYE_SIZES[f["esize"]][0] + EYE_SHAPES[f["eye"]]["name"] + "·" + EYE_LIDS[f["lid"]][0],
                     NOSE_BRIDGE[f["bridge"]][0] + "·" + NOSE_WING[f["wing"]][0], LIP_FULL[f["lips"]][0] + "·" + LIP_CORNER[f["corner"]][0],
                     HAIR_COLORS[f["hcolor"]][0] + HAIRS[f["hair"]]["name"]])
    rows = "".join("<tr><td>%s</td><td>%d</td></tr>" % (NAMES[k], round(v)) for k, v in s.items())
    hrows = "".join('<li class="%s">%+d %s</li>' % ("pos" if p > 0 else "neg", p, html.escape(r)) for p, r in hs) or "<li>无</li>"
    return ('<div class="card"><h3>%s <span class="total">颜值 %d</span></h3>%s<p class="desc">%s</p>'
            '<div class="cols"><table>%s<tr class="sum"><td>部位加权</td><td>%.1f</td></tr></table>'
            '<div><b>相性 %+d</b><ul>%s</ul></div></div>%s</div>' % (html.escape(title), total, portrait(f), html.escape(desc), rows, base, h, hrows, extra))


def main():
    cards = [card(t, f) for t, f in EXAMPLES]
    t, b, a = BEFORE_AFTER
    ops, cost = surgery(b, a)
    lb, la = looks(b)[4], looks(a)[4]
    cards.append(card(t.split(" → ")[0] + "（整容前）", b))
    cards.append(card("整容后", a, '<p class="ops">项目：%s<br>费用 %.1f 万，颜值 %d → %d</p>' % ("、".join(ops), cost, lb, la)))
    price = "".join("<li>%s %s 万</li>" % (k, v) for k, v in PRICES.items())
    doc = """<!doctype html><meta charset="utf-8"><title>捏脸打分原型</title>
<style>body{font-family:-apple-system,"PingFang SC",sans-serif;background:#F3F7FB;margin:24px;color:#23313F}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(300px,1fr));gap:18px}
.card{background:#fff;border-radius:18px;padding:14px;box-shadow:0 2px 10px rgba(30,60,90,.12)}
h3{margin:0 0 8px;font-size:16px;display:flex;justify-content:space-between}.total{color:#2E9E5B}
.desc{font-size:12px;color:#5B6B7B}.cols{display:flex;gap:12px;font-size:12px}table td{padding:1px 8px 1px 0}
.sum td{border-top:1px solid #ddd;font-weight:600}ul{margin:4px 0;padding-left:16px}.pos{color:#2E9E5B}.neg{color:#D0473A}
.ops{background:#FFF6E0;border-radius:10px;padding:8px;font-size:13px}</style>
<h1>捏脸打分原型</h1><p>颜值 = Σ 部位分 × 权重（脸型 18%%、眼睛 22%%、鼻子 12%%、嘴巴 10%%、眉毛 8%%、发型 16%%、皮肤 14%%）+ 相性（−15～+12）。肤色深浅不计分，皮肤只看肤质。</p>
<div class="grid">%s</div><h2>整容价目（万元）</h2><ul>%s</ul>""" % ("".join(cards), price)
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "gallery.html")
    open(out, "w", encoding="utf-8").write(doc)
    for t, f in EXAMPLES:
        s, base, hs, h, total = looks(f)
        print("%-14s base %5.1f harmony %+3d -> %3d" % (t, base, h, total))
    print("before/after", lb, la, ops, cost)
    print(out)


if __name__ == "__main__":
    main()
