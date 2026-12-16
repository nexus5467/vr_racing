# 「巨石环界」赛道视觉重建 · 交接包

| 项 | 内容 |
|---|---|
| 生成日期 | 2026-11-27 |
| 交接范围 | 项目现状 + 策划案 + 可行性产物 + 卡点 + 下一步 |
| 本次动作 | **只做整理**。未修改任何代码、场景、车辆 prefab、RacingSettings；未向 `Assets/` 写入任何内容 |
| 工作区 | `d:\Unity\vr_racing` |
| 文档版本 | HANDOFF v1.0（对应策划案 v0.3、接口规格 v0.1） |

> 本目录是自包含的交接包：策划案、可行性报告、数据 JSON、脚本、模型、出图都已归档到 `01_Docs` ~ `05_Models`。
> 下文提到的「原路径」指工程内位置，「包内路径」指本目录下的副本。

---

## 0. 30 秒速读

**这是什么项目**：一个 Unity（团结引擎 2022.3.62t16）VR 赛车原型，唯一的构建场景是 `Assets/Scenes/RaceTest.unity`。它由官方 UVCP 示例场景 `RaceScene.unity` 加工而来，是一条约 **3.57 km 的沙漠环道**，含 80 点 AI 路径、3 台 AI 车、HUD、后视镜、桌面追车/座舱相机、VR 座舱对位、换车器；输入支持 G923 方向盘（含 TrueForce FFB）与键盘，VR 走 OpenXR（用户设备 Quest 2）。

**这次要做什么**：**只换视觉、不换玩法**。把沙漠风格整体替换为「巨石环界」——巨型石环、盘绕石梁、条石砌体与篆刻、冷灰青浓雾、环心逆光、超尺度压迫。车辆脚本 / prefab / 输入与 FFB / RacingSettings **一律只读**，只允许场景侧接线。

**已经做到哪**：

1. 策划案出到 **v0.3**（双阶段：远观地标 + 环内体验，五区段 A–E）。
2. 环壁打样跑通：**360° 闭合整环**（内径 800 / 外径 910 / 壁厚 55 / 露出 215 m），46,080 tris，3 张 2K 石材贴图，Cycles 出图。
3. 环群构图渲染跑通（8 个环 + 4 根石梁 + 2 个人形参照，12,940 tris）。
4. 车辆可驾驶性量化完成：坡度、banking、最小弯半径、竖曲线、立环不可驾驶等硬边界都有数值依据。
5. 一条**自绕的空间中心线**已成型：闭合 4,855 m → 剪开成 **4,596 m 开放段**，两端 PORT_A / PORT_B 有完整接口规格。
6. 开放段灰模已出：FBX 51,256 tris + 5 张机位图 + 接口规格文档。

**卡在哪**：

- **Unity 一行没改**，所有产物都在 `Docs/` 下，尚未进入 `Assets/`。
- 用户 2026-11-27 要求把赛道**从 4,596 m 压到约 2,500 m**（保留自绕弯段与至少一处自交叉、双端口继续有效、宽度/banking 不变）。脚本里已写入 `TARGET_LEN = 2500` 与整体缩放逻辑，但**运行会崩**：`pick_cut()` 返回 `None`（根因已定位，见 §7.2）。所以 2,500 m 版本**尚不存在**。
- 更上层的决策悬着：新中心线（4.6 km 空间线）与现有 `RaceTest` 的 3.57 km 地面赛道，到底哪一个才是最终赛道几何，**还没拍板**（见 §7.3）。

**接手第一件事**：按 §8 的 Step 1 修 `pick_cut` 的缩放阈值，重跑 2,500 m，再重出灰模与接口规格。

---

## 1. 项目原貌（接手先看这一节）

### 1.1 技术栈与构建

| 项 | 值 | 出处 |
|---|---|---|
| 引擎 | 团结引擎 **2022.3.62t16**（Unity 2022.3 分支） | `ProjectSettings/ProjectVersion.txt` |
| 渲染 | URP **14.2.0-t1** | `Packages/manifest.json` |
| XR | OpenXR **1.14.4-t2**、XR Interaction Toolkit **3.2.2-t2**、XR Management **4.5.1** | 同上 |
| 唯一构建场景 | `Assets/Scenes/RaceTest.unity`（20.2 MB，启用状态 1） | `ProjectSettings/EditorBuildSettings.asset` |
| 构建入口 | `Assets/_Game/Editor/BuildTools.cs` → `Builds/Windows/VRRacing.exe`（Development） | 同文件 |
| 冒烟测试 | `Assets/_Game/Editor/SmokeTest.cs`：打开 `RaceTest`，跑 6 s，要求 0 错误、`Player Car` 存在、`AI Car 1..3` 位移 ≥ 2 m | 同文件 |
| 版本管理 | **没有 git**（机器上未安装 git），改动无历史可回滚 | 实测 |

### 1.2 场景与玩法对象（只接不改）

`RaceTest.unity` 由 `Assets/UniversalVehicleController/Scenes/RaceScene.unity`（20.0 MB）加工而成：

- 静态世界根：`World`（Terrains / Rocks / Parking / Road Network）、`AIPath`（**80 个 Waypoint**，AIPath 自身在原点，waypoint 为世界坐标）、`AIZoneTrigger (1..6)`、`Reflection Probe`、`Cars`（禁用）、`XR Interaction Manager`。
- 运行时生成/必需对象：`XR Origin`、`Player Car`、`AI Car 1-3`、`HUD`、`Cockpit Rig`、`View Director`、`Desktop Camera`、`Desktop Cockpit Camera`、`Player Vehicle Switcher`。
- 图层约定：`9 Ground`、`12 CrashObject`、`8 Car`、`4 AIDetection`、`5 UI`。
- 场景体内嵌 **13 块 Mesh**（路面与连接件）+ 2 块 Terrain（各约 57 MB）+ 396 个 prefab 实例，因此场景体积 20 MB 级。

