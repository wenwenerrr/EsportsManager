# 自动模拟器与平衡验证报告（Story 014）

> 生成：2026-10-29。本节以下内容由 `Assets/Scripts/Editor/Simulation/` 自动生成（重跑：Unity 菜单 Tools/Simulation，或 `-executeMethod EsportsManager.EditorTools.Simulation.SimEntry.RunBatch`）；最后的“结论与建议”为人工分析。

## 0. 运行设置

- **C# 无界面模拟器**：真实游戏代码（`LeagueWorld` 生成 / 预热 / 聘书 / 接手 / 赛段流水线、`SeasonFlow` 赛事、`TransferWindow` 全部玩家决策走公开 API、`LeagueAi`），玩家俱乐部由 16 个机器人操作（移植自 `tools/sim/sim5.py` fixG）
- 种子 1000–1119（120 个）× 预热 + 3 年 × 3 份聘书（强 / 中 / 弱）× 16 个机器人；另有全 AI 联赛 5 年（TV / LV / XV 指标）
- 配置 = `Assets/Data` 发布值：克制 s 0.22、κ_s 0.025、每队挖角报价 2、青训 8、选拔 t_max 0.1、R_ref 0.942、明星标签门槛 15
- 对照：**Py fixG** = `tools/sim/run_fixG.py`（2026-10-27 原型，同样 120 个种子编号）；**Py 当前** = fixG + s 0.22 / κ_s 0.025 / 8 青训 / t_max 0.10（只改配置的部分；2 次挖角、留人 max 规则等代码改动 Python 没有）。种子编号相同但随机数实现不同，只能统计一致，不能逐局一致
- 耗时：发布配置 453 秒，WI 冻结 13 秒，fixG 对照配置 441 秒；决定论：种子 1000, 1001 单线程重跑与批量（多线程）结果的状态哈希完全相同
- 自检：机器人被拒的计划 0 次；转会期卡住交给 AI 规则 2 次；每个机器人世界的预热与全 AI 预热完全相同（状态哈希）：是

## 1. 各机器人结果（3 份聘书合并；冠军 = 年度总决赛冠军；破产 = 游戏结束）

| bot | 冠军率 Y1-3 C# | Py fixG | Py 当前 | Y1 冠军率 强/中/弱 C# | Py fixG | 平均名次 C# | Py fixG | 前四 C# | 破产 Y2 / Y3 C# | Py fixG |
|---|---|---|---|---|---|---|---|---|---|---|
| idle | 0.1 | 0.2 | 0.1 | 0.8/0.0/0.0 | 0.8/0.8/0.0 | 7.17 | 7.16 | 7 | 33.3% / 73.1% | 37.8% / 81.7% |
| ai | 11.5 | 11.3 | 12.6 | 15.8/6.7/3.3 | 11.7/10.0/7.5 | 4.41 | 4.47 | 49 | 0.0% / 1.9% | 0.3% / 1.4% |
| balanced | 15.7 | 14.8 | 16.9 | 22.5/14.2/7.5 | 20.0/16.7/10.0 | 4.10 | 4.15 | 57 | 0.0% / 0.6% | 0.0% / 0.3% |
| early | 11.9 | 13.1 | 14.5 | 17.5/7.5/6.7 | 18.3/15.0/6.7 | 4.28 | 4.26 | 54 | 0.0% / 0.3% | 0.0% / 0.8% |
| mid | 12.7 | 14.4 | 15.5 | 24.2/11.7/5.0 | 13.3/15.0/11.7 | 4.32 | 4.34 | 52 | 0.0% / 0.3% | 0.3% / 0.6% |
| late | 12.2 | 12.4 | 13.4 | 24.2/8.3/5.8 | 14.2/11.7/9.2 | 4.33 | 4.33 | 53 | 0.0% / 0.3% | 0.0% / 0.3% |
| star | 16.1 | 15.5 | 15.8 | 23.3/15.0/7.5 | 18.3/15.0/11.7 | 4.05 | 4.11 | 58 | 0.0% / 0.3% | 0.0% / 0.3% |
| business | 0.1 | 0.3 | 0.3 | 0.8/0.0/0.0 | 1.7/0.8/0.0 | 6.75 | 6.70 | 10 | 0.0% / 0.0% | 0.0% / 0.0% |
| counter | 14.2 | 15.6 | 17.2 | 25.0/12.5/8.3 | 15.8/15.8/10.8 | 4.24 | 4.23 | 54 | 0.0% / 0.0% | 0.0% / 0.3% |
| greedy | 24.1 | 26.6 | 26.5 | 31.7/22.5/16.7 | 33.3/26.7/12.5 | 3.52 | 3.31 | 68 | 0.0% / 0.0% | 0.0% / 0.3% |
| prerest | 16.7 | 20.1 | 19.3 | 24.2/13.3/5.0 | 20.0/17.5/10.8 | 4.10 | 3.91 | 57 | 0.0% / 0.3% | 0.0% / 0.3% |
| contract | 14.1 | 14.0 | 15.3 | 22.5/14.2/7.5 | 20.0/16.7/10.0 | 4.31 | 4.35 | 52 | 0.0% / 0.3% | 0.0% / 0.3% |
| scout | 18.0 | 16.4 | 17.5 | 22.5/14.2/7.5 | 20.0/16.7/10.0 | 3.88 | 4.04 | 60 | 0.0% / 0.0% | 0.0% / 0.3% |
| kda | 11.8 | 13.9 | 14.2 | 17.5/6.7/6.7 | 19.2/14.2/6.7 | 4.31 | 4.28 | 53 | 0.0% / 0.0% | 0.0% / 0.6% |
| bidup | 14.0 | 12.8 | 13.8 | 22.5/14.2/7.5 | 20.0/16.7/10.0 | 4.24 | 4.28 | 54 | 0.0% / 0.3% | 0.0% / 0.3% |
| norest | 1.1 | 0.9 | 1.1 | 4.2/2.5/1.7 | 1.7/3.3/2.5 | 5.98 | 6.16 | 25 | 1.9% / 12.5% | 1.1% / 12.8% |

