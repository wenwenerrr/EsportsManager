"""主界面风格效果图：同一份数据 + 4 套样式（A 奶油手账 / B 清爽运动 / C 像素复古 / D 贴纸漫画）。

用法：python3 mockup.py  → style-a.html … style-d.html；再用 Chrome 无头模式截图（见 README）。
"""
from pathlib import Path

HERE = Path(__file__).parent

PLAYERS = [
    # 名字, 分路, 首发, 年龄, 性格, 心情, 压力, 颜值, 人气, 前期/团战/后期/指挥
    ("Nimbus", "打野", True, 25, "义气 · 圆滑", 87, 48, 71, 33, (72, 78, 62, 55)),
    ("Wren", "发育路", True, 20, "果断 · 沉稳", 97, 43, 66, 33, (64, 88, 58, 64)),
    ("Karma", "游走", True, 25, "认真 · 聪明", 83, 51, 52, 30, (50, 54, 48, 53)),
    ("Saga", "对抗路", True, 24, "犹豫 · 懒惰", 71, 50, 60, 40, (45, 64, 53, 38)),
    ("阿木", "中路", True, 18, "强势 · 沉稳", 68, 19, 55, 39, (60, 69, 63, 63)),
    ("Pebble", "中路", False, 28, "认真 · 实际", 40, 12, 42, 47, (41, 53, 56, 56)),
]
BAR_NAMES = ("前期", "团战", "后期", "指挥")

STYLES = {
    "a": ("A · 奶油手账", "暖奶油纸面、圆角卡片、粉彩色、胶带贴纸，像在翻一本战队手账"),
    "b": ("B · 清爽运动", "白底 + 队色、斜切色块、大号数字，像一个明亮的体育 App"),
    "c": ("C · 像素复古", "整套像素边框和按钮，和头像同一种像素语言，怀旧小游戏感"),
    "d": ("D · 贴纸漫画", "黑色粗描边、硬投影、跳色和网点，像漫画分镜一样热闹"),
}

BASE_CSS = """
* { box-sizing: border-box; margin: 0; padding: 0; }
body { width: 1280px; height: 720px; overflow: hidden; font-family: "PingFang SC", "Hiragino Sans GB", sans-serif; }
.app { width: 1280px; height: 720px; display: flex; flex-direction: column; padding: 14px 16px; gap: 12px; position: relative; }
.top { display: flex; gap: 10px; align-items: stretch; height: 74px; flex-shrink: 0; }
.club { display: flex; flex-direction: column; justify-content: center; padding: 0 16px; min-width: 210px; }
.club b { font-size: 22px; } .club span { font-size: 13px; opacity: .75; }
.stat { display: flex; flex-direction: column; justify-content: center; padding: 0 16px; min-width: 110px; }
.stat span { font-size: 12px; opacity: .7; } .stat b { font-size: 24px; }
.stat.money { min-width: 190px; }
.next { flex: 1; display: flex; flex-direction: column; justify-content: center; padding: 0 16px; gap: 6px; }
.next .cd { font-size: 15px; font-weight: 700; }
.tactics { display: flex; gap: 6px; } .tactics i { font-style: normal; font-size: 12px; padding: 3px 12px; }
.grid { flex: 1; display: grid; grid-template-columns: repeat(3, 1fr); grid-template-rows: repeat(2, 1fr); gap: 12px; min-height: 0; }
.card { padding: 12px 14px; display: flex; flex-direction: column; gap: 7px; position: relative; min-height: 0; }
.head { display: flex; gap: 10px; align-items: center; }
.ph { width: 56px; height: 68px; flex-shrink: 0; display: flex; align-items: flex-end; justify-content: center; overflow: hidden; }
.ph img { width: 48px; height: 58px; image-rendering: pixelated; }
.nm { display: flex; align-items: center; gap: 6px; font-size: 19px; font-weight: 800; }
.lane, .tag { font-size: 11px; font-weight: 600; padding: 2px 7px; }
.age { margin-left: auto; font-size: 12px; font-weight: 500; opacity: .6; }
.tr { font-size: 12.5px; margin-top: 3px; }
.chips { display: flex; gap: 6px; }
.chip { flex: 1; display: flex; justify-content: space-between; align-items: center; font-size: 11.5px; padding: 3px 8px; }
.chip b { font-size: 15px; }
.bars { display: flex; flex-direction: column; gap: 4px; }
.bar { display: flex; align-items: center; gap: 8px; font-size: 11.5px; }
.bar label { width: 28px; opacity: .75; }
.bar .track { flex: 1; height: 12px; position: relative; overflow: hidden; }
.bar .fill { height: 100%; }
.bar em { font-style: normal; font-weight: 700; width: 22px; text-align: right; }
.acts { display: flex; gap: 6px; margin-top: auto; }
.acts button, .bot button { font-family: inherit; font-size: 13px; font-weight: 700; padding: 5px 14px; cursor: pointer; }
.bot { display: flex; align-items: center; gap: 8px; height: 50px; flex-shrink: 0; padding: 0 14px; }
.bot .msg { flex: 1; font-size: 13px; }
.label { position: absolute; right: 16px; bottom: 74px; font-size: 13px; padding: 6px 12px; z-index: 5; }
"""

