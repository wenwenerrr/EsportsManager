"""
Semi-realistic redraw (attempt 2 of the art route): same part parameters and scores as faces.py, painted with soft
blurred shading, hair/brow strands and gradients. Writes realistic.html. Run: python3 realistic.py
"""
import math, os, random, html
import faces as P

W, H, CX = 300, 360, 150
S = 1.25  # scale from faces.py coordinates (240 wide) to this canvas


def sc(v): return v * S


def hexrgb(h): return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def rgbhex(c): return "#%02X%02X%02X" % tuple(max(0, min(255, int(x))) for x in c)


def tint(h, f):  # f<1 darker, >1 lighter (towards white)
    r = hexrgb(h)
    if f <= 1: return rgbhex([x * f for x in r])
    return rgbhex([x + (255 - x) * (f - 1) for x in r])


def warm_shadow(h, f):  # darker and a little redder: skin shadows are warm
    r, g, b = hexrgb(h)
    return rgbhex((r * f * 1.02, g * f * 0.93, b * f * 0.9))


def head_pts(fc):
    F = P.FACES[fc]
    top, chin = sc(F["top"]) + 6, sc(F["chin"]) - 8
    tW, cW, jW, chW = sc(F["tW"]) * 0.92, sc(F["cW"]) * 0.9, sc(F["jW"]) * 0.92, sc(F["chW"]) * 0.95
    y_t, y_c, y_j = top + (chin - top) * 0.3, top + (chin - top) * 0.55, top + (chin - top) * 0.8
    right = [(CX + tW * 0.7, top + 8), (CX + tW, y_t), (CX + cW, y_c), (CX + jW, y_j), (CX + chW, chin - 6)]
    left = [(2 * CX - x, y) for x, y in reversed(right)]
    return [(CX, top)] + right + [(CX, chin)] + left, dict(top=top, chin=chin, tW=tW, cW=cW, jW=jW, chW=chW, y_c=y_c, y_j=y_j)


def geom(fc):
    pts, g = head_pts(fc)
    hgt = g["chin"] - g["top"]
    g["eye_y"] = g["top"] + hgt * 0.50
    g["brow_y"] = g["eye_y"] - hgt * 0.085
    g["nose_y"] = g["top"] + hgt * 0.715
    g["mouth_y"] = g["nose_y"] + (g["chin"] - g["nose_y"]) * 0.38
    g["eye_dx"] = g["cW"] * 0.43
    g["pts"] = pts
    return g


def strands(rng, n, x0, x1, ytop, yfun, col, w=(0.6, 1.4), op=(0.25, 0.6), curl=6, length=(18, 40)):
    out = []
    for _ in range(n):
        x = rng.uniform(x0, x1)
        y = yfun(x) + rng.uniform(-2, 2)
        L = rng.uniform(*length)
        ang = rng.uniform(-0.5, 0.5)
        dx, dy = math.sin(ang) * L, -math.cos(ang) * L
        out.append('<path d="M %.1f %.1f q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="%.2f" fill="none" opacity="%.2f" stroke-linecap="round"/>' % (
            x, y, dx * 0.5 + rng.uniform(-curl, curl), dy * 0.5, dx, dy, col, rng.uniform(*w), rng.uniform(*op)))
    return "".join(out)