- Best bot per seed-offer (score = ranks - 10/title over 3 yrs, ties split): greedy 31%, scout 11%, ai 11%, prerest 10%, contract 5%, mid 5%, bidup 4%, balanced 4%, star 4%, counter 4%, early 3%, late 3%, kda 3%, idle 0%, business 0%
- Repeat-title rate by bot: ai 23% (n=80), balanced 22% (n=120), early 24% (n=86), mid 11% (n=97), late 13% (n=94), star 20% (n=123), counter 13% (n=112), greedy 31% (n=177), prerest 28% (n=117), contract 20% (n=110), scout 30% (n=126), kda 24% (n=84), bidup 21% (n=106), idle 0% (n=1), business 0% (n=1)
- Chem/mood gaps by bot (Y2, player - AI): ai -0.4/+1.6, balanced +6.2/+2.1, early +6.4/+1.7, mid +6.4/+1.0, late +6.1/+1.0, star +6.0/+1.7, counter +6.2/+1.5, greedy +4.8/+1.4, prerest +5.4/+5.1, contract +1.4/-3.9, scout +5.5/+3.9, kda +6.4/+1.6, bidup +6.0/+1.7

## 2. 平衡验证总表（全系统；六份 GDD + 创意总监目标）

| id | 项目 | 目标 | C# 测量 | C# | Py fixG 测量 | fixG | Py 当前 | 当前 |
|---|---|---|---|---|---|---|---|---|
| BV4a / CD | max annual title rate of any bot | <= 35% | greedy 24.1% | **PASS** | greedy 26.6% | PASS | greedy 26.5% | PASS |
| BV4b / CD | bots with >= 5% titles | >= 4 | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | **PASS** | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | PASS | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | PASS |
| BV4c / CD | prerest title edge over balanced | <= +5 pp | +0.9 pp (16.7 vs 15.7) | **PASS** | +5.3 pp (20.1 vs 14.8) | FAIL | +2.4 pp (19.3 vs 16.9) | PASS |
| LV9 / CD | strong offer: max Y1 title rate over bots | <= 35% | greedy 31.7% (sensible median 22.5%) | **PASS** | greedy 33.3% (sensible median 19.2%) | PASS | greedy 30.8% (sensible median 21.7%) | PASS |
| LV9 (info) | mid offer: max Y1 title rate | record | greedy 22.5% | **INFO** | greedy 26.7% | INFO | greedy 25.8% | INFO |
| LV9 / CD | weak offer: best-bot Y1 title rate | >= 3% | greedy 16.7% (sensible median 7.5%) | **PASS** | greedy 12.5% (sensible median 10.0%) | PASS | greedy 15.8% (sensible median 8.3%) | PASS |
| EV4 / CD | sensible bots bankrupt within 2 yrs (worst) | < 10% | ai 0.0% (by Y3 worst ai 1.9%) | **PASS** | ai 0.3% (by Y3 worst ai 1.4%) | PASS | ai 0.0% (by Y3 worst ai 1.4%) | PASS |
| CD fun | seed-years where the 7 competitive plans finish within one rank | well below 54-77% | 36.3% (median spread 2.0) | **PASS** | 27.9% (median spread 3.0) | PASS | 32.3% (median spread 2.0) | PASS |
| LV3a / CD | same fixed strategy wins twice in a row: P(title t+1 \| title t), worst bot | <= 30% | greedy 31% (n=177) | **FAIL** | greedy 30% (n=192) | PASS | greedy 32% (n=194) | FAIL |
| LV3b | all-AI league repeat champion (same club next year) | <= 35% | 13.8% | **PASS** | 14.5% | PASS | 17.7% | PASS |
| LV2 / CD | Y2 player-vs-AI starters chemistry gap (worst sensible bot) | \|gap\| <= 10 | early +6.4 | **PASS** | late +3.4 | PASS | balanced +2.7 | PASS |
| LV2 | Y2 player-vs-AI mood gap (worst sensible bot) | \|gap\| <= 10 | prerest +5.1 | **PASS** | prerest +7.5 | PASS | prerest +7.4 | PASS |
| CD cycle | full-system X-lean vs Y-lean (X beats Y, \|strength diff\|<=1.5, lean>=2): eq p of X side | 0.45-0.55 each | E>L 0.530 (n=2152) / M>E 0.524 (n=1899) / L>M 0.535 (n=1806) | **PASS** | E>L 0.550 (n=1585) / M>E 0.540 (n=1424) / L>M 0.552 (n=1464) | FAIL | E>L 0.547 (n=1630) / M>E 0.536 (n=1439) / L>M 0.548 (n=1483) | PASS |
| XV2 / CD | player seed-years with >= 1 poach offer (sensible bots pooled) | >= 50% | 24.0% (n=14024) | **FAIL** | 9.4% (n=14017) | FAIL | 9.7% (n=14033) | FAIL |
| XV2 | champion seed-years with >= 1 poach offer | >= 80% | 31.6% (n=2083) | **FAIL** | 15.7% (n=2170) | FAIL | 19.3% (n=2294) | FAIL |
| XV3 / CD | AI-AI deals (listed + poach) per window | >= 3 | mean 3.32 (poach 1.28, listed 2.04) | **PASS** | mean 2.90 (poach 0.39, listed 2.51) | FAIL | mean 2.86 (poach 0.35, listed 2.52) | FAIL |
| XV4a | auction unsold rate (all-AI league) | <= 40% | 51.9% of 6.5 lots/yr | **FAIL** | 50.0% of 6.9 lots/yr | FAIL | 50.6% of 7.0 lots/yr | FAIL |
| XV4b / LV7b | AI bidders per lot | >= 1.5 | 1.09 | **FAIL** | 0.93 | FAIL | 0.92 | FAIL |
| LV7c | AI poach offers per year (all-AI league) | >= 1 / yr | offers 1.58, accepted 1.28; years with >= 1 offer 35% | **PASS** | offers 0.48, accepted 0.39; years with >= 1 offer 30% | FAIL | offers 0.45, accepted 0.35; years with >= 1 offer 28% | FAIL |
| LV7a | AI club-years with a league loan / debt | <= 10% | 1.6% | **PASS** | 0.8% | PASS | 0.8% | PASS |
| LV8a / CD | AI starters mean R_main by year Y0..Y5 (all-AI league) | non-decreasing | 58.8 62.3 64.6 66.8 69.0 70.8 (seed-years declining 0%) | **PASS** | 60.2 63.4 65.7 67.6 69.5 71.1 (seed-years declining 0%) | PASS | 60.2 63.5 65.7 67.7 69.5 71.3 (seed-years declining 0%) | PASS |
| LV8b | year-to-year rank correlation (strength / finals place) | 0.3-0.7 | 0.51 / 0.28 | **PASS** | 0.59 / 0.32 | PASS | 0.59 / 0.33 | PASS |
| LV4 | AI champion style / style frequency (max) | <= 1.6 | star 1.08 (invade 1.02, late 1.03, star 1.08, teamfight 0.90) | **PASS** | star 1.26 (invade 0.94, late 0.96, star 1.26, teamfight 0.92) | PASS | star 1.07 (invade 0.92, late 1.02, star 1.07, teamfight 1.01) | PASS |
| LV5 | year-ends with all four styles present (declared style / visible label) | >= 80% | 80% / 65% (labels: star: 2001, invade: 972, late: 963, teamfight: 864) | **FAIL** | 85% / 68% (labels: {'star': 1940, 'invade': 998, 'late': 993, 'teamfight': 869}) | PASS | 84% / 68% (labels: {'star': 1937, 'invade': 1014, 'late': 981, 'teamfight': 868}) | PASS |
| LV6 | AI style switches per club-year; A->B->A share | 0.1-0.5; <= 10% | 0.14; 0% | **PASS** | 0.14; 0% | PASS | 0.14; 0% | PASS |
| LV1 (restated) | idle: Y1 mean rank (bankrupt=8); seed-offers with Y1 rank >= 6 or bankrupt; bankrupt by Y2 | Y1 rank >= 6 or bankrupt | 6.09; 89%; 33% | **PASS** | 6.03; 88%; 38% | PASS | 6.06; 90%; 42% | PASS |
| GV2 | specialists & balanced beat idle (per seed-offer, mean rank Y1-3); specialist vs balanced each better | >= 70%; each >= 25% | beat idle: early 100%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 39/61, mid 33/67, late 36/64, star 52/48 | **PASS** | beat idle: early 99%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 41/59, mid 40/60, late 41/59, star 56/44 | PASS | beat idle: early 100%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 37/63, mid 38/62, late 35/65, star 44/56 | PASS |
| GV3 (restated) | specialties end Y1: early/mid/late/star/greedy (balanced record); league signed share Y1 / Y1-5; from training | each 1-3; 10-25%; >= 50% | 1.70/1.67/1.74/1.05/1.73 (bal 0.81); 20.6% / 33.4%; 98% | **PASS** | 1.88/1.82/1.84/1.14/1.70 (bal 0.93); 23.4% / 34.0%; 99% | PASS | 1.86/1.83/1.84/1.16/1.73 (bal 0.96); 23.4% / 34.2%; 98% | PASS |
| GV4 | no-rest (high stress) vs resting team: Y1 roster phase-rating growth | >= 30% less | norest 2.33 vs balanced 4.40 (-47%); avg starter stress 77 vs 50 | **PASS** | norest 2.00 vs balanced 4.05 (-51%); avg starter stress 80 vs 51 | PASS | norest 2.01 vs balanced 4.01 (-50%); avg starter stress 79 vs 51 | PASS |
| EV1 (restated) | business bot: bankrupt; non-prize income top-2 (seed-years); Y2 finals rank 5-8 | 0; >= 80%; >= 80% | 0.0%; 96%; 96% | **PASS** | 0.0%; 91%; 95% | PASS | 0.0%; 92%; 96% | PASS |
| EV2a | "funds never fall over 24 segments AND >= 1 title" (worst bot) | <= 5% | idle 0.0% | **PASS** | idle 0.0% | PASS | idle 0.0% | PASS |
| EV2b / XV1 | Y1 champion: Y2 wages paid / Y1 (median; all-AI league / player bots) | >= 1.20 | 1.21 / 1.32 (n=652) | **PASS** | 1.33 / 1.38 (n=692) | PASS | 1.42 / 1.40 (n=719) | PASS |
| EV3 (balanced) | Y2 income/wages median; income mix sp/live/biz/prize/ev % | 0.9-1.1; 40/25/20/15 +-8 | 0.90; 46/18/19/16/1 | **PASS** | 0.96; 47/18/18/15/1 | PASS | 0.96; 47/18/18/16/1 | PASS |
| EV3 (ai) | Y2 income/wages median; income mix sp/live/biz/prize/ev % | 0.9-1.1; 40/25/20/15 +-8 | 0.92; 42/23/21/12/1 | **PASS** | 0.93; 44/21/21/12/1 | PASS | 0.96; 44/21/21/12/1 | PASS |
| EV5 | WI over 5 years (all-AI league): min/median/max; seeds always in range | 0.85-1.2 | 1.00/1.07/1.16; 100% | **PASS** | 0.95/1.02/1.09; 100% | PASS | 0.94/1.02/1.07; 100% | PASS |
| TV1 | league players (signed+free) after each window, 5 yrs: min/median/max; free pool max | 80-95; <= 35 | 74/83/92; 38 | **FAIL** | 74/83/91; 35 | FAIL | 74/83/91; 35 | FAIL |
| TV2 | scouted mean true pot vs auctioned youth (all-AI / all runs); scout cost / youth price | >= 5 lower; <= 0.3 | scout 60.5 vs youth 70.6 / 71.2; cost/price 0.20 | **PASS** | scout 60.6 vs youth 69.3 / 69.3; cost/price 0.26 | PASS | scout 59.5 vs youth 69.9 / 70.4; cost/price 0.25 | PASS |
| TV3 | league popularity range (record) | record | 41.4-48.0 (median 44.9) | **INFO** | 41.3-48.3 (median 45.0) | INFO | 41.3-49.2 (median 44.9) | INFO |