### 1.3 现有赛道基线（重建契约的参考值）

| 项 | 数值 |
|---|---|
| 玩家起点 | `(-1667.81, 74.54, 126.44)`，yaw ≈ 131.4°（四元数 `(0, -0.911034, 0, -0.4123314)`） |
| 赛道跨度 | x ≈ −1978 … 1597（≈ **3.57 km**） |
| 路面模块 | 多数宽约 8 m、长 8–28 m；另有两块合并长网格约 2354 × 32.5 m、4059 × 58.7 × 1062 m |
| 地面高度带 | y ≈ 74–78 m（起点 74.54） |
| 地图中心 | `World (-666, 108.5, 159)` / `Terrains (666, -108.5, -159)` |

> 注意：这套 3.57 km 基线是**现有沙漠赛道**的几何。新中心线方案（4,596 m）并不沿着它，二者关系见 §7.3。

### 1.4 车辆与只读清单

车辆物理来自 **UVCP**（Universal Vehicle Controller），玩家车 prefab 是：

`Assets/UniversalVehicleController/ART/Prefabs/Vehicles/S34/S34_Race.prefab`

只读项（代码 + prefab 参数都不可改）：

- 车辆：UVCP 物理 / 引擎 / 变速箱 / WheelCollider、`S34_Race.prefab` 及其所有子节点参数。
- 输入：`G923DriverInput`、`KeyboardDriverInput`、`DriverInputRouter`、`UvcpDriverAdapter`。
- 反馈与遥测：`LogitechForceFeedback`、`TrueForceHaptics`、`TrueForceNative`、`LogitechGSDK`、`VehicleTelemetry`、`VehicleSubstepTuner`。
- 设置：`Assets/_Game/Settings/RacingSettings.asset`（转向锁、FFB 增益、子步参数）。
- 视图/玩法：`RacingHud`、`RearViewMirror`、`PlayerVehicleSwitcher`、`VrCockpitRig`、`XrViewDirector`、`CockpitMounts`、相机脚本。

允许做：起点 Transform、发车格、80 点航点**坐标复用**、HUD/相机/rig 的目标引用与挂点、换车器里的 prefab 列表与引用、新场景内的灯光/雾/反射探针/后处理。

变更控制：任何需要动车辆代码或参数的诉求 → **停止，提交 CR**；默认用几何与材质解决。验收时用车辆脚本/prefab/RacingSettings 哈希与基线一致作为「零改动证明」。

---

## 2. 这次要做什么（视觉目标与参考方向）

### 2.1 目标

1. **远观地标**：进环前有开阔接近段，能完整看到巨环剪影，剪影在雾里「立得住」。
2. **进环仪式**：入口是门廊，暗→亮、外→内，形成明确的「进入」时刻。
3. **环内体验**：环壁内表面、悬浮巨环、盘绕石梁、逆光透光、超尺度压迫，构成整条赛道的高潮段。
4. **其余路段过渡**：石原/雾原，密度低、不抢戏，保证高潮段唯一性。
5. **玩法零改动**：起点、80 点 AI 路径、AI 车、HUD、相机、VR 座舱对位全部沿用。

### 2.2 非目标

- 不改 UVCP 车辆物理/引擎/变速箱/WheelCollider、车辆 prefab 内部组件与参数。
- 不改输入、FFB、Telemetry、SubstepTuner、RacingSettings。
- 不新增玩法逻辑：坠落重生、出界重置、3D 立体 AI 路径**均不采纳**。
- 不做全程贴梁行驶（方案 A 已评估并否决，见 §3 决策 D2）。
- 不改 HUD 布局、后视镜与换车逻辑。

### 2.3 参考方向（用户 2026-11-25 提供参考图）

| 层级 | 内容 | 作用 |
|---|---|---|
| 近景 | 巨型石环内壁弧段、条石砌筑、横向/纵向雕刻带 | 材质细节与尺度参照 |
| 中景 | 盘绕在空中的石梁（近矩形断面、带砌体分缝）、梁端与环体交接 | 主要剪影与穿透感 |
| 远景 | 多个细环悬在雾中，逐层变淡 | 纵深与超尺度 |
| 天空 | 冷灰偏青、低对比、无明显云细节 | 压低环境亮度、突出逆光 |
| 光源 | 太阳位于环心/环后，强逆光、边缘溢光 | 剪影化、压迫感 |

视觉关键词：巨石、环界、悬空梁、条石、篆刻、冷灰青、浓雾、逆光、超尺度、静默、压迫。
构图原则：环与梁必须**穿过**画面并遮挡太阳；路面/车道只占画面下部 1/3。

**色板（草案）**

| 用途 | 色值 |
|---|---|
| 石材亮部 | `#9AA3A2` |
| 石材中间调 | `#7C8687` |
| 石材暗部/缝隙 | `#3E4A4C` |
| 阴影冷调 | `#4E6669` |
| 雾 | `#AEBEC0` |
| 太阳/逆光 | `#F0E2C8` |
| 发光点缀 | `#7FD6D0`（极少量，仅环心缝隙/纹样凹槽） |

**禁用元素**：沙地贴图、荒漠岩块、油桶、木箱、土黄色调、暖橙天空、沙尘粒子、棕榈/枯木。

### 2.4 五区段（v0.3 的空间叙事，基于 3.57 km 旧赛道估算）

| 区段 | 目标长度 | 占比 | 设计要点 |
|---|---|---|---|
| A 远观接近 | 1.35–1.55 km | ≈40% | 视线清障、低矮路侧、地标居中、太阳在环后 |
| B 入口门廊 | 80–120 m | ≈3% | 导流墙、门洞、光缝、雾变薄 |
| C 环内段 | 800–900 m | ≈23% | 8 个 15° 环壁段、悬环、梁、光柱 |
| D 出环 | 150–250 m | ≈6% | 亮度恢复、回望 |
| E 其余过渡 | ≈1.0 km | ≈28% | 低密度石原、碎石、远景小环 |

