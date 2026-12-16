# VR Racing 工程接力棒（2026-12-16 16:55）

> **给下一个会话的 10 秒速览**：跨海斜拉桥星空夜海 + `OCEAN-v4` 三幕式深渊海底玻璃赛道 + VR 高帧率优化（实机 2560×1329 稳 113.8 FPS）均已完工且视觉/物理验收通过；**当前唯一待解决的遗留问题**是「**方案 A 漂移手感调试（按住 W+左右键仍感觉会漂/手感不对，以及大 U 形弯漂移手感）**」，原厂车辆物理有完整备份，可随时一键回滚重做或排查。

---

## 一、工程基础信息与红线

- **工程路径**：`D:\Unity\vr_racing`
- **引擎与管线**：Tuanjie Engine `1.10.4`（Unity `2022.3.62t16`）、URP `14.2.0`、OpenXR `1.14.4`（SinglePassInstanced 立体渲染）、UVCP 车辆物理、法拉利 812（`Player Car` = `Assets/_Import/Ferrari812/Ferrari812_Race.prefab`）。
- **Unity MCP 连接方式**：
  ```powershell
  & 'C:\Program Files\Tuanjie\Tuanjie AI\Tuanjie Cowork\cli\bin\win32-x64\codely.exe' serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing
  ```
  执行 C# 脚本：`D:\python\python.exe D:\Unity\vr_racing\.workbuddy\_run_cs.py <script.cs> [summary]`（机器有本地代理 `127.0.0.1:7890`，PowerShell 直连 localhost 会超时，务必用 Python 脚本）。
- **核心红线（切记遵守）**：
  1. 主场景 `Assets/Scenes/RaceTest_NewTrack_2500.unity` 必须保持**零改动、零污染**（`isDirty = false`，`Skybox = Sky_Anime_03_Day_a`）。
  2. 退出 Play 或编辑完后，确保磁盘上材质默认参数保持归零：`M_BridgeSky._Blend = 0`、`M_BridgeSea._Alpha = 0`、`M_OceanUnderwaterSky._Depth = 0`。
  3. 所有自写可见 Shader 必须包含 URP SPSI 立体宏（`#pragma multi_compile_instancing`、`UNITY_VERTEX_INPUT_INSTANCE_ID`、`UNITY_VERTEX_OUTPUT_STEREO`、`UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX`）。
  4. **切勿运行**：`RacingTestSceneBuilder.cs`、`FerrariInteriorSurgery.cs`、`Assets/CyberpunkTrack/`。
  5. 新增/修改 C# 脚本后，必须先单独 `AssetDatabase.ImportAsset(..., ForceUpdate) + Refresh(ForceSynchronousImport)` 编译，再在下一条 Roslyn 脚本中引用新字段。

---

## 二、当前待解决的唯一核心问题（请下一会话优先接手）

### 问题描述（用户最新实机反馈）
- **用户目标手感（方案 A）**：
  - 电脑键盘键位（`Assets/_Game/Scripts/Input/KeyboardDriverInput.cs`）：`W/S` 油门刹车、`A/D` 或 `←/→` 转向、**`Space` 空格键为漂移/手刹键**、`Left Shift` 加速。
  - 期望：**平时按住 `W + 左右键` 纯抓地稳健过弯（绝对不要自动漂/甩尾）**；**只有按下/轻点 `Space` 时才丝滑起漂**，且在城市赛道的大 `180°` U 形弯里能够从头到尾丝滑拉出大角度漂移、不断漂、不闷停、不 180° 甩死。
- **当前仍存在的问题**：
  1. 用户实测反馈：**即使加了 `HandbrakeDriftController.cs` 的平时 TCS + ESP，`W + 左右键` 转弯时依然感觉会漂/手感不对**；
  2. 城市赛道的大 U 形弯漂移体验仍未令用户满意（感觉拘束 / 漂移中断 / 手感怪异）。