C#：PASS 29，FAIL 7；Py fixG：PASS 27，FAIL 9；Py 当前：PASS 28，FAIL 8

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
| BV4 赛前休息优势（κ_s 0.025） | fixG +5.3 个百分点（κ_s 0.03） | +0.9 pp (16.7 vs 15.7) **PASS** | +2.4 pp (19.3 vs 16.9) PASS | |
| R_ref（全 AI、WI 固定 1.0、各年 R 中位数） | 0.942* | **0.9306**（各年 0.915 0.888 0.922 0.965 0.968） | 0.9435 | 当前配置 wi_ref 0.942 |
| XV2 / CD（每队 2 次报价） | fixG（1 次）：9.4% (n=14017) FAIL | 24.0% (n=14024) **FAIL** | 9.7% (n=14033) FAIL | |
| XV2（每队 2 次报价） | fixG（1 次）：15.7% (n=2170) FAIL | 31.6% (n=2083) **FAIL** | 19.3% (n=2294) FAIL | |
| LV7c（每队 2 次报价） | fixG（1 次）：offers 0.48, accepted 0.39; years with >= 1 offer 30% FAIL | offers 1.58, accepted 1.28; years with >= 1 offer 35% **PASS** | offers 0.45, accepted 0.35; years with >= 1 offer 28% FAIL | |
| TV1（8 名青训） | fixG（7 名）：74/83/91; 35 FAIL | 74/83/92; 38 **FAIL** | 74/83/91; 35 FAIL | |
| TV2（选拔 t_max 0.10） | fixG（0.05）：scout 60.6 vs youth 69.3 / 69.3; cost/price 0.26 PASS | scout 60.5 vs youth 70.6 / 71.2; cost/price 0.20 **PASS** | scout 59.5 vs youth 69.9 / 70.4; cost/price 0.25 PASS | |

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