> C 段是唯一高潮段，A 段的全部目的是让 C 段「被看见」。C 段不足 700 m 时优先压 A，不压 C。

---

## 3. 已定决策（决策账本）

| # | 日期 | 决策 | 理由 / 影响 |
|---|---|---|---|
| D1 | 11-25 | 视觉主题定为「巨石环界」 | 与旧沙漠母题完全切割；见策划案 v0.2 |
| D2 | 11-25 | 采用**方案 B**：赛道留在地面/现有高差带，巨型环作为景观跨在赛道上方 | A（全程贴梁行驶）需出界/坠落重生 + 3D AI 路径，越界；C（局部高架环桥）仅在原路段本身有高差时作为 G2 之后的可选加餐 |
| D3 | 11-25 | v0.3 拆成「远观地标 / 环内体验」双阶段，五区段占比见 §2.4 | C 段 800–900 m；优先完整 360° 环，拟合不足时退化**马蹄形环壁**（220–270°） |
| D4 | 11-26 | **环不是独立几何体**：整条赛道是一条连续闭合空间中心线，环是这条线自身绕出来的互通结构；路面、护栏、AI 航点、远景元素都从中心线派生 | 用户明确纠正；取代「先画环、再配路」的思路 |
| D5 | 11-26 | 立环 / 竖直环**不可驾驶**，只能进剪影层 | 环面倾角 = 路面 banking，车能承受 ≤30–35°，竖直是 90°；物理结论，不是美术选择 |
| D6 | 11-26 | 方案分两层：**可驾驶层**（一条中心线，banking ≤30°，抬到 10–60 m 高架）+ **剪影层**（竖直死环，无碰撞、无航点、不参与赛道） | 兼顾参考图的「环悬在空中」与可玩性 |
| D7 | 11-26 | 车辆硬边界定稿：纵坡常用 ≤9%、短段 ≤15%、硬上限 30%；banking 常用 ≤30°、硬上限 35°；`R ≥ max(60, v²/(1.2g))`；凸竖曲线 `R_v ≥ 1.5v²/g`；行车道高差 ≤150 m、绝对高度 ≤800 m | 见 §6.1 与 `02_Data/vehicle_limits.json` |
| D8 | 11-25 | 环壁打样改为 **360° 闭合整环**，删除石梁/扶壁/门柱/乱石等附加构件，只留环墙 + 地面 | 上一版 15° 单元验证不了圆弧；本版 46,080 tris，1,920 tris/15° 段 |
| D9 | 11-26 | 中心线做成**开放段 + 双接入口**（PORT_A 入口 / PORT_B 出口），不是闭环 | 方便将来与「主赛道」对接；原闭合 4,855 m 去掉 259.8 m 开口弧 |
| D10 | 11-26 | 路面标准：净宽弯道 16 m / 大直道 20 m，两侧各 1.0 m 缓冲；桥面 = 净宽 + 2 m，板厚 1.2 m；箱梁宽 = 桥面 − 4 m、深 5 m；护栏 1.05 × 0.28 m；banking ≤30°；纵坡 ≤9% | 见接口规格 v0.1 §3 |
| D11 | 11-26 | AI 超车宽度**不需要改代码**：`OvertakeZoneLeft/Right` 是航点数据字段，现有 2 m 只是数据 | 16 m 净宽可给单侧 ≈5.5 m（三线并行），20 m 约 7 m（四台并排） |
| D12 | 11-27 | 用户要求把赛道从 **4,596 m 压到约 2,500 m（2–3 km 区间）**；保留「路自身绕成环的弯段」与「至少一处自交叉」；双端口规格继续有效并同步更新；宽度、倾角等其余参数不变 | **尚未执行成功**，详见 §7.2 |

---

## 4. 硬约束（红线，逐条照做）

### 4.1 绝对只读

| 对象 | 具体 |
|---|---|
| 车辆脚本 | UVCP 全部物理/引擎/变速箱/WheelCollider 代码 |
| 车辆 prefab | `S34_Race.prefab` 及所有车辆 prefab 的组件与参数 |
| 输入 | `G923DriverInput`、`KeyboardDriverInput`、`DriverInputRouter`、`UvcpDriverAdapter` |
| FFB | `LogitechForceFeedback`、TrueForce 三件套、`LogitechGSDK` |
| 遥测/子步 | `VehicleTelemetry`、`VehicleSubstepTuner` |
| 设置 | `Assets/_Game/Settings/RacingSettings.asset` |
| 玩法/视图 | HUD、后视镜、换车逻辑、相机/rig 脚本 |

### 4.2 允许的场景侧接线

| 对象 | 允许 | 禁止 |
|---|---|---|
| `Player Car` | 起点 Transform；沿用现有 8 个运行时组件与挂点 | 组件代码/参数、prefab |
| `AIPath` | 复用原 80 点坐标（或按新中心线生成新航点，属新场景数据） | 路径点数值（除批准微调）、AI 行为参数 |
| `AI Car 1-3` | 发车格、命名 | AI 行为参数 |
| `HUD` / `Cockpit Rig` / 相机 | 目标引用与挂点 | 脚本 |
| 玩家换车器 | prefab 列表、HUD/镜/相机引用 | 换车逻辑 |
| 灯光/雾/体积/探针 | 新场景内重建 | URP 全局设置 |

### 4.3 其他红线

- 不新增需要「重生 / 出界重置 / 3D AI 路径」的玩法。
- 环体本身不加碰撞、不进 `AIDetection` 层；只有门洞导流墙、护栏参与碰撞（`CrashObject`，第 12 层）。
- 验收时必须能给出「车辆脚本/prefab/RacingSettings 哈希与基线一致」的证明。

---

## 5. 已产出文件清单

### 5.1 策划案（原路径 `Docs/`，包内 `01_Docs/`）

