# UMA 3D 角色可行性验证

**假设**：免费开源的 UMA 3.1.5（MIT）能在 Unity 6.6 + URP 里生成写实 3D 选手半身像，捏脸滑条和服装可以用代码控制。

**运行**：临时项目在会话 scratchpad（`uma/proj`，未放进仓库，约 3 GB）。步骤：URP 空白模板 → 加 burst / collections / mathematics → 导入 `UMA31_f5.unitypackage` → 导入 `Assets/UMA/SRP/UMAURP.unitypackage` → `Unity -projectPath proj -executeMethod Spike.RunPlay -spikeOut dir`（需有界面的编辑器）。脚本：`Spike.cs`（编辑器）、`SpikeRuntime.cs`（运行时）。

**状态**：进行中（等用户看图决定）。

**发现**
- 能用：Unity 6.6 下导入 0 编译错误；58 个 DNA 滑条（鼻子大小 / 宽度 / 弧度 / 塌陷、眼睛大小 / 间距、嘴唇、下颌、下巴、颧骨、额头……）；19 发型、12 眉形、37 胡子、13 脸部细节、T 恤 / 卫衣 / 背心 / 夹克等。`e-extreme` 证明 DNA 生效。
- 坑：拍照亭场景故意把人渲染成白模特 + 橙头发，要用正常场景；场景要有 `UMA_GLIB` 生成器；要注册标签 `UMAIgnore` / `UMAKeepChain`；UMA3 种族用新 DNA，旧的 predefinedDNA 无效，要先生成再 `GetDNA()[name].Set()` + `ForceUpdate`；后台 batchmode 的进入运行模式能跑，但需要有界面的编辑器才能正常出图。
- 待调：皮肤偏油亮、肤色偏橙；默认眼睛绿色（可改）。
- 成本：包 949 MB，导入后约 1.1 GB；官方说明首个 URP 正式包着色器预处理可能 2 小时以上（未验证）；会拉进几个已弃用的官方包（Analytics、IAP 4），打开时有提示。
