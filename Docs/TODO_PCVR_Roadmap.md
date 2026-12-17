# `vr_racing` PCVR 未完工清单与后续迭代备忘

> **更新时间**：2026-12-17  
> **目标平台**：仅面向 **PCVR**（Windows + OpenXR Single-Pass Instanced + Logitech G923 / TrueForce）  
> **当前 Git 里程碑**：`v0.2-pcvr-p1-code-and-tools`（独立 PCVR `.exe` 打包已打通，1.44 GB；基线回档标签：`v0-baseline-20261216`）  
> **明确暂不改动项**：当前键盘抓地与漂移手感（`ArcadeDriftController.cs` 参数与手感曲线）已满足需求，暂保持原样。

---

## 一、已完成并在团结里一键可执行的 P1 成果（2026-12-17）

- [x] **Standalone PCVR `.exe` 打包已验证打通**：`Builds/Windows/VRRacing.exe`（Mono2x，约 1.44 GB，含三场景完整流式流程与运行时 AI 发车）。
- [x] **Shader 与运行时立竿见影减负（代码已生效）**：
  - `StonePBR.shader`：新增远景细节/法线距离 LOD（160 m 外省细节采样、260 m 外省法线采样）及顶点 UV2/UV3 柱面数据通道；
  - `BridgeSky.shader`：新增 `_USE_BAKED_SKY_CUBEMAP` HDR Cubemap 快路径（配合工具 #2 省 >90% 天空盒片元算力，保留实时流星）；
  - `RearViewMirror.cs`：迁移至 URP `RenderPipelineManager.beginCameraRendering` 回调、追尾视角自动跳过、最远裁剪距离封顶 400 m、中心注视 45 Hz 节流；
  - `CityRaceManager.cs`：玩家离开城市段自动休眠 3 辆 AI 法拉利（释放 ~110 万面 + 120Hz 物理与 AI 射线），并支持离线 `CityRaceRouteAsset`；
  - `ProjectSettings.asset` & `QualitySettings.asset`：包名更新为 `com.VRRacing.PCVR`，High/Very High/Ultra 开启 1.5~2 GB PCVR 贴图流送预算。
- [x] **PCVR 编辑器优化工具集已就绪**（菜单 **`VR Racing → Optimize → 1~6`**）：在团结编辑器里按需点选即可完成只读资产依赖审计、天空盒 Cubemap 烘焙、380 根石柱去 MPB 静态分块、788 空气墙合并与离线路线烘焙、法拉利死碰撞体清理/轻量 AI 变体/切车列表接线、2K+ 贴图流送批量启用。

---

## 二、剩余未完工清单（按优先级 P1 实操 → P3）

### P1 · 待在团结编辑器中点击执行 + 深度减面/烘焙

- [ ] **在团结中依次运行 `VR Racing → Optimize → 1 ~ 6`**：
  - 先跑 **`1. Audit Unused Assets`** 审阅 `Docs/UnusedAssets_Report.md`，再决定将哪些未用包外移到 `D:\Unity_Backups\vr_racing_unused_assets\`；
  - 跑 **`2. Bake BridgeSky HDR Cubemap`**、**`3. Bake 380 Pillar UVs & Batch`**、**`4. Bake City AI Route & Merge 788 AirWalls`**、**`5. Clean Ferrari Prefab & Create Light AI Variant`**、**`6. Enable Texture Mipmap Streaming`** 并保存场景 + 打一次 Git Commit。
- [ ] **法拉利 812 玩家车减面与三档 LOD**（Blender / 减面工具重拓扑 `rear_brakes003_car` 10.3 万面与 `Object30605_car` 7.3 万面，整车压至 LOD0 60k / LOD1 25k / LOD2 8k，并将场景 `AI Car 1..3` 替换为 `Ferrari812_AI.prefab`）。
- [ ] **三大场景烘焙 Occlusion Culling**（Window → Rendering → Occlusion Culling → Bake），以及城市 342 材质 / 318 PNG 贴图合图。
- [ ] **YAML 网格与历史备份冷归档**：将 1.15 GB 纯文本 YAML `.asset` 网格转为压缩二进制格式；正式资产迁出 `Assets/_Import/`；将 3.6 GB 历史手工备份移至 `D:\Unity_Backups\`。

---

### P2 · 架构模块化、流式卸载与底层健壮性

- [ ] **拆分 Assembly Definition (`.asmdef`)**：拆出 `VRRacing.Core / Input / FFB / Vehicle / VR / WorldStreaming / UI / Editor` 及第三方只读插件程序集，加快编译并隔离依赖。
- [ ] **统一 `WorldDirector` + `AtmosphereDirector`**：替代当前分散的 `BridgeSceneStreamer` / `OceanTunnelStreamer`，补齐前序赛段 **`UnloadSceneAsync` 内存与碰撞体回收**，氛围参数全面改用全局 Shader 参数或实例化配置。
- [ ] **Floating Origin（浮动原点）**：赛道跨度超过 7 km（`+1551 m` 到 `-5500 m+`），在传送门黑屏或赛段切点引入原点回拉机制，消除远端 float32 精度退化带来的 VR 座舱微抖。
- [x] **更新包名与基础信息**：已将 `ProjectSettings.asset` 默认包名更新为 `com.VRRacing.PCVR`。

---

### P3 · 产品级玩法闭环、VR 座舱完成度与声景

- [ ] **法拉利 812 专属仪表盘**：将 `VehicleTelemetry` 接入法拉利真实仪表盘指针、档位显示与方向盘换挡提示灯，替换现存旧 S34 的 `Dashboard_NewCar`。
- [ ] **VR 空间化玩家 HUD（Diegetic HUD）**：用 TextMeshPro 制作车内/挡风玻璃 AR 抬头显，替换目前开发者遥测调试版 `RacingHud.cs`。
- [ ] **VR 舒适度套装**：增加可开关的高速急漂/碰撞动态视野暗角（Comfort Vignette）、头显穿出车身渐黑保护。
- [ ] **完整赛局状态机与全段 AI**：补齐主菜单 / 选车与 VR 设置菜单 / 发车倒计时 / 检查点 / 单圈与全段计时 / 实时排名 / 终点结算 / 卡死出界自动复位；实现 AI 车队跨传送门与后续赛段接力竞速。
- [ ] **PCVR 空间音频生态**：配置 `AudioMixer` 分轨（引擎/轮胎/风噪/环境/BGM/UI）、空间化音频插件，以及按赛段区分的 `AudioReverbZone`（城市、石林、入口门廊、跨海桥海风、海底隧道闷响与利维坦低频声浪）。
