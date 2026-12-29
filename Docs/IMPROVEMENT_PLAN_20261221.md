# vr_racing 玩法与赛道改进清单（2026-12-21）

> 依据：当前工程脚本/场景/文档实查（`Docs/Handoff_20261216_OceanV4_Drift/START_HERE.md`、`Docs/TODO_PCVR_Roadmap.md`、`Assets/_Game/Scripts/Race/CityRaceManager.cs`、`RacingHud.cs`、`ArcadeDriftController.cs`、Build Settings 等）。
> 定位：**产品视角的玩法与赛道问题**，与 `TODO_PCVR_Roadmap.md` 的工程性能/打包清单互补，不重复其条目。
> 规模标记：**S** = 单文件或参数级小改；**M** = 新增脚本 + 场景/资产改动；**L** = 跨场景/系统级改造。

---

## 0. 一句话结论

现在工程是一条**视觉完成度很高、但玩法闭环缺失**的三段式展示赛道：没有“一场比赛”的起止与胜负，没有 VR 里可读的驾驶反馈，三段场景靠传送门硬切，赛道可读性和节奏也还没按“竞速”来设计。**最值钱的投入不是再加景色，而是把三段串成一场能跑完、能计时、能赢的比赛。**

---

## 1. 优先级总览

### P0 · 让工程从“驾驶演示”变成“一场比赛”

| 编号 | 项 | 问题一句话 | 规模 |
|---|---|---|---|
| G1 | 统一 `RaceDirector` 比赛会话 | 无倒计时/检查点/计时/排名/结算/复位，赢了输了没有定义 | L |
| G2 | VR 座舱反馈 HUD | 只有开发者遥测 `RacingHud`，头显里看不到速度/档位/圈速 | M |
| G3 | 三段氛围过渡统一 | 城市白天→桥银河夜→海底深渊，靠黑屏/硬切换天空与光照 | M |
| G4 | 赛道可读性引导 | 无刹车牌、路肩色带、岔路标识、隧道速度参照 | M |
| G5 | 基础音频体验 | 有车辆 `VehicleSFX` 和 46 个音频文件，但无 AudioMixer 分轨、无赛段混响，主场景/桥场景 0 个 AudioSource | M |

### P1 · 让它“像一场像样的比赛”、跑得稳

| 编号 | 项 | 问题一句话 | 规模 |
|---|---|---|---|
| G6 | 全段 AI 接力 | AI 只跑城市 21 点环线、上限 26 m/s、不过传送门、玩家离开就休眠 | L |
| G7 | 赛前/设置菜单 | 无开始、选车、难度、驾驶辅助、舒适度设置界面 | M |
| G8 | 驾驶手感统一与可调 | 键盘走 `ArcadeDriftController` 补丁、G923 走 UVCP，两套参数无统一配置 | M |
| T1 | Act 0 直线大坡优化 | 1524 m 纯直线 `-9.5%` 俯冲，单调且 VR 易晕 | M |
| T2 | 岔路玩法化 | 黄/粉两条支线只有景色差异，无风险收益与计时意义 | M |
| T3 | 场景卸载与内存回收 | `OceanTunnelStreamer` / `BridgeSceneStreamer` 只加载不卸载 | M |
| T4 | 流式 pop-in 治理 | 395 块距离剔除无速度自适应/滞回，高速下易见物体跳变 | M |
| T5 | 资产减负与烘焙 | 城市 560 MB / 318 贴图 / 342 材质未打图集；三场景未烘 Occlusion；法拉利无 LOD | L |
| T6 | 删除对象后的完整性复查 | 12-21 删除 8 个 Arch/Viaduct/gate 对象后未做轮廓与引用检查 | S |

### P2 · 深度、生命感与长期维护

| 编号 | 项 | 问题一句话 | 规模 |
|---|---|---|---|
| G9 | 赛局深度 | 多圈/计时赛/本地最佳记录/幽灵车/排行榜 | L |
| G10 | VR 舒适度套装 | 无动态暗角、碰撞黑屏、传送过渡遮罩 | M |
| T7 | Floating Origin | 全程跨度 7 km+，无浮动原点，远端 float 精度退化 | L |
| T8 | 场景生命感 | 城市无观众/交通，利维坦等生物无互动反馈，无昼夜/天气变化 | L |
| T9 | 工程结构 | 拆 `.asmdef`、统一 `WorldDirector/AtmosphereDirector`、YAML 网格转二进制、历史备份迁出 | L |

---

