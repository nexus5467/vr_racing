# 接力棒 · VR 赛车「巨石环界」赛道视觉重建

| 项 | 值 |
|---|---|
| 生成时间 | 2026-11-27 16:20 |
| **最后更新** | **2026-12-01 17:05（桥场景加 `BridgeScenePreview`：单独 Play 时自动把天空/海面拉满，检测到 streamer 自动让位；相机改为主跨侧上方全景。桥场景 md5 → `3cc56bbb`，主场景未变。详见 §12.6ap / §13.10）** |
| 工作区 | `D:\Unity\vr_racing` |
| 当前状态 | 主赛道 2,500 m + 入场段（FBX v12）+ 出口段 B1a（1,300 m，**已抬到 y=42**、加 1.15 m 实体墙 + 钢管栏杆、16 根石墩）+ **跨海斜拉桥 2,600 m（独立场景 Additive 流式切换，白天蓝天白云，桥面已补沥青 + 中心虚线）**，四段全部进场景、接缝连续。主场景 **1,218,016 tris**、桥场景 **81,754 tris**。**整条线一次实车跑都没做过** → 下一步是实车验收（v12 + 平路 + 出口段 + 接缝与桥）；PORT_D 接下一站未开始 |
| 本文件作用 | 全史（12-01 工作按 §12.6aj → §12.6ap 顺序追加；§13 为坑位总表 13.1–13.10） |

> **新会话从这里开始**：**先读 `START_HERE.md`（约 320 行，3 分钟）** —— 现状 / 最近三笔改动 / 待办排序 / 怎么看 / 开工命令 / 必踩的坑，全在里面。
> 本文件（2,508 行）只在需要细节时按小节翻：§0.1 验收基线 → §7 待办 → §0.2 已否决方向 → 对应 §12.6x 实现记录。

---

## 0. 30 秒速读（2026-11-28 19:30 更新）

**项目**：团结引擎（Unity 2022.3 分支）**2022.3.62t16** + URP **14.2.0-t1** + OpenXR，VR 赛车原型，目标设备 **Quest 2**。车辆物理来自官方 UVCP 示例，**车辆代码/prefab/RacingSettings 一律只读**。

**在做什么**：把原来的沙漠纹理赛道，换成「巨石环界」——冷灰青浓雾里立着巨型风化**石柱森林**与**盘绕石环**，赛道从环孔中穿过去，下方是一片被海水半淹的柱基。

**风格已定案（用户确认过，别再改方向）**：**石林 + 天上盘绕石环 + 海面**。石柱分「天然风化岩」与「人工加工过的石构件」两类，靠有无凹槽/柱头/浮雕带区分。

**当前进度（全部已进场景、已渲染验证）**：

| 模块 | 状态 | 数字 |
|---|---|---|
| 2,500 m 新赛道（几何+UV+沥青/水泥+路缘石+防撞墙） | ✅ | 76,848 tris |
| 5 个穿行石环 | ✅ | 126,580 tris |
| 石林 380 根石柱（4 种柱型） | ✅ 2026-11-27 19:40 | 240,818 tris，0 collider |
| 天空盘绕石环 18 个（沿赛道重分布 20:10） | ✅ 2026-11-27 20:10 | 57,241 tris，见 §12.6k |
| 石面真实岩石贴图（三平面 PBR，Poly Haven CC0） | ✅ 18:20 | 见 §12.6f |
| 石柱凹槽 + 柱头柱础 + 浮雕箍带（真几何齿饰） | ✅ 19:40 | 165 条带 / 114 根柱，见 §12.6i |
| 海面（14000 m 四边形）+ 雾加浓 | ✅ 19:45 | `Sea_Surface` y=2，见 §12.6j |
| **入场段接入 PORT_A**（550 m 高起点螺旋 + 绕柱下坡） | ✅ 2026-11-28 | 网格 **5,674.3 m**，y 550→51.5，见 §12.6m–§12.6aa；根对象 `EntryApproach_550m` |
| 入场段贴图材质（Asphalt/BodySide + 两套 UV） | ✅ 22:57 | 接缝两侧风格一致，见 §12.6r |
| PORT_A 端口标记门架删除（用户授权） | ✅ 23:20 | 3 对象，PORT_B 保留，见 §12.6t |
| Pillar_351 下沉 5 m（箱梁顶穿类冲突，用户授权） | ✅ 23:20 | 净距 >4 m，见 §12.6t |
| 桌面默认第一人称 + 座舱相机滞后修复 | ✅ 17:35 | `followSharpness` 500，见 §12.6e |
| **出生点挪到入场段最高处** | ✅ 2026-11-28 | 编辑态 `(632.49, 549.27, 1051.23)`；Play 稳定 `y≈548.93`，见 §12.6u / §12.6v |
| **入场段横坡重做（30°→5°）** | ✅ 2026-11-28 15:35 | 幅度：全程 5.0°、末端 300 m →17.95°，见 §12.6v |
| **入场段横坡符号修正（外倾→内倾）** | ✅ 2026-11-28 15:48 | v6；97.6% 截面内倾，见 §12.6w |
| **接缝贴图统一（UV0/UV1 + 法线）** | ✅ 2026-11-28 16:50 | `entry_h550w.fbx` = v7；跨接缝亮度台阶 0.08→<0.005，见 §12.6y |
| **入场段截面自适应加密（v8）** | ✅ 2026-11-28 17:55 | 截面 1,894→10,720，折面 29.4→**1.5 mm**，见 §12.6z |
| **入场段末段走线重做（v11）** | ✅ 2026-11-28 19:05 | 末 400 m minR **89→131 m**，反向甩尾消除，柱净距 +2.92 m，见 §12.6aa |
| **入场段整段 S 形根治（v12，当前）** | ✅ 2026-11-28 19:50 | `f∈[−700,0]` 重建为**单一向内弯**：拐点 **0**、minR **203 m**、净距 min +3.5 m；挪 7 根柱，见 §12.6ab |
| **无敌调试开关（VehicleGodMode）** | ✅ 2026-11-28 20:10 | 撞路边不再产生任何车损；**不动车辆代码/prefab/物理**，删 1 个场景物体即完全还原，见 §12.6ac |
| **主赛道「减速带」修平（`Road_Deck_flat1`）** | ✅ 2026-11-28 21:10 | 顶面 2 列→**5 列网格**（4,800 新顶点）+ 横坡平滑；10–18 Hz 车体振动 **−77 %**，`Road_Deck` 22,390 tris；一条命令可回滚，见 §12.6ad |
| **B 口出口段装机（B1a）** | ✅ 2026-11-28 22:00 | 1,300 m / minR 650 m / y 60.63→10.00；**跨线净空 3.06 m @ s=35**；6 网格 **143,532 tris**；`ExitApproach_1300m`，见 §12.6ae |
| **出口段桥墩（16 根）** | ✅ 2026-11-28 22:45 | 间距 **75 m**（s=140…1265），柱顶 5.8×9.2 → 底 6.8×10.8，墩底 y=−14；**+384 tris**，无 collider，见 §12.6af |
| **两根石柱穿路修复** | ✅ 2026-11-28 22:55 | `Pillar_211` 顶 94.76→**52.97**、`Pillar_119` 78.00→**50.89**（上一轮挪柱造成）；全量重扫 **0 处穿路**，见 §12.6ag |
| AI 航点 | ❌ | `AIPath` 已删，需按 `centerline_open.json` + `design_h550w_v12.json` 拼合后重生成 |
| VR 实机试驾 / 第八次实车跑 | ❌ | **从未做过**，这是最大的未知；三轮改动（v12 / 平路 / 出口段）攒着一次没验 |

**场景总计 1,194,424 tris**（Unity 实测全激活对象；基线 1,050,508 → 出口段 **+143,532**（§12.6ae）→ 桥墩 **+384**（§12.6af））。
大头：入场段 v12 六件 ≈511,116 ｜ 石林 240,818 ｜ 出口段 143,532 ｜ 环门 126,580 ｜ 天空环 57,241 ｜ 主赛道 `Road_Deck`(flat1) 22,390 ｜ XR Origin 21,216 ｜ 车 8,778 ｜ 桥墩 384 ｜ 其余（主赛道墙/缘石/基体）≈62,000。
**全部是桌面数据，Quest 2 从未验证。**

**接手第一件事**：读 `START_HERE.md` → 跑 §8 启动检查 → 读 §7「P0」。**不要**重做山脊/树林/远景——那个方向已被用户否决（§0.2）。

### 0.1 判"改动没搞坏"的基线（每次改完都验这几条）

| 判据 | 期望值 |
|---|---|
| Play 模式车位置/速度 | 出生点=入场段最高处：编辑态 `(632.4941, 549.2746, 1051.2290)`，Play 稳定 `y = 548.9247`（±0.02）、`vel = 0`（±0.1）。旧出生点基线 `50.01` 已失效 |
| 入场段横坡 | 沿程 **5.0°±0.05**；末端 s≥5450 起抬，s=5674 接缝 **17.95°**（`Tools/tmp/probe_bank_v5.cs`）。外倾比例必须 <5%（生成器内置手性自检） |
| **入场段走线（v12，当前）** | `f∈[−700,0]` 为**单一向内弯**、θ 从 +20.64° 单调收敛到 0°、**拐点 0**；`lat` 从 −47.83 单调升到 0；生成器 `minR = 203.5 m`、`max RIGHT turn = 0.84°/3m`、`length = 5,664.7 m`；拼接点 θ 20.64°→20.66°（连续）。v11 的 `f∈[−360,0]` 数字已成历史，见 §12.6ab |
| 接缝标架 / 端点误差 | `T.PortT = T.PortU = T.PortR = 1.000000`；端点位置误差 **0.0000 m**（Blender 生成器 DIAG 行） |
| 接缝法线 | 入口侧 `(0.232,0.949,−0.214)` vs 主赛道 `(0.231,0.949,−0.216)`，差 ~0.13°；两侧 `localU` 均 0.000（`Tools/tmp/probe_seam_hit.cs`） |
| 柱子净距（扣半宽 10.7 m） | 全段 **min > +2.5 m**；v12 挪柱后 7 根让位柱实测 **+3.5~+8.4 m**（`#168 3.52 / #133 4.53 / #124 5.02 / #211 5.06 / #119 5.45 / #232 6.33 / #361 8.39`） |
| 断面折面（dip） | **max ≤ 1.5 mm**（p95 1.44） |
| 编辑器 Play 帧率 | 225±10 fps（`Tools/tmp/fps_mark.cs`，11 s 帧数差分） |
| 石柱/天空环 collider 数量 | **0** |
| 石柱 `shadowCastingMode` | 全部 `Off` |
| HUD `m_SizeDelta` | 21 处与备份**完全一致**（§6.1 第 2 条） |
| 场景 YAML diff | 只应涉及石柱 FBX / 石材 / 海水 的 guid，无新增或删除已有对象 |

**查帧率正确姿势**：`Time.frameCount` 跨若干秒做差分。**不要**读 `Time.smoothDeltaTime` 的瞬时值，也不要凭编辑器 Game 视图上的数字——上一轮就是把它读成 32 fps，害得美术预算按 1/7 做。

### 0.2 已被否决/放弃的方向（别再重做，会白干）

1. **远景山脊 + 树林 + 云**：做过一版，用户明确说"目前不想做在这一场景里"。
2. **抬高整条赛道让海更"淹"**：要动 `Track_2500_Greybox`，属红线，需用户点头。
3. **给石环加砌块错缝**：环是斜的，世界 Y 方向的层线会和环向打架，已实测更脏，`M_RingStone` 上该功能是关的。
4. **水面的实时倒影**：场景没有可用反射探针，平面反射等于把场景再画一遍，Quest 2 上不建议。

### 0.3 今天的时间线（理解当前形态怎么来的）

| 时间 | 做了什么 | 详见 |
|---|---|---|
| 16:48 | 石林 + 天空盘绕石环 + `ColdSky` 天空盒 | §12.1–12.6 |
| 16:55 | 柱底从 y=-33 抬到原点（18:40 又改回 -33.5） | §12.6b / §12.6g |
| 17:05 | 赛道+环+车/相机整体 +40.8 m | §12.6c |
| 17:12 | 桌面默认切第一人称 | §12.6d |
| 17:35 | 修"视角跑到后座"：`followSharpness 25 → 500` | §12.6e |
| 18:20 | 上真实岩石贴图 + 三平面 PBR（治"海绵感"） | §12.6f |
| 18:40 | 重做柱型：补"直筒圆柱/凹槽柱"（原来全是叠石饼） | §12.6g |
| 18:55 | 加"雕刻感"：砌块错缝 + 柱头柱础 + 石鼓分截 | §12.6h |
| 19:40 | 浮雕带（真几何箍带 + 齿饰 + 崩口） | §12.6i |
| 19:45 | 海面 + 雾 0.0004 → 0.0012 | §12.6j |
| 20:50 | 柱面 45° 接缝根治（柱面投影 shader） | §12.6l |
| 21:40–22:13 | 赛道延长设计定稿：550 m 高起点 + 绕柱下坡 → PORT_A | §12.6m/o/o2 |
| 22:35 | 入场段装进场景（+4 柱后移、MeshCollider） | §12.6p |
| 22:43 | 修"丝带翻折"：横坡低通+末端收敛 17.95°（v2） | §12.6q |
| 22:57 | 入场段上贴图：两套 UV + Asphalt/BodySide（v3） | §12.6r |
| 23:06 | 接缝逐项对齐端口：净宽 19.26 / 5 m 箱梁 / 条纹相位（v4） | §12.6s |
| 23:20 | 删 PORT_A 门架 + Pillar_351 下沉 5 m（场景已保存） | §12.6t |
| 11-28 15:05 | 出生点挪到入场段最高处 s=12 | §12.6u |
| 11-28 15:35 | **用户试驾反馈"平面斜度太大" → 横坡 30°→5°，重出 v5 并重摆出生点** | §12.6v |
| 11-28 15:48 | 反馈"往外倾斜不向内" → 横坡符号外倾→内倾（v6，生成器加手性自检） | §12.6w |
| 11-28 16:35 | 反馈"连接处三角凸起" → 主赛道端口第 1 圈回正 4.362°（网格覆写，不动 FBX） | §12.6x |
| 11-28 16:50 | 反馈"接缝有浅色分界线" → UV0/UV1 与主赛道统一 + 法线改 flat（v7） | §12.6y |
| 11-28 17:55 | 反馈"末段路面不平整、高速翻车" → 3 m 截面非平面四边形折面，自适应加密（v8，折面 29.4→1.5 mm） | §12.6z |
| 11-28 19:05 | 反馈"先向内斜紧接着向右延伸，起伏的坡把车弹飞" → **平面走线重做**（v11，minR 89→131 m，反向甩尾消除） | §12.6aa |

---

## 1. 当前场景的真实状态

**唯一构建场景**：`Assets/Scenes/RaceTest_NewTrack_2500.unity`（Build Settings 第 0 位）
原始 `Assets/Scenes/RaceTest.unity` 未改动，作为回退备份。另有 `Docs/Backup_20261127/`。

### 1.1 场景根节点（2026-11-27 19:50 实测）

```
Reflection Probe (inactive)      AIZoneTrigger (1..6) (inactive)
Directional Light                GlobalVolume_p1
GameController_WithCarSelector (inactive)   GroundDetection
Player Car          8,778 tris   XR Origin        21,216 tris
XR Interaction Manager           Cockpit Rig
Desktop Camera                   Desktop Cockpit Camera
View Director                    Player Vehicle Switcher
AI Car 1 / 2 / 3 (inactive)      各 8,778 tris
Track_2500_Greybox      86,406 tris   （PORT_A 门架已删，§12.6t；`Road_Deck` 网格已覆盖为 `Road_Deck_flat1` 22,390，§12.6ad）
EntryApproach_550m     511,116 tris   （入场段 v12 六件，Deck L9/Wall L12 有 MeshCollider，§12.6z/aa/ab）
Preview_Ground              12 tris   （y=-33，被海面盖住）
RingGates              126,580 tris   （5 个穿行环，11 个子对象）
StoneForest_Pillars    240,818 tris   （380 根柱，0 collider，全关阴影；Pillar_351 已下沉 5 m）
SkyRings                57,241 tris   （18 个盘绕环，沿赛道重分布，0 collider，全关阴影）
Sea_Surface                  2 tris   （14000 m 四边形，pos y=2，无碰撞）
```

**场景总计 ≈ 1.05M tris**（入场段由 v7 的 90,876 涨到 v12 的 511,116，是 v8 加密换来的平滑度；主赛道 `Road_Deck` 平铺又 +9,594 → Unity 实测 **1,052,169**）。今天清掉了两个重复的 `ring_gates` 根节点（原来场景里挂了三份环，多出 25 万面）。天空盒已从默认蓝改为 `M_ColdSky`（`VRRacing/ColdSky`）。20:10 天空环沿赛道重分布（§12.6k）。

> **三角数换算口径（2026-11-28 21:17 核实，别再被吓一跳）**：`1,052,169` = **只算激活对象**。
> 逐根对象相加正好对上：`511,116 + 240,818 + 126,580 + 86,406 + 57,241 + 21,216 + 8,778 + 12 + 2 = 1,052,169`。
> 若用 `GetComponentsInChildren<MeshFilter>(**true**)` 统计会得 **1,078,503**，差额 26,334 **就是 3 台 inactive 的 `AI Car 1/2/3`**（各 8,778），不是回归。
> 另：`AssetPathToGUID` 返回的是 16 进制 guid（`Road_Deck_flat1` = `82c48266bf88d7e4fb266d02d8b36ecd`），
> 而 `.meta` 里写的是 base64 长串 —— **不要拿 meta 里的 guid 去 grep 场景文本**，永远查不到。

### 1.2 关键场景参数

| 项 | 值 |
|---|---|
| 太阳 | `Directional Light` 欧拉角 **(50, 272, 0)**，强度 **1.15**，纯白 |
| 环境光 | Flat，`(0.36, 0.39, 0.44)`，强度 1 |
| 雾 | **ExponentialSquared**，density **0.0012**（19:45 由 0.0004 加浓），色 `(0.66, 0.71, 0.72)` |
| URP 资产 | `Quality URP Config`：shadowDistance **150**、**2 级级联** |
| 地面 | `Preview_Ground` 单面片，`y = -33`，已被 y=2 的海面整体盖住 |
| 海面 | `Sea_Surface`，`pos=(0,2,0)`、`rot=(90,0,0)`、`scale=(7000,7000,1)`、`Cull Off` |
| 桌面视角 | `XrViewDirector.desktopCockpit = true`；`DesktopCockpitCamera.followSharpness = 500` |

---

## 2. 坐标系（最容易踩的地方，先看这段）

### 2.1 换算
**Blender `(x, y, z)` → Unity `(-x, z, -y)`**

赛道 FBX 和环 FBX 用**同一套导出参数**时，导入后世界位置自动重合，不需要手动摆位：

```python
bpy.ops.export_scene.fbx(
    filepath=..., use_selection=False,
    axis_forward='-Z', axis_up='Y',
    bake_space_transform=True,
    object_types={'MESH'},
)
```

### 2.2 FBX 的缩放陷阱
两套 FBX 导入后，**子节点 scale 都是 100，mesh bounds 只有 2×2×2** —— 也就是网格顶点是"世界坐标 / 100"，靠节点缩放拉回来。

**后果**：任何自定义 shader 都不能用 object space 计算，必须用 `positionWS`。`MegaStone.shader` 就是这么写的。

### 2.3 已验证的锚点（可直接引用）

| 项 | Unity 坐标 |
|---|---|
| PORT_A | `(-302.939, 10.736, -34.571)`，切线 `(-0.500246, -0.075731, -0.862565)` |
| 出生点 | PORT_A + tangent × 25，射线打到 `Road_Deck` 后 +0.35 |
| 1 号环（s=200）环孔下方路面 | 约 `(-279, -6.2, -214)` |

---

## 3. 已建成的资产清单

### 3.1 赛道（`Assets/_Game/Environment/NewTrack/`）

| 文件 | 说明 |
|---|---|
| `track_2500_greybox.fbx` | 赛道本体，12 个对象、76,848 tris，**UV 已烘好** |
| `Shaders/TrackSurface.shader` | `VRRacing/TrackSurface`，用 UV1 画路缘石条纹 + 中心虚线 |
| `Materials/M_Track_{Asphalt,Concrete,Kerb,Rail,BodySide}.mat` | 五套材质 |
| `Textures/T_{Asphalt,Concrete}_{Albedo,Normal}.png` | 1024²，程序化周期性 value noise，8 m / 6 m 无缝平铺 |

**UV 约定（重要）**：
- **UV0 = 真实米数**（U 沿路 0..2502.7，V 横向）→ 材质 tiling 单位是"米"
- **UV1 = (归一化横向 0..1, 沿路米数)** → 专门用于画标线
- 顶点数 6,400 → **16,005**（UV seam 拆分后）。**16005 不能被 4 整除**，别想着用 `index / 4` 取横截面

赛道 12 个对象：`Road_Deck`、`Ring_Body`、`Kerb_L/R`、`Guardrail_L/R`、`PORT_A_Frame_{L,R,Top}`、`PORT_B_Frame_{L,R,Top}`。

> `Guardrail_*` 这个名字**不能改** —— `NewTrackPreviewBuilder` 靠 `StartsWith("Guardrail")` 挂 MeshCollider + 第 12 层（CrashObject）。它现在其实是 0.42 厚 × 1.15 高的实体墙，不是薄条。

### 3.2 穿行石环（`Assets/_Game/Environment/NewTrack/RingGates/`）

| 文件 | 说明 |
|---|---|
| `ring_gates.fbx` | 5 环 + 6 个石柱基座，126,580 tris，2.5 MB |
| `Shaders/MegaStone.shader` | `VRRacing/MegaStone`，世界空间三平面程序化噪声，**不需要 UV** |
| `M_RingStone.mat` | 全部环共用这一个材质 |

**5 个环的布置**（`build_ring_gates.py` 里的 `GATES`，单位 m）：

| # | s 里程 | 半径 R | 壁厚 | 开口半宽 | 绕切线倾角 | 横向偏移 | 缺口角 | 带宽 |
|---|---|---|---|---|---|---|---|---|
| 0 | 200 | 110 | 26 | 38 | 0° | 0 | 26° | 48 |
| 1 | 700 | 115 | 26 | 38 | +4° | -3 | 26° | 50 |
| 2 | 1200 | 108 | 24 | 38 | -3° | +3 | 26° | 46 |
| 3 | 1700 | 112 | 26 | 38 | 0° | 0 | 26° | 48 |
| 4 | 2250 | 115 | 26 | 38 | -4° | +2 | 26° | 50 |

**实际生成时还有一层随机抖动**（`GATE_RNG`）：半径 ±4%、壁厚 ±12%、截面方正度 5.5~9.5、侵蚀种子随索引变 —— 这样五个环不会长得一模一样。

每环 25,052 tris；面数来自 `steps=260 × nsec=48`。

---

## 4. 关键数值（不要重新推导）

### 4.1 赛道（`Docs/Feasibility/TrackCenterline/Greybox/centerline_open.json`）

| 指标 | 值 |
|---|---|
| 开放段长度 | **2,500.1 m**（从闭合线剪掉 141.3 m 开口弧，start_s = 352.6） |
| 平面尺度 | 598.5 × 525.6 m |
| 高差 | **-31.0 … +30.7 m**（61.7 m） |
| 最小弯半径 | **96.5 m** |
| 最大纵坡 | 9.0% |
| 净宽 / 桥面宽 | 16–20 m / 18–22 m |
| 最大 banking | 30° |
| 采样 | 3,786 点，ds = 0.66 m |
| 自交叉 | 3 处：s=532↔1607（净空 33.2）、s=795↔2144（净空 58.4）、s=1312↔2402（净空 34.5） |

可缩放参数：`plan_scale_m = 103.137`、`z_amplitude_m = 46.074`。

### 4.2 环的几何铁律（调参前必读，踩过很多次）

1. **环底 = road_z + H − R**，其中 `H = sqrt(innerR² − half_open²)`、`innerR = R − thick/2`。
2. 开口窄（≤50 m）→ 环底比地面高 20~45 m，**腿悬空**；开口 **76 m** 才够低。
3. 环半径**不能大**：360 m 的环会把整条弯道包进去（赛道最小弯半径才 96.5 m）。当前 108~115（直径 210~230）。
4. 缺口必须 `gap_c = 0`（正下方）。偏到一侧会让一条腿落到路面中央。
5. 侵蚀幅度可以到 **3.2 m**，因为开口只有 76 m、路面才 20 m 宽，余量足够。

### 4.3 车辆硬边界（只读参考）

坡度常用 ≤9%、短段 ≤15%；banking ≤30°（硬上限 35°）；`R ≥ max(60, v²/(1.2g))`；立环/倒置**不可驾驶**，只能做剪影。

---

## 5. 已定的设计决策

| # | 决策 |
|---|---|
| D1 | 视觉主题「巨石环界」，与沙漠母题完全切割 |
| D2 | **环是立在赛道上方、赛道从环孔穿过**，不是远景天际线，也不是贴着环壁开 |
| D3 | 环**不加碰撞体**，纯视觉（车撞不到，穿过即可） |
| D4 | 形状归 Blender（脚本生成），外观和物理归 Unity |
| D5 | 材质走**程序化**，不引入外部贴图素材；环无 UV 所以用世界空间三平面 |
| D6 | 机位节奏：s=200/700/1200/1700/2250，间距 500 m，中间留 280 m 开阔段（开阔→穿环→开阔） |

---

## 6. 已知问题（按"会直接浪费时间"排序）

### 6.1 会卡住你的

1. **替换 FBX 后 Unity 不会自动重导入**
   从外部覆盖 `Assets/` 里的 FBX 后，必须显式调用：
   ```csharp
   AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
   ```
   否则场景里还是旧网格（顶点数不变就是没导进来）。同名 mesh 会自动替换，**节点位置/缩放不用动**。

2. **`exec_editor_script` 会强制切回 Edit Mode**
   想在 Play 模式下取状态，必须用 `exec_runtime_script`；Play 模式下**不能静态截图**，只能 `record_game_view` 录 mp4（1~8 s）。

3. **Blender 5.3 的 `nodes["Principled BSDF"]` 会 KeyError**
   必须按类型找：`next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)`。

4. **Blender 体积雾盒子长宽比 > 40:1 会完全失效**
   体积步长按包围盒对角线算，14000×104 的薄盒会直接跨过整层雾。控制在 4200×88 这种比例。

14. **入场段网格（entry_h550w.fbx）改版必读**（§12.6q–z、§12.6aa 的血泪）：
    - 中心线来自 **`design_h550w_v11.json`**（v9/v10 的走线都是错的，别用：坐标系没正交化）；网格生成器最新版是 **`build_entry_mesh_v11.py`**，**不要回退到 v1~v10**（v11 与 v8 的网格逻辑逐行相同，只换输入 JSON）；
    - **末段走线（`f∈[−360,0]`）已在 v11 重建**：正交端口基 `Tools/tmp/port_frame.py` 是全部末段几何的唯一基准；改这一段必须用它，不能用 3D 端口轴 `(PT,PR)`、也不能用未正交化的 `(PTh,PRh)`（两种都踩过，会造出 −49.9° / +80° 的拼接折角）；
    - **横坡参数是红线**：`V_DESIGN=25.814`（= 主赛道 `centerline_open.json` 的 `v_design_m_s`）、`BANK_MAX=5°`。v4 用的是 44 m/s + 30°，被用户判定"平面斜度太大，车很难走"（实测平均 24.7%、43% 里程卡在 30°）；
    - **横坡符号也是红线**：`alpha_raw = +np.sign(k_s) * bank`（**必须是正号**）。主赛道 `build_greybox.py` 跑在 Blender 坐标（up=+Z），`cross(t,up)` = 驾驶员右侧；本生成器用 Unity 坐标（up=+Y），同一个 `cross(T,up)` 却是驾驶员**左**侧。照抄 `-sign(k)` 会让全段**外倾**（v5 就是这样：95.5% 截面外倾，用户反馈"往外倾斜不向内，看不见前方，只能看护栏")。v6 起生成器内置手性自检，外倾 >5% 直接 `SystemExit`；
    - 横坡必须低通 + 末端 **300 m** smoothstep 收敛到 PORT_A 的 +17.95°（主赛道端口本身就这么斜，改不了）；
    - 末端截面必须逐项对齐既有端口：净宽 19.26、整块板 ±10.63、5 m 箱梁、条纹相位 along≈5670（42 的倍数）；
    - 截面加密参数（v8）：`TOL_FOLD=0.0015` + `MAX_STEP_M=0.70`。**两个都要**——只用 `|Δa|` 判据会在横向极值处留下 3 m 大四边形，弦把极值削掉、残留 11 mm；
    - **UV 契约**（`VRRacing/TrackSurface` shader）：UV0=(横向米,沿路米) 平铺贴图，UV1=(归一化横向0..1,沿路米) 画中线/路缘。没有 UV1 就没有标线；
    - 法线必须 `use_smooth=False`（flat，与主赛道 `mesh_smooth_type='FACE'` 同构），`normals_split_custom_set` 在 FBX 导出时会丢；
    - FBX 重导会**重置子对象 layer**（Deck=9、Wall=12）和 collider 归属，重导后必查。

15. **挪石柱前先判断接触类型**：侧碰（横挪）和顶穿（路面从柱顶上方跨过）是两类问题。
    顶穿类横挪几乎无效（Pillar_351 挪 5.6 m 净距 0.40→0.58），只能下沉或大横移 12 m+。
    测距用的 `localToWorldMatrix` 必须每次刷新，缓存旧矩阵会盲移并污染场景（§12.6t 踩过一次）。

16. **保存场景后 HUD 校验看磁盘 diff，且必须和"当前备份"逐项比**（21 处 `propertyPath: m_SizeDelta`）。
    注意：磁盘 YAML 可能滞后于 Unity 内存（出现过磁盘全 0、保存后反而恢复基线的情况），以保存后 diff 为准。

### 6.2 视觉上的

> **本章 5/6/7 条已过时**，保留只为说明历史：5 已由 §12.6f 真实贴图 + §12.6i 浮雕带解决；6 的"远景"方向被用户否决；7 的 `Preview_Ground` 已被 y=2 海面盖住。**当前遗留看 §7 和 §12.7。**

5. **20~45 m 极近景仍偏"海绵"**
   程序化噪声没有真实岩石「大平面 + 硬棱」的截面感。350 m / 110 m 看很好，贴到环底下就露馅。
   解法（二选一）：Blender 里细分 + 置换后烘法线；或换真实扫描岩石贴图走三平面采样（生成器同 `TrackTextureBaker.cs`）。

6. **远景完全空白** —— 只有一张纯色地面 + 天空。这是"像不像"的最大短板，比环体细节更重要。

7. **`Preview_Ground` 是平面，赛道在 s=200 处悬空约 27 m**，从低机位能看到地面的硬边。
   环腿靠 `make_pier()` 石柱接地面，但基座偏粗，看着像"腿"。要么给地面加起伏，要么把石柱做细、做成风化残柱。

8. **环腿悬空** 是几何必然（见 §4.2 第 2 条），不是 bug。

### 6.3 环境/流程上的

