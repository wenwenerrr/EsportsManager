# 自动模拟器与平衡验证报告（Story 014）

> 生成：2026-10-30。本节以下内容由 `Assets/Scripts/Editor/Simulation/` 自动生成（重跑：Unity 菜单 Tools/Simulation，或 `-executeMethod EsportsManager.EditorTools.Simulation.SimEntry.RunBatch`）；最后的“结论与建议”为人工分析。

## 0. 运行设置

- 规则：2026-10-30 版（冠军疲劳 → **媒体邀约**；破产 → **财务危机 → 被解雇 → 新聘书继续**；挂牌流拍自动以身价 × 0.6 卖给联赛）。机器人被解雇后接受最强的一份解雇聘书继续，因此“名次 / 冠军”按每年总决赛时执教的俱乐部计（原型里破产 = 第 8 名）
- **C# 无界面模拟器**：真实游戏代码（`LeagueWorld` 生成 / 预热 / 聘书 / 接手 / 赛段流水线、`SeasonFlow` 赛事、`TransferWindow` 全部玩家决策走公开 API、`LeagueAi`），玩家俱乐部由 16 个机器人操作（移植自 `tools/sim/sim5.py` fixG）
- 种子 1000–1119（120 个）× 预热 + 3 年 × 3 份聘书（强 / 中 / 弱）× 16 个机器人；另有全 AI 联赛 5 年（TV / LV / XV 指标）
- 配置 = `Assets/Data` 发布值：克制 s 0.22、κ_s 0.025、每队挖角报价 2、青训 8、选拔 t_max 0.1、R_ref 0.942、明星标签门槛 15
- 对照：**Py fixG** = `tools/sim/run_fixG.py`（2026-10-27 原型，同样 120 个种子编号）；**Py 当前** = fixG + s 0.22 / κ_s 0.025 / 8 青训 / t_max 0.10（只改配置的部分；2 次挖角、留人 max 规则等代码改动 Python 没有）。种子编号相同但随机数实现不同，只能统计一致，不能逐局一致
- 耗时：发布配置 456 秒，WI 冻结 12 秒；决定论：种子 1000, 1001 单线程重跑与批量（多线程）结果的状态哈希完全相同
- 自检：机器人被拒的计划 0 次；转会期卡住交给 AI 规则 6 次；每个机器人世界的预热与全 AI 预热完全相同（状态哈希）：是

## 1. 各机器人结果（3 份聘书合并；冠军 = 年度总决赛冠军；破产 = 游戏结束）

