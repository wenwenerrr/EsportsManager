# 界面风格效果图

**假设**：在保持轻松基调的前提下，从 4 种视觉风格里选一种作为游戏前端的统一风格。

**运行**：
1. `python3 mockup.py` 生成 `style-a.html` 到 `style-d.html`（头像在 `assets/`，由 `../pixel-avatar/avatar.py` 生成，眼睛已用方案 2）。
2. 用 Chrome 无头模式截图：`"/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --hide-scrollbars --window-size=1280,720 --screenshot=style-a.png file://$PWD/style-a.html`

`python3 eyes.py` 生成 `eyes-options.png`，对比眼睛高光的几种方案。

**状态**：已结束（2026-11-17）。用户选定 C2（像素复古 · 天空蓝）+ 眼睛方案 2，已在游戏中实现（UiKit 换肤）。

**发现**
- 效果图里的卡片比游戏里的简化了：游戏卡片还有潜力估计、薪资合同、专精条、绝活进度等内容，选定风格后再按实际内容排版。