## 5. 额外测量

**5.1 “明星”标签占比**（联赛风格标签，明星路领先 ≥ 15；年末，全 AI 联赛）：第 1–5 年 41.7%（2001/4800 个俱乐部年），预热年 40.3%。

明星路领先（= 某路主分路首发评分 − 各队该路首发中位数，取最大一路）分位数：p25 8.4、p50 13.4、p75 18.4、p90 23.0。不同门槛下的“明星”占比：≥8：77%，≥12：57%，≥15：42%，≥18：27%，≥20：19%，≥25：6%

**5.2 替补心情分布**（全 AI 联赛第 1–5 年，每个赛段结束时；§4.6：替补每段 −m_play 4，回归 0.05 × (50 − 心情)）：替补平均 20.3（81,067 个样本），首发平均 82.5。

| 心情 | =0 | 0–10 | 10–20 | 20–30 | 30–40 | 40–50 | 50–60 | 60–70 | 70–80 | 80–90 | 90–100 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 替补 % | 38.0 | 13.9 | 8.2 | 8.1 | 8.3 | 8.3 | 6.6 | 4.4 | 2.3 | 1.4 | 0.5 |
| 首发 % | 0.2 | 1.1 | 1.4 | 1.6 | 2.0 | 2.9 | 4.6 | 7.3 | 11.0 | 16.6 | 51.4 |