THEMES = {
    # A 奶油手账
    "a": """
body { background: #F6EEDF; }
.app { background: radial-gradient(#efe3cc 1px, transparent 1.2px) 0 0/18px 18px, #FBF5EA; color: #5B4636; }
.top > div { background: #FFFDF8; border-radius: 18px; box-shadow: 0 3px 0 #EADCC6; }
.club b { color: #E07A5F; } .stat b { color: #5B4636; } .stat.money b { color: #3E9C7A; }
.next .cd { color: #D9822B; }
.tactics i { border-radius: 99px; background: #F3E9D8; } .tactics i.on { background: #F2B880; color: #fff; }
.card { background: #FFFDF8; border-radius: 20px; box-shadow: 0 4px 0 #EADCC6; }
.card::before { content: ""; position: absolute; top: -7px; left: 50%; width: 70px; height: 16px; margin-left: -35px; background: rgba(242,184,128,.55); transform: rotate(-3deg); border-radius: 2px; }
.card:nth-child(2n)::before { background: rgba(129,199,180,.55); transform: rotate(2deg); }
.card:nth-child(3n)::before { background: rgba(240,160,180,.5); }
.ph { background: #CFE6F5; border-radius: 14px; border: 3px solid #fff; box-shadow: 0 2px 0 #EADCC6; }
.lane { background: #F3E9D8; border-radius: 99px; } .tag { background: #9BD3BE; color: #fff; border-radius: 99px; } .tag.bench { background: #E8C9A6; }
.tr { color: #C07B4A; }
.chip { background: #F8F0E3; border-radius: 10px; } .chip b.good { color: #3E9C7A; } .chip b.mid { color: #D9A23B; } .chip b.bad { color: #E07A5F; }
.track { background: #F3E9D8; border-radius: 99px; } .fill { border-radius: 99px; background: linear-gradient(90deg, #F7C59F, #F2A07B); }
.bar:nth-child(2) .fill { background: linear-gradient(90deg, #A8DCC8, #6CC0A0); } .bar:nth-child(3) .fill { background: linear-gradient(90deg, #B8D4F0, #85B4E3); } .bar:nth-child(4) .fill { background: linear-gradient(90deg, #E9C8F0, #C99BD9); }
.acts button { border: none; border-radius: 99px; background: #F3E9D8; color: #5B4636; } .acts button.p { background: #F2A07B; color: #fff; }
.bot { background: #FFFDF8; border-radius: 18px; box-shadow: 0 3px 0 #EADCC6; } .bot .msg { color: #9A8572; }
.bot button { border: none; border-radius: 99px; background: #F3E9D8; color: #5B4636; } .bot button.go { background: #6CC0A0; color: #fff; padding: 8px 22px; font-size: 15px; }
.label { background: #5B4636; color: #FFF8EC; border-radius: 99px; }
""",
    # B 清爽运动
    "b": """
body { background: #EEF2F7; }
.app { background: linear-gradient(115deg, #ffffff 0 62%, #EAF0FA 62%); color: #18233A; }
.top > div { background: #fff; border-radius: 6px; box-shadow: 0 1px 3px rgba(20,40,80,.12); }
.club { background: #2F5DBE !important; color: #fff; clip-path: polygon(0 0, 100% 0, 92% 100%, 0 100%); padding-right: 34px; }
.club b { font-style: italic; letter-spacing: 1px; }
.stat span { text-transform: uppercase; letter-spacing: 1px; } .stat b { font-weight: 900; font-style: italic; } .stat.money b { color: #12A37A; }
.next .cd { color: #2F5DBE; } .tactics i { border: 1.5px solid #CBD5E6; border-radius: 4px; } .tactics i.on { background: #E9B949; border-color: #E9B949; color: #18233A; font-weight: 700; }
.card { background: #fff; border-radius: 6px; box-shadow: 0 2px 6px rgba(20,40,80,.10); border-top: 5px solid #2F5DBE; }
.card.benchc { border-top-color: #B6C2D6; }
.ph { background: linear-gradient(160deg, #DCE7FA, #BCD0F2); border-radius: 4px; clip-path: polygon(0 0, 100% 0, 100% 86%, 86% 100%, 0 100%); }
.nm { font-style: italic; } .lane { background: #EEF2F7; border-radius: 3px; } .tag { background: #2F5DBE; color: #fff; border-radius: 3px; } .tag.bench { background: #B6C2D6; }
.tr { color: #6B7A93; }
.chip { background: #F3F6FA; border-radius: 4px; border-left: 3px solid #CBD5E6; } .chip b { font-style: italic; font-weight: 900; }
.chip b.good { color: #12A37A; } .chip b.mid { color: #D9931B; } .chip b.bad { color: #E2434B; }
.track { background: #EEF2F7; transform: skewX(-18deg); } .fill { background: #2F5DBE; } .bar:nth-child(2) .fill { background: #E9B949; } .bar:nth-child(3) .fill { background: #12A37A; } .bar:nth-child(4) .fill { background: #8A63D2; }
.acts button { border: none; border-radius: 4px; background: #EEF2F7; color: #18233A; transform: skewX(-10deg); } .acts button.p { background: #2F5DBE; color: #fff; }
.bot { background: #18233A; color: #fff; border-radius: 6px; } .bot .msg { color: #A9B6CC; }
.bot button { border: none; border-radius: 4px; background: #2A3753; color: #fff; transform: skewX(-10deg); } .bot button.go { background: #E9B949; color: #18233A; padding: 8px 24px; font-size: 15px; }
.label { background: #E9B949; color: #18233A; font-weight: 700; border-radius: 4px; }
""",
    # C 像素复古
    "c": """
body { background: #2B2440; }
.app { background: #3B3157; color: #FFF4D6; font-family: "Menlo", "PingFang SC", monospace; }
.pix { box-shadow: 0 -4px 0 0 #1C1630, 0 4px 0 0 #1C1630, -4px 0 0 0 #1C1630, 4px 0 0 0 #1C1630, inset 0 -4px 0 0 rgba(0,0,0,.25), inset 0 4px 0 0 rgba(255,255,255,.18); }
.top > div { background: #5A4A8A; margin: 4px; }
.club b { color: #FFD166; } .stat b { color: #FFF4D6; } .stat.money b { color: #8EE3A1; } .next .cd { color: #FFD166; }
.tactics i { background: #3B3157; box-shadow: 0 0 0 2px #1C1630; } .tactics i.on { background: #FF8FAB; color: #1C1630; font-weight: 700; }
.grid { padding: 4px; gap: 16px; }
.card { background: #F4E6C8; color: #3B2D4F; }
.ph { background: #76B2E6; box-shadow: 0 0 0 3px #1C1630; }
.lane { background: #3B3157; color: #FFF4D6; } .tag { background: #46B979; color: #fff; } .tag.bench { background: #A08C6B; }
.tr { color: #B0573C; }
.chip { background: #E6D3AC; box-shadow: inset 0 -2px 0 rgba(0,0,0,.15); } .chip b.good { color: #2E8B57; } .chip b.mid { color: #C47F17; } .chip b.bad { color: #C6403A; }
.track { background: #D9C49A; box-shadow: inset 0 0 0 2px #3B2D4F; height: 12px; } .fill { background: repeating-linear-gradient(90deg, #FF8FAB 0 6px, #FF6F91 6px 8px); }
.bar:nth-child(2) .fill { background: repeating-linear-gradient(90deg, #7AD3F0 0 6px, #4FB6D9 6px 8px); } .bar:nth-child(3) .fill { background: repeating-linear-gradient(90deg, #8EE3A1 0 6px, #5BC777 6px 8px); } .bar:nth-child(4) .fill { background: repeating-linear-gradient(90deg, #FFD166 0 6px, #F2B33D 6px 8px); }
.acts button, .bot button { border: none; background: #5A4A8A; color: #FFF4D6; box-shadow: 0 0 0 2px #1C1630, inset 0 -3px 0 rgba(0,0,0,.3); }
.acts button.p { background: #FF8FAB; color: #1C1630; }
.bot { background: #241D38; margin: 0 4px; } .bot .msg { color: #C9BDE8; } .bot .msg::before { content: "▶ "; color: #FFD166; }
.bot button.go { background: #FFD166; color: #1C1630; padding: 8px 22px; font-size: 15px; }
.label { background: #FFD166; color: #1C1630; font-weight: 700; box-shadow: 0 0 0 3px #1C1630; }
""",
    # D 贴纸漫画
    "d": """
body { background: #FFE45C; }
.app { background: radial-gradient(rgba(0,0,0,.09) 1.4px, transparent 1.6px) 0 0/10px 10px, #FFE45C; color: #111; }
.top > div, .card, .bot { background: #fff; border: 3px solid #111; border-radius: 12px; box-shadow: 4px 4px 0 #111; }
.club { background: #FF5C8A !important; color: #fff; transform: rotate(-1.5deg); } .club b { font-size: 24px; font-weight: 900; text-shadow: 2px 2px 0 #111; }
.stat b { font-weight: 900; } .stat.money b { color: #00A86B; }
.next { background: #7AD7F0 !important; } .next .cd { font-weight: 900; }
.tactics i { background: #fff; border: 2px solid #111; border-radius: 8px; } .tactics i.on { background: #FF5C8A; color: #fff; }
.card:nth-child(1) { transform: rotate(-.6deg); } .card:nth-child(3) { transform: rotate(.6deg); } .card:nth-child(5) { transform: rotate(-.4deg); }
.ph { background: #7AD7F0; border: 3px solid #111; border-radius: 10px; }
.nm { font-weight: 900; } .lane { background: #FFE45C; border: 2px solid #111; border-radius: 6px; } .tag { background: #00C27A; color: #fff; border: 2px solid #111; border-radius: 6px; } .tag.bench { background: #ccc; color: #111; }
.tr { color: #FF5C8A; font-weight: 700; }
.chip { background: #F4F4F4; border: 2px solid #111; border-radius: 8px; } .chip b { font-weight: 900; } .chip b.good { color: #00A86B; } .chip b.mid { color: #E08A00; } .chip b.bad { color: #E5304A; }
.track { background: #fff; border: 2px solid #111; border-radius: 99px; height: 14px; } .fill { background: #FF5C8A; } .bar:nth-child(2) .fill { background: #7AD7F0; } .bar:nth-child(3) .fill { background: #00C27A; } .bar:nth-child(4) .fill { background: #FFB020; }
.acts button, .bot button { background: #fff; border: 2.5px solid #111; border-radius: 10px; box-shadow: 3px 3px 0 #111; color: #111; font-weight: 900; }
.acts button.p { background: #FFE45C; }
.bot .msg { font-weight: 700; } .bot .msg::before { content: "💬 "; }
.bot button.go { background: #FF5C8A; color: #fff; padding: 7px 22px; font-size: 15px; }
.label { background: #111; color: #FFE45C; font-weight: 900; border-radius: 10px; transform: rotate(-2deg); }
""",
}