| bot | 冠军率 Y1-3 C# | Py fixG | Py 当前 | Y1 冠军率 强/中/弱 C# | Py fixG | 平均名次 C# | Py fixG | 前四 C# | 被解雇 Y2 / Y3 C# | 破产 Py fixG |
|---|---|---|---|---|---|---|---|---|---|---|
| idle | 0.3 | 0.2 | 0.1 | 0.0/0.0/0.0 | 0.8/0.8/0.0 | 6.35 | 7.16 | 16 | 21.9% / 62.5% | 37.8% / 81.7% |
| ai | 9.3 | 11.3 | 12.6 | 13.3/5.8/2.5 | 11.7/10.0/7.5 | 4.59 | 4.47 | 49 | 0.0% / 0.0% | 0.3% / 1.4% |
| balanced | 12.0 | 14.8 | 16.9 | 23.3/10.8/4.2 | 20.0/16.7/10.0 | 4.27 | 4.15 | 55 | 0.0% / 0.0% | 0.0% / 0.3% |
| early | 9.2 | 13.1 | 14.5 | 16.7/8.3/4.2 | 18.3/15.0/6.7 | 4.42 | 4.26 | 55 | 0.0% / 0.0% | 0.0% / 0.8% |
| mid | 9.8 | 14.4 | 15.5 | 20.8/10.0/4.2 | 13.3/15.0/11.7 | 4.45 | 4.34 | 52 | 0.0% / 0.0% | 0.3% / 0.6% |
| late | 9.2 | 12.4 | 13.4 | 20.0/6.7/1.7 | 14.2/11.7/9.2 | 4.50 | 4.33 | 51 | 0.0% / 0.0% | 0.0% / 0.3% |
| star | 12.8 | 15.5 | 15.8 | 26.7/11.7/3.3 | 18.3/15.0/11.7 | 4.22 | 4.11 | 56 | 0.0% / 0.0% | 0.0% / 0.3% |
| business | 0.1 | 0.3 | 0.3 | 0.8/0.0/0.0 | 1.7/0.8/0.0 | 6.78 | 6.70 | 10 | 0.0% / 0.0% | 0.0% / 0.0% |
| counter | 12.1 | 15.6 | 17.2 | 20.8/10.8/5.0 | 15.8/15.8/10.8 | 4.28 | 4.23 | 55 | 0.0% / 0.0% | 0.0% / 0.3% |
| greedy | 25.4 | 26.6 | 26.5 | 36.7/25.8/16.7 | 33.3/26.7/12.5 | 3.39 | 3.31 | 70 | 0.0% / 0.0% | 0.0% / 0.3% |
| prerest | 14.4 | 20.1 | 19.3 | 20.8/15.0/1.7 | 20.0/17.5/10.8 | 4.18 | 3.91 | 55 | 0.0% / 0.0% | 0.0% / 0.3% |
| contract | 11.1 | 14.0 | 15.3 | 23.3/10.8/4.2 | 20.0/16.7/10.0 | 4.43 | 4.35 | 51 | 0.0% / 0.0% | 0.0% / 0.3% |
| scout | 15.5 | 16.4 | 17.5 | 23.3/10.8/4.2 | 20.0/16.7/10.0 | 4.04 | 4.04 | 59 | 0.0% / 0.0% | 0.0% / 0.3% |
| kda | 9.4 | 13.9 | 14.2 | 16.7/7.5/4.2 | 19.2/14.2/6.7 | 4.42 | 4.28 | 54 | 0.0% / 0.0% | 0.0% / 0.6% |
| bidup | 12.1 | 12.8 | 13.8 | 23.3/10.8/4.2 | 20.0/16.7/10.0 | 4.27 | 4.28 | 56 | 0.0% / 0.0% | 0.0% / 0.3% |
| norest | 0.6 | 0.9 | 1.1 | 3.3/0.0/0.0 | 1.7/3.3/2.5 | 6.02 | 6.16 | 25 | 0.3% / 2.2% | 1.1% / 12.8% |

- Best bot per seed-offer (score = ranks - 10/title over 3 yrs, ties split): greedy 40%, scout 11%, ai 9%, prerest 8%, counter 5%, star 5%, late 4%, bidup 4%, mid 3%, contract 3%, idle 3%, balanced 2%, kda 2%, early 2%
- Repeat-title rate by bot: ai 37% (n=57), balanced 28% (n=87), early 19% (n=73), mid 20% (n=81), late 20% (n=70), star 33% (n=91), counter 26% (n=92), greedy 41% (n=184), prerest 26% (n=103), contract 21% (n=82), scout 41% (n=101), kda 25% (n=73), bidup 29% (n=93), idle 0% (n=1), business 0% (n=1)
- Chem/mood gaps by bot (Y2, player - AI): ai -0.2/-0.5, balanced +6.4/-0.4, early +7.5/-0.3, mid +7.2/-0.5, late +7.6/-0.5, star +6.5/-0.3, counter +7.3/+0.1, greedy +5.6/+1.1, prerest +6.9/+4.0, contract +3.2/-4.8, scout +5.5/+1.8, kda +7.4/-0.2, bidup +6.3/-0.1

## 2. 平衡验证总表（全系统；六份 GDD + 创意总监目标）