| 原路径 | 包内 | 作用 | 关键内容 |
|---|---|---|---|
| `Docs/TrackVisualRebuild_Plan_v0.1.md` | `01_Docs/Plan_v0.1.md` | 第一版总策划 | 基线测绘口径、Blender→Unity 规范、7 周排期、验收阈值（中心线偏差 ≤0.1 m 等） |
| `Docs/TrackVisualRebuild_Plan_v0.2.md` | `01_Docs/Plan_v0.2.md` | 纳入首张参考图 | 参考图拆解、色板、禁用元素、A/B/C 三方案评估（B 采纳）、雾与逆光、性能预算 |
| `Docs/TrackVisualRebuild_Plan_v0.3.md` | `01_Docs/Plan_v0.3.md` | **当前最新策划案** | 双阶段、五区段、环壁 24 段规格、材质表、7 周排期、接线表、验收清单、5 条待确认 |

### 5.2 环壁打样与构图（原路径 `Docs/Feasibility/RingWall_Prototype/`）

| 原路径 | 包内 | 作用 |
|---|---|---|
| `Feasibility_Report.md` | `01_Docs/Feasibility_RingWall.md` | 打样可行性报告 v0.2（收窄版）：尺度、面数、贴图、视口设置、耗时、离参考图还差什么 |
| `build_prototype.py` | `04_Scripts/build_ringwall_prototype.py` | 全流程：程序化贴图 → 整环几何 → 材质 → 相机/灯光/体积雾 → Cycles 渲染 → FBX/Blend/stats |
| `build_composition.py` | `04_Scripts/build_composition.py` | 环群构图：8 环 + 4 梁 + 2 人形，出 1600×900 静帧 |
| `ring_prototype.blend` | `05_Models/ring_prototype.blend` | 视口已调好（Clip 1–20000 m、Material Preview、相机视角），打开即可看完整环 |
| `ring_prototype.fbx` | `05_Models/ring_prototype.fbx` | 只含环墙，0.83 MB，Unity 轴向已对齐 |
| `composition.blend` | `05_Models/composition.blend` | 环群构图场景 |
| `render_hero.png` | `03_Images/ringwall_hero.png` | 单环主图，1600×900 |
| `render_composition.png` | `03_Images/ringwall_composition.png` | 环群构图图（8 环 + 梁 + 逆光） |
| `stats.json` | `02_Data/stats_ringwall.json` | 环壁面数/耗时/贴图字节 |
| `stats_composition.json` | `02_Data/stats_composition.json` | 构图场景面数/相机/耗时 |
| `textures/*.png` | 未归档（可由脚本重生） | 3 张 2048² 石材贴图，共 4.34 MB；BC7/BC5 后显存 ≈17 MB |

**环壁关键数值**：内径 800 / 外径 910 / 壁厚 55 m；露出 215 m、埋深 25 m；360 列（1°/列）；46,080 tris；1,920 tris/15° 段；贴图 tile 32 m、环向 78 次重复；Cycles 1600×900 / 96 spp 单帧 83.9 s。
**构图关键数值**：12,940 tris，8 个环（`R_Deck` / `R_BigWall` / `R_Concentric_Outer` / `R_Concentric_Inner` / `R_Mid` / `R_Far_A/B/C`），4 根梁，2 个人形，28 mm 相机。

### 5.3 中心线可行性（原路径 `Docs/Feasibility/TrackCenterline/`）

| 原路径 | 包内 | 作用 |
|---|---|---|
| `Feasibility_TrackCenterline_v0.1.md` | `01_Docs/Feasibility_Centerline.md` | 车辆硬参数、可驾驶硬边界、不可驾驶区清单、新中心线思路与约束表、视觉映射 |
| `centerline_feasibility.py` | `04_Scripts/centerline_feasibility.py` | 生成闭合自绕曲线 + 搜索高度剖面 + 输出校验图与 limits |
| `centerline.json` | `02_Data/centerline_closed_4855.json` | 闭合线数据：4,855 m、3 处自交叉、min R 177.4 m、最大纵坡 9% 等 |
| `limits.json` | `02_Data/vehicle_limits.json` | 车辆参数派生表：速度-半径、坡度、crest 半径 |
| `centerline_design.png` | `03_Images/centerline_closed_4855.png` | 闭合线三视图/校验图 |

### 5.4 灰模、开放段与接口（原路径 `Docs/Feasibility/TrackCenterline/Greybox/`）

| 原路径 | 包内 | 作用 |
|---|---|---|
| `build_centerline_open.py` | `04_Scripts/build_centerline_open.py` | 把闭合线剪成开放段，生成 `centerline_open.json` 与四联图；**含 2,500 m 目标参数与缩放逻辑（当前会崩）** |
| `build_greybox.py` | `04_Scripts/build_greybox.py` | 读 `centerline_open.json`，扫出路面/护栏/端口门架，渲染 5 机位，导出 FBX/Blend/stats |
| `centerline_open.json` | `02_Data/centerline_open_4596.json` | **当前唯一可用的开放段数据：4,596 m、双端口、3 处自交叉** |
| `stats_greybox.json` | `02_Data/stats_greybox.json` | 灰模统计：51,256 tris、10 个对象、端口数据 |
| `track_centerline_greybox.fbx` | `05_Models/track_centerline_greybox.fbx` | 灰模 FBX，1 单位 = 1 m，包围盒 1 118 × 986 × 126 m |
| `track_greybox.blend` | `05_Models/track_greybox.blend` | 灰模 Blender 场景 |
| `shot_01_overall.png` … `shot_05_port.png` | `03_Images/greybox_01..05_*.png` | 整体 / 自交叉 / 弯道宽度 / 单环 / 接入口 |
| `centerline_open.png` | `03_Images/centerline_open_4596.png` | 平面 / 高程 / 宽度 / 半径四联图 |
| `Port_Interface_v0.1.md` | `01_Docs/Port_Interface_v0.1.md` | 双端口完整规格与对接容差、路面标准、与 AI 超车宽度的关系 |

