# 选手关系、CP 与性格文案：截图证据（2026-11-19）

构建：`Builds/MacRel/EsportsManager.app`，1280×720，`--after 60`。设计：`design/gdd/relationships.md`。

| 文件 | Demo | 看什么 |
|---|---|---|
| relations.png | `--demo relations` | 关系弹窗（AC10）：甜系 CP（挚友 75）、相爱相杀 CP（死对头 −70）、合拍 38、不和 −32；每对有两张头像、名字、关系档、以 0 为中心的数值条和 CP 标记；底部显示"其余 17 对关系普通"。这些关系值由 demo 设定，不是自然演化的结果 |
| main.png | `--demo main` | 主界面底栏新增"关系"按钮，位于"队服"左边，没有挤压其他按钮 |
| events.png | `--demo events` | 赛段结算的事件卡片用了性格版本：找你评理（温和版），以及另一张卡片上的"两人关系 −5"效果；偷偷打排位（勤奋版）；广告爆了（活泼版） |
| choice.png | `--demo choice` | 选择事件弹窗：当事人没有对应性格变体时显示通用文案 |

本次没有截图的情况（由自动测试覆盖）：自然触发的关系事件、CP 诞生 / 塌房 / 官宣和好 / 被拆散的卡片（`Assets/Tests/EditMode/Relationships/RelationshipTests.cs`）。