| id | 项目 | 目标 | C# 测量 | C# | Py fixG 测量 | fixG | Py 当前 | 当前 |
|---|---|---|---|---|---|---|---|---|
| BV4a / CD | max annual title rate of any bot | <= 35% | greedy 25.4% | **PASS** | greedy 26.6% | PASS | greedy 26.5% | PASS |
| BV4b / CD | bots with >= 5% titles | >= 4 | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | **PASS** | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | PASS | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | PASS |
| BV4c / CD | prerest title edge over balanced | <= +5 pp | +2.3 pp (14.4 vs 12.0) | **PASS** | +5.3 pp (20.1 vs 14.8) | FAIL | +2.4 pp (19.3 vs 16.9) | PASS |
| LV9 / CD | strong offer: max Y1 title rate over bots | <= 35% | greedy 36.7% (sensible median 20.8%) | **FAIL** | greedy 33.3% (sensible median 19.2%) | PASS | greedy 30.8% (sensible median 21.7%) | PASS |
| LV9 (info) | mid offer: max Y1 title rate | record | greedy 25.8% | **INFO** | greedy 26.7% | INFO | greedy 25.8% | INFO |
| LV9 / CD | weak offer: best-bot Y1 title rate | >= 3% | greedy 16.7% (sensible median 4.2%) | **PASS** | greedy 12.5% (sensible median 10.0%) | PASS | greedy 15.8% (sensible median 8.3%) | PASS |
| EV4 / CD | sensible bots fired within 2 yrs (worst; Python: bankrupt) | < 10% | ai 0.0% (by Y3 worst ai 0.0%) | **PASS** | ai 0.3% (by Y3 worst ai 1.4%) | PASS | ai 0.0% (by Y3 worst ai 1.4%) | PASS |
| CD fun | seed-years where the 7 competitive plans finish within one rank | well below 54-77% | 34.8% (median spread 2.0) | **PASS** | 27.9% (median spread 3.0) | PASS | 32.3% (median spread 2.0) | PASS |
| LV3a / CD | same fixed strategy wins twice in a row: P(title t+1 \| title t), worst bot | <= 30% | greedy 41% (n=184) | **FAIL** | greedy 30% (n=192) | PASS | greedy 32% (n=194) | FAIL |
| LV3b | all-AI league repeat champion (same club next year) | <= 35% | 34.5% | **PASS** | 14.5% | PASS | 17.7% | PASS |
| LV2 / CD | Y2 player-vs-AI starters chemistry gap (worst sensible bot) | \|gap\| <= 10 | late +7.6 | **PASS** | late +3.4 | PASS | balanced +2.7 | PASS |
| LV2 | Y2 player-vs-AI mood gap (worst sensible bot) | \|gap\| <= 10 | contract -4.8 | **PASS** | prerest +7.5 | PASS | prerest +7.4 | PASS |
| CD cycle | full-system X-lean vs Y-lean (X beats Y, \|strength diff\|<=1.5, lean>=2): eq p of X side | 0.45-0.55 each | E>L 0.527 (n=1919) / M>E 0.521 (n=1645) / L>M 0.533 (n=1580) | **PASS** | E>L 0.550 (n=1585) / M>E 0.540 (n=1424) / L>M 0.552 (n=1464) | FAIL | E>L 0.547 (n=1630) / M>E 0.536 (n=1439) / L>M 0.548 (n=1483) | PASS |
| XV2 / CD | player seed-years with >= 1 poach offer (sensible bots pooled) | >= 50% | 30.3% (n=14040) | **FAIL** | 9.4% (n=14017) | FAIL | 9.7% (n=14033) | FAIL |
| XV2 | champion seed-years with >= 1 poach offer | >= 80% | 42.4% (n=1751) | **FAIL** | 15.7% (n=2170) | FAIL | 19.3% (n=2294) | FAIL |
| XV3 / CD | AI-AI deals (listed + poach) per window | >= 3 | mean 4.49 (poach 1.70, listed 2.79) | **PASS** | mean 2.90 (poach 0.39, listed 2.51) | FAIL | mean 2.86 (poach 0.35, listed 2.52) | FAIL |
| XV4a | auction unsold rate (all-AI league) | <= 40% | 37.7% of 6.9 lots/yr | **PASS** | 50.0% of 6.9 lots/yr | FAIL | 50.6% of 7.0 lots/yr | FAIL |
| XV4b / LV7b | AI bidders per lot | >= 1.5 | 1.49 | **FAIL** | 0.93 | FAIL | 0.92 | FAIL |
| LV7c | AI poach offers per year (all-AI league) | >= 1 / yr | offers 2.13, accepted 1.70; years with >= 1 offer 43% | **PASS** | offers 0.48, accepted 0.39; years with >= 1 offer 30% | FAIL | offers 0.45, accepted 0.35; years with >= 1 offer 28% | FAIL |
| LV7a | AI club-years with a league loan / debt | <= 10% | 0.4% | **PASS** | 0.8% | PASS | 0.8% | PASS |
| LV8a / CD | AI starters mean R_main by year Y0..Y5 (all-AI league) | non-decreasing | 58.3 62.0 64.5 66.8 69.0 70.9 (seed-years declining 0%) | **PASS** | 60.2 63.4 65.7 67.6 69.5 71.1 (seed-years declining 0%) | PASS | 60.2 63.5 65.7 67.7 69.5 71.3 (seed-years declining 0%) | PASS |
| LV8b | year-to-year rank correlation (strength / finals place) | 0.3-0.7 | 0.65 / 0.45 | **PASS** | 0.59 / 0.32 | PASS | 0.59 / 0.33 | PASS |
| LV4 | AI champion style / style frequency (max) | <= 1.6 | invade 1.11 (invade 1.11, late 0.91, star 1.06, teamfight 0.94) | **PASS** | star 1.26 (invade 0.94, late 0.96, star 1.26, teamfight 0.92) | PASS | star 1.07 (invade 0.92, late 1.02, star 1.07, teamfight 1.01) | PASS |
| LV5 | year-ends with all four styles present (declared style / visible label) | >= 80% | 81% / 62% (labels: star: 2146, invade: 966, late: 893, teamfight: 795) | **PASS** | 85% / 68% (labels: {'star': 1940, 'invade': 998, 'late': 993, 'teamfight': 869}) | PASS | 84% / 68% (labels: {'star': 1937, 'invade': 1014, 'late': 981, 'teamfight': 868}) | PASS |
| LV6 | AI style switches per club-year; A->B->A share | 0.1-0.5; <= 10% | 0.14; 0% | **PASS** | 0.14; 0% | PASS | 0.14; 0% | PASS |
| LV1 (restated) | idle: Y1 mean rank; seed-offers with Y1 rank >= 6 or fired; fired by Y2 (Python: bankrupt = rank 8) | Y1 rank >= 6 or bankrupt | 5.96; 83%; 22% | **FAIL** | 6.03; 88%; 38% | PASS | 6.06; 90%; 42% | PASS |
| GV2 | specialists & balanced beat idle (per seed-offer, mean rank Y1-3); specialist vs balanced each better | >= 70%; each >= 25% | beat idle: early 88%, mid 89%, late 87%, star 89%, balanced 90%; vs balanced (spec better/worse): early 40/60, mid 38/62, late 36/64, star 55/45 | **PASS** | beat idle: early 99%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 41/59, mid 40/60, late 41/59, star 56/44 | PASS | beat idle: early 100%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 37/63, mid 38/62, late 35/65, star 44/56 | PASS |
| GV3 (restated) | specialties end Y1: early/mid/late/star/greedy (balanced record); league signed share Y1 / Y1-5; from training | each 1-3; 10-25%; >= 50% | 1.61/1.75/1.68/0.99/1.71 (bal 0.79); 20.1% / 32.2%; 98% | **FAIL** | 1.88/1.82/1.84/1.14/1.70 (bal 0.93); 23.4% / 34.0%; 99% | PASS | 1.86/1.83/1.84/1.16/1.73 (bal 0.96); 23.4% / 34.2%; 98% | PASS |
| GV4 | no-rest (high stress) vs resting team: Y1 roster phase-rating growth | >= 30% less | norest 2.39 vs balanced 4.49 (-47%); avg starter stress 77 vs 50 | **PASS** | norest 2.00 vs balanced 4.05 (-51%); avg starter stress 80 vs 51 | PASS | norest 2.01 vs balanced 4.01 (-50%); avg starter stress 79 vs 51 | PASS |
| EV1 (restated) | business bot: fired; non-prize income top-2 (seed-years); Y2 finals rank 5-8 | 0; >= 80%; >= 80% | 0.0%; 88%; 94% | **PASS** | 0.0%; 91%; 95% | PASS | 0.0%; 92%; 96% | PASS |
| EV2a | "funds never fall over 24 segments AND >= 1 title" (worst bot) | <= 5% | idle 0.0% | **PASS** | idle 0.0% | PASS | idle 0.0% | PASS |
| EV2b / XV1 | Y1 champion: Y2 wages paid / Y1 (median; all-AI league / player bots) | >= 1.20 | 1.22 / 1.29 (n=589) | **PASS** | 1.33 / 1.38 (n=692) | PASS | 1.42 / 1.40 (n=719) | PASS |
| EV3 (balanced) | Y2 income/wages median; income mix sp/live/biz/prize/ev % | 0.9-1.1; 40/25/20/15 +-8 | 0.89; 52/13/18/15/1 | **FAIL** | 0.96; 47/18/18/15/1 | PASS | 0.96; 47/18/18/16/1 | PASS |
| EV3 (ai) | Y2 income/wages median; income mix sp/live/biz/prize/ev % | 0.9-1.1; 40/25/20/15 +-8 | 0.95; 46/21/20/12/1 | **PASS** | 0.93; 44/21/21/12/1 | PASS | 0.96; 44/21/21/12/1 | PASS |
| EV5 | WI over 5 years (all-AI league): min/median/max; seeds always in range | 0.85-1.2 | 1.04/1.11/1.19; 100% | **PASS** | 0.95/1.02/1.09; 100% | PASS | 0.94/1.02/1.07; 100% | PASS |
| TV1 | league players (signed+free) after each window, 5 yrs: min/median/max; free pool max | 80-95; <= 35 | 77/85/92; 41 | **FAIL** | 74/83/91; 35 | FAIL | 74/83/91; 35 | FAIL |
| TV2 | scouted mean true pot vs auctioned youth (all-AI / all runs); scout cost / youth price | >= 5 lower; <= 0.3 | scout 61.1 vs youth 71.5 / 71.8; cost/price 0.18 | **PASS** | scout 60.6 vs youth 69.3 / 69.3; cost/price 0.26 | PASS | scout 59.5 vs youth 69.9 / 70.4; cost/price 0.25 | PASS |
| TV3 | league popularity range (record) | record | 43.2-55.1 (median 50.3) | **INFO** | 41.3-48.3 (median 45.0) | INFO | 41.3-49.2 (median 44.9) | INFO |