### 5.5 归档说明

- `05_Models/` 含 5 个二进制模型文件（FBX/Blend，约 3.9 MB）；贴图未归档，可由 `04_Scripts/build_ringwall_prototype.py` 重新生成。
- 包内文件均为**副本**；原路径文件未改动。两份内容一致，后续请只改原路径，再同步归档。

---

## 6. 关键数值（不要重新推导，直接用）

### 6.1 车辆硬边界（只读推导，来源 `02_Data/vehicle_limits.json`）

| 项 | 结论 |
|---|---|
| 整车 / 轴距 / 轮距 | 1,400 kg / 2.664 m / 1.640 m |
| 驱动 | 后驱，2 个驱动轮；7 挡，主减 3.8 |
| 起步驱动力 / 后轴附着上限 | 10.4 kN / 11.4 kN → 起步约 0.76 g |
| 齿比极速 | ≈347 km/h（无气动） |
| 坡度 | 常用 **≤9%**（5.1°）；短段 **≤15%**（8.5°）；硬上限 **30%**（16.7°）；物理极限约 49° 但无意义 |
| Banking / 环面倾角 | 常用 **≤30°**；硬上限 **35°**；超过 50° 视为不可驾驶 |
| 最小弯半径 | `R ≥ max(60, v²/(1.2g))`；160 km/h → **168 m**；200 km/h → 262 m |
| 凸竖曲线 | `R_v ≥ 1.5 v²/g`（120 km/h → ≥113 m，160 km/h → ≥201 m） |
| 高度 | 行车道高差 ≤150 m，绝对高度 ≤800 m |
| 自交叉净空 | `Δz ≥ 15 m` |
| 平行路段净距 | ≥25 m |
| 立环 / 倒置 | **不可驾驶**，只能做剪影 |

### 6.2 自绕中心线（闭合 4,855 m 版）

| 指标 | 值 |
|---|---|
| 总长 | 4,855 m |
| 平面尺度 | 1,100 × 966 m |
| 高差 | 113 m（−57 … +56.4） |
| 最小弯半径 | 177.4 m |
| 最大纵坡 | 9.0% |
| 最小凸竖曲线半径 | 8,274 m |
| 自交叉 | 3 处，净空 63.5 / 61.0 / 107.3 m，夹角 71–77° |
| 设计车速 | 114–198 km/h（均值 173） |
| 单圈 | ≈104 s；最大侧向 0.58 g |
| lobe 半径 | 142–578 m |

### 6.3 开放段 + 接入口（当前 4,596 m 版，`02_Data/centerline_open_4596.json`）

| 指标 | 值 |
|---|---|
| 段长 | 4,596 m（闭合 4,855 − 开口 259.8） |
| 平面尺度 | 1,100 × 966 m |
| 高程 | 中心线 −57.0 … +56.3 m；含桥面结构 −65.8 … +60.1 m |
| 自交叉 | 3 处，净空 61.0 / 63.5 / 107.3 m |
| 最小弯半径 | 177.4 m |
| 最大纵坡 | 9.0% |
| 净宽 / 桥面 | 16–20 m / 18–22 m |
| 最大 banking | 30° |

**PORT_A（入口）**

| 字段 | 值 |
|---|---|
| 位置 | `556.902, 63.554, 19.737` |
| 切线（行车方向） | `0.500246, 0.862565, -0.075731` |
| outward | `-0.500246, -0.862565, 0.075731` |
| 路面法向 up | `-0.230511, 0.216968, 0.948573` |
| 右手 right | `0.834637, -0.457062, 0.307368` |
| 纵坡 / banking | −7.59% / 17.95°（左弯） |
| 曲率半径 | 385.4 m，left |
| 净宽 / 桥面宽 | 19.26 m / 21.26 m |
| 高程 | 19.737 m |

**PORT_B（出口）**

| 字段 | 值 |
|---|---|
| 位置 | `371.976, -114.048, 36.457` |
| 切线 | `0.863082, 0.502208, -0.053638` |
| outward | `0.863082, 0.502208, -0.053638` |
| up | `-0.053505, 0.196518, 0.979039` |
| right | `0.502222, -0.842121, 0.196482` |
| 纵坡 / banking | −5.37% / 11.35°（左弯） |
| 曲率半径 | 622.2 m，left |
| 净宽 / 桥面宽 | 20.00 m / 22.00 m |
| 高程 | 36.457 m |

**对接容差**：位置 ±10 mm；切线 ±0.05°；纵坡 ±0.05%；法向 ±0.1°；曲率半径 ±2% 且左右一致；端口宽度必须等于表中净宽。
**端口遗留**：两端都落在曲线上（R=385 / 622），**没有缓和段**；若主赛道要求端口为直线，需在端口外 60–80 m 自建缓和段。

---

## 7. 当前进度与卡点

### 7.1 已完成 / 未开始

| 状态 | 内容 |
|---|---|
| ✅ 完成 | 策划案 v0.1–v0.3；环壁打样（整环 + 贴图 + 出图）；环群构图；车辆硬边界量化；闭合自绕中心线；开放段 4,596 m + 双端口规格；灰模 FBX + 5 张机位图 |
| ⛔ 未开始 | Unity 侧任何资产/场景/接线；`Assets/_Game/Environment/MegalithicRing/` 尚未创建；基线测绘表 `TrackBaseline.csv` 未产出；24 段环壁模块库；材质/LOD；性能实测；AI 新航点 |
| ❌ 失败/未完成 | 2,500 m 中心线重切（脚本会崩，见下）；`Port_Interface` 仍是 4,596 m 版 |

### 7.2 卡点 A：2,500 m 重切失败（**这是最直接的卡点**）

