# 沙漠赛道视觉重建 · 策划案（v0.1 评审稿）

| 项目 | 内容 |
|---|---|
| 项目 | VR Racing（Tuanjie 2022.3.62t16 / URP 14.2.0 / OpenXR） |
| 主题 | 替换现有沙漠赛道场景的全部视觉资产，重建场景外观 |
| 周期 | 7 周（W1–W7），含 3 个评审门禁 |
| 硬约束 | 车辆脚本、车辆 prefab、输入/FFB、RacingSettings 一律只读；只允许场景侧接线 |
| 文档状态 | 待评审（风格方向未定，等待参考图） |
| 当前基线场景 | `Assets/Scenes/RaceTest.unity`（唯一构建场景） |

---

## 1. 目标与非目标

### 1.1 目标

1. 用全新风格的模型资产替换现有沙漠赛道场景（地形、路面、环境、道具、天空/光照氛围）。
2. 新视觉与现有沙漠风格**完全不符**：不保留沙地、荒漠岩石、油桶、土黄色调等视觉母题。
3. 玩法逻辑、赛道走向、驾驶手感保持不变：起点、AI 路径、AI 车行为、HUD、相机、VR 座舱对位全部沿用。
4. 交付一份可维护的资产库（模块化 + 命名规范 + 导入规范），后续换风格可复用管线。

### 1.2 非目标（明确不做）

- 不改 UVCP 车辆物理/引擎/变速箱、WheelCollider、车辆 prefab 内部组件与参数。
- 不改 `G923DriverInput`、`KeyboardDriverInput`、`DriverInputRouter`、`UvcpDriverAdapter`、FFB、`VehicleTelemetry`、`VehicleSubstepTuner`。
- 不改 `RacingSettings.asset`（转向锁、FFB 增益、子步参数）。
- 不新增/修改玩法系统（圈速、检查点、起跑灯本轮不做，除非另行立项）。
- 不改 UI/HUD 布局与后视镜逻辑。

---

## 2. 现状基线（重建必须对齐的事实）

### 2.1 场景构成

- `RaceTest.unity`（20.2 MB）由官方示例 `RaceScene.unity` 加工而成，场景内有 **13 块内嵌 Mesh**（路面与连接件）+ 2 块 Terrain（各约 57 MB）+ 396 个预制体实例。
- 根对象：`World`（Terrains / Rocks / Parking / Road Network）、`AIPath`（80 个 Waypoint）、`AIZoneTrigger (1..6)`、`Reflection Probe`、`Cars`（禁用）、`XR Interaction Manager`，以及运行所需生成物：`XR Origin`、`Player Car`、`AI Car 1-3`、`HUD`、`Cockpit Rig`、`View Director`、`Desktop Camera`、`Desktop Cockpit Camera`、`Player Vehicle Switcher`。

### 2.2 关键坐标与尺度（对齐基准）

| 项 | 数值 | 来源 |
|---|---|---|
| 玩家起点 | `(-1667.81, 74.54, 126.44)` | 场景 `Player Car` |
| 起点朝向 | 四元数 `(0, -0.911034, 0, -0.4123314)`，约 yaw 131.4° | 同上 |
| AI 路径 | 80 个 Waypoint，`AIPath` 位于原点，Waypoint 为世界坐标 | `AIPath` 子物体 |
| 赛道 x 跨度 | 约 −1978 … 1597（跨度 ≈ 3.57 km） | Waypoint 实测 |
| 单块路面尺寸 | 多数模块宽约 **8 m**、长 8–28 m；另有两块合并长网格约 2354 × 32.5 m、4059 × 58.7 × 1062 m | 场景内嵌 Mesh AABB |
| 地面高度 | 起点 y ≈ 74.5；场地基准高度带 ≈ 74–78 m | 起点/地形 |
| 地图中心 | `World (-666, 108.5, 159)` / `Terrains (666, -108.5, -159)` | 场景 Transform |

> 重建时以上数值视为**契约数据**：新视觉几何必须能落在同一条中心线上，不要求外观一致，但坡度、宽度、接缝、可用路面范围必须一致。

### 2.3 依赖清单（只接不改）