## 2. P0 详述（建议一个里程碑内做完）

### G1 · 统一 `RaceDirector` 比赛会话
- **现状**：`CityRaceManager` 只负责把 3 辆 AI 发出去跑固定 21 点路线；`CityRaceStarter`/`SegmentTeleportHotkeys` 是 Editor 专用。没有比赛状态、没有计时、没有终点。
- **建议**：
  - 新增 `Assets/_Game/Scripts/Race/RaceDirector.cs`（运行时，进 Build），状态机 `Ready → Countdown → Racing → Finished`，全局单例挂在 `__RaceDirector__` 临时节点上（沿用 `CityRaceManager` 的“不污染磁盘场景”做法）。
  - 赛段表：城市段（起点 `(1551.34, 0, 252.03)`）→ 桥段 → 海底隧道段，每段登记检查点（用现有传送门/流式切点做段界）。
  - 计时：总时间 + 每段分段 + 最佳分段（`PlayerPrefs` 存本地）；出界/翻车/卡死检测 + 一键复位（键盘 `R`，手柄/方向盘按键映射进 `RacingSettings`）。
  - 结算：到达终点弹出总时间/分段表/名次（先用 AI 进度算名次）。
- **涉及**：新增 `RaceDirector.cs`、`RaceSegmentDef.asset`（或 ScriptableObject）；改造 `CityRaceManager` 让它向 `RaceDirector` 报进度而不是自己闭环；`RacingHud` 接 `RaceDirector` 数据。
- **验收**：一次连续跑完 城市→桥→海底，得到完整总时间与三段分段；中途复位不丢总计时；退出 Play 后场景 `isDirty=false`、磁盘材质不残留。
- **注意**：传送门黑屏期间计时是否暂停需明确定义（建议过门不计时、加载完成继续）。

### G2 · VR 座舱反馈 HUD
- **现状**：`RacingHud` 有 world-space canvas，但内容是 FPS/滑移/日志录制；12-15 已拍板“速度用 UI”，尚未实现；仪表盘仍是旧 S34 `Dashboard_NewCar`。
- **建议**：
  - 在 `RacingHud` 旁新增 `CockpitHud.cs`（WorldSpace，挂在 `Fer_Visual` 前方固定偏移，层排除后视镜），只显示：**速度 km/h、档位、当前段用时/最佳差、漂移/辅助状态小图标**。
  - 保留 `RacingHud` 调试内容，用开关切换（默认关，开发键打开）。
  - 把仪表盘指针明确标为“不做”，避免再被提上日程。
- **验收**：头显内正常视角可读（不糊、不穿模、不抖动）；桌面模式不显示或可切换；`RearViewMirror` 里不出现重影。

### G3 · 三段氛围过渡统一
- **现状**：城市 `Sky_Anime_03_Day_a` 白天 → 桥 `M_BridgeSky._NightAmount=1` 银河夜 → 海底 `OceanUnderwaterSky` 深渊蓝；切换依赖 `BridgeSceneStreamer` / `OceanTunnelStreamer` 与传送门。
- **建议**：
  - 定义每段“进入事件”清单：天空盒、`RenderSettings`（ambient/fog/天空）、方向光角度强度、URP 后处理 profile、AudioSnapshot（配合 G5）。
  - 在段界加 1.5~3 s 过渡：传送门淡出淡入 + 光照/雾色插值（或统一用“隧道/穿水口”做天然遮罩）。
  - 城市→桥的过渡目前最生硬（白天直接变星空），优先处理。
- **验收**：连续跑过三个段界，无明显硬切跳变；退出 Play 后磁盘材质 `M_BridgeSky._Blend=0`、`M_BridgeSea._Alpha=0`、`M_OceanUnderwaterSky._Depth=0` 不被写脏。

### G4 · 赛道可读性引导
- **现状**：22 m 等宽单管 + 47 m 岔路大厅 + 294 m 山丘隧道，参考物少；无刹车牌、无赛车线、无岔路标识。
- **建议**（全部用低面数/发光材质，不增加材质槽）：
  - 弯前 100 m / 50 m 刹车距离牌（统一美术风格，贴合科幻/动漫调性）。
  - 岔路口上方门架 + 地面箭头/色带（黄左粉右与现有支线配色一致），标明方向与长度。
  - 路肩/护墙加节奏灯带（隔 10~20 m 一段），隧道内作为速度参照。
  - 大 U 形弯/漂移弯外侧加连续导向灯，减少“找不到弯心”。