用户要求（2026-11-27）：把 4,596 m 压到约 2,500 m（2–3 km），保留自绕成环的弯段与至少一处自交叉，两端接入口规格继续有效并同步更新端口参数，宽度/倾角等其余参数不变。

**现状**：`04_Scripts/build_centerline_open.py` 里已经写入了：

- `TARGET_LEN = 2500.0`（第 34 行）；
- 长度收敛逻辑：对闭合曲线整体等比缩放，`_f0 = (TARGET_LEN + CUT_LEN) / 闭合总长`，同时缩放 `SCALE / Z_AMP / V_DESIGN(√f) / R_W_MIN / R_W_MAX`，并把 `CROSSINGS`、`PORT_R_MIN`、`CUT_CROSS_MARGIN`、`K_WINDOW` 一并换算（第 80–93 行）。

但当前所有产物仍是 **4,596 m** 版本（`centerline_open.json` 的 `design.plan_scale_m = 189.6`，未缩放），说明这一版**没有成功跑出结果**。

**已定位的根因**（用副本在临时目录运行验证，未改动工程文件）：

```
File "build_centerline_open.py", line 177, in main
    (score, start, end, clearance, mean_k), cut_n, top = pick_cut(cl)
TypeError: cannot unpack non-iterable NoneType object
```

`pick_cut()` 返回 `None`，即**找不到任何满足条件的 260 m 开口弧**。原因是缩放只做了一半：

| 位置 | 仍在用未缩放阈值 | 缩放后实际值 | 后果 |
|---|---|---|---|
| 第 110 行 | 端点半径 `< 380.0` 被跳过 | 缩放后所有半径同比变为约 0.57 倍，380 m 门槛等价于要求原曲线 668 m 半径 | **所有候选都被筛掉**，必然返回 None |
| 第 116 行 | 自交叉余量 `120.0` | 实际弧长余量已按 `120 × f0` 定义但未使用 | 判据不一致 |
| 第 131 行 | 弯道惩罚 `900.0` | 已定义 `K_WINDOW` 但未使用 | 评分失真（不致命） |

**缩放的连带后果**（按 f0 ≈ 0.5685 计算，供决策）：

| 量 | 4,596 m 版 | 2,500 m 等比缩放后 |
|---|---|---|
| 最小弯半径 | 177.4 m | ≈100.8 m |
| 平面尺度 | 1,100 × 966 m | ≈625 × 549 m |
| 高差 | 113 m | ≈64 m |
| lobe 半径 | 142–578 m | ≈81–329 m |
| 设计车速 | 35 m/s（126 km/h） | ≈26.4 m/s（95 km/h） |
| 最紧弯按 30° banking 允许车速 | ≈114 km/h | ≈86 km/h |

> 也就是说：等比缩放能保留形体、交叉与纵坡，但赛道会变成一条「小一号、慢一倍」的赛道，最小半径降到约 101 m，与「160 km/h 对应 ≥168 m」的高速设计取向冲突。**是否接受这个代价，或改成重画曲线（例如从三瓣减为两瓣、半径保持在 150 m 以上），需要用户拍板。**

### 7.3 卡点 B：赛道几何契约未拍板

两套几何并存，但彼此不重合：

| 方案 | 几何 | 出处 | 含义 |
|---|---|---|---|
| 旧契约 | `RaceTest` 现有 3.57 km 沙漠环道，80 点航点 | 策划案 v0.1–v0.3 的基线 | 「只换皮」：路面/坡度/接缝按原样重建，环是景观 |
| 新中心线 | 4,596 m（将改 2,500 m）自绕空间线 + 双端口 | 可行性报告、灰模、接口规格 | 「换骨架」：路面、护栏、航点都从新线派生；与旧场景几何无关 |

- 策划案 v0.3 第 53 行仍写「环壁沿**现有路面中心线**外侧偏置 20–40 m 生成，不移动路面」。
- 接口规格写的是「本段是开放段，供将来**主赛道**对接」，暗示新线是一个**独立赛道段**，不是替换品。
- 这两者不能同时成立：如果采用新中心线，旧 80 点航点、旧起点、旧地形契约全部要重做；如果只换皮，新中心线就只是一次平行探索。

**必须在进入 Unity 拼装前定下来**，否则 W1 基线测绘做哪一套都是白做。

### 7.4 其他已知缺口（不阻塞当前一步，但会影响后续）

- 环壁是**单体整环**，没有拆成 24 段，没有 LOD，没有碰撞/剔除结构。
- 砌体过于规整（8 × 4 m 等宽错缝、32 m 重复），远看像现代砌块；无苔痕/水渍/崩边，近景会穿帮。
- 打样图的光是「打亮看清」，不是参考图的低调逆光；Blender 5.x 合成器 API 变化，**没有体积光柱 / Bloom**。
- 构图图整体偏白、雾很厚，画面发灰、细节糊；与用户偏好的高清锐利、清晰不刺眼不一致，需要重打光。
- 端口在曲线上、无缓和段；桥墩未做；路面是整条连续网格，进 Unity 需按 2–5 m 切块做 MeshCollider。
- 高度雾是「远观剪影成立」的关键，但**只在 Blender 里做过，未在 Unity/URP 实测性能**。
- AI 新航点未生成：`SpeedLimit`、`OvertakeZoneLeft/Right`（建议 5.5 / 7 m）都还没写。
- 无 git，任何试验都可能覆盖唯一产物；改前先备份。

---

## 8. 下一步（按顺序执行）

### Step 1 · 修 `pick_cut`，跑出 2,500 m（**先做这个**）

目标文件：`Docs/Feasibility/TrackCenterline/Greybox/build_centerline_open.py`（包内 `04_Scripts/` 同名副本仅作参考）。

具体改法：