# C 风格的浅色背景变体：bg 底色、chk 格子、panel 顶栏/底栏、ink 描边和深色字、soft 次要字
C_VARIANTS = {
    "c1": ("C1 · 奶油", dict(bg="#F6E7C8", chk="#F0DDB6", panel="#FFF8E6", ink="#3A2E46", soft="#8A7560", btn="#E9D6AE")),
    "c2": ("C2 · 天空蓝", dict(bg="#9FD3F2", chk="#AEDBF5", panel="#FFF8E6", ink="#26324A", soft="#5C7088", btn="#CFE7F7")),
    "c3": ("C3 · 薄荷", dict(bg="#B4E2C8", chk="#C1E8D2", panel="#FFF8E6", ink="#2C3B33", soft="#5E7A69", btn="#D6EFDF")),
    "c4": ("C4 · 蜜桃", dict(bg="#F9CDBB", chk="#FAD8CA", panel="#FFF8E6", ink="#46302E", soft="#8E6A60", btn="#F6DCCF")),
}


def c_variant_css(v):
    return f"""
body {{ background: {v['bg']}; }}
.app {{ background: conic-gradient({v['chk']} 25%, {v['bg']} 0 50%, {v['chk']} 0 75%, {v['bg']} 0) 0 0/32px 32px; color: {v['ink']}; font-family: "Menlo", "PingFang SC", monospace; }}
.pix {{ box-shadow: 0 -4px 0 0 {v['ink']}, 0 4px 0 0 {v['ink']}, -4px 0 0 0 {v['ink']}, 4px 0 0 0 {v['ink']}, inset 0 -4px 0 0 rgba(0,0,0,.08), inset 0 4px 0 0 rgba(255,255,255,.6); }}
.top > div {{ background: {v['panel']}; margin: 4px; }}
.club b {{ color: #E8577A; }} .stat span {{ color: {v['soft']}; opacity: 1; }} .stat b {{ color: {v['ink']}; }} .stat.money b {{ color: #2E9E5B; }} .next .cd {{ color: #D9822B; }}
.tactics i {{ background: {v['btn']}; box-shadow: 0 0 0 2px {v['ink']}; }} .tactics i.on {{ background: #FF8FAB; color: {v['ink']}; font-weight: 700; }}
.grid {{ padding: 4px; gap: 16px; }}
.card {{ background: #FFF4DC; color: {v['ink']}; }}
.ph {{ background: #76B2E6; box-shadow: 0 0 0 3px {v['ink']}; }}
.lane {{ background: {v['ink']}; color: #FFF4D6; }} .tag {{ background: #46B979; color: #fff; }} .tag.bench {{ background: #A08C6B; }}
.tr {{ color: #B0573C; }}
.chip {{ background: #F2E2BE; box-shadow: inset 0 -2px 0 rgba(0,0,0,.12); }} .chip b.good {{ color: #2E8B57; }} .chip b.mid {{ color: #C47F17; }} .chip b.bad {{ color: #C6403A; }}
.track {{ background: #EADBB6; box-shadow: inset 0 0 0 2px {v['ink']}; height: 12px; }} .fill {{ background: repeating-linear-gradient(90deg, #FF8FAB 0 6px, #FF6F91 6px 8px); }}
.bar:nth-child(2) .fill {{ background: repeating-linear-gradient(90deg, #7AD3F0 0 6px, #4FB6D9 6px 8px); }} .bar:nth-child(3) .fill {{ background: repeating-linear-gradient(90deg, #8EE3A1 0 6px, #5BC777 6px 8px); }} .bar:nth-child(4) .fill {{ background: repeating-linear-gradient(90deg, #FFD166 0 6px, #F2B33D 6px 8px); }}
.acts button, .bot button {{ border: none; background: {v['btn']}; color: {v['ink']}; box-shadow: 0 0 0 2px {v['ink']}, inset 0 -3px 0 rgba(0,0,0,.15); }}
.acts button.p {{ background: #FF8FAB; }}
.bot {{ background: {v['panel']}; margin: 0 4px; }} .bot .msg {{ color: {v['soft']}; }} .bot .msg::before {{ content: "▶ "; color: #E8577A; }}
.bot button.go {{ background: #FFD166; padding: 8px 22px; font-size: 15px; }}
.label {{ background: #FFD166; color: {v['ink']}; font-weight: 700; box-shadow: 0 0 0 3px {v['ink']}; }}
"""