### 已尝试的改动与完整原厂备份（重要！）
- **原厂物理 100% 完整备份目录**：`D:\Unity\vr_racing\Docs\Backup_20261216_CarPhysics\`
  - `Ferrari812_Race.prefab.bak`（原厂未改动预制体，拷回 `Assets/_Import/Ferrari812/Ferrari812_Race.prefab` 即可 1 秒还原！）
  - `RaceTest_NewTrack_2500.unity.bak`
  - `original_physics_dump.txt`（原厂所有 `CarController.Steer` 曲线与四轮 `WheelCollider` 摩擦力参数完整记录）
- **本会话新增/改动的车辆文件（仅这两处）**：
  1. 新增脚本：`Assets/_Game/Scripts/Vehicle/HandbrakeDriftController.cs`（已挂载到 `Ferrari812_Race.prefab`）
  2. 修改了 `Assets/_Import/Ferrari812/Ferrari812_Race.prefab` 的 `CarController.Steer` 与四轮 `WheelCollider.sidewaysFriction` / `forwardFriction`（原厂参数为：`HelpDriftIntensity=0, DriftLimitAngle=0, Front Side=2.10/1.90, Rear Side=3.00/2.80, SteerLimitCurve=(0->1.0, 100->0.1)`）。

### 下一个会话一眼定位的排查方向（强烈建议先查！）
1. **检查 `Player Car` 实机场景实例是否有 Scene Override 覆盖了 Prefab！**
   - 我们在 `Ferrari812_Race.prefab` 上改了 `HandbrakeDriftController` 和 `WheelCollider` / `Steer`，但没有排查 `RaceTest_NewTrack_2500.unity` 里的 `Player Car` 实例是否对 `CarController.Steer` 或 `WheelCollider` 或 `PlayerVehicleSwitcher` 存在 **Prefab Instance Override**（如果场景里原本就有 Override，改 Prefab 可能部分未生效或混用了旧值！）。
2. **检查 `HandbrakeDriftController.FixedUpdate()` 执行顺序 vs `PG.CarController.FixedUpdate()` / `PG.Wheel.FixedUpdate()`！**
   - `PG.Wheel.FixedUpdate()` 内部每帧是否根据 `CurrentGroundConfig` 重写了 `WheelCollider.sidewaysFriction.stiffness` / `forwardFriction.stiffness`？以及 `PG.Wheel.SetHandBrake(true)` 设置的 `CurrentBrakeTorque` 是在 `Wheel.FixedUpdate()` 里施加到 `WheelCollider.brakeTorque` 的——如果执行顺序在 `HandbrakeDriftController` 之后，我们在脚本里改 `stiffness` 和 `brakeTorque` 就会在同帧被 `Wheel.FixedUpdate()` 覆盖回去！（**极高概率就是这个根因！！** 请第一时间读 `Assets/UniversalVehicleController/Scripts/GamePlay/VehicleComponents/Wheel.cs` 第 160~240 行核实！）
3. **检查“按住 W + 左右键还会漂”的真实遥测**：
   - 在 `Assets/UniversalVehicleController/Scripts/GamePlay/VehicleComponents/Car/Transmission.cs` / `Engine.cs` / `Steering.cs` 核实 `Steer.TCS` 是否真的限制了油门扭矩，以及后轮在 `W` 全油门 + 急转弯时的真实 `forwardSlip` / `sidewaysSlip` 与车身侧滑角。
   - **强烈建议**：下一会话先问用户是否直接先还原原厂备份（或对照 `Wheel.cs` 执行顺序修复 `HandbrakeDriftController` 后），在**城市赛道那个大 U 形弯**实地录一段实机 Play Mode 遥测再精准调校！

---

## 三、已完成并验收通过的所有场景与系统清单

### 1. 跨海斜拉桥 · 宇宙星河行星环夜空与镜面夜海（已完工）
- `Assets/_Game/Environment/NewTrack/BridgeExt/Shaders/BridgeSky.shader` + `M_BridgeSky.mat`（`_Blend = 0` on disk）：双层行星环、天鹅绒粉紫/银蓝银河、抗锯齿星空、8 组循环远景长拖尾流星（`_MeteorAmount = 1.35`）。
- `Assets/_Game/Environment/NewTrack/BridgeExt/Shaders/BridgeSea.shader` + `M_BridgeSea.mat`（`_Alpha = 0` on disk）：零摩尔纹星河倒影夜海 + **OCEAN-v4 22 m 玻璃隧道穿水口精确解析椭圆挖空**（`y = +2.0 m` 处海水严丝合缝贴合玻璃外壁、隧道内 100% 干燥无水）。
- 原件备份：`Docs/Backup_20261215_CosmicRingSky/`。

### 2. OCEAN-v4 三幕式 22 m 宽体深渊海底玻璃赛道（已完工，稳 113+ FPS）
- **场景**：`Assets/Scenes/Ocean_Tunnel_Track.unity`（已加入 Build Settings），由 `Bridge_Standalone.unity` 中的 `OceanTunnelStreamer` 无缝流式加载与切换氛围。
- **路线设计**（`Docs/Design/OceanExt/design_ocean_route_v4.py` / `ocean_route_v4.csv` / `design_ocean_route_v4_sheet.png`）：
  - **22.0 m 等宽单管**（与斜拉桥 `PORT_D` 22.00 m 桥面 1:1 零缩颈接缝），**47.0 m 宽分岔/汇合大厅**，温和最大横坡 `2.88°`，全段单面朝内零摩擦防翻车护墙（`M_OceanWallGlide.physicMaterial`，`Layer 12 CrashObject`），路面 `Ocean_RoadDeck`（`Layer 9 Ground`）。
  - **Act 0 (`trunk_in`, 1524 m)**：`PORT_D (+52 m)` 100% 纯直线缓坡（`-9.5%`）俯冲，从 `s = 540 m` 起无缝切入透明全景玻璃穹顶（已移除原不透明白模罩），穿水口滴水不进，直潜 `-50 m` 分岔大厅。
  - **Act 1 双中层深海岔路（无利维坦）**：
    - 黄色左支线（`1391 m`, `-50 ~ -62 m`, `R_min = 111.6 m` 漂移弯）：26 种贴地珊瑚/海绵/海草花园、58 m 沉船 `SunkenShip_Hero.prefab`、成群热带鱼与锤头鲨/豹纹鲨/海龟。
    - 粉色右支线（`1370 m`, `-50 ~ -72 m`, `R_min = 167.4 m`）：幽蓝荧光水母林（36 只水母）、粉/蓝珊瑚与霓虹鱼群。
  - **Act 2 & 3 (`trunk_out`, 1875 m)**：汇合后舒缓下潜至 `-102 m` → 贯穿 **294 m 中空 3D 海底山丘玻璃隧道**（无入口沙墙遮挡）→ 冲入 `-102 m` 深渊海盆，触发 **主月蚀利维坦压轴掠顶登场**（`OceanLeviathanEncounter.cs`）+ 共 **4 只自由大跨度来回游动的深渊利维坦**（`OceanCreaturePatrol.cs` `BackAndForthCorridor` 模式）。
- **核心定制 URP + SPSI 着色器**（全部在 `Assets/_Game/Environment/OceanTunnel/Shaders/`）：
  - `OceanUnderwaterSky.shader`（丝滑无折痕光学渐变 + 动态斯涅尔水面折光亮斑 + 远景光幕）
  - `OceanTunnelGlass.shader`（全深度色散水波焦散 + 日光高光 + 冰青菲涅尔）
  - `OceanSeabedCaustics.shader`（Davis3D 波纹沙法线 + 双层色散 `T_Caustics` 动态焦散 + 指数雾）
  - `OceanGodRay.shader`（柔边加法丁达尔水下体积光柱）
- **流式无缝衔接与 VR 性能优化**：
  - `OceanTunnelStreamer.cs`：提前 `1250 m` 低优先级异步加载；`Ocean_DirectionalLight` 默认关闭不照白斜拉桥；5 个水下生态批次默认关闭，车潜近海面（`y < 4.5 m`）分帧唤醒，海床全图压低至 `maxY = -24.91 m` 杜绝入口冒沙滩。
  - `OceanProximityCuller.cs`：已注册 `395` 个空间合并块/鱼群/鲨鱼/水母/光柱/利维坦按距离动态启停；高模珊瑚/礁石已剥离 LOD0 并按 `220 m` 合并为 `455` 个静态块，关闭实时软阴影（`shadowCasters = 0`），全场景总面数从 `7092 万` 压至 `1487 万`（同帧仅激活约 `10~15%`），实机 2560×1329 稳定 `113.8 FPS`。
  - 生物资产全清单：`39` 只鲨鱼（含视线平齐伴游与穹顶掠过）、`62` 组 4 色鱼群（禁用 GPU Instancing 无粉鱼）、`44` 只水母、`4` 只深渊利维坦、`1` 艘巨型沉船、全部通过 64 点全轨道 3D 净空校验零穿模零倒游。

---

## 四、当前编辑器干净状态确认
- 活跃场景：`Assets/Scenes/RaceTest_NewTrack_2500.unity`（`isDirty = False`）
- 零编译错误，所有临时测试脚本已清理完毕。
- 磁盘材质状态：`M_BridgeSky._Blend = 0`、`M_BridgeSea._Alpha = 0`、`M_OceanUnderwaterSky._Depth = 0`。
