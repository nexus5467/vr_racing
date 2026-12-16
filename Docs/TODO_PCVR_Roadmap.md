# `vr_racing` PCVR 未完工清单与后续迭代备忘

> **更新时间**：2026-12-16  
> **目标平台**：仅面向 **PCVR**（Windows + OpenXR Single-Pass Instanced + Logitech G923 / TrueForce）  
> **当前 Git 里程碑**：`v0.1-pcvr-p0-complete`（基线回档标签：`v0-baseline-20261216`，可在 GitHub Desktop 直接切换/回滚）  
> **明确暂不改动项**：当前键盘抓地与漂移手感（`ArcadeDriftController.cs` 参数与手感曲线）已满足需求，暂保持原样。

---

## 一、下次开工先做：P0 实机验收（预计 10 分钟）

1. 打开 Tuanjie Editor，等待自动生成新脚本 `Assets/_Game/Scripts/Race/CityRaceManager.cs.meta`（并在 GitHub Desktop 里顺手提交一次）。
2. 打开 `Assets/Scenes/RaceTest_NewTrack_2500.unity` 点 Play 验证：
   - 城市段 3 辆 AI 车由 `CityRaceManager` 正常发车，且不再误跑玩家漂移逻辑；
   - 戴 VR 头显（及桌面模式）核对空间裂隙 / 气泡 / 石林 / 路面双目渲染正常，无右眼缺失或高光错位；
   - 按 `H` 或方向盘 `R3` 回正时，眼睛位置与水平朝向（Yaw）同步对准方向盘，座舱无外推微抖；
   - 从跨海桥俯冲进入海底赛道时氛围平滑过渡、不再闪回石林雾效，退出 Play 后主场景与磁盘材质（`_Blend/_Alpha/_Depth`）保持零污染。
3. 菜单执行 **`VR Racing → Build Windows Player`**（或 `Development`），实机跑通独立 PCVR `.exe`（城市 + 石林 + 跨海桥 + 海底隧道 + AI 发车）。

---

## 二、未完工清单（按优先级 P1 → P3）

### P1 · PCVR 图形帧率、多边形预算与资产瘦身

- [ ] **法拉利 812 减面、LOD 与 Prefab Variant 拆分**
  - 当前单车约 **36.7 万面、零 LOD**（起跑线 4 车合计 ~147 万面），其中 `rear_brakes003_car.asset` 独占 102,852 面、`Object30605_car.asset` 占 72,938 面。
  - 目标：重拓扑压至 **LOD0 ~60k / LOD1 ~25k / LOD2 ~8k**；拆分为 `Ferrari812_Base` → `Ferrari812_Player` / `Ferrari812_AI` 预制体变体；彻底删除预制体内残留的 17 个已禁用旧 S34 `G34_*` MeshCollider；将法拉利加回 `PlayerVehicleSwitcher.carPrefabs` 列表。
- [ ] **380 根石柱去除 MPB，恢复 URP SRP Batcher 与静态合批**
  - 将 `PillarCylinderUV.cs` 的柱面投影 UV 离线烘焙进石柱网格 UV0/UV1，移除场景中 380 个 `PillarCylinderUV` 组件与 `MaterialPropertyBlock` 调用。
- [ ] **高开销程序化 Shader 降负**
  - `BridgeSky.shader`：将静态宇宙行星环 / 银河 / 星空离线烘焙为 HDR Cubemap，运行时仅保留流星与微闪烁（片元开销可降 >90%）。
  - `StonePBR.shader`：拆分中远景轻量化材质变体（减少三平面 9 次采样与 3D 噪声）。
- [ ] **场景合批、遮挡剔除与贴图流送**
  - 为 `RaceTest_NewTrack_2500`、`Bridge_Standalone`、`Ocean_Tunnel_Track` 烘焙 **Occlusion Culling**；
  - 将城市段 **788 个独立 `AirWall_*` BoxCollider** 合并为 2 条低面数护墙碰撞网格；
  - 城市段 **342 个材质 / 318 张 PNG 贴图（242 MB）** 做材质与图集合并；开启 **Texture Mipmap Streaming**。