C#：PASS 27，FAIL 9；Py fixG：PASS 27，FAIL 9；Py 当前：PASS 28，FAIL 8

## 3. 单场模型与公式层（match.md BV1–BV3、BV5；growth.md GV1、GV5；游戏自己的 MatchFormulas / GrowthSystem）

完整示例自检（s 0.22）：S_A 66.296/61.236/56.322（文档 66.296/61.236/56.322），S_B 57.849/62.909/69.583（57.849/62.909/69.583），Base -1.451（文档在 s 0.22 下 −1.452），A 入侵 vs B 发育 p₀ 0.457

| id | 项目 | 目标 | C#（发布 s 0.22、κ_s 0.025） | C#（fixG s 0.25、κ_s 0.03） | 结论 |
|---|---|---|---|---|---|
| BV1 | 克制方均衡胜率（b = 9，每组 1000 对） | 三组 0.51–0.55，差 ≤ 0.02；对均衡 0.47–0.53 | E>L 0.524 / M>E 0.519 / L>M 0.522；对均衡 0.501/0.495/0.503 | E>L 0.526 / M>E 0.521 / L>M 0.524；对均衡 0.501/0.495/0.503 | **PASS** |
| BV1 (记录) | b = 12 / b = 0 | 记录 | b12 E>L 0.537 M>E 0.541 L>M 0.537；b0 0.503/0.498/0.498 | | INFO |
| BV2 | 己方三种战术 p₀ 的 max − min（每个 B 战术） | 平均 0.02–0.08，最大 ≤ 预算对应 0.0935 | 平均 0.0402，最大 0.0822（b 0 平均 0.0256） | 平均 0.0402，最大 0.0822 | **PASS** |
| BV3 | 三阶段平均差 3 / 5 / 10 的均衡 p₀（同战术） | 参考 0.62 / 0.70 / 0.82 | 0.607 / 0.673 / 0.809（同战术 0.607 / 0.673 / 0.810） | 0.607 / 0.673 / 0.809 | INFO |
| BV5 | 同一阵容压力 50 → 20 的单局 p₀ 提升 | ≤ 4 个百分点 | 平均 +1.70，最大 +1.79 个百分点 | 平均 +2.04，最大 +2.15 | **PASS** |
| GV1 | 21 岁潜力 65、每年 6 点练一个阶段：第一年阶段涨幅 | +8～13 | 最小 11.92，最大 12.64，平均 12.24（打野前期带重点维度 3 年：12.48 / 6.47 / 2.57） | 平均 12.24 | **PASS** |
| GV5 | 每个绝活单独给 A 方（完整示例，A 入侵、B 发育）的 ΔG | 0.6–0.9 | 16/16 在范围内（明细见第 4 节） | 16/16 | **PASS** |

