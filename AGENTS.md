# VR Racing — AI Agent Priority Handoff & Standards

> **致所有接手本仓库的 AI Agent**：在修改任何代码、场景或策划方案之前，请**优先完整阅读**主交接与优化案例文档：
> **[Docs/AI_HANDOFF_OPTIMIZATION_CASE_20261229.md](Docs/AI_HANDOFF_OPTIMIZATION_CASE_20261229.md)**

## 1. 最终交付标准（Hard Target）
- **目标平台**：仅面向 **PCVR（Windows + OpenXR Single-Pass Instanced）**，默认测试机 **R7 7840H + RTX 4060 Laptop (8GB) + Meta Quest 2 有线 Link**。
- **最终输入标准**：以 **罗技 Logitech G923（PS/PC 版，带 TRUEFORCE 力反馈）+ Logitech Driving Force 6 速 H 排挡杆 + 赛车座椅** 为最终游玩标准，必须做到**坐进座椅戴头显后全程免碰电脑键盘与鼠标**（详看主文档第二节策划案）。
- **核心产品方向**：
  1. 优先落地 **G923 标准化按键与安全卸力方案**（主文档 2.1–2.4 节）；
  2. 新增 **沙漠主题赛道「绯红沙海 / 荒漠秘境」**（主文档第三节完整策划案）；
  3. 严守 Quest 2 + RTX 4060 的 **90Hz / `gpu_ms <= 9.5ms`** 帧率与防晕底线。

## 2. 不可违背的工程红线
1. **磁盘材质零值红线**：提交前必须保证 `M_BridgeSky._Blend = 0`（`_UseBakedSky = 1`）、`M_BridgeSea._Alpha = 0`、`M_OceanUnderwaterSky._Depth = 0`。
2. **立体渲染红线**：所有自定义 Shader 必须包含 Single-Pass Instanced 三宏（`UNITY_VERTEX_INPUT_INSTANCE_ID`、`UNITY_VERTEX_OUTPUT_STEREO`、`UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX`）。
3. **禁止触碰历史遗留**：不要运行 `RacingTestSceneBuilder.cs`、`FerrariInteriorSurgery.cs`，不要修改 `Assets/CyberpunkTrack/`；不要擅自修改已确认的键盘/漂移默认手感。
4. **安全与编译红线**：任何 C# 改动必须验证 Runtime (Editor) / Runtime (Release) / Editor 三目标 0 错误编译；暂停/菜单状态下必须确保 G923 力反馈立刻卸力。
5. **Git LFS 同步提示**：拉取 `Assets/` 二进制时使用 `git lfs pull origin --include="Assets/**"`，避免拉取 `Docs/` 下大量历史 QA 截图/视频。