9. **没有 git**。改前先备份到 `Docs/Backup_*/`。
10. **Bash heredoc 里的 `\n` 会被破坏成 `/n`** → 多行改写用 Edit 工具或写成 `.py` 文件。
11. **`ViewImage` 按文件名缓存**，迭代出图时每次换后缀，否则看到旧图。
12. **C# 里 `Object` 有歧义** → 一律写 `UnityEngine.Object.DestroyImmediate`。
13. **Blender 打开 blend 看不见模型**：`Atmo_Haze` 体积盒（实心立方体）包住相机 + 视口 `clip_end` 默认 1000。修法写在 `fix_blend_view.py`；注意要用 `ob.hide_set(True)`（只关视口），**不能用 `hide_viewport`**（会连渲染一起关）。

---

## 7. 待办（2026-11-28 23:00 更新）

> **⚠️ 本节已被 11-30 的桥场景推进部分超越，最新待办以 START_HERE.md 的 §4 为准**
> （新增 P0 第 4 项「接缝与场景切换验收」、P1 桥场景视觉 6 条；下面 P0 的 1–3 项仍然有效）。

> **先看这条**：三段路（主赛道 / 入场段 v12 / 出口段 B1a）**从未实车驾驶**——几何/碰撞/材质都只在编辑器和离屏渲染里验证过。
> 起点在 550 m 高空，车已默认出生在入场段最高处。**第八次实车跑是一次性合并验收，也是当前唯一的阻塞项。**
>
> **八轮反馈全部落地**：①横坡幅度（24.7°→5°，§12.6v）；②横坡符号（外倾→内倾，§12.6w）；
> ③接缝三角凸起（§12.6x）；④接缝浅色分界线（UV+法线，§12.6y）；⑤路面不平整/高速易翻车
> （3 m 截面非平面四边形折面 29.4 mm → 2.9 mm，§12.6z）；⑥**末段走线反向甩尾**（v11，§12.6aa）；
> ⑦**上半支 S 形根治**（v12，拐点 0、minR 203 m，§12.6ab）；⑧**主赛道「减速带」**（磨平为 5 列网格，振动 −77%，§12.6ad）。
> 追加：**B 口出口段**（跨线净空 3.06 m，§12.6ae）+ **16 根桥墩**（§12.6af）+ **两根穿路石柱下沉**（§12.6ag）。

### P0 · 第八次实车跑：一次验完三轮改动（下一步就从这里开始，只有用户能做）

- [~] **桌面 Play 实车跑一遍（约 7 km）**：出生点 `(632.4941, 549.2746, 1051.2290)`（s=12），直接 Play 即可；需实车确认：
      ① 8.8% 长下坡的刹车/末速；② 5° 内倾下车是否顺着弯道走；③ 7 根后移柱 / 3 根下沉柱无穿模；
      ④ 接缝（s≈5674）处驾驶观感；⑤ `DesktopCockpitCamera` 在高架段是否稳定；
      ⑥ **高速通过末 400 m 是否还被弹起/翻车**（v8 治折面、v11 治下支甩尾、v12 治上支 S，三个都改了，这是合并验收点）；
      ⑦ **v12 的 203 m 半径在入弯速度下是否顺**——93 km/h 需 0.34 g，5° 横坡给 0.087 g，余量充足但要人跑一遍定刹车点；
      ⑧ **v12 全程单一内弯的观感**——用户截图同机位（`H_oblique_same.png`）已确认 S 消失，需实车确认高速段不飘；
      ⑨ **平路后的手感**（§12.6ad）——s=5645…5740 滑行已确认 10–18 Hz 振动 −77 %，需确认「减速带」消失、
      且**没有新的低频起伏（1.56 m 站距被平滑掉后可能出现的缓坡）**让人晕；
      ⑩ **出口段（§12.6ae）**——跨线 3.06 m 净空的视觉压迫感、+10.2% 短坡（s=35）是否颠、11° 横坡下潜到海面 10 m 的
      速度感与刹车点、末端 100 m 贴水段的观感。
- [x] **主赛道自身的横坡**：源对象 `Track_2500_Greybox/Road_Deck` **仍未动**（红线）；抖动问题通过 `SeamFix` 网格覆盖解决
      （`Road_Deck_flat1.asset`，§12.6ad），可一条命令回滚。
- [x] **出生/上高架的玩法**：已定——出生点直接放在入场段最高处 s=12（§12.6u）。
- [x] **补 `f∈[−700,−350]` 的柱顶点探针 → 修掉那段的 +20 m 右鼓包**：**已在 v12 完成**（§12.6ab）。
      探针 `probe_pillar_verts_wide.cs` 扩到 f=−800，走廊表 `corridor_wide.py`，走线 `make_design_v12_final.py`。
      结论：柱位把走廊切成两段，**不移柱做不到完全无 S**（极限平滑 E 仍有 1 拐点）；
      用户选 D 方案，挪 7 柱后整段拐点 0。
- [ ] **全柱体检（建议做）**：按「平面净距 + **柱顶高度**」双判据扫 380 根柱 × 3 条路。现在只保证「没戳出来」，
      `Pillar_211` 下沉后离路面最近水平距仅 **0.05 m**（在桥下），以后挪路/挪柱容易再撞上。工具已有：
      `find_pillar_clashes.py` + `dump_pillar_clash_verts.cs`（必须顶点级复核，包围球会出假阳性）。
- [ ] **550 m 悬空段支撑**：设计时明确暂缓（§12.6o）。等用户试驾后再定
- [ ] **Quest 2 帧预算实测**：现在 **1,194,424 tris**（入场段加密 511,116 + 出口段 143,532）。上真机前必须先降密：
      调 `MAX_STEP_M`（0.70 → 1.2）或 `TOL_FOLD`（1.5 mm → 4 mm），代价是末段横坡渐变处重新出现 4~6 mm 起伏

### P1 · 赛道延伸（A 口已通，B 口出口段已通，剩「下一站」）

- [x] **PORT_B（终点侧）延伸**：**已完成** → B1a，长 1,300 m、minR 650 m、y 60.63→10.00，末端 `PORT_C=(-1473.138, 10.000, -143.932)` 悬在海面上（§12.6ae）。
      设计过程中推翻了最初 3.72 m 净空估算（实测仅 1.7 m），改为「箱梁收薄 0.45 m + 重解纵坡」，跨线净空 3.06 m。
- [ ] **PORT_C 之后接下一站景色**：用户给的参考图是**暖色落日 + 白色斜拉桥 + 石柱 + 水面**，
      明确说「这个内容可以放进石林的下一个场景」。按项目规矩：**先出设计稿（走线 + 效果图），场景一行不动**，用户点头后再生成 FBX。
- [ ] **末端约 100 m 贴水面**（s=1265 盖梁顶 4.00、海面 2.0）——墩子几乎全淹，读起来像贴水长堤。
      是纵坡降到 y=10 的必然结果，接下一站时一并决定要不要抬。
- [ ] AI 航点：`AIPath` 已删，且现在全线 9,394 m（主赛道 2,420 + 入场段 5,674 + 出口段 1,300）。
      按 **`Docs/Design/TrackExt/design_h550w_v12.json`** + `Docs/Design/TrackExtB/design_exit_final.json` + `centerline_open.json` 拼合后重生成

### P2 · 打磨（老待办，未变）

- [ ] 路缘石无碰撞体（车压上去轮子会视觉切入）
- [ ] 石柱基座收细、做风化；数量/高度按驾驶视角微调
- [ ] 水线湿痕（柱没入水面那一圈泛湿）——需深度纹理
- [ ] 清理 `Distant/` 下被否决方向的残留（山脊/树林 FBX、`DistantRidge.shader`）

---

## 8. 启动检查（新会话第一步）

```bash
# 1) 确认 Unity MCP 在跑（没跑就先拉起）
curl -s -X POST http://127.0.0.1:8765/mcp -H "Content-Type: application/json" \
  -H "Accept: application/json, text/event-stream" \
  -d '{"jsonrpc":"2.0","id":"1","method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"probe","version":"1"}}}'
```

拉不起来时：

```bash
"C:\Program Files\Tuanjie\Tuanjie AI\Tuanjie Cowork\cli\bin\win32-x64\codely.exe" \
  serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing
```

```bash
# 2) 跑一段探针脚本
cd /d/Unity/vr_racing && /d/python/python.exe Tools/tmp/mcp_call.py \
    Tools/tmp/probe_final.cs "status"      # ★ 2026-11-28 实测可用，推荐
# 备选（历史用法，若 mcp_call.py 报错再试）：
#   python Tools/u_exec.py Tools/tmp/scene_status.cs "status"
```

> **注意（2026-11-28 实测）**：`python` 在 PATH 里可能**没有 numpy**；本项目的几何脚本一律用
> **`/d/python/python.exe`**（有 numpy/matplotlib）。Unity 侧脚本投递用 `Tools/tmp/mcp_call.py`
> （直连 `POST http://127.0.0.1:8765/mcp` JSON-RPC，自动 `initialize` + `tools/call`，
> 参数是**脚本文件路径 + summary**）。MCP 工具没注册进会话时这是唯一通道。

常用探针脚本都留在 `Tools/tmp/`，可直接复用：

| 脚本 | 作用 |
|---|---|
| `scene_status.cs` | 场景根节点、三角面、雾、光照、URP 资产 |
| `probe_final.cs` | 石柱/天空环/海面的数量、collider、阴影状态（**接手先跑这个**） |
| `probe_roadprofile.cs` | 路面高度分布 + 被土坡遮挡情况（判水位/抬赛道用） |
| `fps_mark.cs` | 帧率标记，两次调用取 `Time.frameCount` 差分（**唯一可信的测帧法**） |
| `sf_playcheck.cs` | Play 态取车位置/速度/三角面/collider |
| `check_shader2.cs` / `reimport_shader.cs` | 强制重导 shader + 报编译错误（改完 shader 必跑） |
| `install_columns.cs` | **幂等**装配石林 380 根柱（销毁旧节点、关阴影、删 collider） |
| `install_sea.cs` | 装配 `Sea_Surface` + 改 `fogDensity` 并保存场景 |
| `set_course.cs` | 批量设 `StonePBR` 砌缝/粗糙度参数 |
| `fix_sea_mat.cs` | 回写 `M_SeaWater` 全套参数（**材质被调试脚本弄脏时用它复位**） |
| `shot_cols.cs` | 车手前/右/左 + 高空俯瞰 四机位离屏渲染 |
| `shot_relief.cs` | 靠 `bands.txt` 定位浮雕带，拍带子近景/中景/驾驶视角 |
| `shot_sea_final.cs` | 用场景内真实 `Sea_Surface` 出图（最低路段/俯瞰/驾驶视角） |
| `shot_band*.cs` / `shot_carve.cs` / `shot_close_col.cs` | 早期柱型/雕刻对比图（保留可复跑） |
| `hier_gates.cs` / `gateshot.cs` / `dedup_rings.cs` | 环的层级、三机位渲染、清重复根节点 |
| `stoneshot_road.cs` | **沿路面取机位**（对 `Road_Deck` 三角形做 BFS 累加弧长，取 240/110/45 m） |
| `install_entry_v8.cs` | **入场段 FBX 重导 + 自检**（Deck/Wall layer、MeshCollider、接缝射线）—— 换 v11 时就是用它，没改过 |
| `probe_seam_hit.cs` | 接缝两侧逐点 raycast（法线 / `localU`），判有没有台阶 |
| `probe_pillar_verts.cs` | 抓柱顶点 → `out_tail_pillar_verts.csv`（**覆盖只到 f=−358.5，要修 f<−360 必须先扩窗口**） |
| `shot_tail_v11.cs` / `shot_tail_v11b.cs` | 按 v11 走线算驾驶视角机位 + 平面/外侧/追尾视角离屏渲染 |

### 石林重生成（Blender → Unity）

```bash
cd /d/Unity/vr_racing
EXPORT=1 "/d/steam/steamapps/common/Blender/blender.exe" -b --factory-startup \
  -P "Docs/Feasibility/StoneForest/build_stone_forest.py"
cp Docs/Feasibility/StoneForest/stone_pillars.fbx \
   Assets/_Game/Environment/NewTrack/StoneForest/stone_pillars.fbx
python Tools/u_exec.py Tools/tmp/install_columns.cs "install columns"
```

脚本同时输出 `Docs/Feasibility/StoneForest/bands.txt`（`name x z rad 带心高度y 半高`，165 行），截图脚本靠它定位浮雕带——因为 **FBX 节点全在原点**，`transform.position` 恒为 `(0,0,0)`。

可调旋钮（都在 `build_stone_forest.py` 里）：柱型比例在 `style = ("plain" if roll < 0.38 ...)`；柱数 `n_target`；`GROUND_Z`（当前 -33.5）；`hb = clamp(rad*0.20, 0.8, 2.2)`（带高）；`bulge = rad * rng.uniform(0.070, 0.090)`（箍带凸出量）。

### Blender 重生成环

```bash
cd /d/Unity/vr_racing/Docs/Feasibility/RingWall_Prototype
EXPORT=1 NORENDER=1 /d/steam/steamapps/common/Blender/blender.exe -b -P build_ring_gates.py
cp ring_gates.fbx /d/Unity/vr_racing/Assets/_Game/Environment/NewTrack/RingGates/ring_gates.fbx
```

环境变量：`EXPORT=1` 导出 FBX、`NORENDER=1` 跳过 Cycles 出图（省 32 s）、`PV=1` 低分快渲、`TC=1` 赛道染橙调试、`NOFOG=1` 关雾。

**改完必须回 Unity 强制重导**（见 §6.1 第 1 条）。

---

## 9. 红线（不许动）

| 对象 | 具体 |
|---|---|
| 车辆物理 | UVCP 全部代码：`PC.CarController` 等 |
| 车辆 prefab | `Assets/UniversalVehicleController/ART/Prefabs/Vehicles/S34/S34_Race.prefab` |
| 输入 | `G923DriverInput`、`KeyboardDriverInput`、`DriverInputRouter`、`UvcpDriverAdapter` |
| 力反馈 | `LogitechForceFeedback`、`TrueForce*`、`LogitechGSDK` |
| 设置 | `Assets/_Game/Settings/RacingSettings.asset` |
| 玩法/视图 | `RacingHud`、`RearViewMirror`、`PlayerVehicleSwitcher`、`VrCockpitRig`、`XrViewDirector` |

需要动车辆侧任何东西 → **停下来问用户**，默认用几何/材质/灯光解决。

另外**不要运行** `Assets/_Game/Editor/RacingTestSceneBuilder.cs` 重建现有场景 —— 它会覆盖手工调整。

---

## 10. 文件索引

### 生成脚本

| 路径 | 作用 |
|---|---|
| `Docs/Feasibility/TrackCenterline/Greybox/build_centerline_open.py` | 闭合线剪成 2,500 m 开放段 + 双端口 |
| `Docs/Feasibility/TrackCenterline/Greybox/build_greybox.py` | 读 JSON 扫出路面/护栏/路缘石/端口门架 |
| `Docs/Feasibility/TrackCenterline/Greybox/add_uv_and_export.py` | 精确烘 UV0/UV1 再导出 |
| `Docs/Feasibility/RingWall_Prototype/build_ring_gates.py` | **5 个穿行环**（当前使用中） |
| `Docs/Feasibility/RingWall_Prototype/build_winding_rings.py` | 早期的"盘绕石带"实验（未采用，可复用 `ring_path` 做链式咬合） |
| `Docs/Feasibility/RingWall_Prototype/fix_blend_view.py` | 修 blend 视口看不见模型 |
| `Assets/_Game/Editor/NewTrackPreviewBuilder.cs` | Unity 侧装配赛道 + 生成预览图 |
| `Assets/_Game/Editor/TrackTextureBaker.cs` | 程序化生成沥青/水泥 albedo + normal |
| `Assets/_Game/Editor/TrackViewHelper.cs` | 菜单「VR Racing/Preview/0. 对准赛道」 |
| **`Docs/Design/TrackExt/build_entry_mesh_v11.py`** | **入场段路面网格（当前 v11）**：读 `design_h550w_v11.json` → `entry_h550w_v11.fbx` / `_mesh.json` |
| **`Tools/tmp/port_frame.py`** | **末段几何的唯一坐标基准**：正交端口基 `AX/AY` + 柱顶点走廊表 + 单调后缀插值 |
| **`Tools/tmp/make_design_v11.py`** | 走线定稿器（θ 剖面 PCHIP + 残差平滑 + 走廊/曲率自检）→ `design_h550w_v11.json` |
| `Tools/tmp/probe_pillar_verts.cs` | Unity 侧抓柱顶点 → `out_tail_pillar_verts.csv`（**目前只覆盖 f≥−358.5**） |

### 产物 / 参考

| 路径 | 内容 |
|---|---|
| `Docs/Preview_20261127/` | 全部渲染图与视频；`v3_drive_textured.mp4` 是带纹理的行驶验证 |
| `Docs/TrackVisualRebuild_Plan_v0.3.md` | 视觉策划案（双阶段、五区段、色板、禁用元素） |
| `Docs/Feasibility/TrackCenterline/Port_Interface_v0.2.md` | 双端口接口规格（2,500 m 版） |
| `Docs/TrackHandoff_20261127/HANDOFF.md` | **上一版交接（历史）**，里面 §7 的两个卡点今天已解决，其余背景仍有效 |
| `Docs/Backup_20261127/` | 原始 `RaceTest.unity` + `EditorBuildSettings.asset` |
| `Docs/Preview_20261128_Tail_v11/` | **v11 走线对比图**（`T1_plan_compare.png` 最直观：新旧平面走线 + 曲率）+ 驾驶视角 `A_driver_520…E_driver_90` + `F_oblique_same`（对齐旧机位）+ `P3_outer` / `P4_chase` |
| `Docs/Backup_20261128_Tail/` | 换 v11 前的 `design_h550w.json`、v8 生成器、场景文件、`entry_h550w_v8_live.fbx` |
| `Docs/Design/TrackExt/entry_h550w_v11.fbx` / `_mesh.json` | v11 产物（14.3 MB / 6 件 513,324 tris） |
| `.workbuddy/memory/2026-11-27.md` | 当日详细工作日志（踩坑全过程） |

### 色板（策划案 v0.3 草案）

| 用途 | 色值 |
|---|---|
| 石材亮部 | `#9AA3A2` |
| 石材中间调 | `#7C8687` |
| 石材暗部 | `#3E4A4C` |
| 阴影冷调 | `#4E6669` |
| 雾 | `#AEBEC0` |
| 太阳/逆光 | `#F0E2C8` |

**禁用**：沙地贴图、荒漠岩块、油桶、木箱、土黄色调、暖橙天空、棕榈/枯木。

---

## 11. 用户偏好（务必遵守）

- 画面要**清晰锐利**，不要过度模糊、不要糊成一片白、不要闪烁刺眼
- 材质疑似"塑料/橡胶"是他明确会提的意见 —— 判据是**有没有高频细节 + 法线起伏**
- 他关心的是**形态是否对**（环是否套住赛道、是否落地），细节可以后放
- 他会自己打开 Blender / Unity 看，所以**视口必须开箱可见**（clip_end、隐藏体积盒）
- **先出对比图，再落盘**。今天三次大的方向决策（石林基调、天上的环、海面）都是他看过渲染图才定的；反过来，闷头做远景那一轮被当场叫停（"等等等等"）。凡是"要改风格/加一件大东西"，一律先做**不进场景**的原型或 2~3 档对比，出图让他选。
- **"不要影响到赛道"** 是他反复强调的底线。每次改动后必须回报：车 `y=50.01/vel=0`、HUD 未变、场景 diff 范围。
- 他说"太普通了/有点 X 更好"时，通常要的是**真几何**（凹槽、箍带、齿饰），而不是再加一层贴图噪声。
- 他给的帧率/性能上限要**先自己核实**再当预算用（本次 32 fps 是误读，实际 231）。

---

## 12. 石林 + 天空盘绕石环（2026-11-27 16:48 完成）

### 12.1 风格定案（用户确认，别再改方向）
- 基调 = **石林**：石头为主（石柱 / 雕塑 / 风化石环），少量藤蔓 / 青苔点缀。**不要山脊、树林、云海**。
- 天上**布满不规则盘绕石环**：形态照 `Docs/Feasibility/RingWall_Prototype/winding_rings_drive.blend`（扁石带沿 3D 曲线盘绕、互相咬合、拱石分节、断口收尖），不是正圆。
- 参考图：`Docs/Preview_20261127/Keep_the_existing_scene_from_t_2026-11-27T08-32-30.png`（AI 意象图，仅对齐方向）。
- **硬要求：不影响赛道**。

### 12.2 产物
| 文件 | 说明 |
|---|---|
| `Docs/Feasibility/StoneForest/build_stone_forest.py` | 生成器：石柱 `make_pillar` + 天空环 `ring_path/sweep`（从 winding 移植） |
| `Assets/_Game/Environment/NewTrack/StoneForest/sky_rings.fbx` | 17 个盘绕石环，54,052 tris，1.2 MB |
| `Assets/_Game/Environment/NewTrack/StoneForest/stone_pillars.fbx` | ~~210 根石柱，30,974 tris~~ → **已重做为 380 根 / 240,818 tris**（§12.6g/§12.6i），本表其余行是 16:48 时点记录 |
| `Assets/_Game/Environment/NewTrack/StoneForest/Materials/M_StoneMoss.mat` | 青苔变体（复用 `MegaStone` shader，把"落尘土"改成落青苔），53 根石柱用 |
| `Assets/_Game/Environment/NewTrack/StoneForest/Materials/M_ColdSky.mat` | 冷灰青天空盒（`VRRacing/ColdSky`，山脊高度归零、只留渐变+云+太阳） |
| `Assets/_Game/Environment/NewTrack/Distant/Shaders/ColdSky.shader` | 天空 shader（本轮唯一从"远景山脊"方案复用的资产） |
| `Docs/Backup_20261127_StoneForest/` | 改前场景备份 |
| `Docs/Preview_20261127/sf2_01_drive.png` 等 4 张 | 最终实渲对比图（驾驶/抬头/侧看/前方） |

### 12.3 关键约束（改几何前必读）
1. **VR 主相机 far = 1000 m**：天空环中心放 Blender `(x,y,z)` 的 `z=175..500`，导出到 Unity 高度 = z；最远环距出生点约 1863 m（超出远裁剪，会被裁掉但雾里看不出）。近处环最低点 y=112，远高于路面，不会挡路。
2. **石柱离中心线 >= 55 m**，并避开五个环脚 92 m 内；高处/远处柱更高更粗，离路 <95 m 的柱子 `h *= 0.55` 防挡视线。
3. 两组节点**无碰撞体、关阴影投射**（`shadowCastingMode.Off`），装配脚本里双保险销毁任何 Collider。
4. 材质复用 `M_RingStone`（世界空间三平面，不需要 UV）——FBX 无 UV 也能上材质。
5. **石柱底部基准 `GROUND_Z = 0.0`**（`build_stone_forest.py` 第 32 行，`zz = GROUND_Z + h*u`）：2026-11-27 16:55 按用户要求从 -33 抬到原点。此前底部埋在 y=-36.8（贴旧 `Preview_Ground` 平面 y=-33），现在抬到 y≈-1（噪声侵蚀下探 1 m）。天空环不受影响，最低仍是 y=112+。

### 12.4 装配脚本（可重跑，幂等）
`Tools/tmp/install_stoneforest.cs`：强制重导两个 FBX → 实例化 → 挂材质 → 关阴影 → 销碰撞 → 存场景。
`Tools/tmp/apply_sky.cs`：建/更新 `M_ColdSky` 并设为 `RenderSettings.skybox`。

### 12.5 踩坑（会浪费几小时那种）
1. **离屏渲染脚本会污染场景**：`stoneforest_shot.cs` 里 `new GameObject("__ShotCam")` + `DestroyImmediate` 后保存，把场景里两个 prefab 实例的 `m_LocalPosition.y` 从 0 改成了 30 / 65，导致车在 Play 模式持续下落（y→-1347）。**修法**：从干净基线场景重新装配，别在跑过离屏脚本的场景上继续改。现象：基线车稳定 y=9.21/vy=0，污染场景 y=6.9/vy=-7 并持续掉。
2. **每次 `EditorSceneManager.SaveScene` 会把 HUD 的 7 处 `m_SizeDelta` 规范成 0**（61.4/35.73/39.07/32.34/34.8...）。这是 HUD 红线，装配后要用脚本把场景文件第 750/770/798/842/878/906/934 行的 `value` 改回基线值。**最终场景头部与基线唯一差异是天空盒 GUID**（预期）。
3. FBX 导入报一堆 "polygon self-intersecting discarded"：噪声扰动让顶盖 n-gon 不共面，每个网格丢 1–2 个面，不影响主体，可忽略。
4. 天空环最低点必须 `> 路面 70 m`，脚本里有 `__too low` 打印检查（Sky_15 曾触发）。

### 12.6 验证（2026-11-27 16:50）
- Play 模式干净重开场景：车稳定 `y=9.21, vy=0.00`，与基线完全一致 → 赛道未受影响。
- 场景三角面 259,768 → **344,794**（+85,026）。
- 远景碰撞体数量 = 0。
- 最终场景头部与基线 diff 仅 1 行（天空盒 GUID）。

### 12.6b 石柱抬到原点（2026-11-27 16:55）
用户反馈"建筑好多在 y 负半轴，底部升起在原点好一些"。改 `build_stone_forest.py` 的 `GROUND_Z: -33 → 0` 并去掉 `-3` 埋深偏移 → 重生成 FBX → 重导装配。
- 石柱世界 y 从 **-36.8 .. 85.8** 变为 **-1.0 .. 122.5**（底部落在原点，顶部相应抬高 33 m）。
- 天空环完全不变（仍在 y=112 以上）。
- Play 实测车稳定 `y=9.22, vy=0.04`，HUD 红线值全部保持基线，场景无 `value:30/65` 污染。
- 备份：`Docs/Backup_20261127_StoneForest/before_groundzero.unity`；新图覆盖 `sf2_01_drive.png` 等。

### 12.6c 赛道+环+车/相机整体抬升 +40.8 m（2026-11-27 17:05）
用户要求"赛道抬起，圈住赛道的圆环随赛道抬起"。方案确认：**只抬赛道/环/车/相机，石柱与天空环不动**。
- 抬升量 = 40.8（赛道 mesh 原最低 -40.8 → 0）。
- 平移的 17 个根节点：`Track_2500_Greybox`、`RingGates`、`Player Car`、`AI Car 1/2/3`、`XR Origin`（含主相机）、`AIZoneTrigger (1..6)`、`Reflection Probe`、`GroundDetection`、`Desktop Camera`、`Desktop Cockpit Camera`。脚本 `Tools/tmp/lift_track_v2.cs`（遍历根节点匹配名字，`GameObject.Find` 对带空格/括号名字会失败）。
- **不动**：`StoneForest_Pillars`（底部 y≈-1）、`SkyRings`（113+）、`Preview_Ground`（y=-33）。
- 抬后：赛道 mesh y=0..75.4，环 y=-12.7..296.2，车 y=50.33，主相机 y=54.43。
- Play 实测车稳定 `y=50.02, vy=0.00`（= 原 9.22+40.8），无场景污染，HUD 红线值保持。
- 备份：`Docs/Backup_20261127_StoneForest/before_tracklift.unity`。
- 坑：`GameObject.Find("AI Car 1")` 等在 Edit 脚本里返回 null（名字带空格/括号），必须遍历 `GetRootGameObjects()` 匹配。

### 12.6d 桌面默认切到第一人称（2026-11-27 17:12）
用户要运行时第一视角。`XrViewDirector`（`Assets/_Game/Scripts/View/XrViewDirector.cs`）的 `[SerializeField] bool desktopCockpit` 场景值 `false → true`，`Start()->Apply()` 直接生效。不碰脚本源码、不碰 `RacingSettings`。
- 运行键：`V` 切追尾/座舱，`O` 强制桌面渲染（有头显时）。
- Play 实测：`desktopCockpit=True, XrActive=False, ActiveCamera=Desktop Cockpit Camera`，追尾相机 disabled、座舱相机 enabled。
- 备份：`Docs/Backup_20261127_StoneForest/before_cockpit.unity`。脚本 `Tools/tmp/set_cockpit.cs`。

### 12.6e 座舱相机"跑到后座"根因与修复（2026-11-27 17:35）
**现象**：切第一人称后开车，视角随车速慢慢往后，最终固定在驾驶座后方看到前排头枕/靠背。

**根因（已证实）**：`Assets/_Game/Scripts/View/DesktopCockpitCamera.cs` 的 `LateUpdate()` 对**世界坐标**做指数平滑：
`blend = 1 - exp(-followSharpness * dt)`，场景值 `followSharpness = 25` → 时间常数 **τ = 40 ms**。
对匀速运动的目标，一阶平滑的稳态误差恒等于 **v · τ = 车速 ÷ 25**，与车型、换车（C 键）无关。
132 km/h（36.7 m/s）时相机稳定落在座位**后方 1.39 m** —— 正好是后排。

**实证**（`Tools/tmp/lag_isolated.cs`：建临时 GO + 挂同一个 `DesktopCockpitCamera` 组件，不碰真车）：

| 速度 | sharpness=25 实测滞后 | 理论 v·τ | sharpness=500 实测 |
|---|---|---|---|
| 36 km/h | 0.377 m | 0.400 | 0.005 m |
| 72 km/h | 0.763 m | 0.800 | 0.011 m |
| 108 km/h | 1.133 m | 1.200 | 0.016 m |
| 132 km/h | **1.391 m** | 1.468 | **0.027 m** |

**修复**：场景 `Desktop Cockpit Camera` 上 `followSharpness: 25 → 500`（τ=2 ms），只改一个序列化浮点。
- 脚本：`Tools/tmp/set_followsharpness.cs`（`SerializedObject` 改私有序列化字段 + `SaveOpenScenes`）。
- 运行时校验：`followSharpness=500`，静止时 cam→seat = 0.000 m，132 km/h 预测滞后 0.073 m（实测 0.027 m）。
- **没改**脚本源码、车辆 prefab、HUD。备份 `before_followsharpness.unity`。

**两个诊断坑（别再踩）**
1. **不能用覆写 `rb.velocity` 的方式测真实车速下的相机**：这台车是轮式车辆，直接覆写速度会让车失稳俯冲（车头 -23°）并撞停，30 m/s 以上数据全废。必须用隔离实验（临时 GO + 同组件）。
2. 之前 "target 短暂指向 AI Car 1" 是**探针 bug**：`GameObject.Find`/遍历会先命中 inactive 的 AI Car 同名节点。直接读 `cam.GetComponent<DesktopCockpitCamera>().Target` 才是真值，一直是玩家车。

**未验证**：真实高速驾驶的手感（不碰输入红线就没法自己开）。若 500 后觉得车身抖动/侧倾传导过硬，往下调到 150~250 折中。

### 12.6f 石面质感根治：真实岩石贴图 + 三平面 PBR（2026-11-27 18:20）
用户要求"石柱近景偏软，根治上真实岩石贴图"。

**结论先说：真正的"海绵感"主犯是石环，不是石柱。** `M_RingStone`（`MegaStone` shader）靠程序化噪声出凹凸，中频噪声在 7 m 尺度上鼓出一堆圆包，远看像气泡纸/触手。石柱只是次要。

**做法**
- 新 shader `StoneForest/Shaders/StonePBR.shader`（`VRRacing/StonePBR`）：世界空间三平面投影，不需要 UV/切线。
  - 反照率双尺度：基频 `_TileBase` + 细节亮度倍频 `_TileDetail`（打破平铺）
  - 法线：真实法线贴图三平面 + Whiteout blend，按世界法线重建切线基
  - 冷灰统一：贴图本身是暖棕，用亮度映射 `_BaseColor*(0.35+lum*1.85)` 拉回冷灰青
  - 保留大尺度色块变化（`FBm2`）、轻层理、朝上落尘、暗缝自遮蔽
  - 每像素 9 次采样（6 albedo + 3 normal），比原程序化版本 ALU 更省