def level(v, high_bad=False):
    v = 100 - v if high_bad else v
    return "good" if v >= 66 else "mid" if v >= 40 else "bad"


def card(p, style):
    name, lane, starter, age, traits, mood, stress, looks, pop, bars = p
    pix = " pix" if style == "c" else ""
    chips = "".join(f'<div class="chip">{k}<b class="{level(v, k == "压力")}">{v}</b></div>'
                    for k, v in (("心情", mood), ("压力", stress), ("颜值", looks), ("人气", pop)))
    rows = "".join(f'<div class="bar"><label>{n}</label><div class="track"><div class="fill" style="width:{v}%"></div></div><em>{v}</em></div>'
                   for n, v in zip(BAR_NAMES, bars))
    tag = '<span class="tag">首发</span>' if starter else '<span class="tag bench">替补</span>'
    return f"""<div class="card{pix}{'' if starter else ' benchc'}">
  <div class="head"><div class="ph"><img src="assets/{name}.png"></div>
    <div style="flex:1"><div class="nm">{name}<span class="lane">{lane}</span>{tag}<span class="age">{age} 岁</span></div>
    <div class="tr">{traits}</div></div></div>
  <div class="chips">{chips}</div>
  <div class="bars">{rows}</div>
  <div class="acts"><button class="p">训练</button><button>直播</button><button>休息</button></div>
</div>"""