## 4. 复测文档中标 * / “014 重测”的数值

| 项目 | 文档原值 | C# 复测（发布配置） | Python 当前值 | 说明 |
|---|---|---|---|---|
| BV1（s 0.22） | 约 0.52* | E>L 0.524、M>E 0.519、L>M 0.522 | 见第 3 节 | 1000 对 / 组，种子 1 |
| BV5（κ_s 0.025） | 约 +1.7* 个百分点 | 平均 +1.70、最大 +1.79 | — | |
| BV4 赛前休息优势（κ_s 0.025） | fixG +5.3 个百分点（κ_s 0.03） | +2.3 pp (14.4 vs 12.0) **PASS** | +2.4 pp (19.3 vs 16.9) PASS | |
| R_ref（全 AI、WI 固定 1.0、各年 R 中位数） | 0.942* | **0.9668**（各年 0.960 0.938 0.959 0.983 0.995） | 0.9435 | 当前配置 wi_ref 0.942 |
| XV2 / CD（每队 2 次报价） | fixG（1 次）：9.4% (n=14017) FAIL | 30.3% (n=14040) **FAIL** | 9.7% (n=14033) FAIL | |
| XV2（每队 2 次报价） | fixG（1 次）：15.7% (n=2170) FAIL | 42.4% (n=1751) **FAIL** | 19.3% (n=2294) FAIL | |
| LV7c（每队 2 次报价） | fixG（1 次）：offers 0.48, accepted 0.39; years with >= 1 offer 30% FAIL | offers 2.13, accepted 1.70; years with >= 1 offer 43% **PASS** | offers 0.45, accepted 0.35; years with >= 1 offer 28% FAIL | |
| TV1（8 名青训） | fixG（7 名）：74/83/91; 35 FAIL | 77/85/92; 41 **FAIL** | 74/83/91; 35 FAIL | |
| TV2（选拔 t_max 0.10） | fixG（0.05）：scout 60.6 vs youth 69.3 / 69.3; cost/price 0.26 PASS | scout 61.1 vs youth 71.5 / 71.8; cost/price 0.18 **PASS** | scout 59.5 vs youth 69.9 / 70.4; cost/price 0.25 PASS | |