- 贴图：Poly Haven **Rock Face 03**（CC0），2K，来源见 `Docs/Feasibility/StoneTextures/SOURCE.md`
  - `T_RockFace03_Albedo.jpg`（sRGB，2048，BC7）
  - `T_RockFace03_Normal.jpg`（**Default 类型 + sRGB off**，线性直读 `*2-1` 解码）
  - 故意不走 NormalMap 类型：避免 DXT5nm/RGB 解包约定不一致导致法线错乱
- 材质
  - `M_StoneRock` / `M_StoneMoss`（石柱 157 + 青苔 53）
  - `M_RingStone` **就地升级**到新 shader → 5 个穿行环 + 17 个天空环一次生效
  - 亮度对齐：石柱 `_BaseColor≈0.435/0.470/0.495`、`_Brightness 0.95`，与石环一致

**验证**
- 重载场景后材质持久：pillars rock=157 / moss=53 / other=0，ring shader=`VRRacing/StonePBR`
- Play 车辆 `y=50.02, vy=0.08`，与改动前一致
- HUD 7 处 `m_SizeDelta` 保存时又被规范化，已按 `before_rockpbr.unity` 恢复
- 备份 `before_rockpbr.unity`；脚本 `apply_rock_pbr.cs` / `apply_ring_pbr.cs` / `tune_pillar_mat.cs`

**留下的问题（不是贴图能解决的）**：石柱轮廓像"一摞鼓起来的石饼"。
原因在 `build_stone_forest.py` 的 `rr *= 0.86 + 0.24 * sin(u*5π + phase)`——5 个波瓣的半径调制，配合 9 环，形成规则鼓包堆叠。要根治得改几何：环数提到 14~18、把正弦换成逐环随机的不规则扰动、只在 2~3 处做断口，而不是每环都鼓。

**坑**：`exec_editor_script` 会强制退出 Play；改材质后必须 `SaveOpenScenes` 否则材质赋值只在内存里（本次差点丢掉），保存后仍要复查 HUD 7 个值。

### 12.6g 补"圆柱形石柱"——石林柱型重做（2026-11-27 18:40）
用户指着 `Docs/Preview_20261127/Keep_the_existing_scene_from_t_2026-11-27T08-32-30.png`（AI 参考图）说："图中的一些圆柱形的柱子在现在的场景里没有做出来。"

**诊断**：旧的 `make_pillar` 半径被 `0.86 + 0.24*sin(u*5π)` 调制、只有 9 环、顶环再 `*0.58` 收窄，做出来是"一摞鼓起来的石饼"，顶上一收就成了獠牙状，**根本没有圆柱**。参考图里撑起石林观感的是直径沿高度几乎不变的细长直筒柱（高宽比 3.5~9）+ 少量古典凹槽柱。

**改法**（`Docs/Feasibility/StoneForest/build_stone_forest.py`）
- 新函数 `make_column(name, cx, cy, z0, z1, rad, style, tilt, phase, seed)`，四种 style：
  - `plain`  直筒圆柱（主力 58%）：sides 12~15、rings 11~15、taper 5~17%、逐环平滑随机游走抖动 ±3%、竖向风化条纹（相位只跟角度走，沿高度连续 → 竖直的沟）
  - `fluted` 古典凹槽柱：32 边 + 13/15/17 道凹槽（`cos(flutes*a)` 径向调制），柱头/柱础外扩；**8 根，均匀分布全圈、靠路摆放（46~62 m）**
  - `blocky` 沉积层理柱（中景，横向台阶）
  - `stump`  断桩/矮岩块（压边，保留原粗石块观感）
- 柱顶分 3~5 段台阶模拟崩口，42% 概率平切顶（参考图里那种被削平的柱头）
- 顶盖/底盖改成 **fan 三角扇**：噪声扰动后 n-gon 不共面，Unity 会丢自交面（旧 FBX 那堆 "polygon self-intersecting discarded"）
- `GROUND_Z: 0 → -33.5`：柱脚落回 y=-33 的地面平面。**0 会让柱子悬空 33 m**（这是 12.6b 抬底到原点时留下的副作用，本轮顺手修掉）
- 柱顶高度改为**按局部路面高度算**：`z1 = road_z + hz`（`road_z` 取中心线该站点的 Blender z = Unity y），所以柱子始终高出路面一个受控的量，不会被路面起伏甩掉
- 数量 210 → **380**，其中 66% 落在近路带 46~130 m，34% 远带 130~430 m；10% 的 plain 是 150~205 m 高的"地标柱"
- 防重叠：`site_ok()` 用已放置列表做半径和 1.45 倍 +7 m 的间距检查
- 离中心线最小 44 m（hero 柱）/ 45 m（主体），环脚 92 m 内仍然避开

**结果**：`stone_pillars.fbx` 380 objects / 55,712 quads → Unity 102,066 tris；moss 95 根 / rock 285 根；collider 0；阴影投射关。

**验证**
- Play 实测车 `y=50.01, vel=0`（与基线 50.02 一致）→ 赛道物理未受影响
- 场景 diff 只涉及 3 个 guid：`stone_pillars.fbx` / `M_StoneRock` / `M_StoneMoss`，其余对象零改动
- HUD 7 处 `m_SizeDelta` 与备份完全一致（这次 SaveScene 没有触发规范化）
- 备份：`Docs/Backup_20261127_StoneForest/before_columns.unity`

**遗留（下一轮要先定）**
1. **竖直落差**：地面平面 `Preview_Ground` 在 y=-33，路面在 y=4.3~74.4。柱脚站在 -33 上、路面高出 40~85 m，所以车手视角是"高架桥穿过石柱林"。柱脚基本被护栏挡住还行，但远处地平线是一条"海面"似的横带。要么给赛道加一条跟随中心线的地面台地，要么接受高架观感。
2. **雾太淡**：`fogDensity=0.0004`（Exp²），600 m 处才 69% 透光，近处的"海面"边界很清楚。项目主题写的是"冷灰青浓雾"。实测 `0.0011/0.0018` 两档：0.0018 时远处柱影渐隐、地平线变软，近处不受影响（`Tools/tmp/shot_fog.cs` 可重跑，只改内存不落盘）。要动雾再问用户。
3. 石柱近景仍偏"润/塑料"（`_SmoothnessMax 0.15` + 三平面混合）。可压低 smoothness、提法线强度。

### 12.6h 石柱"雕刻感"（2026-11-27 18:55）
用户："石柱的纹理我觉得太普通了，有点雕刻啥的更好。"
上一轮只做到"风化天然岩"，缺"人工加工过的石构件"的味道。分两层加：

**几何（`build_stone_forest.py`）**
- **凹槽柱（fluted）占比 8 根 → 22%**：24 边、12 道凹槽、17 环；`z1` 只做 45~115 m 高的，矮了看不出雕刻
- **柱头 / 柱础**：`cap = min(rad*0.14, 1.5)`、`neck = min(rad*0.07, 0.7)`，**必须用绝对尺寸**——先前按比例（`rr *= 1.26`）在 100 m 高的柱子上放了 7 m 的喇叭口，整排柱子变蘑菇
- 柱头/柱础区把噪声侵蚀 `amp *= 0.35`，保住硬棱
- **石鼓分截**：每根柱子按 3~5 截给不同直径（`drum_r`，plain ±4.5% / fluted ±2.2%），轮廓上能看出"一截一截砌起来"

**Shader（`StonePBR.shader` 新增砌块错缝系统）**
- `_CourseH` 层高（米，世界 Y）/ `_CourseTint` 每层色差 / `_CourseAO` 缝口压暗 / `_CourseBevel` 缝口倒角法线 / `_CourseFadeNear..Far` 距离淡出
- 缝宽只占层高 4%（`CourseFace` 用 `smoothstep(0,0.02)`），否则是"画上去的软带"
- 每层高度再叠一层 hash 抖动（`±0.28 * 层高`），层线不等距平行，避免一眼假
- 下沿压得比上沿重（`lerp(1.15, 0.85, frac)`），模拟上层压出来的阴影
- 距离 80 m 内全强度、400 m 淡出为 0 —— 防远处摩尔纹
- `_BlendSharpness` 6 → **2.2**、`_SmoothnessMax` 0.15 → **0.08**：三平面接缝从"方形拼块"变柔和，整体也不再"湿漉漉发亮"

**参数落点**：`M_StoneRock` / `M_StoneMoss` 层高 4.0 m；**`M_RingStone` 的砌缝关掉**（`_CourseTint/_CourseAO/_CourseBevel = 0`）——环是斜的，横向世界 Y 层线会和环向咬合打架，要开另说。

**代价**：石柱 31k → **142,618 tris**（fluted 一根 ~770 tris）。~~编辑器 Play 里实测 ~32 fps~~ —— 这个数字是误读，实测见 §12.6i（231 fps）。VR 掉帧就先降 fluted 比例（`style` 里 0.64 那个阈值）。

**验证**：Play 车 `y=50.01 / vel=0` 与基线一致；collider=0；HUD 21 处 `m_SizeDelta` 与 `before_columns.unity` 完全一致；场景 diff 仍只涉及石柱 FBX + 两个材质。

**已知缺陷（已修）**：三平面投影在柱面 45° 方向有"竖条状接缝"。→ 2026-11-27 20:50 用**柱面投影 + `PillarCylinderUV` 逐根写柱心（MPB）**根治，见 §12.6l。

### 12.6i 石柱浮雕带（2026-11-27 19:40）

用户："浮雕带先做一版，密度按能跑 32fps 来。"

**先纠正一个数据**：§12.6h 里写的"编辑器 Play ~32 fps"是误读。实测 `Time.frameCount` 跨 11.1 s 差分（`Tools/tmp/fps_mark.cs`）为 **231 fps**，`Time.smoothDeltaTime` 瞬时值一直 250 左右。所以面数并不是当前瓶颈，32 fps 这条限制实际非常宽松。

**只有 `fluted`（被加工过的石柱）才有浮雕带**，`plain` 保持天然风化岩，靠风格区分两种"石"。

几何（`build_stone_forest.py` 里的 `make_column(..., bands=[(带心高度, 半高), ...])`）
- 一圈凸出箍带 + 一圈齿饰（dentil）。齿饰是**真几何块**（6 面 box），不靠贴图
- 箍带剖面 7 环（`prof`）：底沿陡坎 → 立面 → 顶沿收坡。**顶坡要陡、面积要小**，朝上的面吃满主光会白得像积雪
- 齿饰 16 颗/圈，卡在箍带上只凸出 `rad*0.030~0.045`（浅浮雕），随机崩掉 ~12%
- **崩口**：每圈随机 15% 的角向段整段塌到 `kr*0.10`，且该段不长齿——不然一圈箍带看着像勒了个铁圈
- 带高 `hb = clamp(rad*0.20, 0.8, 2.2)`，按半径比例定，细柱细带
- 带宽 165 条：hero 柱 3 条（`0.14/0.42/0.70 * hz`）、近带 fluted 2 条（`0.20/0.55`）、远带 1 条（`0.34`）。**高度按"该柱自身路面的 `hz`"算**，不是按柱高——柱脚埋在 y=-33.5，按柱高算会全跑到地下

坐标陷阱：FBX 节点全在原点、几何世界坐标烘焙，`transform.position` 恒为 `(0,0,0)`。取柱心只能 `t.TransformPoint(mesh.bounds.center)`。`band.txt` 侧车文件就是为此写的。

**踩过的坑**
1. **箍带是个开口筒**，`bmesh.ops.recalc_face_normals` 会把它 orient 成朝里 → 光照一块黑一块亮。修法：上下沿各封一个扇面（都在柱身内部，看不见），让它变成闭合壳体。柱身上加了自检（法线朝里的面 > 8 个就 `[warn]`），现在报出来的都是齿块背面（本来就朝里，正常）。
2. **朝上的窄台沿白得像积雪**。先试 `inputData.bakedGI *= lerp(1, 0.3, n.y)`——**渲染结果字节完全没变**，说明这批材质的环境光（`SampleSH`）贡献接近于零，亮度全来自主光。所以这条路不通，最终靠**几何**解决：顶坡做陡、面积压小。另外 shader 里本来就有 `_DustAmount` 在压朝上的面，不用再加一层。
3. 用 `half4 color = half4(1,0,0,1)` 打红验证过 shader 改动确实会生效（改完必须 `AssetDatabase.ImportAsset(..., ForceUpdate)`，否则编辑器可能还用着旧的编译结果）。

**代价**：石柱 142,618 → **240,818 tris**（+69%，平均一条带 ~450 tris）。Play 实测车 `y=50.01 / vel=0`、collider=0、**231 fps**（11.1 s 帧数差分）。

**验证**：HUD 21 处 `m_SizeDelta` 与 `before_relief.unity` 完全一致；场景 diff 只涉及 3 个 guid（石柱 FBX + `M_StoneRock` + `M_StoneMoss`），无新增/删除对象。备份 `Docs/Backup_20261127_StoneForest/before_relief.unity`。

### 12.6j 海面（2026-11-27 19:45）

用户："地基太空了，我在考虑要不要弄成海淹没石柱" → 出原型三档水位对比 → 用户选"第一张"（水位 y=2、雾 0.0012）。

**硬约束**：路面高度 **4.3 ~ 74.4 m**（28.7% 的路面 > 60 m，只有 0.7% 在 5 m 以下）。水面只要高过 4.3 就有 17% 以上赛道泡水里，所以水位**最高只能到 y≈2**；此时最低那一段（约 `(70.5, 4.3, 256)`）水离路缘只有 **2.3 m**，效果最好。

**资产**
- `Distant/Shaders/SeaWater.shader`：深海色 + 菲涅尔天空反射 + 五层正弦涌浪解析法线（90/41/19/8.5/3.7 m）+ 太阳镜面高光 + 涌浪高度带来的明暗起伏
- `Distant/Materials/M_SeaWater.mat`：`_DeepColor (0.055,0.066,0.072)`、`_ShallowColor (0.135,0.155,0.162)`、`_SkyColor (0.620,0.675,0.695)`、`_RippleStrength 0.55`、`_GlintPow 120`、`_GlintStrength 1.1`、`_HorizonFade 2500`
- 场景对象 `Sea_Surface`：单个四边形，scale `7000×7000`（=14000 m）、`pos=(0,2,0)`、`rot=(90,0,0)`、无 Collider、`shadowCastingMode Off`、light/reflection probe 都关

**雾**：`fogDensity 0.0004 → 0.0012`（`m_FogDensity` 在场景 YAML 第 22 行）。淡雾时海面远端会露出一条生硬的截止边。这是**全局改动**，整场都比之前浓。

**踩的两个坑（都很隐蔽）**
1. **水面从头到尾没渲染过**。手搓的大四边形 `triangles = {0,1,2, 0,2,3}` 算出法线朝 +Z，再绕 X +90° 就成了**朝下**，被背面剔除。症状是：三档水位的图**字节完全相同**——当时误以为看到的是水，其实是 y=-33 的 `Preview_Ground`。修法：绕序改 `{0,2,1, 0,3,2}` + shader 里 `Cull Off`（水面可能从上下两侧被看到）。**以后凡是"改了参数图没变"，先比 md5。**
2. **整片海糊成一片灰白**。四边形只有 4 个顶点，`ComputeFogFactor(positionCS.z)` 在顶点算完再插值，等于把几公里的雾抹到脚下。改成片元里 `ComputeFogFactorZ0ToFar(distance(p, GetCameraPositionWS()))`。用把 `_DeepColor/_ShallowColor/_SkyColor` 全设成纯红的方式确认过那块面就是水。

**效果边界（要提前知道）**：赛道是高架的，大部分段落水在 20~70 m 之下，**外侧土坡会挡住近处俯视视线**，所以车手视角看到的多是中景一片暗色水面，不是"贴海飞行"。只有最低那一段能做出第一张的效果。想更"被淹"只有一条路：把那 27% 的低路段整体抬到 20 m 以上，水面才能提到 15 m 左右——这要动 `Track_2500_Greybox`，属于红线。

**验证**：Play 车 `y=50.01 / vel=0`、225 fps（基线 231，海面开销在噪声内）；场景 diff 只有 1 行删除（`m_FogDensity`）+ 292 行新增（`Sea_Surface` 的 GO/Mesh/Renderer/Transform）；HUD 21 处 `m_SizeDelta` 与 `before_sea.unity` 完全一致。备份 `Docs/Backup_20261127_StoneForest/before_sea.unity`。

### 12.6k 天空环沿赛道重分布（2026-11-27 20:10）

**动机**：用户明确"性能不用在意，是在电脑上"。重新看参考图后判断——当前最大形态缺口是天空环：17 个环的中心几乎全在车的侧后方（旧 LAYOUT 的 Blender y=520..1800，而车在 Unity `(-320,50,-65)` 朝 `-x -z`），**起跑视廊抬头几乎是空的**。先做不进场景的三档原型（`Tools/tmp/sky_proto.cs` / `sky_proto2.cs`，18/36/54 个环），对比图 `sky2_b/c/d_up_v1.png`。用户选 **18 档·重分布**（36/54 档远景被浓雾洗成灰白、层次糊掉）。

**根因不是密度不够，是分布错位**：旧场景的 `SkyRings` 根节点还挂着 `pos=(377,0,996)` 的补偿偏移，把整组环推离了赛道。

**做法**
- 用 `Tools/tmp/probe_centerline18.cs` 从真实 `Road_Deck` 网格做三角形邻接 BFS + 弧长遍历，从车所在点起沿赛道取 18 个等距点（全长实测 2440 m；注意 z 分桶平均会把往返两条路混在一起，不能用来布线）。
- 6 组锚点（索引 0/3/6/9/12/15）× 每组 3 环：沿前向推进 `j*55 m`、横向 `±75 m`、高度 `235 + j*30 + (组%2)*18 m`；半径 100~165、sweep 330~356°、厚 20~31。写成 `build_stone_forest.py` 的新 `LAYOUT`（已标注换算式 `Blender(x,y,z)=(-Ux,-Uz,Uy)`）。
- Blender 重导：`EXPORT=1 ... -P build_stone_forest.py`。**只把新 `sky_rings.fbx` 复制进 Assets**——重跑脚本也会写出 `stone_pillars.fbx`，且其内容与 Assets 里现有版本 md5 不同（浮雕带 149 vs 165，脚本/产物历史漂移），**绝不能覆盖石柱**（红线）。
- `Tools/tmp/install_sky_only.cs`：**只重装 SkyRings**（不能跑 `install_stoneforest.cs`，那会连石柱一起重导并保存），强制重导 FBX、根节点归零、挂 `M_RingStone`、关阴影/收阴影、销 collider、存场景。

**验证**
- 18 环，根节点 `(0,0,0)`，0 collider，全关阴影；mesh 世界中心 y=249~391，最低点 y=82（该处路面 y≈10，净空 70 m+）。
- 场景总计 528,313 → **531,495 tris**（天空环 54,059→57,241）；石柱 240,818 tris 未变。
- Play 稳定态车 `y=50.01 / vel=0`（与基线完全一致）；HUD 9 行 `m_SizeDelta` 与备份逐字一致（这次 SaveScene 没有规范化）。
- 场景 diff 88 行，**全部是 SkyRings 子树**（Prefab 实例 ID、根偏移归零、m_ReceiveShadows、材质引用），无赛道/车辆/HUD 改动。
- 图：`Docs/Preview_20261127/sky_final_up_v2.png`（抬头）、`sky_final_fwd_v2.png`（平视）、`sky2_b/c/d_up_v1.png`（三档原型）。
- 备份：`Docs/Backup_20261127_SkyDensify/before_sky_proto.unity`、`sky_rings_old.fbx`、`build_stone_forest_before.py`。

**遗留**：抬头已有大环交叠，但离参考图"几十个环铺满天空"仍有距离；18 档是用户选定的平衡点（再加会糊）。平视看不到天空环是设计使然（环在 250~390 m 高），不是 bug。

### 12.6l 柱面 45° 竖条接缝根治：柱面投影（2026-11-27 20:50）

**现象**：柱身近看有一条竖直硬边，两侧一半发亮发糊、一半细节锐利，正好压在棱柱的折面上。

**根因（有图有数据，不是猜）**
1. 每根柱子是一个**少面数棱柱**，法线逐面平（`Pillar_109`：3047 顶点 / 1836 三角形的比例说明面之间几乎不共享顶点）。
2. `TriBlend` 用 `pow(|n|, 6)` 算权重，而 n 逐面恒定 → **权重沿柱身是分段常数**。诊断图 `seam_diag_m1_weights45_v1.png` 里能看到几条硬边色带毫无过渡（洋红=X/Z 各半、纯红=X 独大、蓝紫=Z 独大）。
3. 三平面里总有一路投影对当前折面是**斜掠近退化**的：`seam_diag_m2_xonly45_v1.png`（只 X 投影）右侧被拉成长条，`seam_diag_m3_zonly45_v1.png`（只 Z）左侧被拉成长条。相邻折面一边用 100% 好的投影、一边混进 25~50% 的拉伸糊影，亮度差被硬边切断 → 就是那条竖线。

**排除过的方案**
- 锐度 6 → 16（`candC_sharp45_v1.png`）：完全无效。45° 处 `pow(0.707,16)` 两路仍相等，归一化后还是 50/50。
- 按面法线对齐的切平面投影（`candB_align45_v1.png`）：折面处仍有明暗突变，因为每个面各自投影、贴图内容与亮度都不同。
- 统一 mip（`seam_diag_m4_unified45_v1.png`）：只能缓解 mip 不一致，治不了"斜掠退化"。

**做法**
- `StonePBR.shader` 加柱面投影分支：`u = 方位角 × 半径`、`v = 世界 y`，绕柱轴连续，折面之间不再有投影切换；法线用 `(T, cross(n,T), n)` 切线基重建；柱顶（`b.y` 高）仍混入 Y 平面投影。开关是 `_PillarCenter.w`（半径），**≤0.05 自动退回原三平面**，所以共用本 shader 的环门 `M_RingStone` 完全不受影响。
- 新增 `Assets/_Game/Environment/NewTrack/StoneForest/Scripts/PillarCylinderUV.cs`：`[ExecuteAlways]`，从 `mesh.bounds` 算轴心与半径，用 MaterialPropertyBlock 逐根写入（不产生 380 个材质实例）。
- 接缝方位：安装脚本按"离赛道最远的一侧"逐根写 `seamAngleDeg`，从路面看不到环绕接缝。
- 安装：`Tools/tmp/install_pillar_cyl.cs`（380 根，`added=380 failed=0`）。注意：脚本第一次跑必然报 `COMPONENT TYPE NOT FOUND`（Unity 还没编译完），**再跑一次**即可。

**验证**
- 8 m 极近景 / 26 m 中景 / 驾驶视角全部无竖条、无拉伸条纹、无贴图错位（`seam_final_close075_v4.png`、`seam_after_az090_v2.png`、`seam_final_drive_v4.png`）。
- 亮度无回归：同机位平均亮度 before 0.3 / after 0.3（26 m 中景两侧均 0.4）。
- 石柱 240,818 tris、天空环 57,241 tris **均未变**（纯着色改动）；Play 稳定态车 `y=50.01 / vel=0`。
- HUD 9 行 `m_SizeDelta` 与备份逐字一致。
- 场景 diff 7982 行，新增组件 **380 个、全部同一个脚本 guid**（`9d5c8a57…`），无赛道/车辆/HUD/环门改动。
- 备份：`Docs/Backup_20261127_SeamFix/before_seam.unity`、`StonePBR_before.shader`。诊断 shader 已移出 Assets → `Docs/Feasibility/StoneForest/Prototype/StonePBR_Diag.shader`（要复用得先拷回 Assets）。

**代价 / 遗留**
- 380 个渲染器带 MPB，**这 380 个 draw call 不再走 SRP Batcher**（用户已定本阶段不约束性能）。
- 每根柱子仍有**一条**环绕贴图接缝，落在背对赛道侧；从别的方位（比如赛道另一段回望）理论上可能看到，目前未观察到。
- 半径用包围盒水平半轴均值近似，粗柱/板状柱的纹理密度会有几个百分点偏差。

### 12.6m 赛道延长 · 入口段设计（2026-11-27 21:40，**只有设计，场景一行未动**）

**用户决策**：现有 2,440 m 只是「一个阶段」，**两头各自接新赛道**；不要用短段封闭 PORT_A↔PORT_B 的 139.5 m 缺口。先做 **PORT_A（入口）** 这一头。入口段必须**由高到低、从上往下**，石林**循序渐进**地出现；走线可以更曲折盘旋，但**必须单调下坡**。

**结果**：一条 **1,786 m 盘旋下降入场段**，`y 143.3 → 51.4`（落差 92 m），从北面高处顺时针转 **−348°**（近一整圈）下来，末端 500 m 直道正对 PORT_A 切线切入石林。全线可驾驶 **4,226 m**。

| 指标 | 值 |
|---|---|
| 最小弯半径 | **134 m**（既有段 96.5） |
| 纵坡 | **3.60% ~ 7.60%**，单调下降逐点校验为是 |
| 与既有赛道净距 | **35.9 m**（距 PORT_B 断头口 38.6 m，高差 0.8 m；见 DESIGN_NOTES 的说明） |
| 自交 | 1 处，垂直净空 **51 m**（既有段自交 33~58 m，同风格） |
| 石柱需后移 | **12 根**（未做，需用户点头） |
| 设计车速 | 直道 158 km/h，最慢弯 99 km/h |
| 新端口 | `(176.8, 143.3, 524.7)`，纵坡 −3.60% |

**方法（关键，别再走弯路）**：v1 用 Catmull-Rom 穿手调控制点 → 末端靠平滑硬掰向端口切线，结果挤出 **R=31 m 假急弯**、且擦过 PORT_B 只剩 8 m 净距（桥面重叠）。v2 改为**按路段拼骨**：直线 / 定圆弧 / clothoid 逐段积分。
- **总扫角 Δ 先定**，起点朝向由 `TH_T − Δ` 反解 → 末端切线天然等于 PORT_A 切线，不靠残差补角；
- 位置只剩平移一个自由度，平移起点 = 平移终点，2~3 次精确收敛。

**产物**（`Docs/Design/TrackExt/`）：`design_entry.py`（设计+校核+出图）、`design_entry_sheet.png`、`design_entry_3d.png`、`design_entry.json`（1.5 m 采样路径）、`scan_entry.py`（参数扫描）、`DESIGN_NOTES.md`（完整记录）。

~~**⚠️ 未解决**：脚本报「6 个采样点落在某个天空环的半径球面上（误差<0.1 m）」。~~ → **已证伪，是半径/直径用混了，见 §12.6n**。新段与 18 个天空环的 AABB 全部不相交，可以放心建网格。

### 12.6o 入口段改「高起点 550 m + 末段穿柱绕行」（2026-11-27 22:40，**只有设计，场景一行未动**）

**用户两次追加**：① 起点要**比天空环还高**、从上面一路降下来；② 与入口相连的那一段**不要强求直**，遇到石柱绕开更有赛道感。

**v3（550 m 螺旋 + 802 m 直道）**：5,652 m，2.35 圈，落差 498.5 m，min R 203 m，但末段是直线切进去，**要移 8 根柱子**。

**v4（本轮定稿）**：末段 802 m 直道 → **826 m 连续弯**。

| | 纯直道 v3 | 穿柱绕行 v4 |
|---|---|---|
| 新段 / 全线 | 5,652 / 8,092 m | **5,656 / 8,096 m** |
| 末段形态 | 802 m 直线 | **826 m 连续弯** |
| 要移的柱子 | **8 根** | **4 根** |
| 最小弯半径 | ∞（直） | **89 m** |
| 与既有赛道净距 | 35.9 m | **49.1 m** |
| 天空环冲突 | 0 | 0 |

4 根要后移（世界坐标，均未执行）：`#10 (-182.6, 173.4)` 让 16.9 m、`#93 (-232.5, 134.3)` 让 18.3 m、`#119 (-245.2, 88.2)` 让 10.3 m、`#211 (-258.7, 53.2)` 让 6.1 m。

**⚠️ 必须知道的硬约束：末段做不成夸张的 slalom。** 把柱子和既有赛道都投到端口坐标系 `(u,v)` 后逐段算自由区间：`u=620` 只剩 `v ≤ -50` 与一条 6 m 宽的北缝；`u=660` 只剩 `v ≤ -68` 或 `v ∈ [-28,+13]`；而 R=90 m 在 40 m 里程内只允许 2.4 m 横向位移。**620→660 之间根本不存在 R≥90 的通路**，所以「来回穿」在几何上被否决，只能是「大半径缓绕 + 4 根让位」。

**方法（可复用，别再瞎调权重）**：
1. `weave_band.corridor_bands()` 先出**每个里程的自由横向区间**，这是判断「能不能绕」的唯一可靠依据；
2. 走线用**航向参数化** θ(u)（不是 v(u)）：`v=-∫_u^802 tanθ du` 使终点恒 v=0、`θ(802)=0` 使切线精确对齐，曲率 = dθ/ds 由相邻节点差约束，**构造上不可能出尖角**；
3. 优化是有限差分 + 自写 Adam（环境无 scipy）。**权重单独调容易产出假解**（曾给出 R=34 m 的「可跑」解），必须用走廊表交叉验证。

**产物**（`Docs/Design/TrackExt/`）：`design_h550_weave.py`（主）、`weave_band.py`（走廊 + 走线求解）、`sweep_weave.py`、`exp_weave.py`、`design_h550w_{sheet,weave,3d}.png`、`design_h550w.json`。详见 `DESIGN_NOTES.md` 的 v4 章。

### 12.6o2 拼接角 bug 修复 + 路面网格生成（2026-11-27 22:13，**场景仍未改**）

**发现真 bug**：`design_h550_weave.py` 把绕行段的**局部偏角**当世界航向角旋转螺旋，
s≈4,848（螺旋接绕行）处有 **70° 折角**；原 `analyse()` 用设计输入的 `kappa` 数组算半径，
从坐标微分校验漏掉，所以报告写 89 m 却看不出折角（实际该处 R=3 m）。

**修复**：按世界坐标微分取绕行段起点航向；`analyse()` 增加几何曲率校验
（`min_radius_input 89.0` vs `min_radius_geometric 89.4`，一致）。
整条螺旋镜像翻转，起点 **`(-579.1, 550, 1064.2)` → `(641.5, 550, 1043.4)`**；
其余指标不变：5,656 m、落差 498.5 m、环 0 冲突、需移柱 4 根、净距 12.6 m。

**路面网格已生成但没装进场景**：`Docs/Design/TrackExt/entry_h550w.fbx`
（`build_entry_mesh.py`，1,894 截面 / 3 m / 45,444 tris，6 对象：Deck/Body/Wall×2/Kerb×2），
断面完全复用 `build_greybox.py`（净宽 16~20 m、肩 1.0、板厚 1.2、墙 0.42×1.15、banking≤30°）。
`verify_entry_mesh.py` 验证导入后坐标与设计中心线吻合（max 11.0 m = 半宽+护栏）。
`entry_mesh_preview.png` 目视连续无断裂。

**坐标坑**：Blender 建模填 `(-X, Z, -Y)`；FBX 回读 `Unity=(-x, -z, y)`（验证脚本曾写反一次）。

**下一步需用户点头**：装场景（独立根对象，不动 `Track_2500_Greybox`）、移 4 根柱、
550 m 悬空段支撑、AI 航点。