def page(style):
    if style in C_VARIANTS:
        title, v = C_VARIANTS[style]
        css = c_variant_css(v)
        style = "c"
    else:
        title, _ = STYLES[style]
        css = THEMES[style]
    pix = " pix" if style == "c" else ""
    cards = "".join(card(p, style) for p in PLAYERS)
    return f"""<!doctype html><html><head><meta charset="utf-8"><style>{BASE_CSS}{css}</style></head><body>
<div class="app">
  <div class="top">
    <div class="club{pix}"><b>星火电竞</b><span>第 1 年 · 第 3 / 12 赛段</span></div>
    <div class="stat money{pix}"><span>资金</span><b>¥1,729,071</b></div>
    <div class="stat{pix}"><span>人气</span><b>50.4</b></div>
    <div class="stat{pix}"><span>默契</span><b>57.1</b></div>
    <div class="stat{pix}"><span>行动点</span><b>6 / 8</b></div>
    <div class="next{pix}"><div class="cd">距离 春季赛 还有 3 个赛段</div>
      <div class="tactics"><i class="on">入侵</i><i>发育</i><i>团战</i></div></div>
  </div>
  <div class="grid">{cards}</div>
  <div class="bot{pix}"><span class="msg">给选手安排训练、直播或休息，然后结算本赛段</span>
    <button>队服</button><button>拉赞助</button><button class="go">结算本赛段</button></div>
  <div class="label">{title}</div>
</div></body></html>"""


if __name__ == "__main__":
    for s in list(STYLES) + list(C_VARIANTS):
        (HERE / f"style-{s}.html").write_text(page(s), encoding="utf-8")
    print("written", ", ".join(f"style-{s}.html" for s in list(STYLES) + list(C_VARIANTS)))
