# 外观、整容、队服 · 运行截图证据（2026-11-17）

构建：`Builds/MacLooks/EsportsManager.app`（1280×720，种子为默认演示种子）。设计：`design/gdd/appearance.md`。

| 文件 | 启动参数 | 看什么 |
|---|---|---|
| main.png | `--demo main` | 每张选手卡左上角都有像素头像（2 倍），穿俱乐部队服；底栏有「队服」按钮 |
| surgery.png | `--demo surgery` | 整容弹窗：现在 / 整容后两个头像和颜值（33 → 54）；每个部位有 ◀ ▶、部件分、项目名、价格，手术项目有红色「手术」标签；改动的行高亮；合计和 8% 失败风险提示；肤色显示「天生」 |
| kit.png | `--demo kit` | 队服弹窗：5 名选手穿草稿队服（赛车服）的预览；版型、花纹按钮；主色、辅色色板（12 色，选中项白框）；首次免费的说明 |

验收：AC8（头像渲染）已有截图；AC1–AC7 由 `Assets/Tests/EditMode/Appearance/AppearanceTests.cs` 和 `Assets/Tests/EditMode/UI/AppearanceUiTests.cs` 覆盖（913/913 通过）。