### 12.6p 入口段装进场景（2026-11-27 22:35，**场景已改**）

**已做（全部在 `RaceTest_NewTrack_2500.unity`）**：

1. FBX `Assets/_Game/Environment/NewTrack/StoneForest/entry_h550w.fbx`（5,656 m / 45,444 tris / 6 子对象），
   实例化为根对象 `EntryApproach_550m`，位置/旋转/缩放全 identity（顶点已烘焙世界坐标）。
2. 材质换成现有 `M_Track_Concrete`（Deck/Body）、`M_Track_Rail`（两侧墙）、`M_Track_Kerb`（两侧路缘）。
3. **补碰撞体**：`Entry_Deck` → MeshCollider + layer 9；`Entry_Wall_L/R` → MeshCollider + layer 12。
   与既有 `Track_2500_Greybox` 的 Road_Deck(layer 9)/Guardrail(layer 12) 一致。
   ⚠️ **FBX 重导会重置 layer，重导后必须复查**。
4. 4 根石柱后移（世界 `position`，原为 0）：
   `#10 (20.34,0,-17.46)`、`#93 (-21.01,0,18.97)`、`#119 (14.85,0,-13.64)`、`#211 (11.90,0,-5.47)`。
   用 Unity 侧顶点遍历迭代求解，实测到路面净距 **9.1~10.0 m**（要求 ≥9）。

**校验**：世界 bounds y=45~551 / z=−40~1226 与设计吻合；HUD 9 个 `m_SizeDelta` 与备份逐字一致；
场景 diff 排除组件后仅 114 行（一个 PrefabInstance + 4 根柱位移），没碰赛道/车辆/HUD/环门。

**踩过的坑（重要）**：
- `build_entry_mesh.py` 的坐标转换原本写成 `Blender=(-X, Z, -Y)`，错。项目既定是 **Blender `(x,y,z)` → Unity `(-x,z,-y)`**，
  反解应为 `Blender=(-X, -Z, Y)`。而 `verify_entry_mesh.py` 当时用了互逆的错误公式，
  所以"验证通过"是假的。**必须以 Unity 侧 `Renderer.bounds` 实测为准**。
  修正后重新生成 FBX 才装场景。
- 移柱第一版用"柱心 − 路面整体包围盒中心"当方向 → 柱子被推向路内，净距 −9~−13 m；
  第二版用 JSON 精确方向 + need_shift 仍只有 −2 m；最终用 Unity 侧迭代试探 12 个方向 × 3 m 步进才达标。
- `exec_editor_script` 会强制切回 Edit Mode，所以**无法在 MCP 通道做 Play 实车验证**。

**未做**：550 m 悬空段支撑结构、AI 航点（场景本来就没有 AIPath 组件，非新段引入的缺口）、
新段 Play 实车试驾、逐帧帧率。

**产物**：`Docs/Backup_20261127_EntryInstall/`（场景+石柱 FBX 备份）、
`Docs/Design/TrackExt/{build_entry_mesh.py,verify_entry_mesh.py,render_entry_mesh.py,entry_h550w.fbx,entry_h550w_mesh.json,entry_mesh_preview.png}`。

### 12.6q 接入段路面「丝带翻折」修复（2026-11-27 22:43，**FBX 已换，场景未重存**）

**起因**：用户截图反馈新路面接入 PORT_A 处像丝带一样扭曲。

**根因（不是中心线问题）**：`build_entry_mesh.py` 用 `bank=atan(|k|v²/g)`、`alpha=-sign(k)·bank`，
绕行段末段曲率在 15 m 内从 `k=+0.0031` 翻到 `k=-0.0014`，
横坡 3 m 一截面地从 **−30° 硬翻到 +30°**（相邻截面 RIGHT 转角峰值 **13.49°/3m**，s=5631）。
另末段 `np.arange(0,s+3,3)` 多出一个 1.44 m 短截面，末端再跳 8.6°。

**修法（只改截面标架，中心线/柱位/端口全部不动）**：
1. 弧长采样改 `linspace(0, s_end, n)`，ds=2.9992 m 均匀，末点精确落 PORT_A；
2. 曲率高斯低通 σ=50 m **只用于横坡**；路宽仍按原始 k 算（16~20 m 不变，保住柱间净距）；
3. 横坡角再低通 σ=30 m 去掉 30° 限幅平台边缘；
4. 末端 200 m smoothstep 收敛到 PORT_A 既有赛道横坡 **+17.95°**
   （由 `Port_Interface_v0.2.md` 端口法向 `(-0.230511,0.216968,0.948573)` 在本项目坐标约定下反解）。

**结果**：相邻截面 RIGHT 峰值 **13.49° → 2.09°/3m**；末端横坡精确 17.95°；
`entry_h550w_v2.fbx` 已覆盖 `Assets/.../entry_h550w.fbx` 并 `ImportAsset(ForceUpdate)`。
Unity 侧核对：6 子网格 / 45,444 tris（Unity 三角化后 90,888）/ Deck layer 9 + Wall layer 12 碰撞体仍在 /
材质 Concrete/Rail/Kerb 正确 / 4 根让位柱位置未变。**场景文件未重新保存**（22:32 时间戳未变），HUD 红线无风险。

**产物**：`build_entry_mesh_v2.py`、`diag_twist.py`、`diag_port_bank.py`、`render_joint_compare.py`、
`entry_h550w_v2.fbx`、`entry_h550w_v2_mesh.json`、`{joint_v1,joint_v2}.png`、
`Docs/Preview_20261127/joint_v2_{wide,close,top}.png`；
原 v1 脚本与 FBX 备份在 `Docs/Backup_20261127_EntryInstall/v2/`。

### 12.6r 入场段贴图材质（2026-11-27 22:57，**场景已改并保存**）

**起因**：用户「修好后弄上贴图材质」。v2 网格**完全没有 UV**，且 Deck 错挂 `M_Track_Concrete`
（`_Markings=0`）→ shader 只能出纯色，既无沥青纹理也无中线/路缘。

**关键事实 —— `VRRacing/TrackSurface` shader 的 UV 契约（改网格必读）**：
- `UV0`（Unity `uv`）：顶/底面 `(横向米, 沿路米)`，侧面 `(沿路米, 垂直米)`；`_TileScale` 按米平铺。
- `UV1`（Unity `uv2`）：顶面 `(归一化横向 0..1, 沿路米)`；shader 靠它画**中线虚线**与**红白路缘**
  （只对 `normalWS.y > 0.55` 的朝上面生效）。侧面填 `(沿路米,0/1)` 无所谓。
- 规则来源：`Docs/Feasibility/TrackCenterline/Greybox/add_uv_and_export.py`。
- 材质映射（既有赛道实测）：`Road_Deck→M_Track_Asphalt`(_Markings=1)、`Ring_Body→M_Track_BodySide`、
  `Guardrail→M_Track_Rail`、`Kerb→M_Track_Kerb`(_KerbMode=1)。

**做法**：`build_entry_mesh_v3.py`（从 v2 复制，截面标架一字未动）在 `tube_object()` 里给每个 ribbon
写入两套 UV，拓扑规则（每截面 4 点、面 `i*4+k`）与原赛道完全相同。输出 `entry_h550w_v3.fbx`
覆盖 Assets 同名 FBX 并 ForceUpdate 重导。Unity 侧把 `Entry_Deck→M_Track_Asphalt`、
`Entry_Body→M_Track_BodySide`（Kerb/Wall 原本就对）。

**验证**：uv0/uv2 各 18944 顶点，UV1 顶面 0..1 / 沿路 0..5677 m；
`entry_v3_close.png` 近景确认沥青纹理 + 白虚线 + 红白路缘，与既有赛道同风格、接口无差异。
场景保存后 YAML diff 仅 2 处材质 GUID + 7 处 HUD 值（**恢复**为基线 61.4/35.73/39.07/32.34/34.8/61.4/35.73），
transform/碰撞体/layer 零改动。备份 `Docs/Backup_20261127_EntryInstall/v3/`。

**坑**：保存前 `before_mat_save.unity` 的 HUD 全是 0，保存后反而回到正确基线值——
Unity 内存里的 prefab override 才是可信版本，磁盘 YAML 可能滞后；**保存后必须重新比对基线，不能只看保存前**。

### 12.6s 接缝逐项对齐既有赛道端口（v4，2026-11-27 23:06，FBX 已换，场景属性未改）

**起因**：用户「连接处不平整」。在端口标架里实测（`probe_joint4.cs`）：横坡一致(17.95°)、路面共面，
但 (1) 新段净宽 20.00 vs 端口 **19.26**，路缘/墙/涂装带整体外错 **0.37 m**；
(2) 截面构成不同：既有 `Road_Deck` 是整块板 ±(w/2+1)、下面还有 **5 m 深箱梁**，v3 只铺净宽+1.2 m 板；
(3) shader 中线宽度 = 0.008×Deck 宽、红白条纹沿路相位未对齐（5677.4 不是 3 的倍数）。
另：接缝上方那条"横跨路面的暗带"是 `Track_2500_Greybox` 自带的 **PORT_A 端口标记门架**
（路面以上 9 m 横梁 + 两腿，无碰撞体）——属只读层级，未动，待用户拍板删否。

**v4**（`build_entry_mesh_v4.py`，中心线不动）：
- 末端 150 m 宽度 smoothstep → 19.26；末端 200 m 横坡 → 17.95°（v2 的 END_BLEND，v4 一度漏掉，
  自然横坡差 7.6°，已恢复）；末端 60 m 标架 smoothstep → 端口精确标架（Port_Interface_v0.2.md，
  Z-up→Unity 映射 `(-x, z+40.8, -y)`，RIGHT 定义为 `cross(T,UPV)`，即本生成器 RIGHT=低侧）。
- 截面构成照抄 `build_greybox.py`：Deck=整块板 ±ho、Body=箱梁 ±(ho−0.02) 到 −6.2、
  路缘 [hw, ho−0.42+0.01]、墙 [ho−0.42, ho]。
- UV 按**顶点序号**写入（不依赖面 loop 顺序）；沿路坐标统一用中心线弧长并平移，
  接缝里程 = **5670.00**（42 的整数倍，3 m 条纹与 14 m 虚线同时连续）。
- 末端不封口（与既有端面重合，防共面闪烁）。

**验证**：重导后端口标架里新旧截面**逐项一致到毫米**（Deck ±10.63/0..−1.2、Body ±10.61/−1.2..−6.2、
Kerb [9.63,10.22]、Wall [10.21,10.63]，along 全 0.000）；材质/碰撞体/layer 保持原状
（Deck L9+col、Wall L12+col、Body/Kerb 本来就无 col）。渲染 `joint_v4_low/under/top/far.png` 接缝连续。

**新风险排查**：箱梁下降 5 m 后，385 根石柱 AABB 粗筛 + 网格级精确测距：
Pillar_168/063 净距 6.4–7.1 m ✓；**Pillar_351 与箱梁净距 0.33–0.40 m**（双向顶点-三角形测距），
未穿模但贴得很近（`pillar351_contact.png` 可见间隙），待用户决定是否再挪 2–3 m。

备份 `Docs/Backup_20261127_EntryInstall/v4/entry_h550w_v3.fbx`（换 v4 前的 Assets FBX）。

### 12.6n 天空环真实高度 + 新段环碰撞核实（2026-11-27 21:55，只读，场景未改）

**起因**：用户问「顶上的石环多少米高」；同时这是 §12.6m 的 P0 遗留项。

**结论（世界米，`Renderer.bounds` 实测）**：

| 组 | 数量 | 环心 y | 环顶 y | 环底 y |
|---|---|---|---|---|
| **SkyRings**（天空盘绕石环） | 18 | **248.6 ~ 390.8** | **403.8 ~ 543.0** | **82.5 ~ 238.7** |
| RingGates（含 6 个桥墩，车穿过的门） | 11 | 9.5 ~ 168.2 | 24.6 ~ 296.2 | −12.7 ~ 40.3 |

- 最高：`Sky_17` 顶 **543.0 m**，中心 `(-15.3, 390.8, 32.3)` —— 几乎在既有赛道正上方。
- 最低：`Sky_06` 底 **82.5 m**，中心 `(204.8, 248.6, 217.3)`。
- 天空环的竖直跨度 **238 ~ 364 m**，**不是薄片环**，是粗管石环（管径约 50~130 m）。
- `SkyRings` 全部 `euler=(0,0,0)`，倾斜是在 FBX 顶点里烘焙的，无运行时旋转；`RingGates` 是 `euler=(270,0,0)` 立起来的。
- 环底最低 82.5 m，既有路面 50~77 m → **环离路最少 32 m，平视看不到是对的**（§12.6k 已记录「设计使然」）。
- 环门底部有 −12.7 m 的，是刻意做的半淹柱基效果，不是 bug。

**bug 修正（重要）**：`scene_geo.json` 的 `rings` 第 4 个数是 `Mathf.Max(b.size.x, b.size.z)` = **直径**，不是半径。上一轮拿它当半径去比 3D 距离，才报出「6 点落在环面上」的假警报。用真实 AABB 复查：**1,786 m 新段没有一个采样点落进任何 SkyRings 的包围盒**，最近余量 43 m。**建网格不再有环阻塞。**

**方法沉淀（可复用）**：Unity MCP 的工具没注册进会话时，可以直接走 HTTP JSON-RPC：
`POST http://127.0.0.1:8765/mcp`，先 `initialize` 拿响应头里的 `mcp-session-id`，再 `tools/call`。
`exec_editor_script` 的必填参数不只 `script`，**还要 `summary`**（否则报 `parameter validation failed`）。
现成脚本：`Tools/tmp/mcp_ring_probe.py`（读任意节点真实 bounds 的模板）。
注意 `exec_editor_script` 会把编辑器强制切回 Edit Mode，纯读也如此。

**产物**：`Docs/Design/TrackExt/rings_real.json`（18+11 个环的 center/size/top/bot 全量）、`Tools/tmp/mcp_ring_probe.py`、`Tools/tmp/measure_rings.py`（Blender 侧验 FBX 姿态）。

### 12.7 仍然遗留（2026-11-27 20:50 更新）

- **穿行石环近景**：`M_RingStone` 已升级三平面 PBR，但砌缝关着（斜环会打架）。未专门复查过近景；环门仍是三平面，理论上也有同类接缝，但环是横向的、走的是三平面 Y 路，暂未观察到。
- **赛道高架感**：路面 4.3~74.4 m，水在 20~70 m 之下，多数路段看不到海。抬低路段属红线。
- **天空环密度**：18 个沿赛道分组分布（§12.6k）。更密会被浓雾洗白、层次糊掉；如需更满，先降低雾密度再议。
- **性能从未在 Quest 2 上验证**：531k tris / 380 个独立 mesh（用户已明确本阶段只在电脑上跑，性能不做约束）。
- `Distant/distant_scenery.fbx` 与 `DistantRidge.shader` 是**被否决方向的残留资产**，没装配进场景，可删。

---

## 13. 本次新增资产 / 备份 / 预览索引（2026-11-27）

### 新增资产

| 路径 | 说明 |
|---|---|
| `Assets/_Game/Environment/NewTrack/StoneForest/stone_pillars.fbx` | 380 根柱，240,818 tris（**重生成流程见 §8**） |
| `.../StoneForest/Shaders/StonePBR.shader` | 世界空间三平面 PBR + 砌块错缝 + 双尺度反照率 |
| `.../StoneForest/Materials/M_StoneRock.mat`、`M_StoneMoss.mat` | 石柱/岩石材质 |
| `.../StoneForest/Textures/T_RockFace03_Albedo.jpg`、`_Normal.jpg` | Poly Haven Rock Face 03，CC0 2K，溯源见 `Docs/Feasibility/StoneTextures/SOURCE.md` |
| `Assets/_Game/Environment/NewTrack/Distant/Shaders/SeaWater.shader` | 海面：菲涅尔 + 五层涌浪 + 太阳高光，**片元级雾** |
| `.../Distant/Materials/M_SeaWater.mat` | 海面参数（见 §12.6j） |
| `Assets/_Game/Environment/NewTrack/Distant/Shaders/ColdSky.shader` + `StoneForest/Materials/M_ColdSky.mat` | 冷灰青天空盒 |
| `Assets/_Game/Environment/NewTrack/SeamFix/Road_Deck_flat1.asset` | **主赛道顶面 5 列网格覆盖**（20,805 verts / 22,390 tris，场景与 MeshCollider 均指向它，§12.6ad） |

### 场景备份（`Docs/Backup_20261127_StoneForest/`）

按时间顺序，**要回退就挑对应那一步之前的**：

| 文件 | 回退点 |
|---|---|
| `RaceTest_NewTrack_2500.unity` | 最原始（今日全部改动之前） |
| `current_with_stoneforest.unity` | 石林首次装配完成 |
| `before_groundzero.unity` | 柱底抬到原点之前 |
| `before_tracklift.unity` | 赛道整体 +40.8 m 之前 |
| `before_cockpit.unity` | 桌面切第一人称之前 |
| `before_followsharpness.unity` | 相机 `followSharpness 25 → 500` 之前 |
| `before_seat_tune.unity` | 座位锚点实验之前（实验已全部回退） |
| `before_rockpbr.unity` | 上真实岩石贴图之前 |
| `before_columns.unity` | **重做柱型（直筒/凹槽柱）之前** |
| `before_relief.unity` | **浮雕带之前** |
| `before_sea.unity` | **海面之前** |
| `../Backup_20261127_SkyDensify/before_sky_proto.unity` | **天空环重分布之前**（当前场景的前一步，含 `sky_rings_old.fbx` / `build_stone_forest_before.py`） |
| `../Backup_20261128_SpawnTop/before_spawn_top.unity` | **出生点挪到入场段最高处之前**（2026-11-28） |
| `../Backup_20261128_Bank5/RaceTest_NewTrack_2500.unity` | **入场段横坡 30°→5°（v5）之前**（2026-11-28 15:15） |
| `../Backup_20261128_Bank5/entry_h550w_v4.fbx` | 换 v5 之前的 FBX（v4 原件） |
| `../Backup_20261128_deck_smooth/RaceTest_NewTrack_2500.unity` | **主赛道顶面重铺（`Road_Deck_flat1`）之前**（2026-11-28 20:43；同目录含 `Road_Deck_seamfix.asset` 原件 + meta） |

### 预览图

`Docs/Preview_20261127/`。当前最能代表成果的几张：

| 图 | 内容 |
|---|---|
| `seafin_low.png` | 赛道最低处贴水 + 石柱从水里升起（**效果最好的一张，海面定版依据**） |
| `seafin_crane.png` | 高空俯瞰整片海 + 石林 |
| `relief_d_upper.png` | 斜上方看浮雕带齿饰（雕刻感最强） |
| `relief_a_face.png` | 浮雕带近景（能看崩口） |
| `col_fwd.png` | 车手视角正前方整体观感 |
| `carve_a_mid.png` | 中景柱带排列 |
| `../Preview_20261128/spawn_top_close.png` | 新出生点：车停在入场段最高处，朝下坡 |
| `../Preview_20261128/spawn_top_cockpit.png` | 新出生点座舱视角（仪表台 + 前方下坡） |
| `../Preview_20261128/spawn_top_wide.png` | 550 m 悬空起点全貌（无桥墩，既定暂缓） |
| `../Preview_20261128_Bank5/A_spawn.png` | **横坡重做后**：出生点座舱视角，路面水平 |
| `../Preview_20261128_Bank5/B_mid.png` | **横坡重做后**：中段 5° 横坡 + 石林近景 |
| `../Preview_20261128_Bank5/C_late.png` | **横坡重做后**：后段（s=4300）座舱视角 |
| `../Preview_20261128_Washboard/washboard_diag.png` | 「减速带」诊断：逐站滚动抖动 + 屋顶折痕示意（§12.6ad） |
| `../Preview_20261128_Washboard/flat_deck.png` / `flat_side.png` | **顶面重铺后**：路面近景 / 侧视，无折面、无贴图拉丝 |
| `../Preview_20261128_Washboard/flat_high.png` / `flat_cockpit.png` | **顶面重铺后**：俯视整段 / 座舱视角 |

### 记忆

`.workbuddy/memory/2026-11-27.md` 有全程逐条日志（含踩坑）；`.workbuddy/memory/MEMORY.md` 是长期要点。**两者与本文档冲突时，以本文档为准。**

### 12.6t PORT_A 门架删除 + Pillar_351 下沉（2026-11-27 23:20，**场景已改并保存**，用户已授权）

- **PORT_A_Frame_L/R/Top 已删**（3 个标记门架对象，无碰撞体，属 Track_2500_Greybox 的 prefab instance，
  场景 YAML 以 `m_RemovedGameObjects` 3 条 override 记录）。PORT_B 门架保留。
- **Pillar_351 下沉 5 m**（position=(0,−5,0)）：箱梁降 5 m 后柱顶距箱梁底仅 0.33–0.40 m；
  实测它是**路面从柱顶正上方跨过**（柱顶 y=76.72，箱梁底≈77.1），横挪 5.6 m 净距只升到 0.58，
  要出路面投影带需 12 m 以上，会闯进柱林 → 改下沉，净距 >4 m（采样球内无候选点），邻柱零重叠。
  教训：横向挪柱前先确认接触类型（侧碰 vs 顶穿），顶穿只能下沉或大横移。
- 踩坑：`gate_pillar_fix.cs` 第一版把 pillar 的 localToWorldMatrix 缓存在循环外，净距恒定却盲移 8 m
  并存了一次盘；第二版先回滚 (0,0,0) 再修（每次刷新矩阵），最终以 (0,−5,0) 落盘。
- 保存后校验：HUD m_SizeDelta 21 项与备份逐项一致；整场景 diff 仅 3 条门架删除 + 1 条柱位 override。
- 渲染确认：`joint_v4_nogate.png`（接缝无门架、路面连续）、`pillar351_sunk.png`（柱顶低于箱梁）。

### 12.6u 出生点挪到入场段最高处（2026-11-28 15:05，**场景已改并保存**）

**用户要求**：先把车的出生点挪到最高处。即不再从原 2,500 m 赛道 PORT_A 起步，而是从入场段最高点直接开始。

**做法**
- 只动 `Player Car` 根 prefab instance 的 transform，**不改**车辆 prefab / 物理 / 输入 / HUD。
- 出生位姿取自 `build_entry_mesh_v4.py` 的同一套标架（`T` / `UPV`），取 **s=12 m**：
  - 位置 `(632.4895, 549.2696, 1051.2720)` = 该处 `Entry_Deck` 射线命中点 + 0.35 m
  - 旋转 `(0.0580351, -0.4131401, -0.0191474, 0.9086146)` = `LookRotation(T, UPV)`
- **为什么不是 s=0**：s=0 是网格端盖（射线 normal `(0.75, 0.09, -0.65)`，是竖直端面），车会半个身子悬在端盖外；s=12 仍在最高平台，只比绝对顶低 0.73 m。
- `XR Origin` 没有跟着挪：VR 下 `VrCockpitRig.LateUpdate` 每帧把 rig 贴到车内 mount；桌面下 rig 被 `XrViewDirector` 直接禁用。旧出生点也是这个状态（XR Origin 在 PORT_A，车在 35 m 外）。

**验证**
- 编辑态：车 `(632.4895, 549.2696, 1051.2720)`，`Entry_Deck` 命中 y=548.9196，车底距面 **0.3500**。
- Play 静止 ~2.5 min：车稳定 `y=548.986`（悬挂沉降 0.28 m），`grounded=True`，`|vel|=0.003`，无下滑；活动相机 `Desktop Cockpit Camera`。
- 座舱视角出图 `spawn_top_cockpit.png`：仪表台正常，前方就是下坡。
- 场景 YAML diff：**仅 `Player Car` 的 7 条 position/rotation override**；HUD 30 处 `m_SizeDelta` 与备份逐项一致。
- 截图：`Docs/Preview_20261128/spawn_top_close.png`（车尾/前方下坡）、`spawn_top_cockpit.png`（座舱）、`spawn_top_wide.png`（550 m 悬空段全貌，无桥墩是既定暂缓项）。
- 备份：`Docs/Backup_20261128_SpawnTop/before_spawn_top.unity`。
- 脚本：`Tools/tmp/probe_spawn.cs`、`probe_spawn_ray.cs`、`set_spawn_top.cs`、`shot_spawn_top.cs`、`shot_spawn_cockpit.cs`。

**踩坑**：MCP 的 `EditorApplication.isPlaying = false` 退出 Play 后，场景可能残留 `dirty=True`（没有完整重载场景）。**不要直接 Save**；用 `EditorSceneManager.OpenScene(scenePath)` 从磁盘重开即可（磁盘场景本身是对的）。`Tools/tmp/reopen_scene.cs` 就是干这个的。

**未做**：实车驾驶（9% 长下坡的刹车/转向手感、接缝、座舱相机稳定性）；最高处到 PORT_A 的整段仍需 P0 试驾。

### 12.6v 入场段横坡重做：30° → 5°（2026-11-28 15:35，**FBX 已换、场景已保存**）

**起因**：用户实车试驾反馈「新加的赛道问题有点大，就是做出来的平面斜度太大导致车很难走，得重新设计」。

**诊断**（`Docs/Design/TrackExt/diag_bank_v4.py`，复刻 v4 标架计算）：

| 指标 | v4（旧） | v5（新） |
|---|---|---|
| 设计车速 `V_DESIGN` | 44.0 m/s（158 km/h） | **25.814 m/s**（= 主赛道 `centerline_open.json` 的 `v_design_m_s`） |
| 横坡上限 `BANK_MAX` | 30° | **5°** |
| 平均 / p90 / max | **24.73° / 30.00° / 30.00°** | **4.87° / 5.00° / 17.95°（仅末端）** |
| 触到限幅的截面 | **42.8%** | 0（>5° 仅末端 168 m） |
| \|横坡\|>10° 的长度 | 5,128 m（90.3%） | 120 m（末端过渡） |
| 末端过渡长度 `END_BLEND` | 200 m | **300 m** |

**根因**：`bank = atan(|κ_s|·v²/g)`，`tan` 与 `v²` 成正比。v4 把设计车速写成 44 m/s（主赛道的 1.7 倍），横坡被放大 **≈2.9 倍**，于是全段撞 30° 限幅。30° 横坡 = 19 m 宽路面两侧高差 **11 m**；叠加 8.96% 纵坡（5.0°）后，车实际是在 **31° 斜面**上开 —— 不是"偏大"，是几何上不可驾驶。

**改法**（`build_entry_mesh_v5.py`，从 v4 复制，**只改 3 个参数**）：
- `V_DESIGN 44.0 → 25.814`、`BANK_MAX 30° → 5°`、`END_BLEND 200 → 300`；
- 中心线（`design_h550w.json`）、宽度规则、截面构成（整块板 ±ho / 5 m 箱梁 / 路缘 / 墙）、UV 契约、接缝里程 5670.00、末端 60 m 标架收敛 —— **一字未动**。

**验证**
- Blender 自检：sections 1894、length 5677.44、`T·PortT = 1.000000`、`pos err 0.0000`、along_end 5670.00。
- 端环 `end_ring_port_frame`、`width_end_m=19.260`、`along_end_m=5670.00` 与 `entry_h550w_v4_mesh.json` **逐项相同** → 接缝对齐逻辑没被碰。
- Unity 实测横坡（`Tools/tmp/probe_bank_v5.cs`，18 个站）：s=200~5450 稳定 **5.02°**；s=5550 9.3°、5600 14.6°、5640 16.9°、5677 **17.96°**（= 主赛道端口 17.95°）。
- 石柱净距：放平后路面水平投影外扩 `ho·(cos5°−cos30°) ≈ 1.4 m`。385 根柱全量水平扫描（`pillar_sweep_v5.cs`，<5 m 只剩 6 根）+ 网格级暴力最近顶点（`pillar_brute_v5.cs`）：
  `063 5.66 / 168 7.70 / 269 6.93 / 351 8.10 / 010 14.91 / 093 15.77 / 211 15.49` m，**无穿模，一根柱都没再挪**。
- 出生点：s=12 的法向变了（roll −4.75°→−1.64°，夹角 3.11°），按同一约定 `LookRotation(T, UPV)` 重摆 →
  `pos=(632.4941, 549.2747, 1051.2290)`、`quat=(0.0467447, −0.4145696, 0.0056432, 0.9087988)`；Play 稳定 `grounded=True / speed=0.03 / vel≈0`。
- 场景 YAML diff：**仅 `Player Car` 7 条 position/rotation override**；30 处 HUD `m_SizeDelta` 与备份**逐字节相同**。
- 离屏出图（座舱视角 1600×900）：`Docs/Preview_20261128_Bank5/{A_spawn,B_mid,C_late}.png`，路面水平、标线/路缘连续、无破面。

**备份 / 产物**
- 备份：`Docs/Backup_20261128_Bank5/{entry_h550w_v4.fbx, RaceTest_NewTrack_2500.unity, entry_h550w_v4_mesh.json}`。
- 生成器 / FBX：`Docs/Design/TrackExt/build_entry_mesh_v5.py`、`entry_h550w_v5.fbx`、`entry_h550w_v5_mesh.json`。
- 诊断 / 验证脚本：`diag_bank_v4.py`、`Tools/tmp/{install_entry_v5,probe_bank_v5,pillar_sweep_v5,pillar_exact_v5,pillar_brute_v5,probe_pose_v5,apply_spawn_v5,shot_bank5}.cs`、`Tools/tmp/mcp_runtime.py`（`exec_runtime_script` 版调用器）。

**踩坑（下次直接用）**
1. **探针必须从"本截面正上方"起打**：`origin = P(s) + up*4`、向下 12 m。从 y=600 往下打会命中山螺旋上方的另一段（XZ 重叠），s=5675 会读出 y=380 而不是 51.6。
2. `design_h550w.json` 的 `path` 是 **5,231 点 / ~1.09 m 不等间距**，不能 `int(s/3)` 索引，必须按 `s0` 弧长插值（否则整条 s 标签全错）。
3. `entry_h550w.fbx` 重导后 layer/碰撞体这次**没有掉**（Deck 9 + Wall 12 均在），但仍要每次复查。

**遗留**
- 实车试驾仍是 P0（§7）。
- 末端 300 m 必然从 5° 抬到 17.95°（主赛道端口本身就这么斜，不动灰盒就消不掉）。
- **主赛道自身**用同一套公式 + v=25.8 + cap 30°，最紧弯 R=96.5 也会到 30°；本次未动 `Track_2500_Greybox`（红线）。

### 12.6w 入场段横坡**符号**修正：外倾 → 内倾（2026-11-28 15:48，**FBX 已换、场景已保存**）

**起因**：用户第二次试驾反馈「赛道的斜度有点往外倾斜不向内（螺旋中心），导致开车的时候看不见前方，反而是看护栏才知道方向」。
→ 不是幅度问题（§12.6v 已把 30° 压到 5°），是**方向反了**。

**根因：坐标手性被照抄**

| | 主赛道 `build_greybox.py` | 入场段 `build_entry_mesh_v*.py` |
|---|---|---|
| 坐标系 | Blender，`up = (0,0,1)`，右手系 | Unity，`up = (0,1,0)`，左手系（数值上） |
| `cross(t, up)` | 驾驶员 **右侧** | 驾驶员 **左侧** |
| `alpha = -sign(k)*bank` | ✅ 正确（内侧抬高） | ❌ 内侧抬高变成**外侧抬高** |