GV5 绝活 ΔG（s 0.22；完整示例 A 入侵、B 发育；Δeq = 对均衡胜率的影响）：

| 绝活 | ΔG（s 0.22） | 范围 0.6–0.9 | Δeq p | ΔG（s 0.25 对照） |
|---|---|---|---|---|
| solo_king | 0.726 | PASS | +0.0226 | 0.743 |
| top_engage | 0.851 | PASS | +0.0265 | 0.856 |
| top_late | 0.636 | PASS | +0.0188 | 0.619 |
| jungle_king | 0.871 | PASS | +0.0271 | 0.891 |
| jungle_support | 0.843 | PASS | +0.0263 | 0.852 |
| jungle_ops | 0.636 | PASS | +0.0188 | 0.619 |
| mid_lane | 0.822 | PASS | +0.0256 | 0.842 |
| tempo_mid | 0.757 | PASS | +0.0235 | 0.769 |
| mid_mage | 0.670 | PASS | +0.0196 | 0.653 |
| adc_lane | 0.822 | PASS | +0.0256 | 0.842 |
| adc_reaper | 0.776 | PASS | +0.0242 | 0.785 |
| late_king | 0.807 | PASS | +0.0229 | 0.786 |
| sup_roam | 0.822 | PASS | +0.0256 | 0.842 |
| iron_wall | 0.622 | PASS | +0.0194 | 0.634 |
| nanny | 0.636 | PASS | +0.0188 | 0.619 |
| tactical_brain | 0.616 | PASS | +0.0192 | 0.625 |

## 4b. 新规则（2026-10-30）：媒体邀约、财务危机与解雇、流拍自动出售