- 构建：`ProjectSettings/EditorBuildSettings.asset`、`Assets/_Game/Editor/BuildTools.cs`、`Assets/_Game/Editor/SmokeTest.cs` 中的场景路径。
- 参考接线：`VrCockpitRig`（rigRoot / playerTarget / viewCamera）、`XrViewDirector`（3 台相机 + rig 开关）、`PlayerVehicleSwitcher`（车 prefab、HUD、镜、相机）、`RacingHud`、`CockpitMounts`（`Player Target / HUD Mount / Mirror Mount`，已存在于 7 台车 prefab）。
- 图层：`9 Ground`、`12 CrashObject`、`8 Car`、`4 AIDetection`、`5 UI`（HUD/镜）。
- 冒烟测试依赖对象名：`Player Car`、`AI Car 1..3`。

---

## 3. 设计方向（等待参考图，先占位）

### 3.1 输入要求（请用户提供）

- 主参考 3–5 张：整体场景氛围 / 赛道类型。
- 材质特写 2–3 张：路面、护栏、环境主体。
- 光照氛围 1–2 张：时段（白天/黄昏/夜景）、天气。
- 可选：色板或关键词（如“赛博都市夜赛”“高山雪道”“海岸公路”“工业港区”）。

### 3.2 风格提案与定稿流程（W1–W2）

1. 美术基于参考图输出 **3 版方向**（情绪板 + 色板 + 材质表 + 赛道示意图）。
2. 用户评审选 1 版；允许 **1 轮修改**。
3. 输出《风格指南 v1.0》：色板、材质清单、比例参考、光照预设、禁用元素清单。
4. **门禁 G0：风格定稿签核后，才允许进入批量生产。**

> 若参考图延迟：W1–W2 先做基线测绘、Blender→Unity 管线验证与 Hero 段白模，不空等。

---

## 4. 总路线：7 周 / 3 个门禁

| 门禁 | 时间 | 判定内容 | 未通过处理 |
|---|---|---|---|
| **G0 风格定稿** | W2 初 | 3 选 1 方向签核 + 风格指南 v1 | 回到提案，W2 内闭环 |
| **G1 Hero 段验收** | W2 末 | 200–300 m 可跑段在桌面 + VR 中达标 | 修模后 W3 初复评 |
| **G2 全赛道可跑** | W5 末 | 新场景视觉完整、逻辑与车辆行为不变 | W6 修复，不推迟 G3 |
| **G3 发布候选** | W7 末 | 验收清单全绿 + 移交文档 | 顺延需用户批准 |

### 周计划

| 周 | 阶段 | 主要工作 | 产出物 | 验收 |
|---|---|---|---|---|
| W1 | 基线与管线 | 需求澄清；参考图拆解；基线测绘（中心线/宽度/坡度/起点/AIPath 坐标导出）；Blender→Unity 全链路验证（1 段 20 m 直道 + 1 个道具） | 方向提案 ×3、基线数据表、管线测试包 | 管线跑通，坐标/朝向无误 |
| W2 | 风格定稿 + Hero 段 | G0 评审；风格指南；Hero 段（200–300 m）白模→精模：路面、路肩、护栏、1 组地标、背景层次 | 风格指南 v1、Hero 段资产与 prefab | **G1**：桌面 + VR 观感/性能达标 |
| W3 | 赛道模块批量 I | 直道/弯道/坡道/连接件模块化（8–12 种），统一接口尺寸；护栏、看台、门架 | 模块库 v1、接口尺寸表 | 模块可任意拼接、无接缝 |
| W4 | 环境与背景 II | 地形/远景体块、天空盒与雾、光照预设；道具库去重替换（约 25–35 种） | 环境资产包、光照预设、初版性能数据 | 全景截图评审通过 |
| W5 | 全赛道拼装 + 场景接线 | 新场景 `Track01` 拼装；复用原 80 点 AIPath 坐标；起点/发车格；HUD/相机/rig/换车器接线；碰撞体与接缝修复 | 可跑新场景（逻辑不变） | **G2**：3 圈 AI + 玩家可跑 |
| W6 | 性能与打磨 | LOD、合批、贴图压缩、阴影/后处理调优、VR 双目检查、穿模/眩光修复 | 性能报告、优化后场景 | 帧率与预算达标 |
| W7 | 验收与移交 | 桌面 chase/cockpit、VR、AI 3 车、冒烟测试、输入/FFB 回归；资产清单与复现文档 | RC 场景、资产库、验收报告 | **G3** |