`UPV = u0·cosα + r0·sinα`，`r0 = cross(T,u0)`。同一个 `-sign(κ)`，坐标系换手性后整条路的横坡就镜像了。
实测 v5：**95.5% 的截面外倾**（法线偏离弯心），全程恒定 5°；进弯时路面朝外翻 = 车往外侧滑、视线上扬、只能靠护栏读弯形。
另有一处叠加恶化：末端 300 m 平滑时，v5 是从"外倾 5°"回到端口"内倾 17.95°"，**回摆 23°**，这一段视觉上最难受。

**改法**（`build_entry_mesh_v6.py`，从 v5 复制，**只改一行符号**）
- `alpha_raw = -np.sign(k_s) * bank` → **`+np.sign(k_s) * bank`**；
- 新增手性自检：`_outer_low = asin(UPV·R_true)·sign(k_s)`，外倾占比 >5% 直接 `SystemExit("BANK SIGN BUG")`。保险起见，以后再抄横坡代码不会重犯；
- `PORT_ALPHA = +17.95°` **本来就对**（该约定下它就是内倾，PORT_A 是左转 R=209.6 m，主赛道自身正确），因此接缝过渡反而变平滑：v5 是 5°外倾 → 17.95°内倾，v6 是 5°内倾 → 17.95°内倾（单调加深 13°）。

**验证**
- 生成器自检：`HANDEDNESS inward=97.6% outward=1.3%`（1.3% 是末端端口段，由主赛道端口决定，属正常）；`T·PortT = UPV·PortU = RIGHT·PortR = 1.000000`、`pos err 0.0000`、`along_end 5670.00`、`width_end 19.260` —— 接缝逐项仍等于端口。
- 滚转率没有变差：`max UPV turn = 0.65°/3 m`（与 v5 完全相同），>0.5° 的截面数 15 → 6。
- Unity 20 站实测（`Tools/tmp/probe_bank_v6.cs`，R_true = `Cross(up, T)` 才是驾驶员右侧）：
  s=300~4500 法线偏右 **−5.00°**（左转 → 偏左 = 朝弯心），**外侧(右)缘比内侧高 1.40 m**；
  末端 5550 9.28°、5600 15.33°、5676 **18.00°**；跨过接缝主赛道一侧 +10 m 处 **18.98°**、+30 m 处 21.60° → **连续、无回摆**。
- 石柱净距（`pillar_brute_v5.cs` 复跑，横坡反向会让两侧边缘各上下移 ~0.9 m）：
  `063 5.35 / 269 6.83 / 168 8.48 / 351 10.02 / 010 14.88 / 093 15.60 / 211 15.60` m，**无接触**（063 由 5.66 降到 5.35，仍安全）。
- 出生点：s=12 的 UPV 由 `(-0.049015, 0.995566, 0.080284)` 变为 `(-0.086475, 0.995566, 0.037015)`，roll −1.640° → **+1.640°**，位置不变
  `pos=(632.4941, 549.2746, 1051.2290)`、`quat=(0.0348623, −0.4157374, 0.0316469, 0.9082651)`；Play 稳定 `grounded=True / speed=0.0013 / vel≈0`。
- 场景 YAML diff：**仍只有 `Player Car` 的 7 条 position/rotation override**；30 处 HUD `m_SizeDelta` 与备份**逐字节相同**。
- 出图：`Docs/Preview_20261128_BankDir/{A_spawn,B_mid,C_late,D_seam}.png`（水平机位，与 `Preview_20261128_Bank5/` 同站可对比；下半屏 53.5% 像素改变，证明确实换了网格）+ `{E_driver_mid,F_driver_late}.png`（相机随车身倾斜 = 实际视框；地平线滚转实测 5.97°，世界水平相机基线 1.94°）。

**备份 / 产物**
- 备份：`Docs/Backup_20261128_BankDir/{entry_h550w_v5.fbx, RaceTest_NewTrack_2500.unity, entry_h550w_v5_mesh.json}`。
- 生成器 / FBX：`Docs/Design/TrackExt/build_entry_mesh_v6.py`、`entry_h550w_v6.fbx`、`entry_h550w_v6_mesh.json`。
- 脚本：`Tools/tmp/{probe_bank_v6,apply_spawn_v6,shot_bankdir,shot_driver_frame}.cs`。

**踩坑**
1. **抄横坡/标架代码前先确认坐标系手性**。同一份 `cross(t,up)`，Blender(Z-up) 给右侧，Unity(Y-up) 给左侧。判据用物理量：`R_true = cross(up_world, T)`，再看 `dot(UPV, R_true)` 与 `sign(κ)` 的符号关系。
2. `probe_bank_v5.cs` 里 `yl/yr` 的注释（"左缘高"）与实际相反 —— `yl` 采的是 `+R_true` = **右**缘。数值没错，标签写错了，读表时别被名字带跑。
3. "改了参数图没变"先做像素比对（53.5% 下半屏改变才算真的换了网格），别用眼睛判断 5° 的差别。

**遗留**
- 实车试驾仍是 P0（§7）。
- 末端 300 m 仍要从 5° 加深到 17.95°（主赛道端口本身就这么斜，不动灰盒消不掉）；现在方向一致，属于"越开越贴弯心"。
- 主赛道自身横坡**是对的**（Blender 坐标下 `-sign(k)` 正确），不需要动 `Track_2500_Greybox`。

### 12.6x 接缝「三角凸起」修平（2026-11-28 16:35，**主赛道网格已做局部修正，场景已保存**）

**起因**：用户第三轮试驾反馈「连接处那里的三角凸起，得修平」。位置 s≈5670（PORT_A）。

**诊断**（`Tools/tmp/seam_{verts,cross2,outline,heightmap,profile,rings,tris,isolate,only}.cs`）
- 先用射线/顶点把问题定位到**主赛道自己**，不是入场段：入场段所有对象 `max f = 0.00`（没有顶点越过接缝平面），且 f=0 的断面环两侧**逐点重合**（lat ±10.112 / h 0.000）。
- 端口坐标系下逐环测高（f=沿路，h=相对端口路面）：
  | 环 | 左缘 h | 右缘 h | 说明 |
  |---|---|---|---|
  | f=0（端口） | 0.000 | 0.000 | 与入场段完全一致 ✅ |
  | **f≈1.65** | **+0.839** | **−0.835** | **相对端口面扭转 4.49°** ❌ |
  | f≈3.1 | −0.044 | +0.058 | 已回平 ✅ |
  | f=6~8 | −0.08 | +0.14 | 自然横坡（渐变） |
- 顶面拓扑是三角带（每段左右各 1 顶点交替），所以这一圈扭转会在 1.6 m×10 m 的三角形上放大，视觉上就是"翘起的三角"。
- **根因**：`build_greybox.py` 的端口对齐把 `pts[0]/t1[0]/upv[0]/right[0]/width[0]` **硬写成端口规格**，只对 idx=0 生效，没有向内侧过渡；于是第 1 圈仍用自然标架（与端口差 4.49°），第 2 圈已回正 → 中间夹出一个折面。

**修法**（最小改动，**只动这一圈**）
- 在端口断面内建正交基 `e1 = cross(PU, PT)`（横向）、`e2 = PU`（高），把这圈的顶点绕 PT **回转 4.362°**（由左右缘实测反算），法线同转；其余 2.5 km 一字不动。
- 影响顶点：Deck 11 / Guardrail_L 16 / Guardrail_R 14 / Kerb_L 16 / Kerb_R 14 / Ring_Body 5，共 76 个。
- 因为 FBX 是只读导入，网格**复制成独立资产**再替换引用：
  `Assets/_Game/Environment/NewTrack/SeamFix/{Road_Deck,Ring_Body,Guardrail_L,Guardrail_R,Kerb_L,Kerb_R}_seamfix.asset`，
  场景里保存为 **prefab override（m_Mesh）**，`MeshCollider` 同步指向新网格。

**验证**
- 修后该圈左/右缘 h：**0.00 / 0.00**（`Road_Deck`），`Ring_Body` −1.20/−1.20、护栏 +1.15/+1.15、路缘 +0.08/+0.08 —— 全断面一致。
- 纵剖面（lat=±8，f=−2~+4 步长 0.25 m）：**全部 0.00**，不再有 0.5~0.7 m 的下沉与回弹。
- 顶视图 `Docs/Preview_20261128_Seam/H_above.png`：楔形消失；驾驶员视框 `J_front.png` 路面平整。
- 红线核对：30 处 HUD `m_SizeDelta` 与备份**逐字节相同**；场景 diff 仅 **40 行**，全是这 6 个对象的 `m_Mesh` override + 3 个 MeshCollider。

**注意（重要）**
- `Track_2500_Greybox` 属红线对象。本次**只改接缝后 1.6 m 那一圈**，未动布局/标高/宽度；若要回滚：`Tools/tmp/seam_revert.cs` 会把 6 个对象重新指回 FBX 原始网格（并可用 `Docs/Backup_20261128_SeamFix/` 还原场景）。
- 本修复**在场景层**（prefab override），不写进 FBX。若将来重新生成 `track_2500_greybox.fbx`，必须**同时删掉这 6 条 override**，否则会把修正叠加两次。
- 根治做法（未做）：在 `build_greybox.py` 里把端口对齐改成「最后 K 圈平滑收敛」，而不是只硬写 idx=0。

**遗留（纯外观，非几何）** → **已于 §12.6y 解决（v7）**
- ~~接缝两侧材质明暗/贴图相位有台阶~~：实测两个原因——① UV0 约定相反（入场段横向米从右起、主赛道从左起）+ 沿路 v 差 5670 m；② **主因是法线**（`use_smooth=True` 把顶面法线与 45° 斜面平均，整段暗 24%）。v7 已把 UV 统一、法线改 flat，跨接缝亮度台阶 0.08 → <0.005。

**备份**
- `Docs/Backup_20261128_SeamFix/RaceTest_NewTrack_2500.unity`（改动前场景）。
- 预览：`Docs/Preview_20261128_Seam/{K_both,L_entry_only,M_track_only,H_above,J_front,crop_dash}.png`。

### 12.6y 接缝浅色分界线消除：UV 统一 + 法线修正（2026-11-28 16:50，**FBX 已换，场景未改**）

**起因**：用户第四次反馈「UV0 统一吧，别留浅色分界线」（§12.6x 遗留项）。

**诊断：两个独立原因叠加，法线才是主因**

1) **UV 约定相反**（`Tools/tmp/uv_seam.cs` 实测接缝断面）

   | 位置 | 主赛道 Road_Deck | 入场段 Entry_Deck |
   |---|---|---|
   | lat = −10.112（驾驶员左侧） | uv0 u=**0.000**, v=**0.000** | u=**21.260**, v=**5670.0** |
   | lat = +10.112（驾驶员右侧） | uv0 u=**21.260**, v=0.000 | u=**0.000**, v=5670.0 |

   - 横向 u 完全**镜像**（主赛道 0 点在左，入场段 0 点在右）；
   - 沿路 v 差 **5670 m**，而 `_TileScale = 0.125`（8 m 一个 tile），5670/8 = 708.75 → 纹理沿路错开 6 m。
   - 主赛道 PORT_A 的弧长起点恰好是 `s = 0`（`add_uv_and_export.py` 从端口起算），所以对齐量就是 5670。

2) **法线（主因）**：入场段生成器对所有面 `use_smooth = True`，而顶面顶点（c=0/1）与 45° 斜边板共用 → 平滑把顶面法线与斜面法线平均。
   实测顶面法线与端口法向夹角 **45.1°**（`dot = 0.7068`），主赛道只有 **2.3°**（`dot = 0.9992`）。
   整段入场段受光因此比主赛道暗约 24%，接缝处就是一条**亮暗台阶**——这才是"浅色分界线"。

**改法**（`build_entry_mesh_v7.py`，从 v6 复制）

- UV0/UV1：顶面 `u` 的 0 与 `w` 互换（0 点挪到左侧）；沿路（含侧面与 UV1）统一 `along − ALONG[-1]`，使接缝处 `v = 0`。
  平移量 5670 = 3×1890 = 14×405，所以红白路缘（3 m）与中心虚线（14 m）相位本来就连续，平移不破坏。
- 法线：`use_smooth = False`（全 flat），与主赛道 `mesh_smooth_type='FACE'` 完全同构 → 顶面法线 = 截面法向。
  代价：截面间距 3 m（主赛道 0.63 m），弯道上相邻面法线差约 1.9° → 亮度调制 <1%，实测无可见条带（B_mid 近景确认）。
- 中途试过 `normals_split_custom_set`（沿路平滑 + 截面硬边），FBX 导出后**未保留**（顶点没拆分、法线仍被平均，反而偏到 55°/84°），已放弃。

**验证**
- 法线（Unity 实测）：入场段顶面 `n=(0.2303, 0.9485, −0.2173)`、`dot(N, PU) = 1.0000`；同位置侧面 `dot = 0.0000` → 硬边正确。
- UV（Unity 实测）：接缝处两侧顶面 **lat=+10.112 → u=21.260 / lat=−10.112 → u=0.000，v 两侧均为 0.000**，逐点一致。
- **亮度剖面**（`H_above` 同机位，沿接缝法向 f=−6…+6 m、lat=+5 m 处采样）：

  | f(m) | −6 | −3 | −1 | 0 | +1 | +3 | +5 | +6 |
  |---|---|---|---|---|---|---|---|---|
  | 旧 v6 | 0.266 | 0.269 | 0.272 | 0.269 | 0.263 | 0.271 | **0.345** | **0.351** |
  | 新 v7 | 0.330 | 0.329 | 0.325 | 0.332 | 0.333 | 0.340 | 0.345 | 0.351 |

  旧版在 f=+3→+5 之间跳 **0.08（30%）**；新版跨接缝瞬时变化 **<0.005**，只剩距离造成的平缓渐变。
- 出图：`Docs/Preview_20261128_UVUnify/{A_spawn,B_mid,C_late,D_seam}.png`（水平机位）、`{G_back,H_above,I_side,J_front}.png`（接缝特写）、`compare_seam.png`（左新右旧）。
- 几何零改动：tris 仍 15,146 ×6；`Deck bounds y=[47.13,550.30]` 与 v6 相同 → 不需要重测柱距/出生点/接缝坐标。
- **场景文件未改**（`diff` 0 行）：本次只重导 FBX，场景是 prefab 实例引用，HUD 与 6 条 seamfix override 完全不受影响。

**备份 / 产物**
- 备份：`Docs/Backup_20261128_UVUnify/{entry_h550w_v6.fbx, RaceTest_NewTrack_2500.unity}`。
- 产物：`Docs/Design/TrackExt/build_entry_mesh_v7.py`、`entry_h550w_v7.fbx`、`entry_h550w_v7_mesh.json`（含 `uv_convention` 字段）。

**踩坑**
1. `Mesh.uv1` 在 Unity 里已废弃，MCP 脚本里要用 **`mesh.uv2`** 读 TEXCOORD1。
2. 读入场段顶点时 `mtx.MultiplyVector(normal)` **不会归一化**，法线筛选阈值会全部落空（进场段 transform 曾带 scale=100 的历史遗留检查习惯）。
3. **"换个写法让法线正确"要落到实测**：`normals_split_custom_set` 在 Blender 侧看似生效，导出 FBX 后完全丢失。判据只能是 Unity 里 `dot(mesh.normals[i], PU)`。
4. 接缝诊断的**第一顺位不是 UV 而是法线**：`use_smooth=True` 在"顶面与斜面共用顶点"的 ribbon 上会把法线拉斜 45°，肉眼看到的是整段亮度不同，很容易被误判成贴图问题。

**遗留**
- 实车试驾仍是 P0（§7）。
- 末端 300 m 横坡仍从 5° 加深到 17.95°（主赛道端口本身如此，不动灰盒消不掉）。

---

### 12.6z 入场段「路面不平整」：非平面四边形折面（2026-11-28 17:55，**FBX 已换，场景未改**）

**反馈（第五轮试驾）**：「新赛道和 A 口连接处前面一小段，快到 A 口的一段赛道路面不平整，速度很快的情况下很容易翻车不好控制。」

**诊断：不是贴图、不是碰撞体，是路面三角化之后的折痕**

`Tools/tmp/entry_collider_audit.cs` 先排除了碰撞问题：入场段只有 3 个碰撞体
（`Entry_Deck` layer 9 / `Entry_Wall_L`/`R` layer 12），且 `MeshCollider.sharedMesh == MeshFilter.sharedMesh`；
路缘 `Entry_Kerb_*` 和 `Entry_Body` **无碰撞体**，所以车只踩 `Entry_Deck`。

然后逐 0.5 m 打射线量路面高度（`Tools/tmp/gen_entry_profile.py` → `entry_profile_gen.cs` → `out_entry_profile.csv`），
按里程看「路面 − 设计中心线」：**s=5452~5478 处是一条 3.000 m 周期的三角波，峰峰 29.4 mm**；
s=5380~5600 整段 20~29 mm；中段 7~11 mm；横坡几乎不变的地方（s=4900~4960）只有 2 mm。

机理（解析 + 实测吻合）：

- 相邻两个横截面之间是一个**非平面四边形** —— 两条截面线不平行（横坡 α、半宽 ho 都在变），
  四个角点不共面。Unity 沿对角线切两个三角面，而这条对角线**正好穿过行车线**；
- 对角线上跨过中心那一点的塌陷量 = **ho · |Δsin α| / 2**（ho = 半宽+路肩 ≈ 9.6~10.6 m）；
- s=5460 实测：Δα/3 m ≈ 0.33° → 9.6 × 0.00576 / 2 = 27.6 mm，实测 29.4 mm ✓
- `END_BLEND=300 m` 的中段 Δα 最大（5°→17.95°，有效坡度约 0.11°/m）→ 起伏最大，
  正是用户报的「快到 A 口那一段」；
- 主赛道截面 0.63 m（Δα 只有 1/5）所以没问题 —— 这就是「主赛道顺、新赛道抖」的原因。

按 3 m 周期、55 m/s 估算：18 Hz、峰峰 29 mm → 垂直加速度 ≈ **19 g**，车必然被弹飞。压到 3 mm 以下是 2 g 量级。

**改法（`build_entry_mesh_v8.py`）：只加密网格，不动任何设计量**

- 3 m 设计网格上的一切（P/T/α/width/UPV/ALONG、`END_BLEND`、端口标架、UV 约定、flat 法线）与 v7 逐位相同；
- 在相邻设计节点之间贪心插入中间截面，中间截面的 P / T / UPV 用归一化线性插值（slerp），
  width / α / ALONG 线性插值，UPV 插值后再对 T 正交归一化；
- 判据是**直接从四角点算的塌陷量**：`a = y(A) − y(P) = −ho·R.y`，`dip = |a(t1) − a(t0)| / 2`，目标 ≤ 1.5 mm；
- **外加一条 `MAX_STEP_M = 0.70` 的间距上限**（对齐主赛道 0.63 m 的量级）。只有 dip 判据不够：
  `a` 在局部极值附近两端值接近、dip 很小，会留下 3 m 长的大四边形，而弦把极值切掉 ——
  实测正是这里残留了 11 mm（见下），加上限之后才消掉。

**验证（同一份射线剖面，v7 → v8 对比）**

| 指标（1.8 km 采样，0.5 m 间距） | v7（3 m 截面） | v8（0.66 m 截面） |
|---|---|---|
| 3 m 窗峰峰 max | 29.4 mm | 21.5 mm（端点/接缝附近读数，非折面） |
| 高通（减 ±1.5 m 直线）max | **16.8 mm** | **2.89 mm** |
| 同上 p99 / rms | — | 1.99 mm / 0.49 mm |
| 生成器自算 dip max | — | **1.50 mm**（p95 1.43） |

- 截面 1,894 → **10,720**（最大步长 0.656 m）；单件 quads 24,493 → 42,877，tris **85,754**（v7 是 15,146）；
  6 件合计 514,524 tris（v7 是 90,876）。FBX 2.6 MB → **14.3 MB**。
- 接缝截面对比：法线仍为 `(0.2303, 0.9485, −0.2173)`、`y=51.6439`，与 v7 **逐位一致**（末截面原样收尾，不插值）。
- layer 9/12 重导后保持；`MeshCollider.sharedMesh == MeshFilter.sharedMesh` 全 6 件 ✓。
- **场景文件 diff 0 行**；出生点地面 `548.9247`、`Player Car` 根 `549.2746`（与 v7 相差 mm 级，落地状态不变）。
- 出图：`Docs/Preview_20261128_Rough/{A_driver_5500,B_driver_5555,C_graze_5545,D_graze_5630,E_oblique,F_seam}.png`
  —— 贴近路面 15 cm 掠射看过去，路面轮廓、中心虚线、红白路缘全部连续，无台阶无明暗条带。

**踩坑（新会话必读）**

1. **不能只在设计节点上「重复发截面」**：贪心循环若在某区间末尾补 `t=1.0`，下一区间的 `t=0` 就是同一个截面，
   每个设计节点会多出 4 个退化面 → Unity `weldVertices` 直接剔除，**Blender 24,493 quads 到 Unity 只剩 33,842 tris**。
   判据：`Blender quads × 2` 应该等于 `Unity tris`，不等就查重复截面。
2. **`|Δa|` 判据会漏掉「弦切极值」**：`a` 有局部极值时两端值接近，dip 看起来很小，实际弦把极值削掉。
   必须再加一条截面最大间距上限（本版 0.70 m）。
3. **量路面粗糙度不能直接用「射线高度 − 设计中心线」**：17.95° 横坡下 1 cm 横向错位 = 3.2 mm 高度差。
   要用（a）±0.5 m 对称双射线取平均 —— 平面横坡下恒等于中线高度；
   （b）沿路 ±1.5 m 直线高通 —— 顺带扣掉坡度。两者一起才能把「折面」和「横向错位」分开。
4. **`optimizeMesh=True` + `weldVertices=True` + `keepQuads=False`** 是当前 FBX 导入设置（`Tools/tmp/probe_mesh_asset.cs` 可查）。
   四边形会被切成三角、重合顶点被焊接、退化面被剔除 —— 排查「Unity 面数 ≠ Blender 面数」先看这三项。

**备份 / 产物**

- 备份：`Docs/Backup_20261128_Rough/{entry_h550w_v7.fbx, RaceTest_NewTrack_2500.unity}`
- 产物：`Docs/Design/TrackExt/build_entry_mesh_v8.py`、`entry_h550w_v8.fbx`、`entry_h550w_v8_mesh.json`、
  `_dbg_sections_v8.csv`（每根截面的 s / ho / a / dip，对账用）
- 探针：`Tools/tmp/{entry_collider_audit,probe_mesh_density,probe_mesh_asset,probe_tri_5564,install_entry_v8,shot_rough}.cs`、
  `Tools/tmp/{gen_entry_profile,analyze_entry_profile,analyze_ripple,check_path_y,analyze_window}.py`

**遗留**

- 实车试驾仍是 P0（§7）：这一轮只解决了「路面不平整」。末段 300 m 横坡仍从 5° 加深到 17.95°（主赛道端口本身如此）。
- 入场段 tris 涨到 51.5 万（场景约 1.0 M）。桌面端没问题，**上 Quest 2 前必须做 LOD 或按需降密**（`MAX_STEP_M` 与 `TOL_FOLD` 是两个旋钮）。

### 12.6aa 入场段末段**走线**重做：消掉「向内斜→向右甩」的 S（2026-11-28 19:05，**FBX 已换，场景未改**）

**反馈（第六轮试驾）**：「是太斜了，路面先是向内斜紧接着路面又向右边延申，导致这个路面有一个起伏的坡，
这个坡导致车飞起来，你看你发的第三张图（`E_oblique.png`），问题就处在这，主要还是**路的模型**有问题，得修平整。」

即 §12.6z 解决的「折面」（1.5 mm 级）不是用户看到的那个「坡」。这一轮是**平面走线**本身。

**诊断（三个结论，都有数据）**

1. **接缝几何完全连续**：`probe_seam_hit.cs` 在 f=−6…+16、lat=−8/0/+8 共 27 点逐点 raycast，
   f=0 处入口侧法线 `(0.232,0.949,−0.214)`、主赛道侧 `(0.231,0.949,−0.216)`（差 0.13°），
   两侧 `localU` 都是 0.000 → **没有台阶**。
2. **纵断面没有鼓包**：末段 500 m 坡度单调 −7.57%→−8.04%→−7.57%，无符号翻转。
3. **真凶是平面走线的反向甩尾**：原走线在端口坐标系下 `+11.27 (f=−360) → −24.16 (f=−110) → 0 (f=0)`，
   末段 110 m 内以 **R=90 m 反向** 甩回 0。这个反向弯的「理想横坡」方向与端口强制的 **+17.95°**
   正好相反 → 车被横坡和弯道双重向外甩，坐舱视角看就是「先向内斜、紧接着向右延伸」的坡。

**改法：只换走线，f∈[−360, 0] 重建；f<−360 一字不动**

`Tools/tmp/make_design_v11.py` → `Docs/Design/TrackExt/design_h550w_v11.json`（5451 点，5674.3 m）

- **正交平面基底**（`Tools/tmp/port_frame.py`，所有末段几何计算的唯一基准）：
  `AX = normalize(PT 水平投影)`（→ f，`lat=0` 即端口轴线）、`AY = normalize(PR_h − (PR_h·AX)AX)`（→ lat）；
  位置 `P = PP + AX·f + AY·lat`，y 独立取原纵断面 `interp(f)`。
- **航向角剖面 θ(f)**：PCHIP 保形插值，`θ(−360)` 直接取上游实测 `dlat/df = −0.1335 (−7.606°)` 保证 C1；
  过零点 f=−96（横向极值处）、峰值 f=−48、末端斜率 `MN=−0.30 °/m`（不让 PCHIP 把末端曲率归零）；
  正向 θ 整体乘 k 二分使 `lat(0)=0`（残差用 `u³(10−15u+6u²)` 平滑阶跃吸收，两端一二阶导为 0）。
- **横坡/宽度/UV/ALONG/端口标架逻辑一字未改** —— `build_entry_mesh_v11.py` 与 v8 逐行相同，只换 `JSON/FBX/META`。

**结果**

| 指标 | 原（v8） | 新（v11） |
|---|---|---|
| 末 360 m 横向摆幅 | 35.4 m（+11.27 … −24.16） | **25.9 m（+11.27 … −14.65）** |
| 末 400 m 最小曲率半径 | **89 m @f=−20**（反向甩尾） | **131 m @f=−53** |
| 反向甩尾 | 有（R=90 急反） | **无**（单峰回正） |
| 生成器 `radius.min` | 90.3 | **151.1** |
| 柱子净距 min（扣半宽 10.7 m） | +5.66（#063） | **+2.92 @f=−134** |
| 接缝标架 | T.PortT/U/ R = 1.000000 | **同上，1.000000** |
| 端点位置误差 | 0.0000 m | **0.0000 m** |
| 拼接点 θ 连续 | — | **7.39° → 7.59°**（跨 2.02→1.01 m 段） |
| 折面（dip） | max 1.50 mm | **max 1.50 mm**（p95 1.44） |
| 截面 / quads / tris | 10,720 / 257,262 / 514,524 | 10,695 / 256,662 / 513,324 |
| 长度 / 起点 / 端点 | 5677.4 m / (641.527,550,1043.408) | 5674.3 m / **同** / (−302.939,51.536,−34.571) |

- 走廊约束（`port_frame.py` 的柱顶点净距表，`HALF=10.7`、`YBAND=7 m`）逐条核对：
  `f=−240 ≤+6`、`−220 ∈[−16,+13]`、`−200 ≤0`、`−180 ∈[−31,−1]`、`−140 ∈[−28,−9]`、
  `−120 ≤−9`、`−100 ≤−12`、`−80 ≤+2` —— **全部满足**。
- 出生点不变：地面 `548.9247`、`Player Car` 根 `549.2746`。
- 层/碰撞器：`Entry_Deck` layer=9、`Entry_Wall_L/R` layer=12，`sharedMesh==MeshFilter.sharedMesh` ✓。
- 出图：`Docs/Preview_20261128_Tail_v11/`
  `T1_plan_compare.png`（走线+曲率对比，最直观）、`A_driver_520…E_driver_90`、`F_oblique_same`（对齐旧机位）、`P3_outer`、`P4_chase`。

**踩坑（这一轮踩了两个坐标系，都是同一个坑的不同变体 —— 新会话务必先读）**

1. **不能用 3D 端口轴 `(PT, PR)` 当"平面横纵"基底**：`PR` 的 y 分量是 **−0.307**
   （因为端口本身 17.95° 横坡），横向偏移会把高度差混进来，
   3D 点乘读出的 `lat` 与真实平面 lat 差 8.7 m（f=−330 处 6.42 vs 15.13）→ 重建点偏 0.94 m → 拼接处 **−49.9° 折角（R=40 m）**。
2. **也不能用水平投影 `PTh/PRh` 直接当基底**：两者**不正交**，`PTh·PRh = −0.0245`。
   当基底会把点剪切 `0.0245·f`，f=−360 处凭空多 **8.82 m** → 拼接处 **+80.0° 跳变**。
   **必须 Gram-Schmidt 正交化**（`port_frame.AX/AY`，`AX·AY=4.6e−18`）。
3. **`np.interp` 必须切"单调后缀"**：整条入场段是 550 m 高的螺旋，端口轴上的 f 在螺旋段
   来回折（5230 个点里 **2053 个负差**），`searchsorted` 在乱序数组上会命中螺旋段 → 锚点/纵断面全取错。
   `load_orig()` 里 `i_tail = argmax(where(diff(F)<=0)) + 1` 之后**只用 `F[i_tail:]`**。
4. **半径不是靠"继续调参"能提上去的**：横向要退回 Δ 米、回程长 L 米，
   最优（三角形 θ 剖面、等曲率）的曲率峰值 ≈ `4Δ/L²` → 本段 Δ≈15 m、L≈108 m 得到 `R≈150 m` 上限。
   想再大只能**减小 Δ**，而 Δ 被走廊 `f=−100 ≤ −12` 卡住（#211/#119 必须从左侧绕）。
   实测 `D=0.86` 时 R 升到 145 但净距只剩 **+1.58 m**（蹭柱子），`D=0.92` 是拐点（R=131 / 净距 2.92）。
5. **`k` 缩放会让"峰值 A"变成冗余参数**：`A=12/16/22` 扫出来的 minR 完全一样 —— 因为正向 θ 被整体缩放去满足 `lat(0)=0`。

**备份 / 产物**

- 备份：`Docs/Backup_20261128_Tail/{design_h550w.json, build_entry_mesh_v8.py, RaceTest_NewTrack_2500.unity, entry_h550w_v8_live.fbx}`
- 产物：`build_entry_mesh_v11.py`、`design_h550w_v11.json`、`entry_h550w_v11.fbx`、`entry_h550w_v11_mesh.json`、
  场景内 `Assets/_Game/Environment/NewTrack/StoneForest/entry_h550w.fbx`（= v11）、`_dbg_sections_v8.csv`
- 工具：`Tools/tmp/{port_frame,build_tail_v11,make_design_v11,sweep_theta_v11,sweep_theta_v11b,plot_plan_compare}.py`、
  `Tools/tmp/{install_entry_v8,probe_seam_hit,shot_tail_v11,shot_tail_v11b,mcp_call}.cs|.py`

**遗留**

- **实车试驾仍是 P0**。这一轮只保证「几何平滑、无反向甩尾、无折角、走廊合法」，
  R=131 m 在 `V_DESIGN=25.814 (93 km/h)` 下需要 `v²/(gR)=0.52 g`，靠 5° 横坡（0.087 g）+ 轮胎余量够，
  但**刹车点/入弯速度要用户实际跑一遍确认**。