连续坐替补的赛段数与平均心情：1–2 段 46.7（8,062），3–5 段 38.1（11,847），6–11 段 25.7（22,481），12 段以上 6.2（38,677）

**5.3 第一个转会期的重谈要价比**（market / current，市场年薪 ÷ 现年薪；只有 ≥ 1.2 的人会提出重谈）：

| 样本 | 次数 | 每队 / 每次 | p10 | p25 | p50 | p75 | p90 | 最大 | ≥ 2× | ≥ 3× | 同意 % |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 预热年转会期（全联赛） | 3869 | 4.03 | 1.34 | 1.55 | 1.88 | 2.22 | 2.50 | 3.53 | 40.3% | 1.0% | 78% |
| 第 1 年转会期（全 AI 联赛） | 1282 | 1.34 | 1.24 | 1.30 | 1.44 | 1.61 | 1.78 | 2.35 | 3.4% | 0.0% | 63% |
| 玩家俱乐部第一个转会期（全部机器人 × 聘书） | 8510 | 1.48 | 1.24 | 1.31 | 1.43 | 1.61 | 1.76 | 2.41 | 1.2% | 0.0% | 59% |

分解（预热年 + 第 1 年，3852 个有年初快照的请求；market/current = 年初差距 × 基础年薪变化 × 荣誉/绝活加成变化 × WI 变化）：中位数 年初差距 1.10、基础 1.09、加成 1.42、WI 1.10；对 log 比值的平均贡献 年初差距 16% / 基础 16% / 加成 55% / WI 13%。

