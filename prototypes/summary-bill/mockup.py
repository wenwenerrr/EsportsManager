"""Mockup of the segment summary as a bill plus player chat bubbles (throwaway prototype).

Run: python3 mockup.py  -> mockup.html; screenshot with headless Chrome at 1280x720.
Numbers are taken from production/qa/evidence/relationships-2026-11-19/events.png; portraits from ../ui-mockups/assets.
"""

INK = "#26324A"
CSS = f"""
* {{ box-sizing: border-box; margin: 0; padding: 0; }}
body {{ width: 1280px; height: 720px; overflow: hidden; font-family: "PingFang SC", "Menlo", sans-serif; color: {INK};
  background: conic-gradient(#AEDBF5 25%, #9FD3F2 0 50%, #AEDBF5 0 75%, #9FD3F2 0) 0 0/64px 64px; }}
.head {{ display: flex; align-items: center; height: 52px; padding: 0 14px; }}
.head h1 {{ font-size: 22px; }} .head .sub {{ margin-left: 12px; font-size: 13px; opacity: .7; }}
.head .go {{ margin-left: auto; background: #46B979; color: #fff; font-weight: 700; padding: 6px 16px; box-shadow: 0 0 0 2px {INK}, inset 0 -4px 0 rgba(0,0,0,.2); }}
.main {{ display: flex; gap: 14px; padding: 0 14px; height: 656px; }}
.chat {{ flex: 1; background: #FFF8E6; box-shadow: 0 0 0 3px {INK}; padding: 12px 14px; overflow: hidden; }}
.chat h2, .side h2 {{ font-size: 14px; color: #3A80D6; margin-bottom: 8px; }}
.msg {{ display: flex; align-items: flex-start; margin-bottom: 10px; }}
.msg.reply {{ margin-left: 56px; }}
.av {{ width: 48px; height: 58px; flex: none; background: #76B2E6; box-shadow: 0 0 0 2px {INK}; image-rendering: pixelated; }}
.av img {{ width: 48px; height: 58px; image-rendering: pixelated; display: block; }}
.b {{ position: relative; margin-left: 14px; background: #fff; box-shadow: 0 0 0 2px {INK}; padding: 7px 10px 6px; max-width: 600px; }}
.b::before {{ content: ""; position: absolute; left: -10px; top: 14px; border: 6px solid transparent; border-right: 8px solid {INK}; }}
.b::after {{ content: ""; position: absolute; left: -6px; top: 15px; border: 5px solid transparent; border-right: 6px solid #fff; }}
.who {{ font-size: 12px; font-weight: 700; }} .who i {{ font-style: normal; font-weight: 400; opacity: .6; margin-left: 6px; }}
.who .ev {{ margin-left: 6px; background: #FF8FAB; padding: 0 5px; font-weight: 700; box-shadow: 0 0 0 1px {INK}; font-size: 11px; }}
.say {{ font-size: 14px; line-height: 1.45; margin-top: 2px; }}
.chips {{ margin-top: 4px; font-size: 12px; }}
.chips span {{ display: inline-block; margin-right: 6px; padding: 0 5px; background: #F2E2BE; }}
.g {{ color: #2E9658; }} .r {{ color: #CE403A; }}
.money {{ font-weight: 700; }}
.side {{ width: 430px; display: flex; flex-direction: column; gap: 12px; }}
.bill {{ position: relative; background: #FFFDF6; padding: 18px 20px 16px; font-family: "Menlo", "PingFang SC", monospace; font-size: 13px;
  box-shadow: 0 0 0 3px {INK}; }}
.bill::before, .bill::after {{ content: ""; position: absolute; left: 0; right: 0; height: 8px;
  background: linear-gradient(-45deg, transparent 6px, #FFFDF6 0) 0 0/12px 8px, linear-gradient(45deg, transparent 6px, #FFFDF6 0) 0 0/12px 8px; }}
.bill::before {{ top: -8px; transform: rotate(180deg); }} .bill::after {{ bottom: -8px; }}
.bill .t {{ text-align: center; font-weight: 700; font-size: 15px; }} .bill .t2 {{ text-align: center; font-size: 11px; opacity: .6; margin-bottom: 8px; }}
.bill .sec {{ margin-top: 8px; font-weight: 700; font-size: 12px; opacity: .7; }}
.ln {{ display: flex; align-items: baseline; }} .ln .k {{ white-space: nowrap; }} .ln .k i {{ font-style: normal; opacity: .55; font-size: 11px; }}
.ln .dots {{ flex: 1; border-bottom: 2px dotted rgba(38,50,74,.35); margin: 0 6px; transform: translateY(-3px); }}
.hr {{ border-top: 2px dashed {INK}; margin: 8px 0; }}
.tot {{ font-size: 15px; font-weight: 700; }}
.stamp {{ position: absolute; right: 18px; top: 14px; transform: rotate(-14deg); color: #CE403A; border: 3px solid #CE403A; padding: 2px 10px;
  font-weight: 900; font-size: 20px; opacity: .8; letter-spacing: 2px; }}
.note {{ font-size: 11px; opacity: .65; margin-top: 2px; }}
.team {{ background: #FFF8E6; box-shadow: 0 0 0 3px {INK}; padding: 10px 14px; font-size: 13px; }}
.team .row {{ display: flex; justify-content: space-between; line-height: 1.6; }}
"""