- `f=−360 … −620` 那一段还有一个 **+20 m 的右鼓包**（末段 S 的上半支），**没有动**：
  柱子顶点探针 `out_tail_pillar_verts.csv` 只覆盖到 `f=−358.5`，没有走廊数据不敢改。
  要一起修必须先补 `f∈[−700,−350]` 的柱顶点探针。

### 12.6ab 入场段整段 S 形根治：单一向内弯（2026-11-28 19:50，**FBX v12 已装机，场景已保存**）

**反馈（第七轮，用户截图 `屏幕截图 2026-11-28 173541.png`）**：「还是这里，这条路线是一个 s 形的，
我希望把它改成规整的向内弯，把 s 形修掉。不然还是会让车子飞起来。」
截图时间 17:35 早于 v11 装机（19:05），但**反馈有效**：v11 只修了 `f∈[−360,0]` 下半支，
截图里那段是上半支 `f≈−620…−360` 的 +20 m 右鼓包，原封未动。

**诊断（三个结论）**
1. v11 的 `θ` 在 `f∈[−800,−360]` 从 +20.7° 降到 −7.6°（f≈−460 过零），
   再在 `f∈[−360,0]` 回升到 +19° 后归零 → **两次变号 = S**，用户看到的正是这个。
2. 扩探针 `Tools/tmp/probe_pillar_verts_wide.cs`（f∈[−800,60]、y∈[40,150]）得 67 柱 / 16,105 顶点；
   `corridor_wide.py` 出 `f∈[−800,0]` 走廊表 → **中段净距 +30~100 m，空间充足**，
   但 `f≈−520` 可走区间只有 `lat≤−29` 或 `lat≥+9`（柱子把走廊切两段）。
3. **几何硬约束**：不移柱时「完全无 S」做不到——极限平滑 E（σ=56）仍留 1 拐点，只是 minR 131→280。
   出对比图 `Docs/Preview_20261128_Straighten_v12/V12_plan_compare.png` 让用户选，
   用户选 **D（移柱、彻底无 S）**。

**做法**
- 走线：`Tools/tmp/make_design_v12_final.py` 定参数（θ 剖面 `θ=20.64°·u^p`，`u=−f/700`，二分 p 使 lat(0)=0）
  → `p=4.3627`；`make_design_v12_install.py` 拼 `design_h550w_v12.json`（f<−700 保留原螺旋，5,231→5,581 点）。
- 网格：`build_entry_mesh_v12.py`（= v11 **逐行相同**，只换 JSON/FBX/META 三个文件名）→ `entry_h550w_v12.fbx` 覆盖 Assets。
- **挪 7 柱**（`Tools/tmp/shift_pillars_v12.cs`，Unity 侧逐顶点迭代 12 方向×3 m 步进）：
  | 柱 | 原净距 | 新净距 | 位移 |
  |---|---|---|---|
  | #168 | −9.80 | +3.52 | (−17.53, 6.45, 9.60) |
  | #211 | −9.13 | +5.06 | (24.42, −4.61, −12.33) |
  | #119 | −8.81 | +5.45 | (27.37, −4.61, −20.50) |
  | #133 | −7.55 | +4.53 | (−10.02, 3.69, 5.48) |
  | #124 | −0.68 | +5.02 | (5.01, −1.84, −2.74) |
  | #232 | +0.64 | +6.33 | (−5.01, 1.84, 2.74) |
  | #361 | +5.54 | +8.39 | (2.50, −0.92, −1.37) |
  `#010/#093/#351` 保持原样（#351 仍 −5 m 下沉）。

**自检（Blender 生成器）**：sections 1,890 / length 5,664.67 / ds 2.9988；
`radius.min=203.5`、`max RIGHT turn=0.84°/3m`（v11 是 131 / 更急）；
`T.PortT=UPV.PortU=RIGHT.PortR=1.000000`、`pos err=0.0000`、`along_end=5670.00`、
`width_end=19.260`、`end bank=−17.901°`；手性 inward 94.7% / outward 4.7%（末端端口段）；
密化到 10,649 截面、最大步长 0.656 m、折面 max 1.50 mm；拼接点 θ 20.64°→20.66° 连续。

**Unity 实测**：`install_entry_v8.cs` 重导 → Deck layer 9 / Wall 12 / MeshCollider sharedMesh 全对；
接缝 `n=(0.2304,0.9486,−0.2171)` vs `(0.2305,0.9486,−0.2170)`；
出生点地面 `548.9247` / 车 `(632.4941,549.2746,1051.2290)` 逐位不变；
柱 380 根 / collider 0 / shadowOn 0；全场景 tris **1,042,575**。
场景 diff 76 行，**全是 7 根柱的 m_LocalPosition override**；HUD 21 处 `m_SizeDelta` 与备份逐项一致。

**踩坑（本轮新增）**
1. **按 `F` 值切前缀会断路径**：螺旋段 `F` 来回折，`F<−700` 只取到 idx=4879 却漏了中间 721 个
   `F≥−700` 的点 → 拼接处半径塌到 **R=7.4**、生成器报 `BANK SIGN BUG`（其实是断裂不是横坡错）。
   **必须按索引切**：`i_cut=argmin(|F−F0|)`、`Pk=P0[:i_cut]`。v11 用 `F<−360` 没事是因为 −360 已在单调后缀区内。
2. 缩柱脚本里 `transform.position` 是**位移**（柱节点原点、几何世界坐标烘焙），对已挪过的 #119/#211 是**增量**，
   不要当绝对坐标覆盖。
3. `F0=−700` 的 θ 起点必须取上游实测 `dlat/df=+20.64°` 才能 C1；p 二分只调中段形状、端点 θ 固定。

**备份 / 产物**
- 备份：`Docs/Backup_20261128_V12Straighten/{RaceTest_NewTrack_2500.unity, entry_h550w_v11_live.fbx, design_h550w_v11.json}`。
- 产物：`Docs/Design/TrackExt/{design_h550w_v12.json, entry_h550w_v12.fbx, entry_h550w_v12_mesh.json, build_entry_mesh_v12.py}`。
- 工具：`Tools/tmp/{probe_pillar_verts_wide.cs, corridor_wide.py, analyze_s_v12.py,
  make_design_v12_final.py, make_design_v12_install.py, d_pillar_shift.py, shift_pillars_v12.cs,
  shot_v12.cs, verify_v12.cs}`。
- 出图：`Docs/Preview_20261128_Straighten_v12/`（`V12_plan_compare.png` 走线+曲率对比最直观；
  `H_oblique_same.png` 对齐用户截图机位，S 已消失；`A~G_driver_*.png` 沿程驾驶视角）。

**遗留**
- **第八次实车跑是 P0**：v12 只保证几何连续、无 S、走廊合法，minR 203 m 的刹车点/入弯速度要用户实跑。
- `f<−700` 的螺旋段未动；PORT_B 延伸（缺口 139.5 m）、AI 航点仍未开始。
- v12 全场景 ≈1.04M tris，上 Quest 2 前仍须降密。

### 12.6ac 可删除的「无敌」调试开关 VehicleGodMode（2026-11-28 20:10，已装机、场景已保存）

**需求**：「给车加上无敌状态，不然老是碰到路边就会损坏，其他的别改，到时候可以直接删掉无敌状态最好。」

**做法（零侵入）**：新增独立脚本 `Assets/_Game/Scripts/Vehicle/VehicleGodMode.cs`（`namespace VRRacing`），
场景根物体 **`VehicleGodMode`** 上挂一个实例。
运行期用反射把 `PG.VehicleDamageController` 的私有序列化字段 **`DamageFactor` 压成 0** ——
`OnCollision()` 里 `Mathf.Max(relVel, impulse) * DamageFactor > 1` 直接为假，**入库前就返回**：
不变形车身、不掉血（`DamageableObject`）、不砸掉可拆件/可动件。
**物理完全不动**：车照样被墙弹开，只是不再凹陷。

**为什么不是改 prefab / 改车辆代码**：`S34_Race.prefab`、`VehicleDamageController.cs` 属红线只读。
本方案 **md5 前后一致**（prefab `813e9122…`、`VehicleDamageController.cs` `699da696…`），
场景 diff **仅 +49 行**（新增 GameObject + SceneRoots 一条），HUD 21 处 `m_SizeDelta` 与备份逐项一致。

**删除方式（任选其一，无需其他回滚）**
- 删场景里的根物体 `VehicleGodMode`；或
- 删 `Assets/_Game/Scripts/Vehicle/VehicleGodMode.cs`。
组件 `OnDisable/OnDestroy` 会把 `DamageFactor` 还原成原值（实测销毁后立即回到 1），
所以「删掉就恢复原厂车损」。Inspector 上把 `godMode` 取消勾选是临时开关，同样即时还原。
`rescanInterval = 0.5 s` 重扫，按 **C 切车**后新车的 `VehicleDamageController` 也会被自动接管。

**验证（Play 实测，A/B 对照）**
| 步骤 | DamageFactor | 车身顶点哈希（36 mesh / 9,191 verts） |
|---|---|---|
| 开局（无敌 ON） | 0 | `19540.799404` |
| 直调 `DoSetDamage(force=50)` | 0 | `19540.799404`（**一字未变**） |
| +12 m 高度 28 m/s 砸地 + 10 s 翻滚 | 0 | `19540.799404`（**一字未变**） |
| 对照组：销毁开关（factor 还原 1）后同样直调 `DoSetDamage` | 1 | `19513.756536 → 21950.503348`（**明显凹陷**） |
出生点/车位不受影响：`(632.494, 549.274, 1051.229)`，`vel≈0`。

**产物 / 备份**
- 脚本：`Assets/_Game/Scripts/Vehicle/VehicleGodMode.cs`
- 场景：`Assets/Scenes/RaceTest_NewTrack_2500.unity`（根物体 `VehicleGodMode`，`godMode: 1`）
- 备份：`Docs/Backup_20261128_V12Straighten/RaceTest_NewTrack_2500_preGodMode.unity`
- 工具：`Tools/tmp/{install_godmode.cs, probe_damage.cs, check_godmode_runtime.cs, g_hash.cs, g_damage.cs, g_drop.cs, mcp_call_tool.py}`

### 12.6ad 主赛道「减速带」定性并修复：`Road_Deck` 顶面重铺 5 列 + 横坡平滑（2026-11-28 21:10，**网格已换、场景已保存**）

**需求**：「接近入口那里会抖，像是有减速带一样。」→ 追问后用 AskUserQuestion 让用户在三选一里定了
**「整条主赛道全磨平」**（不是只修接缝附近）。`Track_2500_Greybox / Road_Deck` 属红线只读，
所以走既有 `SeamFix/*_seamfix.asset` 网格覆盖机制 + 场景备份。

#### 定性：抖的不是中线，是「梯子」的两条边轨

| 检查 | 结果 | 结论 |
|---|---|---|
| 入场段截面平面度 | 折面 1.5 mm（§12.6z 已修） | 排除入场段 |
| 中线 `cy(s)`（4 m 窗） | pkpk 8.22 mm / **rms 0.20 mm** | 中线是光滑的 |
| 横坡 `k(s)` | 干净三角波（0 / −30 / −11.3° 平台），无振荡 | 宏观横坡没问题 |
| A/B 两条边轨高度 | **pkpk ≈ 0.4 m 噪声**，站距中位 1.56 m | **噪声全在 rails 上** |

`Road_Deck` 是「梯子」拓扑：**每个截面只有 2 个顶点**（偶 index = A 轨，奇 index = B 轨），
1,600 个截面、3,198 个顶面三角形（`Tools/tmp/rail_analyze.py` 用 ring 索引奇偶性证明）。
顶点 0–3,199 是顶面条带，3,200–16,004 是路缘墙/底面，**顶面顶点在墙区间有一份精确复制**，
所以任何位移必须两处一起动，否则开缝。

两个叠加的机制：

- **层 1 · roll jitter（滚动抖动）**：两轨高度差就是逐站横坡，逐站跳 ~0.08°（Nyquist 频率）。
  0.08° × 6.6 m 全宽 ≈ **12 mm 台阶，每 1.56 m 一次**，在 ±8 m 偏移处最明显；
  `off = 5 m` 的二阶差分中位 **0.79 %**、p99 **3.4 %**。
- **层 2 · 屋顶折痕（roof fold）**：每站只有 2 个顶点 → 2 个满宽三角形，表面沿对角线按
  **`f(1−f)·Δ(yB−yA)`** 起折。接缝处最高 **63 mm**，最后一环 **562 mm**。
  这就是「像减速带」的手感来源：车身每 1.56 m 被折痕顶一下。

#### 修法：三级，最后留下第三级

**v1 `Road_Deck_smooth1.asset`** —— Whittaker–Henderson（二阶差分惩罚）平滑横坡：
0.5 m 均匀网格、`λ = 300`、两端 12 m cos 渐变，`yA = cy − Wh/2·kT`、`yB = cy + Wh/2·kT`。
`off = ±5 m` 二阶差分 **0.79 % → 0.021 %**。
但接缝环不许动 → 63 mm 接缝斜坡还在，实测车体 `|accel|` rms 5.13→4.00、p95 12.09→8.97，只算半个药。

**v2 `Road_Deck_smooth2.asset`** —— v1 + 接缝锚 `anchor(s) = (k[0]−ks[0])·exp(−s/8)`：
接缝斜坡 **63 → ~28 mm**；0–4 m 段（off 5 m）bump rms **17.90 → 8.80 mm**。
位移 `|dy| max 126.7 mm / rms 11.1 mm`，首末环严格 0（8,002 个顶点：3,200 顶面 + 4,802 墙复制体一起动）。

**最终 `Road_Deck_flat1.asset`** —— 在 v2 的高度上**把顶面条带重铺成 5 列网格**（`NSUB = 5`）：
保留原 16,005 个顶点，新增 `NR×(NSUB−2) = 4,800` 个环内线性插值顶点（位置/法线/UV/UV2/切线全部插值），
顶面索引重排为每站 8 个三角形，非顶面三角形**原样追加**在最后。
折痕按 `(j/4)(1−j/4)` 分摊，最坏情况只剩原来的 **1/4**。

对账：顶面面积 old 5.2 m² → new 5.2 m²（**−0.007 %**，即纯重划分不改变曲面）；
三角形绕向一致 **345 / 不一致 1**（唯一那个是原有的接缝收尾三角）。
踩坑：第一版把新顶点索引从 `TOPV = 3200` 起（落在墙顶点区间里）又写了 `mesh.Clear()`，
结果 `vc=0 / 面积 +12.8 %`；改成 `vs.Length + i*(NSUB−2) + (j−1)` 并去掉 `Clear()` 后正常。

#### 实测：三套互相独立的证据

**① 场景内射线 vs 解析**：`probe_cs.cs` 每环 3 个横向位置向下打，最大差 **0.09 mm** —— 说明下面的解析模型可信。

**② 真实碰撞面采样**（`wheel_line.py`，按梯子三角形的真实索引做重心插值，不是解析）：

| 指标 | 原 `Road_Deck_seamfix` | `Road_Deck_flat1` |
|---|---|---|
| bump rms @ off 0 m | 5.78 mm | **0.02 mm** |
| bump rms @ off 2 m | 5.78 mm | **0.02 mm** |
| bump rms @ off 5 m | 5.78 mm | **0.69 mm** |
| bump rms @ off 8 m | 5.83 mm | **0.40 mm** |
| 屋顶折痕中位（`abs(Δ(yB−yA))/2`） | 11.8 mm | 6.1 mm |

**③ Play 内滑行 A/B**（同一路径 s = 5645…5740、不踩油门纯滑行，`coast_probe*.cs` + FFT 分带）：

| 频带 | 原网格 | `flat1` | 变化 |
|---|---|---|---|
| 车体 `abs(vy)` 加速度 rms | 5.11 m/s² | 4.47 m/s² | −13 % |
| 2–10 Hz | 1.412 | 0.395 | −72 % |
| **10–18 Hz** | **1.843** | **0.423** | **−77 %** |
| 18–40 Hz | 0.864 | 0.923 | 持平（车架自身，与路无关） |
| 40–100 Hz | 2.367 | 1.340 | −43 % |

10–18 Hz 正是「减速带」的体感频段，掉 77 % 即达标。

#### 代价 / 风险

- `Road_Deck` 三角 **12,796 → 22,390**，顶点 **16,005 → 20,805**；全场景 **1,042,575 → 1,052,169 tris**（+0.9 %）。
  桌面无感；将来 Quest 2 降密时这一项要一起算（顶面本身只有 12,792 tris，大头仍在石林/环门）。
- 顶面三角形数 ×4，但 UV 沿宽度线性插值 → 贴图不拉伸。4 张实拍
  （`flat_deck / flat_side / flat_high / flat_cockpit.png`）确认无新折面、无贴图拉丝。
- 流形检查：`non-manifold = 0`，`boundary = 19,206` 全是原本就存在的自由边（墙脚/端头）。

#### 回滚（一条命令，不需要手改场景）

`Tools/tmp/revert_deck_mesh.cs` 里把 `TARGET` 改成想要的网格名再跑一次 `exec_editor_script`：

| TARGET | 得到 |
|---|---|
| `Road_Deck_flat1` | 当前状态（最平） |
| `Road_Deck_smooth2` | 只平滑横坡、未平铺（保留折痕，但比原厂好） |
| `Road_Deck_seamfix` | 完全回到本次改动之前 |

备份 `Docs/Backup_20261128_deck_smooth/`：`RaceTest_NewTrack_2500.unity`（md5 `26dd31fa6588f62815738e5b0785de7e`）、
`Road_Deck_seamfix.asset`（md5 `02452bb16861ace473e22467cc7b60d9`）+ meta。
中间产物 `Road_Deck_smooth1.asset` 已删除（`SeamFix` 现存：`Guardrail_L/R`、`Kerb_L/R`、`Ring_Body`、`Road_Deck_flat1`、`Road_Deck_seamfix`、`Road_Deck_smooth2`）。

#### 产物 / 工具

- 网格：`Assets/_Game/Environment/NewTrack/SeamFix/Road_Deck_flat1.asset`（场景 + MeshCollider 均指向它，layer 9，renderer 开，bounds `(615.45, 70.04, 544.50)`）
- 诊断：`Tools/tmp/{rail_analyze.py, rail_profile.py, probe_cs.cs, probe_seam_grid.cs, probe_entry_seam.cs}`
- 生成：`Tools/tmp/{smooth_deck.py, smooth_deck2.py, smooth_deck3.py, smooth_deck_final.py, smooth_deck_v2.py, wheel_line.py}`
- 应用：`Tools/tmp/{apply_deck_smooth.cs, apply_deck_smooth2.cs, rebuild_deck_flat.cs, revert_deck_mesh.cs, deck_use_base.cs, deck_use_smooth1.cs, del_smooth1.cs}`
- 验证：`Tools/tmp/{coast_probe.cs, coast_probe2.cs, push_probe.cs, probe_wline.cs, probe_flat_qc.cs, probe_nrm.cs, qc_final.cs}`
- 预览：`Docs/Preview_20261128_Washboard/{washboard_diag.png, rails_and_bank.png, smooth_plan.png, flat_deck.png, flat_side.png, flat_high.png, flat_cockpit.png}`
- 驾驶路径：`Tools/tmp/{drive_path_seam.csv, drive_path_main.csv}`

#### 保存校验（2026-11-28 21:17 复核）

改完之后只做过「内存里换 mesh」，因此专门核了一遍**磁盘场景是不是真的引用了 `Road_Deck_flat1`**：

- `AssetPathToGUID(".../Road_Deck_flat1.asset")` = `82c48266bf88d7e4fb266d02d8b36ecd`，场景文本里 `m_Mesh: {fileID: 4300000, guid: 82c48266…, type: 2}` **存在**。
- 打开状态 `mesh=Road_Deck_flat1 vc=20805 tris=22390`，`colliderMesh=Road_Deck_flat1`，renderer 开、layer 9、bounds `(615.45, 70.04, 544.50)`。
- `scene.isDirty` 为 True 但 **`EditorSceneManager.SaveScene(scene, tmp, saveAsCopy:true)` 出来的副本与原文件 `diff` 为 0 行** →
  没有任何未保存内容，dirty 只是 Play 探针临时物体 add/destroy 留下的空标记。**别因为 dirty 就再存一次**（重存会再触发 HUD `m_SizeDelta` 归 0 的老问题）。
- 三角数换算见 §1.1 下方「三角数换算口径」（26,334 的差额是 3 台 inactive AI 车）。

### 12.6ae B 口出口段装机（B1a）：跨线净空实测只有 1.7 m 的真相与修法（2026-11-28 22:03，**场景已改并保存**）

**决策链**：用户给了一张参考图（暖色落日 + 白色斜拉桥 + 石柱 + 水面），说明那是**下一步换景**的参考，
当前先给 B 口接出口段 → 出设计（§`Docs/Design/TrackExtB/DESIGN_NOTES_EXIT.md`）→ 用户选
**「B1 挪五根柱 + 跨线」** → 实测发现净空不对 → 用户再选 **「A 抬 2.4 m + 箱梁收到 1.5 m」**（实际实现见下）。

#### 设计稿的 3.72 m 为什么是错的

原稿把净空算成「本段**桥面板底** → 入场段**中心线 +1.05 m 护栏**」，漏了两项：

1. 入场段在 B 口附近**横坡 17.95°**，把靠本段的**近侧护栏**抬到 `y=61.19`（比中心线高 3.4 m）；
2. 本段桥面下有 **5 m 箱梁**（灰模 `BODY_DEPTH=5.0`），不是 1.2 m 桥面板。

用 `Tools/tmp/out_cross_world.csv` 的**真实 Unity 顶点**重算：入场段护栏顶只在本段中心线平面下方
**3.31 m**，且正好落在 `a=−10.73`（外缘）——本段 +9° 横坡又把它抬 1.7 m → **5 m 箱梁侵入 2.89 m**。
已证「靠平面错位」无解：入场段中心线必须横穿 22 m 走廊，它的高侧护栏必然落在本段横坡抬高的那一侧。

#### 最终形态（用户选的 A，参数微调）

| 手段 | 值 |
|---|---|
| 箱梁收薄 | `body_depth` 5.00 → **0.45 m**（`s=38` 最薄），`s=185` 回 5.00；两端各 38 m / 55 m smoothstep 过渡 |
| 纵坡重解 | `−5.37% (s=0) → +10.2% (s=35) → +2.0% (s=95) → −10.0% (s=170) → −6.2% (s=250…1000) → 0% (s=1300)` |
| 结果 | **跨线净空 3.06 m @ s=35**；竖向加速度峰值 **2.96 m/s²（0.30 g）@ s=16**（原方案端口处本就 0.23 g） |
| 走线 | 长 **1,300 m**、minR **650 m**（前 440 m 转 −25°）、高程 60.63 → 10.00 m、横向漂移约 +461 m |
| 新端口 | `PORT_C = (-1473.138, 10.000, -143.932)`，切线 `(-0.996219, 0, -0.086878)`，纵坡 0% |

**关键实现点**（`Docs/Design/TrackExtB/exit_frames.py`，纯 numpy、无 Blender、被设计器与生成器共用）：

- 起端标架用 `smooth_w(F_BLEND, DS)[::-1]` 强制收敛到 `PORT_T/PORT_U/PORT_R`。
  **反了就会在 s=0 留 2.33° 转角、fold 2.55 mm**（首次就踩了这个坑，权重方向错）。
- 起端断言放到 `0.9995`：3 m 有限差分弦 vs 端口切线本身就差 0.6–0.9°（端口处纵坡变化快），
  断言只用来抓「切线打错字」，真正对齐靠 F_BLEND 混合。
- **UV `v` 从 `A0_UV = 2502.662` 续上**，不从 0 重开 —— 否则接缝处贴图会错一格。
- `s_sub`（加密后累积弧长）必须单独返回：`f['s']` 是 435 个设计节点，`f['P']` 是 2,991 个加密截面，
  混用会得出「无重叠」的假净空结论（踩过）。
- 箱梁渐变用 `thin = min(rise, fall)`；早先用 `np.minimum(up, dn)` 且分母写错，全程退化成 0.60 m。
- 末端高度修正必须**只在后段起作用**：`w = smoothstep((s−250)/(L−250))`。
  一开始用全长线性 `y += (PORT_C_Y−y[−1])·(s/L)`，把端口纵坡从 −5.37% 改成 −4.46%。

#### 挪的 5 根柱（`Tools/tmp/move_pillars_exit.cs`，已执行）

`Pillar_119 +(0,0,18)`、`Pillar_211 +(−14,0,30)`、`Pillar_044 +(−4,0,22)`、`Pillar_361 +(0,0,−8)`、`Pillar_364 +(0,0,20)`。
按新标架复测全程：挪后净距 `119 +7.14 / 211 +7.08 / 044 +7.56 / 361 +8.63 / 364 +8.17 m`；
**0 根 < 4 m、0 处碰撞**，最紧是 `Pillar_167 +4.30 m @ s=246.6`（未挪的那批里）。

#### 装机 + 复验（实测）

`Tools/tmp/install_exit.cs` → 根对象 `ExitApproach_1300m`，6 个子网格各 **23,922 tris**（合计 **143,532**），
Deck→layer 9、Wall→layer 12（各带 MeshCollider，`convex=false`），Body/Kerb 无 collider，
材质 `M_Track_Asphalt / M_Track_BodySide / M_Track_Rail / M_Track_Kerb`。

| 复验项 | 实测 | 判定 |
|---|---|---|
| 接缝位置 | `f=−0.05 → 60.6347`、`f=+0.05 → 60.6297`，两端外推到 `f=0` 都是 **60.6320**（差 0.01 mm） | ✅ |
| 接缝法线 | 主赛道末面 `(0.053511,0.979040,−0.196515)` vs 出口首面 `(0.059146,0.979369,−0.193231)`，夹角 **0.37°**；投到端口标架后**横坡分量只有 0.064°**，其余是纵向坡度（出口一开始就爬坡） | ✅ |
| 参照 | 主赛道**自身相邻面片**法线差已达 **2.87°** → 接缝比主赛道内部更平顺 | ✅ |
| 横坡连续 | 出口 `f=+0.3…+8` 恒 **−11.116°**、左右法线点积 **1.00000**（纯平面）；主赛道 `f=−8…−4` 恒 **−10.887°**，过渡 0.23° | ✅ |
| collider | 恰 3 个、layer 正确 | ✅ |
| 出生点 / 车 | `Player Car @ (632.494, 549.275, 1051.229)`，与记录一致 | ✅ |
| HUD | 14 处 `m_SizeDelta` override，7 个非零值与 12 份历史备份**逐字一致** | ✅ |
| 全场景 tris | **1,194,040**（active + renderer.enabled 口径）；退出段自身 143,532 | ✅ |

**PORT_C 之前报 `hit=False` 是探针错**：用端口标架的 `L` 当末端横向、用 `−T` 当回退方向，
在转过大弯的末端完全对不上（偏 10.9 m）。改成从末端顶点簇中心直接下打，`f=0` 处 `y=10.0001`
稳定命中 `Exit_Deck` —— 末端桥面正常、无缺面。

#### 事故：退出段被实例化了两次（已修）

`Tools/tmp/verify_dup.cs` 查出场景根下同时有 `ExitApproach_1300m` 和 **`exit_1300`**，
同一 FBX（guid `89da5df77571cf24a909c40a81991d34`）、位置完全重合。
`exit_1300` 是**未配置的裸副本**：全部 layer 0、材质是 FBX 自动生成的 `M_ExitDeck/M_ExitRail`、
另多带 3 个 **layer 0 的 MeshCollider** → 多 143,532 tris、路面 z-fighting、layer 0 上重复碰撞体。
已用 `Tools/tmp/cleanup_exit_dup.cs` 删除，三角数 1,337,572 → **1,194,040**。
**教训：装机脚本的「幂等清理」按 `go.name` 匹配太弱，要按「源 prefab guid」清。**

#### 备份 / 回滚

- 装机前：`Docs/Backup_20261128_ExitPre/`（md5 `db1737f2fba830353479231223073fc2`）
- 装机后：`Docs/Backup_20261128_ExitInstalled/`（md5 `8a8b619c3c6faa44a24c61281f1fcdac`）
- 回滚：删场景根 `ExitApproach_1300m` + 把 5 根柱的 `transform.position` 减去各自增量 + 还原上面那份备份。
  柱位移是**增量**（柱节点原点在 0、几何世界坐标已烘焙），再挪会在当前值上叠加。

#### 产物 / 工具

- 设计：`Docs/Design/TrackExtB/{exit_frames.py, design_exit_final.py, design_exit_final.json, build_exit_mesh.py}`
- 生成：`Assets/_Game/Environment/NewTrack/StoneForest/exit_1300.fbx`（3.87 MB）+ `exit_1300_mesh.json`
- 应用：`Tools/tmp/{install_exit.cs, move_pillars_exit.cs, cleanup_exit_dup.cs}`
- 复验：`Tools/tmp/{verify_exit.cs, verify_exit2.cs, count_tris.cs, verify_dup.cs, scene_diff_audit.py, hud_sizedelta_audit.py}`
- 场次 diff 审计（16 hunks 全部归因，附 `hud_sizedelta_audit.py` 的 13 份备份对照表）：
  0–6 = HUD `m_SizeDelta`（`ExitPre` 那份备份是坏的，全 0；当前与 12 份基线一致）、
  7–8 = 石柱 044/364 的**新增** position override、9–12 = 石柱 119/211/361 的位移、
  13–14 = 两个 `PrefabInstance` 块、15 = 场景根列表 +2 项。

### 12.6af 出口段桥墩：把「飘着的路」变成跨海长桥（2026-11-28 22:45，**场景已改并保存**）

**起因**：出口段装完后从外部一看，1,300 m 高架**下面一根墩都没有**，就是从海上 10~65 m 飘过去的一条路。
用户在当前这轮选了「给出口段加桥墩」。

#### 布点：先把地基数据导出来，再离线算

新增 `Tools/tmp/dump_roads_world.cs` → `Tools/tmp/roads_world.csv`（`Road_Deck` 20,805 /
`Entry_Deck` 85,196 / `Exit_Deck` 23,932 / 两个 `*_Body`，共 23.9 万世界顶点）
+ `Tools/tmp/pillars_now.csv`（380 根石柱的当前包围盒，**含已挪过的 5 根**）。

之后布点全在 `Docs/Design/TrackExtB/plan_piers.py` 里离线算，不用来回问 Unity：

- **别的路压着头**：主赛道/入场段顶点落在墩体水平投影（顺桥 ±4.6、横桥 ±6.6）内且低于墩顶 → 该站位作废；
- **石柱净距**：墩心到柱轴水平距离 − 柱半径 > 墩半宽 + 6 m。

1 m 精度扫全段，**只有 `[42,71]` 和 `[84,110]` 被占**——正是跨线区（入场段在下面）。
从 `s=140` 起按 75 m 均匀推进（局部 ±18 m 找空位）→ **16 根，`s=140…1265`，间距全部 75 m**。

#### 尺寸 / 材质

柱顶 **5.8×9.2 m** → 柱底 **6.8×10.8 m**（收分）；盖梁 **7.2×12.2×1.6 m**，与箱梁底面**平行**的斜盖板；
墩底 `y=−14`（海面 `y=2` 以下 16 m，「半淹柱基」）。材质 **`M_StoneRock`**（石林同一套），
**无 collider**、layer 0。单对象 `ExitPiers`，**384 tris**（16 × 24）。

#### 三个必须踩对的几何点（都是本轮真踩到的）