按荣誉分组的中位要价比（预热年 + 第 1 年）：荣誉 0：1.39（961），30–60：1.71（1819），70–80：1.95（1532），100：2.15（839）；有绝活的请求中位 1.79。

## 6. 移植校验：C#（fixG 旋钮）对 Python fixG

C# 用 fixG 的可配置旋钮重跑（s 0.25、κ_s 0.03、每队 1 次挖角、7 名青训、选拔 t_max 0.05），与 Python fixG 比较每行的第一个数。容差（本任务定义）：冠军率 ±4 个百分点、平均名次 ±0.25，其余各行见“容差”列（约为 120 种子下的抽样波动的 2～3 倍）。仍不一致的行由代码层面的差异解释（见第 8 节）。

| bot | C# 对照 冠军率 | Py fixG | Δ | C# 对照 名次 | Py fixG | Δ | 一致 |
|---|---|---|---|---|---|---|---|
| idle | 0.1 | 0.2 | -0.1 | 7.16 | 7.16 | +0.00 | 是 |
| ai | 10.1 | 11.3 | -1.2 | 4.56 | 4.47 | +0.09 | 是 |
| balanced | 12.6 | 14.8 | -2.2 | 4.24 | 4.15 | +0.09 | 是 |
| early | 11.8 | 13.1 | -1.4 | 4.31 | 4.26 | +0.05 | 是 |
| mid | 13.7 | 14.4 | -0.7 | 4.30 | 4.34 | -0.04 | 是 |
| late | 11.4 | 12.4 | -1.0 | 4.37 | 4.33 | +0.03 | 是 |
| star | 13.4 | 15.5 | -2.0 | 4.17 | 4.11 | +0.06 | 是 |
| business | 0.1 | 0.3 | -0.2 | 6.77 | 6.70 | +0.07 | 是 |
| counter | 15.3 | 15.6 | -0.4 | 4.23 | 4.23 | +0.00 | 是 |
| greedy | 21.9 | 26.6 | -4.6 | 3.53 | 3.31 | +0.22 | **否** |
| prerest | 15.8 | 20.1 | -4.3 | 4.08 | 3.91 | +0.16 | **否** |
| contract | 11.9 | 14.0 | -2.0 | 4.40 | 4.35 | +0.05 | 是 |
| scout | 14.4 | 16.4 | -2.0 | 4.16 | 4.04 | +0.12 | 是 |
| kda | 11.1 | 13.9 | -2.8 | 4.36 | 4.28 | +0.08 | 是 |
| bidup | 11.2 | 12.8 | -1.6 | 4.34 | 4.28 | +0.06 | 是 |
| norest | 1.1 | 0.9 | +0.2 | 6.06 | 6.16 | -0.10 | 是 |