def hair_shape(f, g):
    """Front hair outline points (closed) per style; None = no front mass."""
    hr = f["hair"]; t = g["top"]; tw = g["tW"]
    ey = g["brow_y"]
    if hr == "buzz":
        return [(CX, t - 3), (CX + tw * 0.85, t + 6), (CX + tw + 2, t + 40), (CX + tw - 3, t + 52), (CX + tw * 0.6, t + 30), (CX, t + 26),
                (CX - tw * 0.6, t + 30), (CX - tw + 3, t + 52), (CX - tw - 2, t + 40), (CX - tw * 0.85, t + 6)], 0.85
    if hr == "crew":
        return [(CX, t - 16), (CX + tw * 0.9, t - 6), (CX + tw + 5, t + 38), (CX + tw - 2, t + 60), (CX + tw * 0.6, t + 32), (CX + 10, t + 27),
                (CX - tw * 0.6, t + 31), (CX - tw + 2, t + 60), (CX - tw - 5, t + 38), (CX - tw * 0.9, t - 6)], 1
    if hr == "fringe":
        return [(CX, t - 19), (CX + tw * 0.95, t - 8), (CX + tw + 7, t + 42), (CX + tw + 3, ey - 6), (CX + tw - 8, ey - 14), (CX + tw * 0.6, ey - 8),
                (CX + tw * 0.35, ey - 16), (CX + tw * 0.12, ey - 7), (CX - tw * 0.1, ey - 15), (CX - tw * 0.35, ey - 6), (CX - tw * 0.62, ey - 15),
                (CX - tw + 8, ey - 9), (CX - tw - 3, ey - 4), (CX - tw - 7, t + 42), (CX - tw * 0.95, t - 8)], 1
    if hr == "middle":
        return None, 1
    if hr == "slick":
        return [(CX, t - 30), (CX + tw * 0.95, t - 16), (CX + tw + 4, t + 30), (CX + tw - 1, t + 54), (CX + tw * 0.55, t + 22), (CX, t + 17),
                (CX - tw * 0.55, t + 22), (CX - tw + 1, t + 54), (CX - tw - 4, t + 30), (CX - tw * 0.95, t - 16)], 1
    if hr == "bowl":
        return [(CX, t - 15), (CX + tw + 6, t + 8), (CX + tw + 10, ey - 8), (CX + tw + 8, ey + 2), (CX - tw - 8, ey + 2), (CX - tw - 10, ey - 8),
                (CX - tw - 6, t + 8)], 1
    if hr == "unkempt":
        return [(CX, t - 22), (CX + tw, t - 8), (CX + tw + 14, t + 50), (CX + tw + 8, ey + 6), (CX + tw * 0.5, ey - 18), (CX + tw * 0.2, ey - 4),
                (CX, ey - 20), (CX - tw * 0.3, ey - 2), (CX - tw * 0.55, ey - 18), (CX - tw - 8, ey + 6), (CX - tw - 14, t + 50), (CX - tw, t - 8)], 1
    if hr == "thinning":
        return None, 1
    return None, 1


