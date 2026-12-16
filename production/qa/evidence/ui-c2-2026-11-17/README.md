# 界面风格 C2「像素复古 · 天空蓝」运行截图（2026-11-17）

风格来源：`prototypes/ui-mockups/style-c2.png`（用户选定 C2 背景 + 眼睛方案 2）。构建：`Builds/MacLooks/EsportsManager.app`，1280×720，各截图用 `--demo <名字>` 启动。

| 文件 | 看什么 |
|---|---|
| main.png | 天空蓝格子地板；奶油色卡片加粗深色像素边框；按钮有深色描边和下沿阴影；卡片左上角是头像 |
| surgery.png / kit.png | 整容、队服弹窗换成新风格；未改动的部位行不带边框，改动的行高亮 |
| training.png | 训练弹窗 |
| summary.png / bracket.png / standings.png | 赛段结算、赛事结果、积分榜 |
| event-prep.png | 首发列表带头像（替补变淡）；对手信息带头像 |
| job-offers.png | 三份聘书，每名选手一行，2 倍头像 |
| xfer-hub.png / xfer-poach.png | 转会桌：自己的阵容、挖角列表都带头像 |
| choice.png / offer.png | 选择事件、商务邀约弹窗 |

眼睛：亮眼和大圆眼的高光藏进瞳孔（方案 2），卡片上的小图不再变成 L 形。测试 913/913 通过（其中一个联赛性能计时测试偶发超时 0.04 ms，单独重跑通过，与本次改动无关）。