**连冠（LV3，媒体邀约取代冠军疲劳）**：同一固定策略连续两年夺冠（最差机器人）greedy 41% (n=184) **FAIL**；全 AI 联赛卫冕率 34.5% **PASS**（Py fixG 冠军疲劳下 14.5%）。全 AI 卫冕冠军次年平均名次 2.67，进前四 83%。

**媒体邀约（每个俱乐部年）**：

| 样本 | 俱乐部年 | 邀约 | 接受 | 拒绝 | 接受率 | 邀约收入 | 首发平均压力 |
|---|---|---|---|---|---|---|---|
| 全 AI：卫冕冠军 | 600 | 10.67 | 9.75 | 0.92 | 91% | 17.6 万 | 47.8 |
| 全 AI：其他俱乐部 | 4200 | 7.87 | 6.87 | 1.00 | 87% | 11.0 万 | 48.9 |
| 玩家机器人（合理 13 个）：卫冕年 | 1577 | 9.73 | 8.14 | 1.59 | 84% | 14.3 万 | 48.5 |
| 玩家机器人（合理 13 个）：其他年 | 12463 | 7.83 | 6.61 | 1.22 | 84% | 10.5 万 | 48.6 |
| business（全接） | 1080 | 7.59 | 7.59 | 0.00 | 100% | 11.9 万 | 54.3 |
| idle（全不回应 = 拒绝） | 1080 | 6.39 | 0.73 | 5.66 | 11% | 1.2 万 | 56.1 |

**被解雇率**（财务危机宽限 2 段用完；目标：合理机器人 < 10%）：

| bot | 2 年内（合并） | 3 年内（合并） | 强 | 中 | 弱 | 每次运行的危机次数 | 危机化解 % | 自救卖人 / 运行 |
|---|---|---|---|---|---|---|---|---|
| idle | 21.9% | 62.5% | 65.0% | 61.7% | 60.8% | 0.69 | 1% | 1.19 |
| ai | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.31 |
| balanced | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| early | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| mid | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.00 |
| late | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| star | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| business | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.00 |
| counter | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| greedy | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| prerest | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.01 |
| contract | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.00 |
| scout | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.03 |
| kda | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.00 |
| bidup | 0.0% | 0.0% | 0.0% | 0.0% | 0.0% | 0.00 | — | 0.05 |
| norest | 0.3% | 2.2% | 1.7% | 2.5% | 2.5% | 0.04 | 29% | 0.09 |

合理机器人合计：2 年内被解雇 0.0%，3 年内 0.0%（按聘书 强 0.0% / 中 0.0% / 弱 0.0%）。

**财务危机与队员自掏腰包**（全部 16 个机器人 × 3 份聘书 × 120 个种子 = 5760 次运行）：危机 261 次（4.4% 的运行至少一次），化解 6 次（2%）；危机赛段 508 个；自掏腰包 66 次（每个危机赛段 0.13 次；53 次运行出现过），平均每次 1.3 万，合计 89 万。

**挂牌流拍自动卖给联赛**（transfer.md 6）：全 AI 联赛每个转会期 1.15 人（因名单 / 末位主分路保护留队 0.00 人），平均价 18.9 万；挂牌 3.93 件 / 期，其中流拍 29%。玩家机器人每个转会期 0.08 人。

## 5. 额外测量

**5.1 “明星”标签占比**（联赛风格标签，明星路领先 ≥ 15；年末，全 AI 联赛）：第 1–5 年 44.7%（2146/4800 个俱乐部年），预热年 39.0%。

明星路领先（= 某路主分路首发评分 − 各队该路首发中位数，取最大一路）分位数：p25 8.0、p50 13.9、p75 19.3、p90 23.9。不同门槛下的“明星”占比：≥8：75%，≥12：58%，≥15：45%，≥18：31%，≥20：22%，≥25：8%

**5.2 替补心情分布**（全 AI 联赛第 1–5 年，每个赛段结束时；§4.6：替补每段 −m_play 4，回归 0.05 × (50 − 心情)）：替补平均 21.9（89,756 个样本），首发平均 83.7。

| 心情 | =0 | 0–10 | 10–20 | 20–30 | 30–40 | 40–50 | 50–60 | 60–70 | 70–80 | 80–90 | 90–100 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 替补 % | 35.0 | 13.7 | 8.3 | 8.4 | 9.1 | 8.9 | 7.1 | 4.8 | 2.7 | 1.5 | 0.5 |
| 首发 % | 0.1 | 1.0 | 1.3 | 1.5 | 1.9 | 2.6 | 4.1 | 6.8 | 10.4 | 16.2 | 54.2 |