def portrait(f, jersey="#2F5FC4", seed=1):
    rng = random.Random(seed)
    g = geom(f["face"])
    skin = P.SKIN_TONES[f["tone"]][1]
    sh1, sh2 = warm_shadow(skin, 0.86), warm_shadow(skin, 0.72)
    hl = tint(skin, 1.25)
    hcol = P.HAIR_COLORS[f["hcolor"]][1]
    hdark, hlight = tint(hcol, 0.65), tint(hcol, 1.35 if P.lum(hcol) < 0.3 else 1.12)
    brow_col = tint(hcol, 0.8) if f["hcolor"] in ("black", "darkbrown", "chestnut", "wine") else "#3A2C26"
    o = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="%d" height="%d">' % (W, H, W, H)]
    o.append('<defs>'
             '<filter id="b2" x="-50%%" y="-50%%" width="200%%" height="200%%"><feGaussianBlur stdDeviation="2"/></filter>'
             '<filter id="b4" x="-50%%" y="-50%%" width="200%%" height="200%%"><feGaussianBlur stdDeviation="4"/></filter>'
             '<filter id="b8" x="-50%%" y="-50%%" width="200%%" height="200%%"><feGaussianBlur stdDeviation="8"/></filter>'
             '<filter id="b1"><feGaussianBlur stdDeviation="0.8"/></filter>'
             '<radialGradient id="bg" cx="0.5" cy="0.35" r="0.8"><stop offset="0" stop-color="#F4F1EC"/><stop offset="1" stop-color="#C9D3DA"/></radialGradient>'
             '<radialGradient id="faceShade" cx="0.5" cy="0.45" r="0.62"><stop offset="0.55" stop-color="%s" stop-opacity="0"/><stop offset="1" stop-color="%s" stop-opacity="0.55"/></radialGradient>'
             '<linearGradient id="neck" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="%s"/><stop offset="0.35" stop-color="%s"/></linearGradient>'
             '<linearGradient id="jersey" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="%s"/><stop offset="1" stop-color="%s"/></linearGradient>'
             '<linearGradient id="hairG" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="%s"/><stop offset="1" stop-color="%s"/></linearGradient>'
             '<radialGradient id="lipG" cx="0.5" cy="0.3" r="0.7"><stop offset="0" stop-color="%s"/><stop offset="1" stop-color="%s"/></radialGradient>'
             '<clipPath id="face"><path d="%s"/></clipPath>'
             '</defs>' % (sh2, sh2, sh2, sh1, tint(jersey, 1.15), tint(jersey, 0.7), hcol, hdark,
                          P.mix(skin, "#C4626A", 0.5), P.mix(skin, "#9E4A50", 0.55), P.catmull(g["pts"])))
    o.append('<rect width="%d" height="%d" fill="url(#bg)"/>' % (W, H))
    # back hair
    hr = f["hair"]; t = g["top"]; tw = g["tW"]
    if hr in ("middle", "fringe", "unkempt"):
        low = g["eye_y"] + (34 if hr == "unkempt" else 8)
        back = [(CX, t - 16), (CX + tw + 10, t + 10), (CX + g["cW"] + 10, low - 20), (CX + g["cW"] + 4, low), (CX - g["cW"] - 4, low),
                (CX - g["cW"] - 10, low - 20), (CX - tw - 10, t + 10)]
        o.append('<path d="%s" fill="%s"/>' % (P.catmull(back), hdark))
    # neck & shoulders
    o.append('<path d="M %.1f %.1f C %.1f %.1f %.1f %.1f %.1f %.1f L %.1f %.1f C %.1f %.1f %.1f %.1f %.1f %.1f Z" fill="url(#neck)"/>' % (
        CX - 30, g["chin"] - 40, CX - 30, g["chin"] + 10, CX - 34, g["chin"] + 30, CX - 40, H - 40, CX + 40, H - 40,
        CX + 34, g["chin"] + 30, CX + 30, g["chin"] + 10, CX + 30, g["chin"] - 40))
    o.append('<ellipse cx="%.1f" cy="%.1f" rx="34" ry="12" fill="%s" filter="url(#b4)" opacity=".7"/>' % (CX, g["chin"] + 4, sh2))
    o.append('<path d="M 0 %d L 0 %.1f C 30 %.1f 80 %.1f 108 %.1f Q %d %.1f 192 %.1f C 220 %.1f 270 %.1f 300 %.1f L 300 %d Z" fill="url(#jersey)"/>' % (
        H, H - 30, H - 52, H - 62, H - 66, CX, H - 40, H - 66, H - 62, H - 52, H - 30, H))
    o.append('<path d="M 108 %.1f Q %d %.1f 192 %.1f" stroke="%s" stroke-width="6" fill="none"/>' % (H - 66, CX, H - 40, H - 66, tint(jersey, 0.55)))
    o.append('<path d="M 60 %d q 20 -30 50 -40" stroke="%s" stroke-width="5" fill="none" opacity=".25" filter="url(#b4)"/>' % (H, tint(jersey, 0.5)))
    # ears
    for s_ in (1, -1):
        ex = CX + s_ * (g["cW"] + 2)
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="11" ry="19" fill="%s"/>' % (ex, g["eye_y"] + 12, sh1))
        o.append('<path d="M %.1f %.1f q %.1f 8 0 22" stroke="%s" stroke-width="2.4" fill="none" opacity=".5" filter="url(#b1)"/>' % (
            ex + s_ * 1, g["eye_y"] + 2, s_ * 6, sh2))
    # face base + shading (clipped)
    o.append('<path d="%s" fill="%s"/>' % (P.catmull(g["pts"]), skin))
    o.append('<g clip-path="url(#face)">')
    o.append('<path d="%s" fill="url(#faceShade)"/>' % P.catmull(g["pts"]))
    ey, ex = g["eye_y"], g["eye_dx"]
    for s_ in (1, -1):
        # eye socket, cheekbone shadow, temple
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="20" ry="11" fill="%s" opacity=".55" filter="url(#b4)"/>' % (CX + s_ * ex, ey - 4, sh1))
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="12" ry="20" fill="%s" opacity=".45" filter="url(#b8)"/>' % (CX + s_ * (g["cW"] - 6), g["nose_y"] + 6, sh2))
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="14" ry="7" fill="%s" opacity=".55" filter="url(#b4)"/>' % (CX + s_ * (ex + 4), ey + 20, hl))
    # forehead + nose bridge highlight, under-jaw shadow, upper lip shadow
    o.append('<ellipse cx="%d" cy="%.1f" rx="26" ry="12" fill="%s" opacity=".5" filter="url(#b8)"/>' % (CX, g["top"] + 38, hl))
    o.append('<path d="M %d %.1f L %d %.1f" stroke="%s" stroke-width="6" opacity=".45" filter="url(#b2)" stroke-linecap="round"/>' % (
        CX, ey + 2, CX, g["nose_y"] - 6, hl))
    o.append('<ellipse cx="%d" cy="%.1f" rx="%.1f" ry="16" fill="%s" opacity=".35" filter="url(#b8)"/>' % (CX, g["chin"] + 4, g["jW"], sh2))
    # complexion
    cpx = f["complexion"]
    if cpx == "clear":
        for s_ in (1, -1):
            o.append('<ellipse cx="%.1f" cy="%.1f" rx="15" ry="9" fill="#E9867E" opacity=".16" filter="url(#b8)"/>' % (CX + s_ * (ex + 6), ey + 30))
    elif cpx == "rough":
        o.append('<path d="%s" fill="#7A7058" opacity=".14"/>' % P.catmull(g["pts"]))
        for _ in range(60):
            x = CX + rng.uniform(-g["cW"] * 0.8, g["cW"] * 0.8); y = rng.uniform(ey + 14, g["chin"] - 14)
            o.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" opacity="%.2f"/>' % (x, y, rng.uniform(0.5, 1.4), sh2, rng.uniform(0.2, 0.55)))
        for s_ in (1, -1):  # eye bags
            o.append('<path d="M %.1f %.1f q 10 7 20 0" stroke="%s" stroke-width="2.5" fill="none" opacity=".45" filter="url(#b1)"/>' % (CX + s_ * ex - 10, ey + 10, sh2))
    # stubble shadow (male)
    o.append('<path d="M %.1f %.1f Q %d %.1f %.1f %.1f Q %d %.1f %.1f %.1f Z" fill="#5A5048" opacity=".07" filter="url(#b4)"/>' % (
        CX - g["jW"] * 0.8, g["mouth_y"] - 8, CX, g["mouth_y"] - 14, CX + g["jW"] * 0.8, g["mouth_y"] - 8, CX, g["chin"] + 4, CX - g["jW"] * 0.8, g["mouth_y"] - 8))
    o.append('</g>')
    # ---------------- nose (shading only, no outline)
    nb = g["nose_y"]
    bl = {"low": 12, "mid": 24, "high": 34}[f["bridge"]]
    wing = P.NOSE_WING[f["wing"]][1] * S * 0.95
    for s_ in (1, -1):
        o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="%.1f" fill="none" opacity="%.2f" filter="url(#b2)" stroke-linecap="round"/>' % (
            CX + s_ * 7, nb - bl - 6, CX + s_ * 9, nb - 12, CX + s_ * (wing - 1), nb - 4, sh2, 3.2, 0.25 + bl / 90))
        # alar wing crease
        o.append('<path d="M %.1f %.1f q %.1f 5 %.1f 10" stroke="%s" stroke-width="2" fill="none" opacity=".6" filter="url(#b1)"/>' % (
            CX + s_ * (wing - 1), nb - 6, s_ * 3, s_ * -3, sh2))
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="2.4" fill="%s" opacity=".85" filter="url(#b1)"/>' % (
            CX + s_ * wing * 0.42, nb + 3, max(2.6, wing * 0.22), warm_shadow(skin, 0.45)))
    o.append('<ellipse cx="%d" cy="%.1f" rx="%.1f" ry="5" fill="%s" opacity=".55" filter="url(#b2)"/>' % (CX, nb + 5, wing * 0.6, sh2))
    o.append('<ellipse cx="%d" cy="%.1f" rx="5" ry="3.5" fill="%s" opacity=".7" filter="url(#b2)"/>' % (CX, nb - 3, hl))
    if f["bridge"] == "high":
        o.append('<path d="M %d %.1f L %d %.1f" stroke="%s" stroke-width="3" opacity=".6" filter="url(#b1)" stroke-linecap="round"/>' % (CX, ey - 2, CX, nb - 10, hl))
    # ---------------- mouth
    up, lo, _ = P.LIP_FULL[f["lips"]][1:4]
    up, lo = up * S * 0.95, lo * S * 0.95
    dy = P.LIP_CORNER[f["corner"]][1] * S
    mw = P.LIP_WIDTH[f["mwidth"]][1] * S * 1.1
    my = g["mouth_y"]
    o.append('<path d="M %d %.1f L %d %.1f" stroke="%s" stroke-width="5" opacity=".35" filter="url(#b2)"/>' % (CX, nb + 8, CX, my - up, sh1))  # philtrum
    o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f Q %d %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f Q %d %.1f %.1f %.1f Z" fill="%s"/>' % (
        CX - mw, my + dy, CX - mw * 0.5, my - up - 1, CX - 3, my - up * 0.9, CX, my - up * 0.65, CX + 3, my - up * 0.9,
        CX + mw * 0.5, my - up - 1, CX + mw, my + dy, CX, my + 1, CX - mw, my + dy, P.mix(skin, "#9E4A50", 0.5)))
    o.append('<path d="M %.1f %.1f Q %d %.1f %.1f %.1f Q %d %.1f %.1f %.1f Z" fill="url(#lipG)"/>' % (
        CX - mw + 2, my + dy * 0.8, CX, my + 1, CX + mw - 2, my + dy * 0.8, CX, my + lo * 2.1, CX - mw + 2, my + dy * 0.8))
    o.append('<path d="M %.1f %.1f Q %d %.1f %.1f %.1f" stroke="%s" stroke-width="1.8" fill="none" stroke-linecap="round" filter="url(#b1)"/>' % (
        CX - mw - 1, my + dy, CX, my + 2 - dy * 0.4, CX + mw + 1, my + dy, warm_shadow(skin, 0.38)))
    o.append('<ellipse cx="%d" cy="%.1f" rx="%.1f" ry="%.1f" fill="#fff" opacity=".35" filter="url(#b2)"/>' % (CX + 2, my + lo * 1.0, mw * 0.35, lo * 0.35))
    o.append('<ellipse cx="%d" cy="%.1f" rx="%.1f" ry="4" fill="%s" opacity=".45" filter="url(#b2)"/>' % (CX, my + lo * 2.1 + 6, mw * 0.55, sh2))
    for s_ in (1, -1):  # corners
        o.append('<circle cx="%.1f" cy="%.1f" r="2.2" fill="%s" opacity=".6" filter="url(#b1)"/>' % (CX + s_ * (mw + 1), my + dy, sh2))
    # ---------------- eyes
    e = P.EYE_SHAPES[f["eye"]]; esz = P.EYE_SIZES[f["esize"]][1]
    ew, eh = e["w"] * esz * S * 1.08, e["h"] * esz * S * 1.05
    lid = f["lid"]
    for s_ in (1, -1):
        cx, cy = CX + s_ * ex, ey
        tilt = -e["tilt"] * s_
        upk = 1.3 if lid != "single" else 1.0
        inner_x, outer_x = cx - s_ * ew / 2, cx + s_ * ew / 2
        white = "M %.1f %.1f Q %.1f %.1f %.1f %.1f Q %.1f %.1f %.1f %.1f Z" % (
            cx - ew / 2, cy, cx - ew * 0.05 * s_, cy - eh * upk, cx + ew / 2, cy, cx + ew * 0.05 * s_, cy + eh * 0.85, cx - ew / 2, cy)
        cid = "e%d" % (s_ + 2)
        o.append('<g transform="rotate(%.1f %.1f %.1f)">' % (tilt, cx, cy))
        o.append('<clipPath id="%s"><path d="%s"/></clipPath>' % (cid, white))
        o.append('<path d="%s" fill="#F2EEE8"/>' % white)
        r = min(eh * 0.78, ew * 0.27) + 0.6
        iy = cy + (eh * 0.1 if lid == "single" else 0)
        o.append('<g clip-path="url(#%s)">' % cid)
        o.append('<radialGradient id="ir%d" cx="0.5" cy="0.5" r="0.5"><stop offset="0.3" stop-color="#6B4B33"/><stop offset="0.85" stop-color="#3A2618"/><stop offset="1" stop-color="#1C120C"/></radialGradient>' % (s_ + 2))
        o.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="url(#ir%d)"/>' % (cx, iy, r, s_ + 2))
        o.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="#0B0705"/>' % (cx, iy, r * 0.42))
        o.append('<path d="%s" fill="none" stroke="%s" stroke-width="%.1f" opacity=".55" filter="url(#b2)"/>' % (white, sh2, eh * 0.9))  # lid shadow on eyeball
        o.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="#fff" opacity=".9"/>' % (cx + r * 0.35, iy - r * 0.38, max(1.0, r * 0.22)))
        o.append('</g>')
        # upper lash line (thicker toward outer corner)
        o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="#1A120F" stroke-width="%.1f" fill="none" stroke-linecap="round"/>' % (
            cx - ew / 2 - 1, cy + 0.5, cx - ew * 0.05 * s_, cy - eh * upk, cx + ew / 2 + 1, cy - 0.3, 2.2 if lid != "single" else 2.8))
        o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="1" fill="none" opacity=".6" filter="url(#b1)"/>' % (
            cx - ew / 2 + 2, cy + 2, cx, cy + eh * 0.95, cx + ew / 2 - 1, cy + 1.5, sh2))
        if lid == "double":
            o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="1.4" fill="none" opacity=".75" filter="url(#b1)"/>' % (
                cx - ew / 2 + 3, cy - eh * 0.55, cx, cy - eh * upk - 6, cx + ew / 2, cy - eh * 0.6, sh2))
        elif lid == "inner":
            o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="1.2" fill="none" opacity=".55" filter="url(#b1)"/>' % (
                cx + s_ * 0, cy - eh * upk - 3, cx + s_ * ew * 0.3, cy - eh * upk - 3, cx + s_ * ew / 2, cy - eh * 0.5, sh2))
        else:
            o.append('<path d="M %.1f %.1f Q %.1f %.1f %.1f %.1f" stroke="%s" stroke-width="5" fill="none" opacity=".35" filter="url(#b2)"/>' % (
                cx - ew / 2, cy - eh * 0.6, cx, cy - eh * upk - 3, cx + ew / 2, cy - eh * 0.6, sh2))
        o.append('</g>')
    # ---------------- brows (strands)
    b = f["brow"]
    prof = {  # (inner_dy, peak_dy, outer_dy, thickness, density, opacity)
        "sword": (3, -3, -7, 5.5, 46, .9), "straight": (1, -1, 0, 4.5, 40, .85), "arched": (2, -5, 2, 3.2, 30, .8),
        "bushy": (0, -2, -1, 7.5, 70, .95), "sparse": (1, -1, 0, 3, 14, .55), "droopy": (-3, -1, 6, 4.5, 36, .85), "messy": (2, -2, -3, 7, 80, .95),
    }[b]
    bl_ = 34 if b != "messy" else 40
    for s_ in (1, -1):
        x_in = CX + s_ * (9 if b != "messy" else 3)
        for i in range(prof[4]):
            u = rng.random()
            x = x_in + s_ * u * bl_
            base = g["brow_y"] + (prof[0] * (1 - u) ** 2 + prof[1] * 2 * u * (1 - u) + prof[2] * u ** 2)
            th = prof[3] * (1.1 - 0.6 * u)
            y = base + rng.uniform(-th / 2, th / 2)
            ln = rng.uniform(4, 7)
            ang = (0.35 if u < 0.25 else 1.2) * s_ + rng.uniform(-0.2, 0.2)
            o.append('<path d="M %.1f %.1f l %.1f %.1f" stroke="%s" stroke-width="%.1f" opacity="%.2f" stroke-linecap="round"/>' % (
                x, y, math.sin(ang) * ln, -math.cos(ang) * ln * 0.45, brow_col, rng.uniform(0.8, 1.4), prof[5] * rng.uniform(0.6, 1)))
    # ---------------- front hair
    shape, op = hair_shape(f, g)
    if hr == "middle":
        for s_ in (1, -1):
            pts = [(CX + s_ * 2, t - 16), (CX + s_ * tw * 0.95, t - 6), (CX + s_ * (tw + 8), t + 40), (CX + s_ * (tw + 5), g["eye_y"] - 4),
                   (CX + s_ * (tw - 6), g["brow_y"] - 4), (CX + s_ * tw * 0.5, t + 34), (CX + s_ * 4, t + 22)]
            o.append('<path d="%s" fill="url(#hairG)"/>' % P.catmull(pts))
        o.append(strands(rng, 120, CX - tw, CX + tw, t, lambda x: t + 30 + abs(x - CX) * 0.4, hlight, length=(16, 36)))
        o.append(strands(rng, 80, CX - tw, CX + tw, t, lambda x: t + 26 + abs(x - CX) * 0.5, hdark, length=(14, 30)))
    elif hr == "thinning":
        for s_ in (1, -1):
            pts = [(CX + s_ * (tw - 2), t + 40), (CX + s_ * (tw + 6), t + 56), (CX + s_ * (tw + 4), g["eye_y"] + 2), (CX + s_ * (tw - 4), g["eye_y"]), (CX + s_ * (tw - 6), t + 56)]
            o.append('<path d="%s" fill="%s"/>' % (P.catmull(pts), hcol))
        o.append(strands(rng, 14, CX - 26, CX + 26, t, lambda x: t + 24, hcol, w=(0.5, 0.9), op=(0.3, 0.6), length=(10, 18)))
    elif shape:
        o.append('<path d="%s" fill="url(#hairG)" opacity="%.2f"/>' % (P.catmull(shape, t=0.35), op))
        clip = "hc"
        o.append('<clipPath id="%s"><path d="%s"/></clipPath><g clip-path="url(#%s)">' % (clip, P.catmull(shape, t=0.35), clip))
        n = 220 if hr != "buzz" else 260
        ln = (5, 9) if hr == "buzz" else (18, 44)
        o.append(strands(rng, n, CX - tw - 12, CX + tw + 12, t, lambda x: t + 60 + rng.uniform(-30, 30), hlight, op=(0.15, 0.45), length=ln))
        o.append(strands(rng, n // 2, CX - tw - 12, CX + tw + 12, t, lambda x: t + 60 + rng.uniform(-30, 30), hdark, op=(0.2, 0.5), length=ln))
        o.append('<ellipse cx="%.1f" cy="%.1f" rx="%.1f" ry="9" fill="#fff" opacity=".18" filter="url(#b4)"/>' % (CX - 10, t + 8, tw * 0.55))
        o.append('</g>')
        # contact shadow on forehead under the hair
        o.append('<path d="%s" fill="none" stroke="%s" stroke-width="5" opacity=".25" filter="url(#b4)" transform="translate(0 4)" clip-path="url(#face)"/>' % (
            P.catmull(shape, t=0.35), sh2))
    o.append('</svg>')
    return "".join(o)


def main():
    picks = [("普通路人", P.EXAMPLES[4][1]), ("顶级帅哥", P.EXAMPLES[0][1]), ("冷峻单眼皮", P.EXAMPLES[2][1]), ("真·丑", P.EXAMPLES[10][1])]
    cards = []
    for i, (t, f) in enumerate(picks):
        total = P.looks(f)[4]
        cards.append('<div class="c"><h3>%s · 颜值 %d</h3>%s</div>' % (html.escape(t), total, portrait(f, seed=i + 3)))
    doc = ('<!doctype html><meta charset="utf-8"><title>半写实重画</title><style>body{font-family:-apple-system,"PingFang SC";background:#EEF1F4;margin:20px}'
           '.c{display:inline-block;margin:10px;background:#fff;border-radius:14px;padding:10px}h3{margin:4px 0 8px;font-size:15px}</style>%s' % "".join(cards))
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "realistic.html")
    open(out, "w", encoding="utf-8").write(doc)
    print(out)


if __name__ == "__main__":
    main()