| id | 项目 | C# 对照 | Py fixG | Δ（第一个数） | 容差 | 一致 |
|---|---|---|---|---|---|---|
| BV4a / CD | max annual title rate of any bot | greedy 21.9% | greedy 26.6% | -4.7 | 4 | **否** |
| BV4b / CD | bots with >= 5% titles | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | 13 (ai,balanced,early,mid,late,star,counter,greedy,prerest,contract,scout,kda,bidup) | +0 | 2 | 是 |
| BV4c / CD | prerest title edge over balanced | +3.2 pp (15.8 vs 12.6) | +5.3 pp (20.1 vs 14.8) | -2.1 | 4 | 是 |
| LV9 / CD | strong offer: max Y1 title rate over bots | greedy 31.7% (sensible median 20.0%) | greedy 33.3% (sensible median 19.2%) | -1.6 | 6 | 是 |
| LV9 (info) | mid offer: max Y1 title rate | greedy 21.7% | greedy 26.7% | -5 | 6 | 是 |
| LV9 / CD | weak offer: best-bot Y1 title rate | greedy 12.5% (sensible median 5.8%) | greedy 12.5% (sensible median 10.0%) | +0 | 6 | 是 |
| EV4 / CD | sensible bots bankrupt within 2 yrs (worst) | prerest 0.3% (by Y3 worst ai 1.1%) | ai 0.3% (by Y3 worst ai 1.4%) | +0 | 2 | 是 |
| CD fun | seed-years where the 7 competitive plans finish within one rank | 39.2% (median spread 2.0) | 27.9% (median spread 3.0) | +11.3 | 6 | **否** |
| LV3a / CD | same fixed strategy wins twice in a row: P(title t+1 \| title t), worst bot | prerest 23% (n=109) | greedy 30% (n=192) | -7 | 10 | 是 |
| LV3b | all-AI league repeat champion (same club next year) | 18.2% | 14.5% | +3.7 | 6 | 是 |
| LV2 / CD | Y2 player-vs-AI starters chemistry gap (worst sensible bot) | bidup +5.4 | late +3.4 | +2 | 3 | 是 |
| LV2 | Y2 player-vs-AI mood gap (worst sensible bot) | prerest +5.2 | prerest +7.5 | -2.3 | 3 | 是 |
| CD cycle | full-system X-lean vs Y-lean (X beats Y, \|strength diff\|<=1.5, lean>=2): eq p of X side | E>L 0.538 (n=2123) / M>E 0.529 (n=1891) / L>M 0.539 (n=1755) | E>L 0.550 (n=1585) / M>E 0.540 (n=1424) / L>M 0.552 (n=1464) | -0.012 | 0.02 | 是 |
| XV2 / CD | player seed-years with >= 1 poach offer (sensible bots pooled) | 16.9% (n=14012) | 9.4% (n=14017) | +7.5 | 5 | **否** |
| XV2 | champion seed-years with >= 1 poach offer | 33.9% (n=1886) | 15.7% (n=2170) | +18.2 | 8 | **否** |
| XV3 / CD | AI-AI deals (listed + poach) per window | mean 3.04 (poach 0.70, listed 2.34) | mean 2.90 (poach 0.39, listed 2.51) | +0.14 | 0.8 | 是 |
| XV4a | auction unsold rate (all-AI league) | 48.4% of 6.6 lots/yr | 50.0% of 6.9 lots/yr | -1.6 | 8 | 是 |
| XV4b / LV7b | AI bidders per lot | 1.14 | 0.93 | +0.21 | 0.3 | 是 |
| LV7c | AI poach offers per year (all-AI league) | offers 0.90, accepted 0.70; years with >= 1 offer 37% | offers 0.48, accepted 0.39; years with >= 1 offer 30% | +0.42 | 0.3 | **否** |
| LV7a | AI club-years with a league loan / debt | 2.0% | 0.8% | +1.2 | 3 | 是 |
| LV8a / CD | AI starters mean R_main by year Y0..Y5 (all-AI league) | 58.9 62.3 64.7 66.8 68.9 70.6 (seed-years declining 0%) | 60.2 63.4 65.7 67.6 69.5 71.1 (seed-years declining 0%) | -1.3 | 2 | 是 |
| LV8b | year-to-year rank correlation (strength / finals place) | 0.54 / 0.29 | 0.59 / 0.32 | -0.05 | 0.1 | 是 |
| LV4 | AI champion style / style frequency (max) | star 1.04 (invade 0.99, late 1.04, star 1.04, teamfight 0.95) | star 1.26 (invade 0.94, late 0.96, star 1.26, teamfight 0.92) | -0.22 | 0.3 | 是 |
| LV5 | year-ends with all four styles present (declared style / visible label) | 83% / 67% (labels: star: 2062, invade: 981, late: 975, teamfight: 782) | 85% / 68% (labels: {'star': 1940, 'invade': 998, 'late': 993, 'teamfight': 869}) | -2 | 8 | 是 |
| LV6 | AI style switches per club-year; A->B->A share | 0.13; 0% | 0.14; 0% | -0.01 | 0.05 | 是 |
| LV1 (restated) | idle: Y1 mean rank (bankrupt=8); seed-offers with Y1 rank >= 6 or bankrupt; bankrupt by Y2 | 6.06; 92%; 38% | 6.03; 88%; 38% | +0.03 | 0.4 | 是 |
| GV2 | specialists & balanced beat idle (per seed-offer, mean rank Y1-3); specialist vs balanced each better | beat idle: early 100%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 44/56, mid 47/53, late 41/59, star 59/41 | beat idle: early 99%, mid 100%, late 100%, star 100%, balanced 100%; vs balanced (spec better/worse): early 41/59, mid 40/60, late 41/59, star 56/44 | +1 | 5 | 是 |
| GV3 (restated) | specialties end Y1: early/mid/late/star/greedy (balanced record); league signed share Y1 / Y1-5; from training | 1.70/1.64/1.78/1.05/1.70 (bal 0.79); 20.5% / 33.1%; 98% | 1.88/1.82/1.84/1.14/1.70 (bal 0.93); 23.4% / 34.0%; 99% | -0.18 | 0.4 | 是 |
| GV4 | no-rest (high stress) vs resting team: Y1 roster phase-rating growth | norest 2.28 vs balanced 4.29 (-47%); avg starter stress 78 vs 50 | norest 2.00 vs balanced 4.05 (-51%); avg starter stress 80 vs 51 | +0.28 | 0.6 | 是 |
| EV1 (restated) | business bot: bankrupt; non-prize income top-2 (seed-years); Y2 finals rank 5-8 | 0.0%; 96%; 98% | 0.0%; 91%; 95% | +0 | 2 | 是 |
| EV2a | "funds never fall over 24 segments AND >= 1 title" (worst bot) | idle 0.0% | idle 0.0% | +0 | 2 | 是 |
| EV2b / XV1 | Y1 champion: Y2 wages paid / Y1 (median; all-AI league / player bots) | 1.24 / 1.34 (n=639) | 1.33 / 1.38 (n=692) | -0.09 | 0.1 | 是 |
| EV3 (balanced) | Y2 income/wages median; income mix sp/live/biz/prize/ev % | 0.91; 46/19/20/15/1 | 0.96; 47/18/18/15/1 | -0.05 | 0.06 | 是 |
| EV3 (ai) | Y2 income/wages median; income mix sp/live/biz/prize/ev % | 0.90; 44/23/20/12/1 | 0.93; 44/21/21/12/1 | -0.03 | 0.06 | 是 |
| EV5 | WI over 5 years (all-AI league): min/median/max; seeds always in range | 1.01/1.07/1.16; 100% | 0.95/1.02/1.09; 100% | +0.06 | 0.04 | **否** |
| TV1 | league players (signed+free) after each window, 5 yrs: min/median/max; free pool max | 74/83/92; 38 | 74/83/91; 35 | +0 | 4 | 是 |
| TV2 | scouted mean true pot vs auctioned youth (all-AI / all runs); scout cost / youth price | scout 57.9 vs youth 69.2 / 69.4; cost/price 0.20 | scout 60.6 vs youth 69.3 / 69.3; cost/price 0.26 | -2.7 | 3 | 是 |
| TV3 | league popularity range (record) | 41.5-47.5 (median 44.9) | 41.3-48.3 (median 45.0) | +0.2 | 4 | 是 |