连续坐替补的赛段数与平均心情：1–2 段 49.6（8,957），3–5 段 40.5（13,196），6–11 段 27.5（25,659），12 段以上 6.8（41,944）

**5.3 第一个转会期的重谈要价比**（market / current，市场年薪 ÷ 现年薪；只有 ≥ 1.2 的人会提出重谈）：

| 样本 | 次数 | 每队 / 每次 | p10 | p25 | p50 | p75 | p90 | 最大 | ≥ 2× | ≥ 3× | 同意 % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 预热年转会期（全联赛） | 3938 | 4.10 | 1.36 | 1.55 | 1.91 | 2.26 | 2.57 | 3.70 | 43.2% | 1.5% | 78% |
| 第 1 年转会期（全 AI 联赛） | 1210 | 1.26 | 1.24 | 1.30 | 1.44 | 1.62 | 1.80 | 2.47 | 3.2% | 0.0% | 66% |
| 玩家俱乐部第一个转会期（全部机器人 × 聘书） | 7962 | 1.38 | 1.24 | 1.29 | 1.42 | 1.58 | 1.76 | 2.62 | 1.7% | 0.0% | 61% |

分解（预热年 + 第 1 年，3795 个有年初快照的请求；market/current = 年初差距 × 基础年薪变化 × 荣誉/绝活加成变化 × WI 变化）：中位数 年初差距 1.10、基础 1.08、加成 1.42、WI 1.13；对 log 比值的平均贡献 年初差距 16% / 基础 14% / 加成 52% / WI 17%。

按荣誉分组的中位要价比（预热年 + 第 1 年）：荣誉 0：1.41（1027），30–60：1.73（1884），70–80：2.04（1424），100：2.19（813）；有绝活的请求中位 1.78。

## 7. 诊断（全 AI 联赛，发布配置）

- Y1: AI income/wages median 0.96; funds median 61.6 wan; roster mean 6.82; R_league 0.883; WI 1.139; choices auction/scout/sell/skip 5.8/0.2/1.2/0.8; released 2.7 renewed 12.5; fire sales 0.2; retired 5.0; reneg asked/agree 10.1/6.7; poach offers/acc/ret 7.63/5.98/1.66; lots 6.1 sold 5.9
- Y2: AI income/wages median 0.95; funds median 38.6 wan; roster mean 6.82; R_league 0.884; WI 1.121; choices auction/scout/sell/skip 3.9/0.2/2.4/1.5; released 4.2 renewed 18.1; fire sales 0.9; retired 6.4; reneg asked/agree 7.5/3.5; poach offers/acc/ret 2.16/1.79/0.37; lots 7.2 sold 5.2
- Y3: AI income/wages median 0.99; funds median 29.5 wan; roster mean 6.44; R_league 0.928; WI 1.104; choices auction/scout/sell/skip 2.8/0.4/2.7/2.1; released 3.5 renewed 19.6; fire sales 1.4; retired 6.0; reneg asked/agree 6.8/2.7; poach offers/acc/ret 0.58/0.48/0.11; lots 7.3 sold 3.9
- Y4: AI income/wages median 1.04; funds median 29.2 wan; roster mean 6.21; R_league 0.966; WI 1.100; choices auction/scout/sell/skip 2.4/0.5/2.7/2.4; released 2.8 renewed 19.7; fire sales 1.2; retired 5.2; reneg asked/agree 7.0/2.6; poach offers/acc/ret 0.19/0.19/0.00; lots 7.0 sold 3.6
- Y5: AI income/wages median 1.04; funds median 28.0 wan; roster mean 6.13; R_league 0.964; WI 1.107; choices auction/scout/sell/skip 2.0/0.4/3.0/2.7; released 2.5 renewed 19.2; fire sales 1.2; retired 4.7; reneg asked/agree 6.7/2.2; poach offers/acc/ret 0.09/0.08/0.01; lots 7.1 sold 3.0
- Warm-up Y0: AI income/wages median 1.72; funds median 102.2 wan; prize share 14%
- All-AI Y1 income mix sp/live/biz/prize: 48%/21%/17%/15%