---

## 5. Blender → Unity 制作规范

### 5.1 尺度与坐标系

| 项 | 规范 |
|---|---|
| 单位 | Blender：Metric，Unit Scale **1.0**；1 Blender 单位 = **1 m** = 1 Unity 单位 |
| 朝向 | Blender Z-up / −Y forward → Unity Y-up / +Z forward（FBX 导出时完成轴向转换，不在 Unity 里转 90°） |
| 变换 | 导出前 `Ctrl+A` 应用 Scale/Rotation；根物体 Rotation = 0、Scale = 1 |
| 轴心（Pivot） | 路面模块：轴心在**行车面中心、模块入口端**，前进方向 +Y（Blender）/+Z（Unity）；道具：底部中心；护栏：地面接触点 |
| 验证 | 每批资产首个文件放 1 m×1 m×1 m 参考立方体，导入 Unity 后量测应为 1 m；朝向用箭头标记物验证 |

### 5.2 FBX 导出设置（Blender）

- 仅导出选中物体；不导出相机/灯光/空物体（需要挂点的另建空物体并说明）。
- `Apply Scalings = FBX Units Scale`，`Apply Unit = 开`，`Apply Transform = 开`（烘焙物体变换）。
- `Forward = -Z Forward`，`Up = Y Up`；导出后在 Unity 抽查一次；若朝向相反，改用 `+Z Forward` 并写入规范，避免每个资产各自为政。
- `Triangulate = 关`（Unity 侧三角化）；`Apply Modifiers = 开`；Smoothing 按法线方案（Edge/Face 二选一，全项目统一）。
- `Embed Textures = 关`；`Bake Space Transform = 关`（已 Apply Transform）。
- 文件名全英文、下划线分隔，版本号不进文件名（用目录/提交管理）。

### 5.3 Unity 导入设置（Model Importer）

- Scale Factor = 1，Convert Units = 开，Bake Axis Conversion = 关。
- Mesh Compression = Off（Hero）/ Low（远景）；Optimize Mesh = 开；Read/Write = **关**。
- Normals = Import；Tangents = Calculate；Generate Lightmap UVs = 开（静态环境）。
- Generate Colliders = **关**：碰撞体在 prefab 上手工配置，避免误用高模。
- Materials = 不自动导入；统一在 `Assets/_Game/Environment/<Style>/Materials` 建 URP 材质后手工/脚本指定。

### 5.4 URP 材质规范

- Shader：`Universal Render Pipeline/Lit`（近景）/ `Simple Lit`（远景、植被、背景体块）；禁用 Standard/Legacy。
- Blender Principled 映射：Base Color → `_BaseMap`（sRGB）；Metallic + Smoothness 打包为 `_MetallicGlossMap`（R=金属度，A=光滑度，勾选 Metallic Map），或不用贴图时用 `_Metallic`/`_Smoothness` 标量；Roughness = 1 − Smoothness。
- 法线：OpenGL 法线贴图（Unity 默认），强度 ≤ 1.2，避免远景噪点。
- 贴图：2 的幂；尺寸 Hero 2K / 常规 1K / 远景 512；非颜色贴图（法线、金属度、AO、遮罩）关闭 sRGB；Mipmap 开，Aniso 4–8。
- 透明：尽量避免 Alpha Cutout（VR 代价高）；确需透明时单独材质并限制面积。
- 合批：同类资产共享材质实例，不开 per-renderer 材质副本；道具启用 GPU Instancing；静态环境标记 Static。

### 5.5 碰撞体策略（物理手感不变的关键）

| 资产 | 碰撞方案 | 图层 |
|---|---|---|
| 行车路面 | MeshCollider（非凸，Mesh Cleaning + Weld Colinear Vertices 开），碰撞网格可用低模 `_col`，**必须与视觉面完全贴合** | 9 Ground |
| 路肩/缓冲带 | 低模 MeshCollider 或 BoxCollider 拼接；台阶高度 ≤ 5 cm，不得有凸起唇边 | 9 Ground |
| 护栏/围墙 | BoxCollider 或简化 MeshCollider，高度 ≥ 1.2 m，连续无缺口 | 12 CrashObject |
| 道具/景观 | Box/Capsule/Covex MeshCollider；不可穿越的才加碰撞 | 13 Prop |
| 远景/天空 | 无碰撞 | — |