- **验收**：不看小地图也能预判下一个弯方向；高速通过岔路大厅时 2 秒外能看清左右分支。

### G5 · 基础音频体验
- **现状**：车辆 prefab 有 `VehicleSFX` 与 AudioSource（11 处引用），全工程 46 个音频文件；但主场景、桥场景 0 个 AudioSource，无 `AudioMixer` 资产，无赛段混响。
- **建议**：
  - 新建 `AudioMixer`（Master / Engine / Tyres / Wind / Ambience / SFX / UI 分轨），`VehicleSFX` 输出改到 Engine/Tyres 轨。
  - 每段配一个 `AudioReverbZone` + 环境底噪：城市（街道）、桥（海风/高空风）、海底（闷响低频 + 利维坦声浪触发）。
  - 段界切换 AudioSnapshot，与 G3 的进入事件同表驱动。
- **验收**：戴头显跑完三段，段与段之间听感明显区分；过隧道/桥有空间感变化；无爆音、无音量突变。

---

## 3. P1 详述

### G6 · 全段 AI 接力
- 现状：`CityRaceManager` 3 辆 AI 只在城市段 21 点路线，`MaxSpeedMps = 26`，玩家离开城市（>950 m 或 y>120）即休眠。
- 建议：为桥段、海底段各生成一条 AI 路线（复用 `CityRaceRouteAsset` 离线烘焙思路，桥/海底路线用 CSV 或 ScriptableObject）；AI 到段界时由 `RaceDirector` 在下一场景重新实例化并给“已用时间偏移”，保持名次连续；3 辆 AI 给不同 `MaxSpeedMps / LatAccelMax / 走线偏移` 形成快中慢三档。
- 验收：玩家全程都能看到至少 1 辆 AI；最终名次与总时间一致；AI 不卡在段界、不飞出路面。

### G7 · 赛前/设置菜单
- 现状：`PlayerVehicleSwitcher` 是运行时按键切车（原 8 辆 + 法拉利），无菜单 UI；VR 内无法操作。
- 建议：WorldSpace 菜单（XR Interaction Toolkit 已在工程内）或方向盘按键 + 腕部小面板；内容：开始比赛、选车（保留 8 车列表但默认法拉利）、AI 难度、辅助开关（TCS/ESP/自动挡）、舒适度选项；参数写入 `RacingSettings.asset`。
- 验收：不进 Editor 菜单、不碰键盘也能在头显里开始一场比赛。

### G8 · 驾驶手感统一与可调
- 现状：键盘走 `ArcadeDriftController.cs`（509 行，12-16 起），G923 走 UVCP 原生；用户已认可当前手感，**不动默认值**。
- 建议：把 `ArcadeDriftController` 的关键参数（抓地/漂移阈值/回正力度）抽到 `DriftProfile` ScriptableObject，键盘与方向盘各挂一份；加一个仅开发版可见的调参面板（Play 内实时看 `forwardSlip/sidewaysSlip/侧滑角`）。
- 验收：默认手感与现在完全一致；切换输入设备时参数可分别保存。

### T1 · Act 0 直线大坡优化
- 现状：`Ocean_Tunnel_Track` Act 0 `trunk_in` 1524 m 纯直线、`-9.5%` 连续下坡俯冲，VR 里易晕且无驾驶挑战。
- 建议：把坡度拆成 `-9.5% → -4% → 0%` 分段，中段加 1~2 个缓 S 弯或宽度变化；穿水口位置保持不动，避免影响 `BridgeSea` 的椭圆挖空解析（改动前先确认与 `BridgeSea.shader` 的 y=+2.0 m 接口）。
- 验收：全程最大坡度 ≤6%，直道连续长度 ≤800 m；VR 试跑无眩晕反馈。

### T2 · 岔路玩法化
- 现状：黄左（1391 m，R_min 111.6 m）与粉右（1370 m，R_min 167.4 m）只是景色不同。
- 建议：明确“左线短但急、右线长但快”的取舍：左线保留漂移弯作为高风险捷径，右线设高速流畅弯；`RaceDirector` 为两条支线各记分段成绩；岔路口门架标明长度/难度（配合 G4）。
- 验收：两条支线都能跑通且计时有意义；玩家能说清“为什么选这边”。