1. **柱顶面要用完整 3D 轴 `T/R`（含纵坡），底面用水平轴 —— 分开算**。
   第一版把 `T/R` 水平化后拿去算顶面，`top_max == top_min`，横坡被抹平，柱顶与箱梁底面裂出 1.5 m 楔形缝。
2. **盖梁必须与箱梁底面平行**。第一版做水平箱、顶面锚在 `top_max+0.45`：箱梁底面在 12.2 m 宽的盖梁上
   有 **1.27 m** 落差 → 盖梁只在**高侧**露头 1.18 m、**低侧整个埋进箱梁**。改成「顶面贴箱梁底面、
   底面沿 `−U` 平移 1.6 m」后，四周腰带厚度均匀 1.5 m。
3. **盖梁顶再顶进箱梁 0.1 m**，否则两个面共面 → z-fighting。

#### 复核

| 项 | 实测 |
|---|---|
| 逐墩墩心向下射线（mask 1<<9） | 全部命中 `Exit_Deck`，桥面比盖梁顶高 **1.6~5.7 m**（正好是箱梁厚度） |
| 盖梁顶 vs 箱梁底面（解析） | 盖梁在 `top_max+0.5`，箱梁底面外缘最高只到 `top_max+0.27` → 处处嵌入、无缝隙 |
| 三角数 | 1,194,040 → **1,194,424**（+384 = 16×24，完全对上） |
| HUD | 7 个非零 `m_SizeDelta` 未变 |

#### 已知遗留

- **末端约 100 m 桥面贴水面**（`s=1265` 盖梁顶 4.00、海面 2.0），墩子几乎全淹，读起来像贴水长堤。
  这是纵坡降到 `y=10` 的必然结果，等下一站接上去再定要不要抬。
- 桥墩是矩形棱柱，与石林天然风化柱体形态差明显（刻意：人造 vs 自然）。要更「巨石」，
  把柱身换成 6/8 边棱柱即可，`build_pier_mesh.py` 里换截面顶点表。

#### 产物

- 生成：`Docs/Design/TrackExtB/{plan_piers.py, pier_plan.json, build_pier_mesh.py, exit_piers_mesh.json}`
  → `Assets/_Game/Environment/NewTrack/StoneForest/exit_piers.fbx`（22 KB）
- 装机：`Tools/tmp/install_piers.cs`（幂等清理按名字**和**源 prefab guid 都扫 —— §12.6ae 的教训）
- 预览：`Docs/Preview_20261128_Piers/`（postcard / elevation / from_sea / colonnade / closeup / from_port / end）
- 文档：`Docs/Design/TrackExtB/DESIGN_NOTES_EXIT.md` §10

### 12.6ag 两根石柱穿过入场段路面（**是我上一轮挪柱造成的**，已修，2026-11-28 22:5x）

**发现**：用户截图指出 B 口右侧两根石柱直接插在路面上。

**根因**：§12.6ae 给出口段让位时挪了 5 根柱，其中 `Pillar_211 −14x+30z`、`Pillar_119 +18z`。
当时只用**平面净距（到出口段走廊）**判定，**没查「柱顶是否高于任一路面」**。移动后：

| 柱 | 移动前横偏 | 移动后横偏 | 结果 |
|---|---|---|---|
| `Pillar_211` | −21.6 m | **+5.56 m** | 挪到入场段正中间 |
| `Pillar_119` | −22.35 m | −13.32 m | 压入场段左缘 |

**真实顶点测量**（`dump_pillar_clash_verts.cs` → `pillar_clash_verts.csv`）：

- `Pillar_211`：`y>62` 的顶点横偏 `[−7.14, +11.28]`，**39 个顶点戳出路面、最高 31.70 m**；
- `Pillar_119`：**17 个顶点戳出、最高 17.33 m**；
- `Pillar_168`：**0 个** —— 用包围盒半径扫出来的假阳性（r=12.13 但实际体形偏细，横偏 20.3 m 已在路外 9 m）。

> **教训**：柱间「净距」的平面判定不足以防穿路。必须加第二条：**柱顶 y 与足印内路面 y 比高低**。
> 且包围盒半径 `r` 会把假阳性扫出来，定性要看真实顶点（`pillar_clash_verts.csv` 那种 dump）。

**为什么不能靠挪**：`Pillar_211` 在**入场段（上）与出口段（下）之间**被夹住 ——
向一侧（+r）挪 20.6 m 会撞上 `Pillar_063`（净距 −0.9），向另一侧（−r）挪 24.8 m 会压**出口段桥面**（净距 −11.09）。
两侧都堵死。

**采用的修法：整体下沉**（沿用 `Pillar_351` 的先例，顶穿类冲突下沉有效）

| 柱 | 原柱顶 | 新柱顶 | Δy | 新柱底 |
|---|---|---|---|---|
| `Pillar_211` | 94.76 | **52.97** | **−41.79** | −83.90 |
| `Pillar_119` | 78.00 | **50.89** | **−27.11** | −69.23 |

下沉量算法：`目标柱顶 = 足印内最低路面 y − 1.2(桥面板) − 5.0(箱梁) − 2.0(安全间隙)`。
即柱顶落在**桥底以下 2 m**，读起来像「石柱托着高架」，而不是被切断悬空。

**复核**

| 项 | 结果 |
|---|---|
| `find_pillar_clashes.py` 全量重扫（380 根 × 3 条路） | **0 处穿路** |
| 顶点级复核（真实顶点 vs 三条路面） | 两柱 **0 个顶点高于任一路面**，`Pillar_211` 到路面最近水平距 0.05 m（在桥下，不穿） |
| 三角数 | 1,194,424 **不变**（下沉不改拓扑） |
| HUD `m_SizeDelta` | 7 个非零值未动 |
| 场景 diff vs 上一备份 | **仅 2 行**（两柱 `position.y`），零副作用 |

**产物**：`Docs/Design/TrackExtB/find_pillar_clashes.py`（包围盒粗筛）、
`Tools/tmp/dump_pillar_clash_verts.cs`（真实顶点 dump）、`Tools/tmp/sink_clash_pillars.cs`（下沉+保存）、
`Docs/Preview_20261128_PillarFix/`。备份 `Docs/Backup_20261128_PillarFix/`（场景 md5 `cad8cb2e`）。

---

### 12.6ah 接力 · MCP 基线复核 + 螺旋景观方案「提出又作废」（2026-11-30 上午，**场景一行未动**）

**① MCP 连通性 + 基线复核（只读）**：拉起 `codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing`，Unity Bridge（localhost:50151）连上、HTTP 200。`state_snapshot.cs` / `count_tris.cs` / md5 全量核对：场景 `cad8cb2e`、权威 tris **1,194,424**、出生点 `(632.4941,549.2746,1051.2290)`，与 11-28 打包基线逐项一致。

**② 新工具**：`Tools/tmp/check_deck_probe.cs`（只读）。起因：`state_snapshot.cs` 报 `Road_Deck_flat1 -> MISSING` 是假警报——它按 GameObject 名找，而 flat1 是 `Road_Deck` 的 MeshFilter 上挂的 asset。实测 `mesh=Road_Deck_flat1, path=Assets/_Game/Environment/NewTrack/SeamFix/Road_Deck_flat1.asset, tris=22390`，覆盖正常。该假警报 + `state_snapshot.cs` 的 `TOTAL_ACTIVE` 多算 3,837 已记入长期记忆坑表 §28。**以 `count_tris.cs` 为准**。

**③ 螺旋景观方案（全部作废，勿再推进）**：用户先说「做螺旋处的场景」，选了「加周边景观氛围 + AI 概念图」→ 出了石环/石柱林氛围图 3 张（00:56，目录 `Docs/Preview_20261130_Spiral/`）。用户否定「石头参与」，改为新意象：**一把巨剑立在螺旋中轴，雕塑立在赛道之外，巨人握剑柄**，且**雕塑等用户自己找参考**。按此出巨剑参考图 3 张（01:21–01:22，`Docs/Preview_20261130_Spiral/Sword/`：正面全貌 / 低角度全貌 / 剑柄特写）。**09:23 用户看完说「算了，取消这个计划，好丑啊」→ 整个方向作废。** 概念图留作存档，不要再据此落地。全程场景未改、无需回滚。

**④ 用户能力询问**：问「可以看视频吗」。答复：不能直接播放，但可用 Blender 抽帧成 PNG 后逐帧看；环境无 ffmpeg/OpenCV，Blender 在 `D:\steam\steamapps\common\Blender\blender.exe`。后续若用户给视频路径，按此流程处理。

**⑤ 当前待办不变**：**P0 实车跑仍是唯一阻塞项**（用户做，7 km 验 v12 走线 / 磨平段 / 出口段），反馈未到前不动车辆物理与走线。P1/P2 见文首 §待办。螺旋景观不再列在待办内。

---

### 12.6ai 跨海斜拉桥：设计 → 首装回滚 → 独立场景 → 流式切换 → 天空海面氛围（2026-11-30 全天，**主场景已改并保存，桥在独立场景**）

> 这一节把 11-30 一整天的桥线全部收进来。同日还做了**哥特渡槽城 Blender 复刻**（v1→v42，最后只留主教堂），
> 未进 Unity，产物在 `Docs/Design/GothicCity/`，记在当日日志；螺旋段「巨剑 + 巨人」方案 09:23 作废，不再提。

#### ① 设计（CSB1-v1 → CSB2-v2）

用户给的参考图：**白色双塔斜拉桥 + 橙红落日 + 深蓝海面**（`D:\picture\微信图片_20261128150117_359_30.jpg`），
要求接在 `PORT_C=(-1473.138, 10.000, -143.932)` 的断口上。规矩照旧：**先出设计稿，场景一行不动**。

- **CSB1-v1**：1,700 m、塔高 145 m、主跨 500 m、桥面宽 26 m。用户反馈「**桥不够高，不够大**」。
- **CSB2-v2**（定稿）：**2,600 m 直线**（无曲率 → 横坡恒 0，与 PORT_C 的 0 横坡天然严丝合缝）、
  纵坡 `10 → 46（主跨平段 s≈920–1680）→ 20`、峰值 +7.01 % / 谷值 −5.20 %、**塔高 240 m**、
  **主跨 800 m**、两组门式双柱塔（s=900 / 1700）、**160 根扇形索**、**18 根引桥高墩**（间距 90 m，墩底 y=−14）、
  末端 `PORT_D=(-4063.307, 20.000, -369.814)`。
- 接缝实测：位置误差 **0.0000 m**、`T·PortT = 1.000000`、横坡 0↔0，**不需要 F_BLEND 过渡段**。
- 前方 740 m 内 **0 根石柱**（石林最外缘 x≈−731），**不用挪柱**。

**效果图分两版**：PBR 版 `bridge_effect.png`（用户嫌「太光滑、太写实」）→ 用户给出 **6 条扁平化规格**
（全 Unlit 纯色 / 天空纯 `#0A2AA8` / 落日纯橙 `#FF4500` **圆形**面片 / 桥纯白 / 海面深蓝+镜面倒影+**横向拉丝** / 全局抗锯齿），
实现为 `render_stylized.py` → `bridge_flat.png`（**最终交付以此为准**）。

#### ② 首次装进主场景 → 用户「赶快还原」→ 全量回滚

15:45 按用户「装机吧，按这版进 Unity」执行，md5 `cad8cb2e` → `1579cda5`，世界 **1,228,331 tris**，
装了 `Bridge_CableStayed` + `Bridge_Sun`（96 边圆盘）+ `Bridge_Mirror`（y=2 镜像组）+ 纯色天空/关雾/换海面/关阴影。

**用户立刻反馈「不对，我的天，赶快还原」**，全量回滚：

1. 备份场景复制到 `_RestoreTemp_Bridge.unity` → Refresh → `OpenScene` 卸载当前（dirty=False）；
2. 用 `Backup_20261130_BridgeInstall/` 的 `.unity` + `.meta` 覆盖 → `OpenScene` 切回 → md5 回 `cad8cb2e`；
3. **残留修复（关键）**：全局阴影存在 `ProjectSettings`，**不在场景文件里** —— 装机把 `ShadowQuality` 从 `All(2)`
   改成 `Disable(0)`，还原场景根本不动它，必须单独用 `(ShadowQuality)2` 恢复；主光恢复 Soft/1.15。
4. 删 `_RestoreTemp_Bridge.unity` + 整个 `BridgeExt/` 资产目录；
5. 终验：md5 `cad8cb2e` / 1,194,424 tris / HUD 7 非零值 / skybox=`M_ColdSky` fog=True shadows=2 / 桥对象全无。

> **教训**：①`ROLLBACK_install.txt` 被重复装机覆盖成装机后值，**不可用** —— 备份的场景文件才是唯一可靠还原源；
> ②全局设置（阴影/天空/雾/环境光）横跨 `RenderSettings` + `ProjectSettings`，回滚必须逐项核对。

#### ③ 改成独立场景 `Bridge_Standalone.unity`（用户明确要求）

用户三条意见：①**不要塞进石林场景，要做独立场景**，将来石林出口走着走着切过去；②上次装满氛围「全部是蓝色根本看不清」；
③**先只导模型，氛围之后填**。

- 新场景：`Bridge_CableStayed`（FBX 实例，6 网格 **19,328 tris**）+ 中性浅灰 Lit 材质 + 深灰背景 + 方向光 2.0 + 平坦环境光。
  **无天空盒 / 无雾 / 无海面 / 无太阳 / 无倒影**。
- 材质分层（全部 `_Cull=0` + `_DOUBLE_SIDED`）：`M_BridgeDeck` 0.26（沥青深灰）/ `Wall` 0.90 / `Body` 0.72 /
  `Tower` 0.94 / `Cable` 0.86 / `Pier` 0.80。
- `Bridge_Deck / Body / Wall` 带 MeshCollider。主相机 `(-1900,430,780) → (-2768,120,-257)` fov 42。
- Build Settings 加 `Bridge_Standalone.unity`（index 2）。**主场景 md5 仍 `cad8cb2e`，一行未动。**

> 坑：①坐标修正 `U()=(-x,-z,y)` 是**镜像变换（det=−1）**，模型面朝内，URP Lit 必须双面，否则只见轮廓线；
> ②Codely 脚本里 `foreach{...}` 块语句报 CS1026，改 `for` 循环。

#### ④ 方案 2：Additive 预加载 + 到接缝关渲染（`BridgeSceneStreamer.cs`）

**不能用 `LoadScene` 硬切** —— 车/相机/HUD 都在主场景里，硬切会一起卸掉。做法：

```
along = dot(player.position - PORT_C, PORT_C.forward)     // 负=还没到

along > -400  → LoadSceneAsync("Bridge_Standalone", Additive)
                加载后把桥场景自带的 Camera / AudioListener / Light 全部 disable（避免双相机双灯）
along >  -60  → 把 9 个石林根对象的 Renderer.enabled = false
                （Track_2500_Greybox / StoneForest_Pillars / SkyRings / EntryApproach_550m /
                  ExitApproach_1300m / ExitPiers / Preview_Ground / RingGates / Sea_Surface）
                ★ collider 全部保留 —— 车不会掉
```

- 带 `OnGUI` 调试浮层（`state` / `along` / `atmoT` / `seaAlpha` / `fogDensity`）和 `[ContextMenu] Restore`。
- `OnDisable` / `OnDestroy` 自动 `RestoreAtmosphere()`；**删掉这个根对象即完全还原**。
- 主场景：md5 `cad8cb2e` → `1dc92bd0`（**唯一改动就是新增这一个根对象**），1,194,424 tris 不变。

> 坑：①Play 态必须 `exec_runtime_script`；②`rb.linearVelocity` 在团结引擎不存在，是 `rb.velocity`；
> ③退出 Play 后场景 `isDirty=True` 且内存里 HUD 已被污染为 0 —— **此时绝不能 SaveScene**，必须 `OpenScene` 重载。

#### ⑤ 天空 + 海面氛围（`BridgeSky.shader` / `BridgeSea.shader`）

用户问「桥的氛围和石林截然不同，能做到自然变换吗」→ 能，且**必须**做成渐变：

天空盒、雾、环境光都是 `RenderSettings` 上的**全局参数**，没法只对桥生效。做法是沿 `along` 把整套参数连续插值。
**`_Blend = 0` 时天空 shader 输出精确等于石林此刻的雾色**（视觉等价），所以 skybox 可以提前挂上而零跳变 —— 这是「自然过渡」成立的基础。

| 参数 | 石林侧 | 桥侧 | 区间 |
|---|---|---|---|
| `BridgeSky._Blend` | 0（= 雾色） | 1（`#0A2AA8` + 落日） | −650 → −50 |
| `BridgeSea._Alpha` | 0 | 1 | −650 → **−140**（必须早于 swap，否则关掉石林海面会露底）|
| `fogDensity` | 0.0012 | **0.00011** | 同主区间，**exp 空间插值**（线性会让「不太浓」阶段拖太久）|
| `fogColor` | 石林现读值 | `#163499` | 同主区间 |
| 环境光 sky/eq/gnd | 石林现读值 | `#8CA1F2` / `#6B80C7` / `#1F2E5C` | 同主区间 |

- **几何天穹不可行**：`Desktop Camera` far clip 只有 **3000 m**（`Main Camera` 1000 m），桥长 2600 / 塔高 240 必被裁。
  skybox 是无穷远、不吃 far clip，唯一可行路线。落日用 `acos(dot(dir, sunDir))` 画角，任何视角都是正圆。
- 石林自带的 14 km `Sea_Surface` 会被一起关掉 → 桥场景新增 `Sea_Surface_Bridge`（**14000²，y=2**，Transparent + ZWrite Off）。
- 海面「横向拉丝」= **世界空间沿 Z 的平行直线**（禁同心圆）+ 100 m 切段随机错相；
  落日倒影带 `halfW = dist*tan(角) + minWidth`，`band = 1-smoothstep(halfW*0.78, halfW*1.04, perp)`。

**Play 实测**（`exec_runtime_script` 推车）：along −750/−650 → `atmoT=0.00`；−550 → 0.07；−450 → 0.26（桥场景已加载）；
−350 → 0.50；−150 → 0.93；0 → **`state=swapped`、atmoT=1.00**，之后再无变化。**全程无跳变。**

主体 md5：`1dc92bd0` → `40cd5f32`（streamer 新增 bridgeSky/bridgeSea 引用）→ `7ab7448f`（提亮后，**当前**）。

#### ⑥ 用户「太暗了感觉，好奇怪」→ 九成是截图 bug

项目是 **Linear 色彩空间**。`RenderTexture`（哪怕写 `RenderTextureReadWrite.sRGB`）和 Game View back buffer
读回来**都是 linear 原值**（实测 0.5 进 0.5 出），`EncodeToPNG` 直接存 → 图比屏幕**暗 3~4 倍**。

**铁证**：`d_sky_asis.png` 天空像素 `(1,5,72)` 反推 linear `(0.0039,0.0196,0.2824)` = 材质 `_ZenithColor (0.0026,0.0177,0.2809)`。
同一片天空在 `shot_atmo_v2.cs`（做了编码）里是 `(13,38,156)`，在 `drive_atmo2.cs`（没做）里是 `(11,12,42)`。

顺手修掉**三处真·偏暗**：①天顶色比地平线暗 28 % → 齐平；②桥侧雾色 `#0E1E4D → #163499`（原来远景被吞成黑块）+ 密度 0.00016→0.00011；
③海面 `_DeepColor #0F2C60→#133375`、`_NearColor→#214A9E`；④环境光三色提亮。

**倒影带发粉根治**（第二次踩）：橙+蓝线性 `lerp` 中间必过粉紫。三条一起改 —— 过渡带收窄到 `smoothstep(halfW*0.78, halfW*1.04)`、
距离方向不衰减（一路橙到地平线才接得上天空落日）、调制 0.90~1.00；**外加顺序改成「先融地平线、再叠倒影」**。
实测全程 `(253,69,59)/(252,69,56)/(255,69,22) ≈ #FF4500`。

**两个假警报**（别再排查）：①`L_p300` 天空变灰 —— 相机 y 固定 12.6 m，桥面 s=300 已爬到 17 m，相机穿到桥底了；
②`d2_p060` 两侧浅紫带 —— 是箱梁侧面（白材质吃蓝环境光），不是海面（`_Alpha=0` 隔离可证海面是 `(22,59,132)` 深蓝）。

#### ⑦ 本轮终态

| 项 | 值 |
|---|---|
| 主场景 md5 | **`7ab7448f`**（相对 `40cd5f32` 只改了颜色/密度/环境光数值）|
| 三角数 | **1,194,424**（世界 1,189,483 + 车 4,941）不变 |
| 桥场景 | `Bridge_Standalone.unity`，md5 `13eebdc0`，含海面共 **19,330 tris** |
| HUD | 7 个非零 `m_SizeDelta` 完好（归零事故修过两次，见 §12.6ai⑥ 与 `DESIGN_NOTES_ATMO.md` §6）|
| 已验证 | 流式切换全区间无跳变、接缝无台阶、颜色正确（编码后）|

**待做**：①桥改 Unlit 要去蓝、要纯白 ②白桥倒影（现只有橙色落日带，桥体无倒影）③斜拉索加粗（亚像素走样）
④接缝雾门/淡入 ⑤回程（桥→石林，`Restore()` 未自动触发）~~⑥桥面车道线~~（已完成，见 §12.6an）。
详见 `Docs/Design/BridgeExt/DESIGN_NOTES_ATMO.md` §8 与 `START_HERE.md` §4-P1。

**新增文件**：`BridgeExt/Shaders/{BridgeSky,BridgeSea}.shader`、`Materials/{M_BridgeSky,M_BridgeSea,M_Bridge*}.mat`、
`BridgeSeaQuad.asset`、`Scripts/BridgeSceneStreamer.cs`、`Assets/Scenes/Bridge_Standalone.unity`。
工具：`Tools/tmp/{install_atmo_v2,shot_atmo_v2,shot_live_rt,drive_atmo2,reload_scene,install_bridge,revert_bridge_install}.cs`。

### 12.6aj B 口（出口段起点）接缝「三角凸起」修平（2026-12-01，**场景已保存**）

**用户反馈**：「修一下出口位置，a 点那里，连接处那里有一个三角形突起，得修平」。

**定位：不是新问题，是 §12.6x 的镜像**。`build_greybox.py` 只把 `idx=0`（PORT_A 侧）的端点环硬写成端口规格，
**末环（PORT_B 侧）没做**，所以倒数第 2 圈仍用自然标架。2026-11-28 只修了 A 口那一圈，B 口一直带着。

实测（`Tools/tmp/probe_rings_B2.cs`，端口坐标系）：

| 环 | 左缘 h | 中 | 右缘 h | 判定 |
|---|---|---|---|---|
| f=0（端口环） | 0.000 | 0.000 | 0.000 | ✅ |
| **f≈−1.51** | **+0.561** | 0.000 | **−0.561** | ❌ 扭转 **2.925°** |
| f≈−2.98 | 0.000 | 0.002 | 0.0000 | ✅ |

顶面是 **h = k·lat（k≈5.1 %）的线性倾倒**，绕中线回转 2.925° 即可。同一圈护栏/路缘/箱梁盖同步偏
（护栏顶 1.723 / 0.574，应 1.15），视觉上就是 1.5 m 内鼓起 0.56 m 的**三角楔**。

**修法**：`Tools/tmp/fix_seam_B.cs`，照抄 §12.6x（绕 `PT` 转 φ，法线同转），只动 f∈[−2.10,−0.95] 那一圈，
影响 `Road_Deck 13 / Ring_Body 5 / Guardrail_L 14 / Guardrail_R 14 / Kerb_L 14 / Kerb_R 14` 个顶点。
新资产 **`SeamFix/*_Bfix.asset`**（**没有覆盖** A 口的 `*_seamfix`），场景存 prefab override。

**验证**
- 该圈左右缘：`0.000/0.000`（Deck）、`1.16/1.14`（护栏）、`0.09/0.06`（路缘）、`−1.187/−1.213`（Body）。
- 残差表：修前同一 f 行左右差 **52 cm** → 修后 **4 cm**；沿 f 仍平滑（端口 −5.37 %→+10.2 % 纵坡过渡，属设计）。
- 三角数 **1,194,424 不变**；场景 diff **36 行**（6 个对象 × MeshFilter + MeshCollider），红线对象布局/标高未动。
- HUD 7 个非零 `m_SizeDelta` 完好（`hud_sizedelta_audit.py` 逐字对齐）。
- 主场景 md5 `7ab7448f` → **`3033b8a2`**；备份 `Docs/Backup_20261201_SeamB/`。
- 出图：`Docs/Preview_20261201_Seam/`（修前）与 `Docs/Preview_20261201_SeamB/`（修后），同机位 s1~s6。

**踩坑 / 备忘**
1. `seam_fix2.cs` 里写的 `*_seamfix.asset` 路径**会覆盖 A 口那批**，做 B 口必须换后缀（用了 `_Bfix`）；
   同一脚本还被 `Tools/tmp/revert_deck_mesh.cs` 的 `TARGET` 引用，回滚时记得加 `_Bfix` 这一档。
2. 判「有没有修对」只看**同一 f 行的左右缘差**，别看绝对值：绝对值里混着纵坡过渡，本来就会变。
3. 出图必须先做 sRGB 编码（`L2S`），否则接缝的明暗差会被放大成假问题（§12.6ai⑦）。

---

## 13. 坑位总表（从 MEMORY.md 迁移，2026-12-01 归档）

> 这些是踩过的坑，按「工具 / 几何 / 判据」三类排列。以后遇到同类现象先扫这里。

### 13.1 工具链

1. 外部覆盖 FBX/shader 后必须 `AssetDatabase.ImportAsset(..., ForceUpdate|ImportRecursive)`；重导会重置 layer（Deck 9 / Wall 12）与 collider。
2. `exec_editor_script` 强制切回 Edit Mode；Play 态取状态用 `exec_runtime_script`。MCP 未注册时直连 `POST http://127.0.0.1:8765/mcp`（initialize 取 mcp-session-id，tools/call 必填 `script` + `summary`）。
3. HUD 的 `m_SizeDelta.x` override 共 14 个，其中 **7 个非零**：`61.4 / 35.73 / 39.07 / 32.34 / 34.8 / 61.4 / 35.73`，这才是正确态（与 12 份历史备份逐字一致）。`Docs/Backup_20261128_ExitPre` 那份是全 0 的**坏快照，别当基线**；`Tools/tmp/hud_sizedelta_audit.py` 可跨全部备份对照。每次 `SaveScene` 后核这 7 个值。
4. 测帧率只用 `Time.frameCount` 差分；`smoothDeltaTime` / Game 视图曾误读成 32（实际 231）。
5. 「改了参数图没变」先比 md5；离屏连拍亮度会抖，判变暗用 `probe_img_luma.cs`。
6. 新 MonoBehaviour 装后首次 `AddComponent` 报 COMPONENT TYPE NOT FOUND → 再跑一次。
7. `.meta` 里的 guid 是 base64 长串，`AssetDatabase.AssetPathToGUID` 返回 16 进制 —— **别拿 meta 的 guid grep 场景**，永远 0 命中。核「场景是否真保存」：查 hex guid 在场景文本里 → 再 `SaveScene(saveAsCopy:true)` 到临时路径与原文件 `diff`（0 行 = 没未保存内容）。`isDirty=True` 常是 Play 探针留下的空标记，别盲目重存（重存会把 HUD `m_SizeDelta` 归 0）。
8. 装机脚本的幂等清理按 `go.name` 太弱：`PrefabUtility.InstantiatePrefab` 的裸副本可能叫 FBX 原名（如 `exit_1300`），按目标名清会漏 → 同一几何两套实例（双倍 tris、layer 0 重复 collider、z-fighting）。要按**源 prefab guid** 清；装完用「同名网格出现次数」自查。
9. `state_snapshot.cs` 两个假警报：① `Road_Deck_flat1 -> MISSING` 是按 GameObject 名字找，flat1 是 MeshFilter 上的 asset（对象名仍叫 `Road_Deck`），核实用 `Tools/tmp/check_deck_probe.cs`；② 其 `TOTAL_ACTIVE=1,198,261` 多算 3,837，**以 `count_tris.cs` 的 1,194,424 为准**。
10. 场景三角数只算激活对象（active + renderer.enabled）：2026-12-01 起 **1,194,424**；历史 1,194,040 / 1,052,169 / 1,050,508。`GetComponentsInChildren(true)` 会多算 3 台 inactive `AI Car 1/2/3`（各 8,778）。
11. 天空环重生成只复制 `sky_rings.fbx` + `install_sky_only.cs`；**绝不跑 `install_stoneforest.cs`**（石柱 FBX 有版本漂移）。新根节点偏移须归零。
12. `scene_geo.json` 的 rings 第 4 数是**直径**不是半径；真实值看 `rings_real.json`。
13. 无 scipy，自写 Adam；权重单调会出假解。
14. Blender `D:/steam/steamapps/common/Blender/blender.exe`；几何脚本用 `/d/python/python.exe`（PATH 里的 python 无 numpy）；MCP `codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing`。

### 13.2 几何与走线

15. 石柱走**柱面投影**（`_PillarCenter.w` 开关，MPB 逐根写柱心），不是三平面；调 `_BlendSharpness` 对 45° 折面无效。
16. 判绕柱先出走廊表 `weave_band.corridor_bands()`；走线用航向 θ(u) 参数化。
17. 端口平面基底必须正交化 `AX=normalize(PT_h)`、`AY=normalize(PR_h-(PR_h·AX)AX)`（`Tools/tmp/port_frame.py`）；3D 轴或未正交水平投影会造 −49.9°/+80° 拼接折角。
18. `np.interp` 只用单调后缀（`i_tail=argmax(where(diff(F)<=0))+1`）：螺旋段 f 来回折 2053 次。**拼接前缀必须按索引切** `P0[:argmin(|F-F0|)]`，按 `F<F0` 值切会漏掉折返点 → 路径断裂、R 塌到 7、误报横坡错。
19. 挪柱脚本里 `transform.position` 是**位移**（柱节点原点、几何世界坐标烘焙），对已挪过的柱是增量，别当绝对坐标覆盖。
20. 路面不平整先查**非平面四边形折面**：加密截面 + `MAX_STEP_M=0.70`，对账 `Blender quads×2 == Unity tris`；粗糙度用 ±0.5 m 双射线 + 沿路 ±1.5 m 高通。
21. 横坡红线：`V_DESIGN=25.814`、`BANK_MAX=5°`、`alpha_raw=+sign(k)*bank`；生成器内置手性自检。判倾斜靠读数不靠截图。
22. 射线从每截面正上方打（`P+up*4` 向下 12 m），别从 y=600 打（会命中螺旋另一段）。
23. `design_h550w.json` path 5,231 点不等间距，按 `s0` 插值。
24. 量柱净距用**逐顶点 CSV**，包围盒 `rad` 无效；顶穿类冲突横挪无效（`Pillar_351` 下沉 5 m）。
25. `Road_Deck` 是「梯子」拓扑：每截面仅 2 顶点（偶=A 轨、奇=B 轨），顶面顶点 0–3,199 在墙区间 3,200–16,004 有**精确复制**，位移必须两处一起动。重建网格时新顶点索引不能从 `TOPV=3200` 起（落进墙顶点区间）、也不能 `mesh.Clear()`；用 `vs.Length + i*(NSUB−2) + (j−1)`。判路面粗糙别用解析：按真实三角形重心插值（`wheel_line.py`），并核 `quads×2 == tris` 与绕向。
26. 逐站抖动的诊断顺序：先量中线（4 m 窗 rms）确认是否光滑 → 再看两轨高度差（等价横坡）→ 最后看每站三角形数（2 个时必然有 `f(1−f)` 折痕）。中线光滑而体感抖 = 边轨/折痕问题，不是走线问题。
27. 端口标架不能直接当末端标架：转过弯后 `L`/`−T` 已对不上末端，探针会打出偏 10.9 m 的假 `hit=False`。末端探测取「离端口最远的顶点簇中心」再向下打。
28. 给新路段定标高前，**必须用真实 Unity 顶点量跨线净空**，不能只按中心线 + 1.05 m 护栏估：横坡会把近侧护栏抬高（17.95° 时 3.4 m），桥面下还有箱梁厚度。
29. 桥墩盖梁这类「贴在带横坡桥面底下」的构件：**顶面要用完整 3D 轴 `T/R`（含纵坡），水平底面另用水平轴**，混用会把横坡抹平（`top_max==top_min`）并裂出楔形缝；盖梁必须做成**与箱梁底面平行的斜板**；顶面再顶进 0.1 m 防共面 z-fighting。
30. **挪柱只查平面净距不够，必须加高度判据**：柱顶 y 是否高于足印内路面 y。2026-11-28 挪 5 柱时漏了这条，`Pillar_211/119` 被推进入场段路面（211 横偏 −21.6→+5.56，39 个顶点戳出 31.7 m）。判穿路不能只看包围盒半径（`Pillar_168` r=12.13 却 0 顶点侵入）。顶穿且两侧被夹只能**整体下沉**：`目标顶 = min(足印内路面 y) − 桥面板 − 箱梁 − 2 m`。全量查 `Docs/Design/TrackExtB/find_pillar_clashes.py`。
31. `entry_h550w_v12.fbx` 的**末端不在 B 口**（`unity_end=(-302.9,51.5,-34.6)`），它是从石林高处下来、在 B 口附近**从出口段下方穿过**的那条；B 口那端属于 `Road_Deck`。算「入场段离端口多远」要按 `design_h550w_v12.json` 的 path 弧长，不能拿端口位置算。
32. 灰盒生成器 `build_greybox.py` 只把 `idx=0` 的端点环写成端口规格，**末环（PORT_B 侧）没做** → 倒数第 2 圈残留自然标架，接缝鼓起 0.56 m 的三角楔。已用 `SeamFix/*_Bfix.asset` 局部补（`fix_seam_B.cs`），**根治未做**（应改成首末各 K 圈平滑收敛）。