1. 第 110 行端点半径判据改用已定义的 `PORT_R_MIN`（`380 × f0`，2,500 m 时约 216 m），或改成「全曲线半径分位数」的自适应阈值。
2. 第 116 行自交叉余量改用 `CUT_CROSS_MARGIN`；第 131 行弯道惩罚改用 `K_WINDOW`。
3. `cut_n` 允许在 200–300 m 内浮动，给候选搜索留余量；找不到时按「先放宽半径、再放宽余量」逐级降级，并打印每级被筛掉的数量，避免再次静默返回 `None`。
4. 在 `pick_cut` 里加兜底：若 `best is None`，直接 `raise SystemExit` 并输出诊断信息，而不是让 `main()` 解包崩溃。

验收（必须同时满足）：

- 段长 **2,400–2,600 m**；
- 自交叉 **≥1 处**，净空 ≥15 m；
- 最小弯半径使 `v_at_30°bank` 对应的横向加速度不超过设计值，且**在文档中明确记录新的最小半径与设计车速**；
- 最大纵坡 ≤9%（短段 ≤15%）；
- 两个端口都存在，位置/切线/宽度/曲率可复现。

### Step 2 · 重出全部几何产物并升版

依次运行（路径按实际）：

```
python Docs\Feasibility\TrackCenterline\Greybox\build_centerline_open.py
& "D:\steam\steamapps\common\Blender\blender.exe" -b --factory-startup `
    --python "D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\build_greybox.py"
```

产出/更新：`centerline_open.json`、`centerline_open.png`、`track_centerline_greybox.fbx`、5 张 `shot_*.png`、`stats_greybox.json`；
同时把 `Port_Interface_v0.1.md` 升到 **v0.2**：新段长、新端口坐标/切线/坡度/banking/曲率/宽度、新自交叉表，并保留对接容差与「无缓和段」的说明。
最后把新图同步进本交接包的 `02_Data` / `03_Images`。

### Step 3 · 拍板赛道几何契约（需要用户决策）

在 Step 1 结果出来后，向用户确认二选一：

- **A. 新中心线作为主赛道**：以 2,500 m 线为唯一骨架，重新生成路面/护栏/航点/起点；旧 3.57 km 场景只作为「接线参考」，不再作为几何契约。策划案 v0.3 的五区段占比要按 2,500 m 重算。
- **B. 只换皮**：保留旧 3.57 km 赛道，新中心线降级为「未来赛道段/独立关卡」，环壁按 v0.3 沿旧中心线摆放。

> 建议在 Step 1 完成后立刻问，因为 A 会让 W1 基线测绘的对象从「旧 80 点」变成「新中心线」。

### Step 4 · W1 基线测绘（只读）

若走 B，先导出 `TrackBaseline.csv`：80 个 waypoint 的世界坐标、相邻间距、路面宽度、高度、起点位姿、`AIPath`/`Player Car`/`AI Car`/HUD/rig 的引用关系。阈值沿用 v0.1：中心线偏差 ≤0.1 m、高度 ≤0.1 m、接缝 ≤0.01 m。

### Step 5 · 环段选址与拟合

在最终中心线上找 800–900 m 连续弧段（2,500 m 版需按比例降到 500–700 m），拟合 R400–500，决定**完整 360° 环**还是**马蹄环（220–270°）**；输出环段拟合报告，包含入口/出口在中心线上的 s 值。

### Step 6 · Unity 管线验证（新场景，不碰 `RaceTest`）

新建 `Assets/Scenes/TrackGreybox_Test.unity`（名字自定），只放：1 段 15° 环壁 + 门洞 + trim 材质 + 1 m 参考立方体，验证尺度/朝向/材质/URP 光照。**不要运行 `RacingTestSceneBuilder`**（它会覆盖手工调整，且场景内含大量内嵌网格，体积失控）。

### Step 7 · 高度雾与逆光实测

在 URP 里做全屏高度雾（scale height ≈60 m）+ 逆光 + Bloom，测 2.5 / 1.5 / 0.8 km 三个机位的剪影对比度与帧时间；预算：雾相关 ≤ 总帧时间 15%，VR 90 fps。不达标先退「远景代理 + 雾因子钳制」。

### Step 8 · 拼装与接线

按策划案 v0.3 §10 的 W4/W5：A–E 段布景 → 24 段环壁 + 门洞 + 悬环 + 梁 + 光柱 → 起点/AI/相机/HUD/rig 接线 → 冒烟测试 → 哈希零改动证明。

---

## 9. 未解决 / 未执行清单

- [ ] **赛道 4,596 m → 约 2,500 m 的重切**（脚本已写参数，`pick_cut` 崩溃，产物未更新）
- [ ] `Port_Interface` 升到 v0.2（新段长与新端口参数）
- [ ] 新中心线下自交叉数量/净空复核（2,500 m 版至少保留 1 处）
- [ ] 决定等比缩放（min R≈101 m、设计车速≈95 km/h）还是重画曲线（保持 R≥150 m）
- [ ] 赛道几何契约二选一：新中心线当主赛道 / 旧 3.57 km 只换皮
- [ ] 旧场景基线测绘 `TrackBaseline.csv`（80 点坐标、宽度、高度、起点位姿）
- [ ] 环段在最终中心线上的选址与拟合（完整环 vs 马蹄环）
- [ ] 环壁拆 24 段 + LOD0/1/2 + 远景代理 + 接口尺寸表
- [ ] 砌体去规整化（随机块尺寸/缺角/错位）、表面做旧（苔痕/水渍/崩边）
- [ ] 重打光：低调逆光 + 体积光柱 + Bloom；解决构图图过曝/发灰
- [ ] 高度雾在 Unity/URP 的实测与三档质量（Off/Base/Full）
- [ ] 门洞导流墙碰撞、护栏碰撞、`CrashObject` 层验证
- [ ] 端口缓和段（端口在曲线上，主赛道若需直线端口需外扩 60–80 m）
- [ ] 桥墩/箱梁结构体量（灰模未做）
- [ ] 路面按 2–5 m 切块生成 MeshCollider（现在是一整条连续网格）
- [ ] 新 AI 航点：`SpeedLimit = v_design(s)`、`OvertakeZoneLeft/Right`（16 m → 5.5 m，20 m → 7 m）
- [ ] Unity 侧资产目录 `Assets/_Game/Environment/MegalithicRing/`（尚未创建）
- [ ] 性能预算实测（Draw Call ≤900/眼、三角面 ≤2.0 M、雾卡片 ≤3、光柱 ≤4）
- [ ] VR 双目检查、LOD 跳变录制、AI 3 圈冒烟、车辆哈希零改动证明
- [ ] 策划案 v0.3 §15 的 5 条待确认：环内实现方式是否接受、入口是否要声音、C 段长度、雕刻是否要可读文字、目标硬件优先级（PC VR / Quest 2）
- [ ] 项目无 git：建议至少对 `Docs/` 与 `Assets/_Game/` 做手工快照

---

## 10. 环境与复现

| 项 | 值 |
|---|---|
| Blender | **5.3.0（Steam 版）**，`D:\steam\steamapps\common\Blender\blender.exe`，不在 PATH，需绝对路径 |
| Blender Python | 3.13.13 + numpy；Cycles **CPU**，96 spp + 降噪，无 GPU 依赖 |
| 外部 Python | 3.11.5，numpy 2.4.3、matplotlib 3.10.8（跑中心线/灰模脚本用） |
| 单次整环构建 | 约 87 s（含启动），其中渲染 83.9 s |
| 灰模构建 | 渲染 5 机位约 120.5 s |
| Unity | 团结引擎 2022.3.62t16，URP 14.2.0-t1，OpenXR |
| 版本管理 | 无 git；`git` 命令不可用 |

**复现命令**

```powershell
# 环壁整环（贴图 + 几何 + 渲染 + FBX + blend）
& "D:\steam\steamapps\common\Blender\blender.exe" -b --factory-startup `
    --python "D:\Unity\vr_racing\Docs\Feasibility\RingWall_Prototype\build_prototype.py"

# 环群构图
& "D:\steam\steamapps\common\Blender\blender.exe" -b --factory-startup `
    --python "D:\Unity\vr_racing\Docs\Feasibility\RingWall_Prototype\build_composition.py"