一致：机器人 14/16，指标行 32/38。

## 7. 诊断（全 AI 联赛，发布配置）

- Y1: AI income/wages median 0.92; funds median 51.0 wan; roster mean 6.76; R_league 0.854; WI 1.107; choices auction/scout/sell/skip 5.2/0.1/1.8/0.9; released 2.7 renewed 12.4; fire sales 0.5; retired 4.9; reneg asked/agree 10.7/6.8; poach offers/acc/ret 6.18/4.89/1.29; lots 6.9 sold 6.2
- Y2: AI income/wages median 0.91; funds median 27.8 wan; roster mean 6.63; R_league 0.848; WI 1.081; choices auction/scout/sell/skip 3.0/0.3/2.6/2.2; released 4.2 renewed 17.9; fire sales 2.0; retired 6.7; reneg asked/agree 7.2/3.3; poach offers/acc/ret 1.42/1.23/0.19; lots 7.3 sold 3.9
- Y3: AI income/wages median 0.97; funds median 22.0 wan; roster mean 6.14; R_league 0.910; WI 1.054; choices auction/scout/sell/skip 1.8/0.3/2.6/3.4; released 3.2 renewed 19.7; fire sales 2.7; retired 5.7; reneg asked/agree 6.4/2.4; poach offers/acc/ret 0.27/0.26/0.01; lots 6.5 sold 2.3
- Y4: AI income/wages median 1.03; funds median 22.2 wan; roster mean 5.94; R_league 0.959; WI 1.045; choices auction/scout/sell/skip 1.5/0.3/2.3/4.0; released 2.4 renewed 19.3; fire sales 2.3; retired 5.3; reneg asked/agree 6.3/2.2; poach offers/acc/ret 0.01/0.01/0.00; lots 5.9 sold 1.9
- Y5: AI income/wages median 1.04; funds median 22.6 wan; roster mean 5.84; R_league 0.955; WI 1.050; choices auction/scout/sell/skip 1.1/0.3/2.4/4.3; released 1.9 renewed 19.7; fire sales 2.6; retired 4.6; reneg asked/agree 6.2/2.0; poach offers/acc/ret 0.01/0.01/0.00; lots 5.9 sold 1.4
- Warm-up Y0: AI income/wages median 1.57; funds median 93.7 wan; prize share 15%
- All-AI Y1 income mix sp/live/biz/prize: 44%/24%/17%/14%