### 13.3 色彩与出图

33. 项目是 **Linear 色彩空间**：`Material.SetColor` 写 linear 要 sRGB→linear；离屏截图（RenderTexture / Game View back buffer）读回来是 **linear 原值**，直接 `EncodeToPNG` 会比屏幕暗 3~4 倍，**必须先手动 `L2S`**。
34. 橙 + 蓝线性 lerp 中间必过粉紫：落日倒影带用黄白光晕、过渡带收紧、距离方向不衰减。
35. 天空盒立方体面接缝会把大范围渐变切出硬边：光晕必须**角度硬截止**。

### 13.4 回滚

36. `RenderSettings`（天空/雾/环境光）与 `ProjectSettings` 的 `ShadowQuality` **不在场景文件里**，还原场景不会还原它们，必须逐项核对；`ROLLBACK_install.txt` 会被重复装机覆盖成错值，**只有备份的场景文件可靠**。
37. `seam_fix2.cs` 的资产路径是 `*_seamfix.asset`，直接重跑**会覆盖 A 口那批**；B 口必须换后缀（用了 `_Bfix`）。`revert_deck_mesh.cs` 的 `TARGET` 也要补档才能回滚。

### 12.6ak 出口段抬高 10→42 m + 全程加栏杆（2026-12-01，**两个场景都已改并保存**）

**用户**：「高架桥那里，桥的边缘还是加点围栏吧，另外高架桥离海面太近了，得加高」。选定：**末段抬到 y=42（离海 40 m）**，
栏杆做法 **1.15 m 实体墙 + 顶部立柱钢管栏杆到 1.75 m**。

**根因**：出口段一路从 60.63 下潜到 `PORT_C=10.0`，而海面在 y=2 —— 末 400 m 离水 <20 m、最后 250 m <13 m，
箱梁底只剩 3 m，16 根桥墩几乎全淹。抬高必然要动桥场景（桥从 PORT_C 接出，起点也被钉死在 10）。

**改动**
1. `design_exit_final.py`：`PORT_C_Y 10→42`；纵坡关键点 s≤170 一字未动（端口 + 跨线净空锁死），
   s>170 重解为 `−5.5% → −2.0% → −1.4% → −1.0% → 0%`。**跨线净空仍 3.06 m、竖加速度仍 2.96 m/s²**。
2. `build_exit_mesh.py`：新增 `Exit_Fence`（23,496 tris，三道横杆 1.32/1.51/1.70、立柱每 4 m、贴 `±10.79`，无 collider）。
3. `plan_piers.py` + `build_pier_mesh.py`：16 墩重布，墩顶 33.8…59.9 m，墩底仍 −14。
4. `design_bridge.py`：`PORT_POS` 改成直接读 `design_exit_final.json`；`Y_START=42 / Y_DECK=78 / Y_END=52`。
5. `build_bridge_mesh.py`：桥面半宽 10→**11**（与出口段同宽）、防撞墙改 0.42 实体（原来只有**单面**叶片，从桥面看是隐形的）、
   新增 `Bridge_Fence`（46,824 tris）。

**验收**
| 项 | 值 |
|---|---|
| 出口段末端顶点 y | **42.000**（设计 42.0） |
| 站点高程 s=50/100/300/600/900 | 62.853 / 65.216 / 53.462 / 46.996 / 44.019（±1 mm） |
| 主场景三角数 | 1,194,424 → **1,218,016**（+23,592，无重复实例） |
| 主场景 md5 | `3033b8a2` → **`ee98085f`**，diff 506 行 |
| 桥场景 md5 | `13eebdc0` → **`3fb338b1`**，diff 66 行 |
| 桥面高程 s=0/400/1000/2600 | 42.000 / 50.919 / **78.000** / 52.000 |

备份：`Docs/Backup_20261201_Raise/`（两场景 + 两个 FBX + 设计 JSON）。出图：`Docs/Preview_20261201_Raise/`。

**踩坑（新增，已并入 §13）**
1. **Blender 自建网格的顶点必须先 `to_bl()`**：`Exit_Fence` 第一版直接把 Unity 坐标喂给 `from_pydata`，
   FBX 轴变换按 `(-x, z, -y)` 把它翻到镜像位置（跑到 +x、y=−154），模型在、tris 对、画面上完全看不见。
2. `install_exit.cs` 幂等清理不能在 `FindObjectsOfType` 循环里 `DestroyImmediate`（父物体销毁后子物体仍在数组里，
   读 `.name` 直接抛 `destroyed but still trying to access`）——先收集再统一销毁。
3. **桥场景不要跑 `install_bridge.cs`**：`Bridge_CableStayed` 现在是 FBX 的 prefab 实例，逐部件材质 override 挂在实例上；
   那个脚本是早期版本（还会 `Shader.Find("VRRacing/KleinSky")`，该名字已废）。正确做法是只替换 FBX 资产，
   再给新子物体 `Bridge_Fence` 补一条材质 override → `M_BridgeWall`。

### 13.5 本轮新增（2026-12-01 出口段抬高 + 栏杆）

38. **Blender 里自己攒的网格顶点是 Unity 坐标，必须先 `to_bl()` 再 `from_pydata`。**
    漏了这一步，FBX 轴变换会按 `(-x, z, -y)` 把它翻到镜像位置：模型在、tris 对、`MeshFilter.sharedMesh` 正常，
    **但画面里完全看不见**（`Exit_Fence` 第一版跑到 +x、y=−154）。判据：dump 该网格的世界包围盒，和相邻对象比 x 正负号。
39. **不能在 `FindObjectsOfType` 的循环里 `DestroyImmediate` 父物体**：子物体随后仍在数组里，
    继续读 `.name` 直接抛 `The object of type 'GameObject' has been destroyed but you are still trying to access it`。
    先收集成 list，再统一销毁。
40. **桥场景不是「跑装机脚本」维护的**：`Bridge_CableStayed` 是 **FBX 的 prefab 实例**，逐部件材质 override 挂在实例上。
    `Tools/tmp/install_bridge.cs` 是早期版本（会推倒 root 重建、把材质全刷成单色，而且 `Shader.Find("VRRacing/KleinSky")`
    早已改名成 `VRRacing/BridgeSky`，第一次 `Shader.Find` 就返回 null 直接退出）。
    正确姿势：**只替换 FBX 资产**（`ImportAsset(ForceUpdate|ImportRecursive)`），实例自动跟着更新、override 保留；
    新增的子物体补一条材质 override 即可。

### 12.6al 场景交替时「路面消失一段」——`hideRoots` 误伤高架本体（2026-12-01，**已修 + 场景已存**）

**用户反馈**：「两个场景进行交替时，这一段路会消失一段，让这段路保持有赛道」（附 Play 截图，
画面里 `BridgeStreamer state=swapped along=-104 m`，脚下与前方全是天色，只剩远处斜拉桥一小块）。

**根因（一句话）**：`BridgeSceneStreamer.hideRoots` 里带了 **`ExitApproach_1300m`（出口段高架本体）和 `ExitPiers`**。
`Swap()` 在 `along > -swapDistance`（= **距接缝 60 m**）时就整段关掉这些根对象的 Renderer，
而**跨海桥场景的桥面是从接缝 `PORT_C` 才开始画的** —— 于是车最后 60 m 走的路在画面上凭空消失。
更糟的是 `_swapped` 一旦置真就锁死，**倒车回到 −104 m 也不恢复**，所以用户看到的是「一整段路没了」。

**这不是新代码 bug，是设计时的取舍写反了**：那 14 万三角本来是为了在桥上省性能，
但被隐藏的正是接缝前最后那段路 —— 省不得。

**修法**
1. `BridgeSceneStreamer.hideRoots` 去掉 `ExitApproach_1300m`、`ExitPiers`（7 项，全是石林侧）；
   场景实例上的序列化数组同步改（`Tools/tmp/fix_streamer_roots.cs`）。
2. 新增安全阀 `bool EndsAtSeam(GameObject)`：根对象包围盒 8 角投影到 `seamForward`，
   若 `maxAlong ∈ [−10, +10]` 且 `minAlong < −50`（几何**正好终止在接缝上**）则拒绝隐藏并打 warning。
   实测：`ExitApproach_1300m=True`（会被拦）、`Track_2500_Greybox / Sea_Surface / Preview_Ground /
   SkyRings / RingGates / StoneForest_Pillars / EntryApproach_550m` 全 `False`（照常隐藏，不误伤）。

**验收**
- 模拟 swap 后 Renderer 状态：`ExitApproach_1300m 7/7 on`、`ExitPiers 1/1 on`、
  `Sea_Surface 0/1`、`SkyRings 0/18`、`Track_2500_Greybox 0/9` —— 石林照旧关，高架留着。
- 运行时要的端到端：Play 里手动调 `Swap()`，`state=swapped` 且高架 7/7 可见。
- 出图 `Docs/Preview_20261201_GapFix/`：`f1_old_-104`（复现用户截图，路没了） vs `e1_driver_-104`
  （路从脚下一直连到远处双塔）；`e7_low_seam` 接缝低机位无台阶、无缝隙。
- 三角数 **1,218,016 不变**；主场景 md5 `ee98085f` → **`bf89a73b`**，**diff 仅 2 行**（少两条数组项）。
- 桥场景未动（仍是 `3fb338b1`）。

**踩坑**
1. **不要用 `EditorSceneManager.SaveScene` 存这个场景**：会把 HUD 的 7 个非零 `m_SizeDelta` 全部归 0
   （§13.1 第 3 条）。这次第一遍就是这么把 `ee98085f` 存坏的 —— 正确做法是
   **从备份文件用文本替换改数组，再 `OpenScene` 重载**：diff 只剩 2 行，HUD 逐字不动。
2. 探针机位别把「绝对高程」当相对偏移用：`S + FW*a + Vector3.up*(deckY + 1.6f)` 等于把 42 m 又加了一遍，
   相机会跑到 43 m 高空，拍出来「路面消失在远处」的假缺口 —— 先后两张假图都是这个原因。
   正确写法 `Vector3.up * (deckY + 1.6f - S.y)`。
3. `exec_runtime_script` 会**在需要时自己进入 Play Mode**；用它在 Play 里做多帧验证不可靠
   （每次调用可能重开一局）。要验「切换后的可视状态」，用编辑模式开双场景 + 手动关 Renderer 更可控。

### 13.6 本轮新增（2026-12-01 交替缺口修复）

41. **`BridgeSceneStreamer.hideRoots` 里绝不能放「终止于接缝」的对象**（`ExitApproach_1300m`、`ExitPiers`）。
    切换发生在 `along > −60`，而桥面从接缝才开始画 → 隐藏 = 接缝前 60 m 路凭空消失，且 `_swapped` 锁死后倒车也不恢复。
    代码里已加 `EndsAtSeam()` 安全阀拦截，但**别再往列表里加路**。
42. **不要用 `SaveScene` 存 `RaceTest_NewTrack_2500`**：HUD 的 7 个非零 `m_SizeDelta` 会被写回 0（§13.1-3）。
    改这类「只想动一个数组」的需求，正确姿势是：**备份文件上做文本替换 → `OpenScene` 重载**，
    改完 `diff` 应该只剩你要改的那几行。
43. **探针机位的 `Vector3.up` 只能用相对高度**：`S` 的 y 往往就是路面标高（42 m），
    再 `+up*(deckY+1.6)` 会把相机抬到 43 m 高空，拍出「路不见了」的假缺口。写 `deckY + 1.6f - S.y`。
44. `exec_runtime_script` 需要时**会自己进 Play Mode**，多帧验证不可靠（可能每次调用重开一局）；
    要验「切换后的可视状态」，用**编辑模式开双场景 + 手动关 Renderer** 更稳。

### 12.6am 桥场景氛围：克莱因蓝落日 → 白天蓝天白云（2026-12-01，**两场景已改并存盘**）

**用户**：「现在先把这个场景的蓝色去掉，改成普通的阳光照射，蓝天白云」。

**改了什么（只动氛围，一个顶点没碰）**

| 文件 | 改动 |
|---|---|
| `Shaders/BridgeSky.shader` | 新增程序化云（2 层 fbm4，云平面投影 + 地平线淡出）；天顶 `#4A86C8` / 地平线 `#C8D8E8`；太阳仰角 5.5°→**50°**、颜色橙红→暖白；光晕范围 16° |
| `Materials/M_BridgeSky.mat` | 白天配色；`_SunDir` 对齐主场景方向光 |
| `Materials/M_BridgeSea.mat` | `_DeepColor #295B8A` / `_NearColor #4785AE`；太阳倒影带 0.55→**0.06**（高太阳时不该有长带） |
| `Scenes/Bridge_Standalone.unity` | 雾 `(0.72,0.79,0.88)` / 密度 7e-5；AmbientMode→Trilight，三个环境光改中性偏冷；Directional Light → **(50°,272°,0°) / 1.15 / 白** |
| `Scenes/RaceTest_NewTrack_2500.unity` | `BridgeSceneStreamer` 的 `bridgeFogColor / bridgeAmbient* / bridgeHorizonColor` 改成白天值（**文本替换，不是 SaveScene**） |

**为什么太阳要挪到车后方**：运行时 `LoadBridgeAsync` 会把**桥场景的所有 Light 全部 `enabled=false`**，
桥的照明完全来自主场景的方向光（`euler 50/272`、强度 1.15）。天空若把太阳画在正前方，
就成了「迎着太阳开、阴影却在背后」。所以把 `_SunDir` 改成主光的反向 `(0.6424, 0.7660, -0.0224)`——
太阳落在车身后上方 50°。代价是驾驶视角看不到太阳圆盘（回头看才有）。
**没有去改主场景的方向光**（会连带改石林的阴影，红线区）。

**验收**
- 三角数 **1,218,016 不变**（纯氛围改动，几何零变化）。
- 主场景 md5 `bf89a73b` → **`fe745d52`**，diff **14 行**（只有那 6 个氛围字段）。
- 桥场景 md5 `3fb338b1` → **`3f682065`**，diff **30 行**（RenderSettings + Light，无对象增删）。
- HUD 7 个非零 `m_SizeDelta`（34.8 / 35.73 / 39.07 / 61.4 …）逐字未变。
- 出图 `Docs/Preview_20261201_DaySky/`：`AB_daysky.png`（前/后）、`b1~b6`（桥场景）、`j1~j5`（双场景接缝）。

**踩坑（重要，已并入 §13.7）**
1. **`.mat` 里的 Color 是 sRGB 语义**，Unity 上传 GPU 时才转 linear。这批材质历史是用
   `SrgbToLinear()` **之后**的值写进去的 → 双重转换 → 整体偏暗（这也是「桥太暗」的一部分原因）。
   验证：`_DeepColor` 写 0.10（当 sRGB）→ 渲染出来正好 0.0118 linear = `S2L(0.10)`。
   **手改 .mat 必须写 sRGB 原值**；只有 `RenderSettings.*` 与运行时 `SetColor` 才要 linear。
2. **出图脚本里不能 `AssetDatabase.SaveAssets()`**：它会把内存里的旧材质值写回磁盘，
   把手改的 YAML 悄悄覆盖掉（这次被坑了一轮，`_DeepColor` 的改动凭空消失）。
3. 桥场景的 `Sea_Surface_Bridge` 材质 `_Alpha` 默认 0（靠 streamer 运行时推开），
   编辑模式下单独出图必须先设 1，否则海面隐形、画面下半部是天空盒下半球。

**遗留**
- ~~接缝处高架段有车道线、桥面纯色偏浅~~ → **2026-12-01 已修**（§12.6an），桥面现为同款沥青 + 同相位中心虚线。
- 桥面朝太阳方向低角度看会偏亮（URP/Lit 掠射高光），已把 `_Smoothness` 0.18→0.10 压过一轮。

### 13.7 本轮新增（2026-12-01 白天天空改造）

45. **`.mat` 文件里的 Color 是 sRGB 语义，不是 linear。** Unity 上传 GPU 时才做 sRGB→linear。
    判据：写 `_XxxColor = 0.10`，渲染出来 linear 正好 0.0118 = `S2L(0.10)`。
    → **手改材质 YAML 写 sRGB 原值**；`RenderSettings.fogColor / ambient*` 和运行时 `material.SetColor`
    才需要先 `SrgbToLinear`。这批桥材质历史值是被 `SrgbToLinear` 过的 → 一直偏暗，这次一并修正。
46. **别在预览/出图脚本里调 `AssetDatabase.SaveAssets()`**：它会把内存中的旧材质值写回磁盘，
    覆盖掉你手改的 YAML（症状：改完材质、`grep` 也对，出图却没变）。
47. **桥场景的 Directional Light 运行时是被禁用的**（`BridgeSceneStreamer.LoadBridgeAsync` 里
    `foreach light.enabled = false`）。所以桥的照明 = 主场景光。任何「天空里的太阳」都必须跟主场景光一致，
    否则出现「迎着太阳开、阴影在背后」。主场景光当前 `euler(50,272)` 强度 1.15（`RenderSettings.sun`）。
48. 桥场景的 `Sea_Surface_Bridge` 材质 `_Alpha` 静态值是 0（运行时由 streamer 推到 1）。
    单独打开桥场景出图前必须手动设 1，否则海面隐形，画面下半部露出天空盒下半球。

### 12.6an 桥面补车道线（2026-12-01，**只改 FBX 资产 + 材质资产，两个场景文件 md5 都没变**）

**用户**：「给桥面补车道线，P1 里排着」。

**根因不是参数，是缺 UV。** `Bridge_Deck` 是 URP/Lit 纯色（`_BaseColor 0.34`），FBX 里**一个 UV 层都没有**
（Unity 里实测 `uv=0 uv2=0`）。而出口段 `Exit_Deck` / 主赛道 `Road_Deck` 的车道线是
`VRRacing/TrackSurface` **在着色器里程序化画的**，靠 `UV1 = (归一化横向 0..1, 沿路米)`：
`abs(across-0.5) < _LineHalfWidth(0.008)` 且 `frac(along/12) < 0.32` → 12 m 周期、3.84 m 实的白虚线。
（`_CurbWidth=0`，所以主赛道/出口段没有路缘石带，只有中心虚线 —— 桥面照同一规格做。）

**做法**
1. `Docs/Design/BridgeExt/build_bridge_mesh.py` 新增 `RoadGeo`（带 UV 的 Geo 子集），`Bridge_Deck` 顶/底面逐段写：
   - `UV0 = (横向米 0..22, 沿路米)`：沥青铺贴，`_TileScale 0.125` → 8 m 一贴，与出口段同密度
   - `UV1 = (归一化横向 0=驾驶员左 .. 1=右, 沿路米)`：车道线
   - 方向判定：Blender 里 `side = (-t.y, t.x)`（水平左），转 Unity 后指向驾驶员左，
     所以 `aL = a - side*hw` 是**右侧** → `u=22 / uv1.x=1`。
2. **v 起点接出口段末端** `UV_V0 = 3803.352`（运行时从 `exit_1300_mesh.json` 的 `along_range_m[1]` 读，不写死）。
   `design_bridge.json` 自带的 `uv[]` 从 3804.314 起 —— 那是设计阶段口径，比出口段实际末端多 0.96 m，
   用它在接缝处会让虚线相位跳 1 m，**没用它**。
3. `M_BridgeDeck.mat`：`shader = M_Track_Asphalt.shader` + `CopyPropertiesFromMaterial(M_Track_Asphalt)`
   （贴图和 `_MARKINGS` keyword 一起过来），再把 `_Smoothness` 从 0.12 压到 **0.10**（桥面 2.6 km 掠射高光）。
   **材质名保留 `M_BridgeDeck`**，prefab override 一条都不用动。
4. 替换 FBX 只走 `AssetDatabase.ImportAsset(ForceUpdate|ImportRecursive)`；子物体集合没变，所以 override 原样保留。

**验收**
| 项 | 值 |
|---|---|
| `Bridge_Deck` | tris **5,200**（1,300 段 × 顶/底各 2 三角），`uv=7548 uv2=7548` |
| UV 范围 | `uv2.v=[3803.352, 6403.352]`、`uv2.x=[0.00, 1.00]`、`uv0.u=[0.00, 22.00]` |
| 接缝对齐 | 桥首 4 点 `(-1474.0930,42,-132.9735)` / `(-1472.1820,42,-154.8903)` 与 `Exit_Deck` 末截面**完全同位**，全宽均 22.0 |
| 桥场景 tris | 81,752 → **81,754**（+2，重导入的索引合并差异，可忽略）|
| 桥场景 md5 | **`3f682065` 不变**（没碰场景序列化）|
| 主场景 md5 | **`fe745d52` 不变** |
| 材质 md5 | `e32c4b97` → **`b05c5d4a`** |

**出图** `Docs/Preview_20261201_LaneLines/`：
`AB_laneline.png`（同机位 A/B，接缝后 10 m + s=300 两组，只切材质）、
`l1/l2/l3` 接缝三机位（虚线连续、路面同色）、`l4_top_seam` 俯视（相位无错位）、`l5/l6` 桥中段、`l7_side_seam` 侧视无台阶。

**备份** `Docs/Backup_20261201_LaneLines/`：旧 FBX / 旧 `M_BridgeDeck.mat` / 旧 `Bridge_Standalone.unity` / 旧 `build_bridge_mesh.py`。

### 13.8 本轮新增坑（2026-12-01 桥面车道线）

49. **Blender 里看不到车道线是正常的** —— 标线在 Unity 的 `TrackSurface.shader` 里算，Blender 只吃 UV。
    `build_bridge_mesh.py` 的 EEVEE 出图已改由 `BRIDGE_SKIP_RENDER=1` 默认跳过（省 1~2 分钟），
    UV 正确性靠脚本末尾 DIAG 打印 + Unity 出图双重确认。
50. **跨场景拼 UV 要接「实际末端」而不是「设计末端」**。桥的设计 JSON 自带 `uv[]`（3804.314），
    与出口段实测末端（3803.352）差 0.96 m；虚线周期 12 m，差 1 m 在接缝处肉眼可见一个短间隔。
    任何「续相位」的 UV 都应该从**上游段的实际网格数值**读，别信设计阶段的推算值。

### 12.6ao 「一片灰白啥也看不见」= 主场景 RenderSettings 被桥场景值覆盖（2026-12-01）

**用户**：「现在运行后怎么一片灰白啥也看不见」。

**不是相机问题，也不是没渲染。** 运行时实测：`Hero` 相机正常、501 个 renderer 在、车停在出生点，
但 `_origSkybox = M_BridgeSky`、`_origFogDensity = 0.0001`、`_origFogColor = (0.477, 0.587, 0.748)`、
`ambientMode = Flat / (0.296, 0.367, 0.448)` —— **一整套桥场景氛围**。
而磁盘上主场景仍是 `fog 0.0012 / fogColor (0.66,0.71,0.72) / M_ColdSky`，`md5` 也还是 `fe745d52`。
所以是**编辑器内存里的 RenderSettings 被污染，且没保存**。

**为什么画面全灰白**：石林雾从 0.0012 掉到 0.0001（纵深分离没了）+ 天空盒换成 `M_BridgeSky`，
而它的 `_Blend = 0` 正好输出**一片均匀的 (0.66,0.71,0.72) 雾色**。灰白岩石 + 灰白天空，糊成一整片。

**为什么会污染**：`BridgeSceneStreamer` 在 `Awake` 里快照 `_orig*`、`OnDisable/OnDestroy` 里还原，
本意是自洽的；但只要**有一次退出 Play 没走完还原**（例如用 `exec_runtime_script` 打断 Play），
下一次 `Awake` 就会把**桥的整套氛围当成"石林原值"**抓下来，然后自己"还原"成桥的值 —— 自锁死循环。
一旦这时按了 `Ctrl+S`，桥氛围就永久写进主场景了。

**修复**
1. `EditorSceneManager.OpenScene(主场景, Single)` 重载 → 内存回到磁盘值，`dirty=False`。
   **不保存**。验证：`skybox=M_ColdSky`、`density=0.0012`、`ambientSky=(0.36,0.39,0.44)`。
2. `BridgeSceneStreamer.Awake` 末尾加**防脏自检**：若 `_origSkybox == bridgeSky` 就 `LogWarning`
   提示「内存已污染，请重开主场景（不要保存）再 Play」。只改 C#，**场景 md5 不变**。
3. 实测再跑一轮 Play→退出：`RenderSettings` 依然正确（只留 `dirty=True` 标记，值是干净的）。

**顺带修**：`M_BridgeSky.mat` / `M_BridgeSea.mat` 里的 `_SunDir` 被误写成了 `_SunColor` 的 y/z
（`(0.642, 0.957, 0.878)` / `(0.642, 0.941, 0.851)`），太阳高度角只有 40.7°、方位全错。
已改回 shader 默认的正确值 `(0.642396, 0.766044, -0.022433)`（= 主场景方向光 `euler(50,272)` 的反向）。

**验收**：主场景 `fe745d52`、桥场景 `3f682065` **均未变**；材质 `M_BridgeSky e30d126e` / `M_BridgeSea af1ae27d`。
出图 `Docs/Preview_20261201_GreyFix/`：`g1_spawn`（出生点正常）、`g2_elevated`（高架 + 栏杆 + 虚线）、
`g3_elevated_side`、`g4_bridge_mid` / `g5_bridge_back`（桥面蓝天白云正常）。

### 13.9 本轮新增坑（2026-12-01 灰白屏）

51. **Play 退出后一定要看一眼 `RenderSettings`**。`BridgeSceneStreamer` 的 `_orig*` 是运行时快照，
    一次没还原干净就会把桥氛围当石林原值，之后越跑越脏，且**看起来毫无关联**（表现为"一片灰白"）。
    排查口诀：`skybox 是不是 M_ColdSky`、`fogDensity 是不是 0.0012`。不对就重开场景。
52. **手改 `.mat` 的 `_SunDir` 别照着 `_SunColor` 抄**。两者在 YAML 里都是 4 分量 `m_Colors` 条目，
    肉眼容易串行；`_SunDir` 是**方向向量**（可含负数），必须 `normalize` 后等于 `-方向光forward`。

### 12.6ap 桥场景「单独 Play」开关（2026-12-01）

**用户**：「装吧，桥场景单独 Play 也一起弄上」。

**背景**：桥场景的天空 `_Blend`、海面 `_Alpha` 静态值都是 0，这是给主场景 `BridgeSceneStreamer`
沿行进距离推的「过渡起点态」（= 石林雾色）。单独运行桥场景时没有 streamer，
于是天空一片均匀灰白、海面完全不画 —— 这就是上一次「一片灰白」之外的另一半原因。

**做法**：新增 `Assets/_Game/Environment/NewTrack/BridgeExt/Scripts/BridgeStandalonePreview.cs`，
挂在桥场景新根对象 `BridgeScenePreview` 上。
- `Awake` 先 `FindObjectOfType<BridgeSceneStreamer>()`：**找到就 `enabled = false` 直接退出**，
  绝不和 streamer 抢（主场景 Additive 加载桥场景时这条分支生效）。
- 找不到才接管：`RenderSettings.skybox.SetFloat(_Blend, 1)`、
  海面 `_Alpha = 1`、`_HorizonColor = SrgbToLinear(#C8D8E8)`（跟天空地平线对齐，避免天海交界色差线）。
- `OnDestroy` 把两个值写回 0，避免材质资产残留满值。
- 删掉 `BridgeScenePreview` 即完全还原。

**顺带调相机**：桥场景 `Main Camera` 从 `(-1900, 430, 780)`（旧的高空斜视）改到
主跨中点 `s=1300` 的侧上方 `(-2829.0, 260.0, 440.5)`，看向 `(-2768.2, 120, -256.9)`，
`fov 55 / far 12000` —— 两座 240 m 塔和主跨能完整入画。

**验收**
| 项 | 值 |
|---|---|
| 单独 Play 桥场景 | `_Blend=1.00`、`_Alpha=1.00`、`previewComp enabled=True`、`streamer=none` |
| 出图 | `Docs/Preview_20261201_StandalonePreview/p1_standalone.png`（蓝天白云 + 双塔 + 索面 + 海面）|
| 主场景 Play + Additive 加载桥 | `previewComp **enabled=False**`、`skybox=M_ColdSky`、`_Alpha=0.000`、`fogDensity=0.00120`、`scenes=2` |
| 桥场景 tris | 81,754（不变）|
| 桥场景 md5 | `3f682065` → **`3cc56bbb`** |
| 主场景 md5 | **`fe745d52` 不变** |

**备份** `Docs/Backup_20261201_StandalonePreview/`（旧场景 + 两个材质）。

### 13.10 本轮新增坑（2026-12-01 单独 Play 开关）

53. **给「从场景」加运行时初始化脚本，必须先判断「主场景在不在」**。桥场景既是独立文件、又被主场景
    Additive 加载，同一份 `Awake` 会在两种语境下各跑一次。判断依据用
    `FindObjectOfType<BridgeSceneStreamer>()`（查激活对象，不受 enabled 影响），
    找不到才认为「我是单独跑的」。加完**必须实测两条路径**：单独 Play 生效、主场景加载时让位。
54. **`.mat` 里 `_HorizonColor` 存的是 linear 值**（`0.577, 0.687, 0.807` 对应 sRGB `#C8D8E8`），
    运行时 `SetColor` 也要喂 linear。直接写 sRGB 会让天海交界出现一条亮线。