# 闭合中心线可行性
python "D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\centerline_feasibility.py"

# 开放段 + 端口
python "D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\build_centerline_open.py"

# 灰模 + 5 机位
& "D:\steam\steamapps\common\Blender\blender.exe" -b --factory-startup `
    --python "D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\build_greybox.py"
```

---

## 11. 给接手的 AI / 人的操作守则

1. **先读** `01_Docs/Plan_v0.3.md` 的 §1、§11、§14，再读 `01_Docs/Port_Interface_v0.1.md` 的 §0–§2；这两处决定你能不能动某样东西。
2. **不要碰** §4.1 的任何文件；不要把环体加进碰撞或 `AIDetection` 层。
3. **不要运行** `Assets/_Game/Editor/RacingTestSceneBuilder.cs` 去重建现有沙漠场景：它会覆盖手工调整，且场景内嵌网格/冗余对象极多。
4. **不要** 在没有备份的情况下重跑生成脚本——它会覆盖 `centerline_open.json`、FBX、PNG，而这些是目前唯一的几何证据。
5. **改赛道几何前先问**：§7.3 的契约二选一没定之前，任何 Unity 拼装都可能白做。
6. 视觉上遵守用户偏好：**画面要清晰锐利，不要过度模糊、不要糊成一片白、不要闪烁刺眼**；远景剪影靠高度雾，不靠整体降雾。
7. 车辆侧任何诉求 → 停，提 CR；默认用几何/材质/灯光解决。

---

## 12. 包内文件索引

```
Docs/TrackHandoff_20261127/
├─ HANDOFF.md                     ← 本文件（先读这个）
├─ 01_Docs/
│  ├─ Plan_v0.1.md                策划案 v0.1（基线/规范）
│  ├─ Plan_v0.2.md                策划案 v0.2（参考图/方案评估）
│  ├─ Plan_v0.3.md                策划案 v0.3（最新，双阶段）
│  ├─ Feasibility_RingWall.md     环壁打样可行性报告 v0.2
│  ├─ Feasibility_Centerline.md   中心线可行性判断 v0.1
│  └─ Port_Interface_v0.1.md      接入口接口规格 v0.1（4,596 m 版）
├─ 02_Data/
│  ├─ centerline_closed_4855.json 闭合中心线
│  ├─ centerline_open_4596.json   开放段 + 双端口（当前有效版）
│  ├─ vehicle_limits.json         车辆硬边界派生表
│  ├─ stats_greybox.json          灰模统计
│  ├─ stats_ringwall.json         整环统计
│  └─ stats_composition.json      构图统计
├─ 03_Images/
│  ├─ ringwall_hero.png           单环主图
│  ├─ ringwall_composition.png    环群构图
│  ├─ centerline_closed_4855.png  闭合线校验图
│  ├─ centerline_open_4596.png    开放段四联图
│  └─ greybox_01..05_*.png        灰模五机位
├─ 04_Scripts/
│  ├─ build_ringwall_prototype.py 整环生成
│  ├─ build_composition.py        环群构图
│  ├─ centerline_feasibility.py   闭合中心线
│  ├─ build_centerline_open.py    开放段 + 端口（含 2,500 m 未修完逻辑）
│  └─ build_greybox.py            灰模 + 机位渲染
└─ 05_Models/
   ├─ track_centerline_greybox.fbx
   ├─ ring_prototype.fbx
   ├─ track_greybox.blend
   ├─ ring_prototype.blend
   └─ composition.blend
```

> 原始文件仍在 `Docs/TrackVisualRebuild_Plan_*.md`、`Docs/Feasibility/RingWall_Prototype/`、`Docs/Feasibility/TrackCenterline/`，两边内容一致。