### T3 · 场景卸载与内存回收
- 现状：`OceanTunnelStreamer` 提前 1250 m 异步加载；未发现 `UnloadSceneAsync`。
- 建议：`RaceDirector` 在“下一段加载完成 + 车离开 200 m”后卸载上一段；卸载前把该段动态生成的运行时节点（AI、撒点生态等）回收；监控 `Profiler.GetTotalAllocatedMemoryLong` 记录全程曲线。
- 验收：完整跑一遍后内存回到接近起始值；不出现材质/贴图被误卸导致的粉色。

### T4 · 流式 pop-in 治理
- 现状：`OceanProximityCuller` 注册 395 块按距离启停，无速度自适应/滞回说明。
- 建议：启用距离按当前车速动态外推（提前 1~2 秒到达距离）；启用/停用阈值做滞回（如 开 150 m / 关 180 m）；重点检查 100+ km/h 时的隧道内与岔路大厅。
- 验收：实机 100 km/h 直行与转弯无肉眼可见的物体突然出现/消失。

### T5 · 资产减负与烘焙
- 与 `TODO_PCVR_Roadmap.md` P1 合并执行：`VR Racing → Optimize 1~6`、城市 318 贴图打图集/342 材质合并、三场景 Occlusion Bake、法拉利 LOD0 60k / LOD1 25k / LOD2 8k 并替换 `AI Car 1..3` 为 `Ferrari812_AI.prefab`。
- 验收：主场景帧时间在目标头显下不劣化；场景文件体积与导入时间下降。

### T6 · 删除对象后的完整性复查
- 现状：12-21 主场景删除 `Arch_1205/1375/2035/2235`、`Viaduct_3`、`Viaduct_3_L/R`、`gate_outer`，场景内仍检出 1 处相关字符串引用。
- 建议：确认那 1 处引用是残留组件还是无关文本；在赛道沿线截图检查是否有镂空/远景缺口；确认无碰撞体悬空。
- 验收：删除区域视觉与物理均无异常。

---

## 4. P2 简述

- **G9 赛局深度**：多圈/计时赛模式、本地最佳记录、幽灵车、排行榜（先本地 JSON）。
- **G10 VR 舒适度**：高速/漂移动态暗角、碰撞黑屏、传送淡入淡出（可与 G3 过渡共用一套遮罩）。
- **T7 Floating Origin**：在传送门/段界把玩家与场景根节点回拉原点，解决 7 km 跨度的 float32 抖动；需与 `VrCockpitRig`、`OceanProximityCuller` 的绝对坐标假设一起改。
- **T8 场景生命感**：城市观众/灯光/少量交通、利维坦靠近时的镜头震动与低频音、昼夜或天气变化（依赖 `Night_Profile` 前置）。
- **T9 工程结构**：`.asmdef` 拆分（Core/Input/FFB/Vehicle/VR/WorldStreaming/UI/Editor）、统一 `WorldDirector + AtmosphereDirector`、1.15 GB YAML 网格转二进制、`Docs/Backup_*` 3.3 GB 迁到 `D:\Unity_Backups\`。

---

## 5. 建议里程碑

| 里程碑 | 内容 | 完成标志 |
|---|---|---|
| **M1 · 能跑完一场** | G1 + G2 + G3 + G4 + G5（P0 全部） | 头显里从发车到结算完整跑通一次，有速度/圈速/分段，段间过渡不跳戏 |
| **M2 · 像一场比赛** | G6 + G7 + G8 + T1 + T2 + T3 + T4 + T5 + T6 | 全段有对手、有菜单、岔路有意义、内存不涨、无 pop-in、资产减负 |
| **M3 · 可发布与可维护** | G9 + G10 + T7 + T8 + T9 | 有记录/排行榜、舒适度齐全、可长期迭代 |

---

## 6. 明确不做 / 红线提醒

- **不做**：仪表盘指针（12-15 已拍板，改做 HUD）；Sian / P1 等无完整内饰的外部车；硬改模型修座舱；`RacingTestSceneBuilder.cs`、`FerrariInteriorSurgery.cs`、`Assets/CyberpunkTrack/`。
- **不动默认手感**：`ArcadeDriftController` 当前默认参数、UVCP 物理、`S34_Race.prefab`、FFB、输入。
- **主场景红线**：`RaceTest_NewTrack_2500.unity` 保持零污染（`isDirty=false`、Skybox `Sky_Anime_03_Day_a`）；退出 Play 后磁盘材质默认参数归零；新 shader 必须带 SPSI 宏。
- **未提交工作区**：主场景（删 8 对象）、`Open XR Package Settings.asset`、`M_BridgeSea.mat`（`_HorizonColor`）、`OceanEcosystemScatterer.cs`——开工前先决定是否先 commit。