- [ ] **后视镜 `RearViewMirror.cs` 管线改造与接线**
  - 从 `LateUpdate` 直接 `Camera.Render()` 迁移为 URP `RenderPipelineManager` 渲染，用独立 Layer 剔除车身替代每帧开关整车 Renderer，将 `farClip` 从 `3000m` 压至 `250~400m`；补上主场景 `PlayerVehicleSwitcher.mirror` 引用。
- [ ] **资产安全瘦身（两阶段隔离观察，不盲删）**
  - 写依赖扫描脚本（`AssetDatabase.GetDependencies`）生成三大正式场景的依赖白名单；
  - 将未被引用的资产（重复的 75.66 MB `Assets/_Game/Vehicles/Ferrari812/Ferrari812.FBX`、`LeartesStudios`/`Davis3D`/`UVCP`/`BeautifulSky`/`VRTemplateAssets` 未用 Demo 与贴图）**连同 `.meta` 按原路径外移到工程外 `D:\Unity_Backups\vr_racing_unused_assets\`** 观察，确认打包无缺图后再删；
  - 将 `OceanTunnel/Meshes`（814 MB）与 `CityStreet/Meshes`（333 MB）共 1.15 GB 纯文本 YAML `.asset` 网格转为压缩二进制格式；
  - 通过 Unity `AssetDatabase.MoveAsset` 将 `Assets/_Import/Ferrari812/` 正式资产迁入 `Assets/_Game/Vehicles/Ferrari812/`；
  - 将工程内 3.6 GB 历史手工备份（`Docs/Backup_*`、`Docs/Preview_*`、`screenshots/`、`Tools/tmp/`）外移冷归档到 `D:\Unity_Backups\`。

---

### P2 · 架构模块化、流式卸载与底层健壮性

- [ ] **拆分 Assembly Definition (`.asmdef`)**：拆出 `VRRacing.Core / Input / FFB / Vehicle / VR / WorldStreaming / UI / Editor` 及第三方只读插件程序集，加快编译并隔离依赖。
- [ ] **统一 `WorldDirector` + `AtmosphereDirector`**：替代当前分散的 `BridgeSceneStreamer` / `OceanTunnelStreamer`，补齐前序赛段 **`UnloadSceneAsync` 内存与碰撞体回收**，氛围参数全面改用全局 Shader 参数或实例化配置。
- [ ] **Floating Origin（浮动原点）**：赛道跨度超过 7 km（`+1551 m` 到 `-5500 m+`），在传送门黑屏或赛段切点引入原点回拉机制，消除远端 float32 精度退化带来的 VR 座舱微抖。
- [ ] **更新包名与基础信息**：将 `ProjectSettings.asset` 中残留的默认包名 `com.Unity-Technologies.VR-Template` 改为正式项目标识。

---

### P3 · 产品级玩法闭环、VR 座舱完成度与声景

- [ ] **法拉利 812 专属仪表盘**：将 `VehicleTelemetry` 接入法拉利真实仪表盘指针、档位显示与方向盘换挡提示灯，替换现存旧 S34 的 `Dashboard_NewCar`。
- [ ] **VR 空间化玩家 HUD（Diegetic HUD）**：用 TextMeshPro 制作车内/挡风玻璃 AR 抬头显，替换目前开发者遥测调试版 `RacingHud.cs`。
- [ ] **VR 舒适度套装**：增加可开关的高速急漂/碰撞动态视野暗角（Comfort Vignette）、头显穿出车身渐黑保护。
- [ ] **完整赛局状态机与全段 AI**：补齐主菜单 / 选车与 VR 设置菜单 / 发车倒计时 / 检查点 / 单圈与全段计时 / 实时排名 / 终点结算 / 卡死出界自动复位；实现 AI 车队跨传送门与后续赛段接力竞速。
- [ ] **PCVR 空间音频生态**：配置 `AudioMixer` 分轨（引擎/轮胎/风噪/环境/BGM/UI）、空间化音频插件，以及按赛段区分的 `AudioReverbZone`（城市、石林、入口门廊、跨海桥海风、海底隧道闷响与利维坦低频声浪）。
