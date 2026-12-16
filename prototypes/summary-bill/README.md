# 赛段结算：账单 + 队员对话（效果图原型）

**假设**：把赛段结算拆成两部分会更有代入感。战队的总收支做成一张账单；队员自己带来的收入、支出和感受，由他们在对话气泡里说出来，像真实的队员在汇报。

**运行**：`python3 mockup.py` 生成 `mockup.html`，再用无头 Chrome 截图（1280×720）得到 `mockup.png`。数值取自 `production/qa/evidence/relationships-2026-11-19/events.png`，头像取自 `../ui-mockups/assets/`。

**状态**：已结束（2026-11-19）。布局已获用户确认，并已重写进游戏：`Assets/Scripts/UI/SummaryScreen.cs`、`SummaryBill.cs`、`SummaryChat.cs`。

**发现 / 用户决定**
- 布局按效果图做：左边队员对话，右边账单加战队变化。
- 带来收支或卷入事件的人一定说话；其他人根据事件、相性和本回合做的事，选择性地说。
- 气泡一次全部显示，带一个入场动画。
- 队员之间会按关系互相搭话：挚友夸、死对头呛、CP 互动。
- Unity 里显示不了表情符号，所以台词里不用 emoji。