硬性要求：

1. 路面接缝高差 ≤ 1 cm，横向缝隙 ≤ 1 cm；禁止重叠面与双层碰撞。
2. 弯道外侧不得出现“看不见的墙”；护栏位置与视觉一致。
3. 坡度变化连续，避免 WheelCollider 弹跳；不新增陡坡/跳台。
4. 摩擦/路面类型沿用现有 GroundConfig（Asphalt），不新增物理材质参数。

### 5.6 目录与命名

```
Assets/_Game/Environment/<Style>/
├─ Models/          Track_Straight_40_A.fbx, Track_Turn90_L_20.fbx, Env_Barrier_02.fbx ...
├─ Materials/       M_Track_Asphalt_A.mat, M_Env_Metal_01.mat ...
├─ Textures/        T_Track_Asphalt_A_BaseColor.png, T_..._Normal.png ...
├─ Prefabs/         PF_Track_Straight_40_A.prefab ...
└─ StyleGuide/      StyleGuide_v1.md, palette.png
```

- 前缀：`Track_`（赛道）、`Env_`（环境/背景）、`Prop_`（道具）、`M_`（材质）、`T_`（贴图）、`PF_`（预制体）、`SM_`（源网格）。
- 源文件（.blend）放仓库外或 `ArtSource/`（不进 Unity Assets），只提交 FBX + 贴图。
- 变体用后缀 `_A/_B`，不用 `_final/_new`。

### 5.7 与现有赛道对齐

1. **中心线唯一基准**：沿用现有 80 个 Waypoint 世界坐标导出表（W1 产出 `TrackBaseline.csv`），新路面几何按此中心线重建，不重新设计路线。
2. **起点不变**：`(-1667.81, 74.54, 126.44)`、yaw 131.4°，发车格相对偏移沿用现状（横向 ±3 m，纵向 7/13/19 m）。
3. **高度带不变**：路面顶面 y 与原地形/路面一致；地形可换外观，但可行驶区域高度与边界不得改变。
4. **宽度契约**：逐段实测原路面宽度（8 m 模块、32.5 m 宽直道等）并写进模块接口表；新模块不得窄于原宽度。
5. **验证工具**：新增 Editor 校验脚本（只读场景），输出每 10 m 采样点的：中心线偏差、路面高度偏差、左右边界距离、接缝高差；阈值：中心线 ≤ 0.1 m、高度 ≤ 0.1 m、接缝 ≤ 0.01 m。

---

## 6. 性能预算（草案，G1 前确认目标硬件）

| 指标 | PC VR（OpenXR，90 fps） | 桌面（1080p，60 fps） |
|---|---|---|
| Draw Call | ≤ 900 / 眼 | ≤ 1200 |
| 三角面 | ≤ 2.0 M 总 | ≤ 2.5 M |
| 贴图显存 | ≤ 1.5 GB | ≤ 2 GB |
| 实时灯光 | 1 平行光 + 烘焙 | 同左 |
| 阴影 | 仅主光，距离 ≤ 80 m | 同左 |
| 后处理 | Bloom + 轻量调色，禁重 AO/SSR | 可略高 |

- 远景使用体块/贴图山体 + LOD；道具 LOD0/1/2（100%/50%/15%）+ 剔除距离。
- 不做实时反射（保留现有 Reflection Probe 烘焙）。

---

## 7. 场景侧接线清单（唯一允许的改动面）

| 对象 | 接线内容 | 不改动 |
|---|---|---|
| 新场景 `Track01` | 新建，加入 Build Settings（验收后再替换默认场景） | 旧 `RaceTest.unity` 保留为回退 |
| `Player Car` | 起点 Transform；沿用现有 8 个运行时组件与挂点 | 组件代码/参数、prefab 内容 |
| `AIPath` | 复用原 80 点坐标；AI 车引用 `RaceAIConfig.asset` | 路径点数值（除显式批准的微调） |
| `AI Car 1-3` | 发车格位置、对象命名 | AI 行为参数 |
| `HUD` / `Cockpit Rig` / 相机 | 挂点与目标引用 | HUD/相机脚本 |
| `Player Vehicle Switcher` | 车 prefab 列表、HUD/镜/相机引用 | 换车逻辑 |
| 灯光/体积/探针 | 新场景内重建 | URP 资产全局设置 |