def av(name):
    return f'<div class="av"><img src="../ui-mockups/assets/{name}.png"></div>'


def msg(name, meta, say, chips="", ev="", reply=False):
    evtag = f'<span class="ev">{ev}</span>' if ev else ""
    return f"""<div class="msg{' reply' if reply else ''}">{av(name)}<div class="b">
<div class="who">{name}<i>{meta}</i>{evtag}</div><div class="say">{say}</div>{f'<div class="chips">{chips}</div>' if chips else ''}</div></div>"""


def chips(*items):
    return "".join(f'<span class="{c}">{t}</span>' for t, c in items)


CHAT = "".join([
    msg("Wren", "发育路 · 活泼 · 果断", "广告拍完啦！我在里面即兴跳了段舞，导演差点喊停，结果全网都在模仿 这次给俱乐部挣了 <span class='money g'>¥20,637</span>～",
        chips(("商务 +¥20,637", "g"), ("人气 +4.6", "g"), ("心情 +6.2", "g"), ("压力 −7.7", "g")), ev="广告爆了"),
    msg("Nimbus", "打野 · 义气 · 圆滑", "练了一把团战，手感还行，<b>团战 +6.1</b>。晚上开播收了 <span class='money g'>¥10,395</span>，弹幕说我今天话特别多。",
        chips(("直播 +¥10,395", "g"), ("心情 −1.9", "r"))),
    msg("Saga", "对抗路 · 犹豫 · 懒惰", "说好休息的……但我真的只打了一把排位！好吧，打到了半夜。", chips(("休息减压 ×0.5", "r"), ("心情 +2", "g")), ev="偷偷打排位"),
    msg("Karma", "游走 · 认真 · 聪明", "上次那波团战，明明是你先冲的。", ev="找你评理"),
    msg("Pebble", "中路 · 认真 · 实际", "行了行了，经理都说让我们自己解决了。……下次你先开团，我跟。",
        chips(("两人默契 −5.3", "r"), ("两人关系 −5", "r")), reply=True),
    msg("阿木", "替补 · 中路", "这赛段没轮到我上场，我就在旁边看大家练。压力倒是降了点。", chips(("心情 −1.4", "r"), ("压力 −4", "g"))),
])

BILL = """
<div class="t">星火电竞 · 第 1 赛段账单</div><div class="t2">第 1 年 · 1/12 · No.0001</div>
<div class="sec">收入</div>
<div class="ln"><span class="k">直播 <i>Nimbus</i></span><span class="dots"></span><span class="g">+10,395</span></div>
<div class="ln"><span class="k">商务分成 <i>Wren</i></span><span class="dots"></span><span class="g">+20,637</span></div>
<div class="ln"><span class="k">赞助合约 ×2</span><span class="dots"></span><span class="g">+31,917</span></div>
<div class="ln"><span class="k">奖金</span><span class="dots"></span><span>0</span></div>
<div class="sec">支出</div>
<div class="ln"><span class="k">薪资 <i>7 人</i></span><span class="dots"></span><span class="r">−68,257</span></div>
<div class="ln"><span class="k">粉丝见面会亏本</span><span class="dots"></span><span class="r">−27,058</span></div>
<div class="note">　来的人比预想少一半，场地费照付。俱乐部人气 +1</div>
<div class="hr"></div>
<div class="ln"><span class="k">收入合计</span><span class="dots"></span><span class="g">+62,949</span></div>
<div class="ln"><span class="k">支出合计</span><span class="dots"></span><span class="r">−95,315</span></div>
<div class="ln tot"><span class="k">本赛段净额</span><span class="dots"></span><span class="r">−32,366</span></div>
<div class="hr"></div>
<div class="ln"><span class="k">资金</span><span class="dots"></span><span>1,185,804 → 1,153,438</span></div>
<div class="note">拉赞助 第 1 次：成功率 37% → 失败</div>
<div class="stamp">亏损</div>
"""

TEAM = """<h2>战队变化</h2>
<div class="row"><span>人气</span><span>43.8 → 42.7 <b class="r">−1.1</b></span></div>
<div class="row"><span>战队默契</span><span>60.0 → 61.3 <b class="g">+1.3</b></span></div>
<div class="row"><span>实力 前期 / 团战 / 后期</span><span>56.7 / 58.4 / 51.9 <b class="g">+0.2</b></span></div>
<div class="row"><span>绝活</span><span style="opacity:.6">本赛段没有变化</span></div>
"""

HTML = f"""<!doctype html><html><head><meta charset="utf-8"><style>{CSS}</style></head><body>
<div class="head"><h1>第 1 赛段结算</h1><span class="sub">使用行动点 8，浪费 0</span><span class="go">下一赛段</span></div>
<div class="main">
  <div class="chat"><h2>队员们说</h2>{CHAT}</div>
  <div class="side"><div class="bill">{BILL}</div><div class="team">{TEAM}</div></div>
</div></body></html>"""

if __name__ == "__main__":
    import os
    here = os.path.dirname(os.path.abspath(__file__))
    with open(os.path.join(here, "mockup.html"), "w", encoding="utf-8") as f:
        f.write(HTML)
    print("wrote mockup.html")