**变更控制**：若重建中发现必须改车辆侧代码或参数，立即停止并提交变更申请（CR），由用户批准；默认方案是场景侧适配（例如通过路面几何解决而非改悬挂）。

---

## 8. 验收标准（G3 清单）

视觉
- [ ] 全场景无沙漠母题资产（沙地贴图、荒漠岩石、油桶、土黄色调）。
- [ ] 与参考图/风格指南一致性评审通过（截图对照）。
- [ ] 天空、雾、光照统一，无接缝、无穿插、无浮空道具。

功能（全部不改代码）
- [ ] 桌面 chase / cockpit 两种视角可用，切换键正常。
- [ ] VR 座舱对位正确，H 重校准正常。
- [ ] 3 台 AI 车完成 ≥ 3 圈，无卡死/穿模。
- [ ] 玩家车可正常起步、换挡、刹车、换车（C 键）。
- [ ] 冒烟测试（`-smoketest`）通过；输入日志可保存。
- [ ] 车辆脚本、prefab、RacingSettings 与基线哈希一致（零改动证明）。

物理与性能
- [ ] 全赛道 10 m 采样：中心线偏差 ≤ 0.1 m，高度偏差 ≤ 0.1 m，接缝 ≤ 0.01 m。
- [ ] 高速通过所有弯道无异常弹跳、无“隐形墙”。
- [ ] 达到第 6 节性能预算。

交付
- [ ] 资产库（FBX/贴图/prefab/材质）+ 命名与导入规范。
- [ ] 风格指南、资产清单、场景搭建与复现步骤。
- [ ] 替换前后对比截图/录屏。

---

## 9. 风险与应对

| 风险 | 影响 | 应对 |
|---|---|---|
| 参考图延迟 | 风格定稿顺延 | W1 做基线与管线，W2 白模并行；G0 最迟 W2 末 |
| 风格反复 | 批量返工 | 只允许 1 轮修改；Hero 段先验收再量产 |
| 模块接缝/高差 | 车辆弹跳、穿模 | 统一接口尺寸表 + 自动校验脚本 + G1 实车试跑 |
| 物理手感变化 | 违反“控制不变” | 几何契约（宽度/坡度/摩擦不变），只在场景侧适配 |
| 性能不达标 | VR 体验差 | 每周性能采样；LOD/合批/贴图预算前置 |
| 地形替换成本 | 工期风险 | 优先“新视觉地形 + 保留碰撞高度”；必要时保留隐藏碰撞体 |
| 误改控制代码 | 违反硬约束 | 只读清单 + 提交前哈希比对 + CR 流程 |

---

## 10. 待确认事项（请评审时回复）

1. 参考图与目标风格（主方向、时段、天气）。
2. 赛道几何是否允许微调（建议：不允许，保持中心线/宽度/高度契约）。
3. 地形处理：新建地形外观 / 仅换材质 / 保留原碰撞。
4. 是否需要在 W7 之前额外做圈速/检查点（当前不在范围）。
5. 目标硬件优先级：PC VR 优先，还是兼顾 Quest 2 一体机（直接影响预算与资产规格）。
6. 旧 `RaceTest.unity` 的最终去留（建议 G3 通过后再决定删除）。

---

## 11. 交付物清单

| 阶段 | 交付物 |
|---|---|
| W1 | 风格方向提案 ×3、基线数据表（中心线/宽度/高度/起点）、管线测试包 |
| W2 | 风格指南 v1、Hero 段资产与 prefab、导入规范 v1 |
| W3 | 模块库 v1（8–12 种）、模块接口尺寸表 |
| W4 | 环境资产包、道具库、光照预设、性能初测 |
| W5 | 新场景 `Track01`（可跑）、对齐校验报告 |
| W6 | 性能报告、优化版场景 |
| W7 | RC 场景、资产库、验收报告、复现文档、对比素材 |
