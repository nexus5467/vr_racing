# 石林出口下一站 · 跨海斜拉桥高架 · 设计稿（CSB2-v2，2026-11-30）

> **状态：设计稿，等用户点头。Unity 场景一行未动。**
> v2：用户反馈「桥不够高、不够大」，整体放大一档（塔高 145→240 m、主跨 500→800 m、全长 1700→2600 m、桥面 26→46 m）。
> 用户跑了现有路线后要求：从 PORT_C 断口接下一段，「那里的路就做成这样的高架桥」
> （参考图 `D:\picture\微信图片_20261128150117_359_30.jpg`：白色双塔斜拉桥 + 橙红落日 + 深蓝海面）。

---

## 1. 设计结论

从 PORT_C `(-1473.138, 10.000, -143.932)` 精确接出，向正西跨海铺 **2,600 m** 高架桥：
- **直线走线**（无曲率 → 横坡恒 0，与 PORT_C 的 0 横坡天然严丝合缝）；
- 纵坡 0 → 平滑抬升到 **y=46 m**（离海面 44 m 通航净空）→ 主跨 800 m 平段 → 平滑缓降到 **y=20 m**（末端留下一站接口）；
- **两组门式双柱塔**（s=900 / 1700，塔高 **240 m**）+ 每组两侧各 20 根**扇形密索**（共 **160 根**）+ 引桥 **18 根白色高墩**（墩底 y=−14，海面下 12 m）；
- UV 相位从出口末端 3804.314 续上，不从 0 重开。

一句话：**把参考图那座「落日下的白色斜拉桥」接到石林出口的断口上**。

## 2. 为什么这样接（硬约束复核）

| 项 | 实测 / 结论 |
|---|---|
| PORT_C 标架 | P=`(-1473.1379,10,-143.9319)`、T=`(-0.996219,0,-0.086878)`、UP=`(0,1,0)`、横坡 0、纵坡 0、净宽 20 m |
| 前方石柱 | **740 m 内 0 根**（石林最外缘在 x≈−731，PORT_C 在 x≈−1473）—— 桥不用挪柱 |
| 海面 | `Sea_Surface` y=2、7000×7000，桥终点 x≈−3167 仍在水面内 |
| 接缝 | 起点位置误差 **0.0000 m**、T·PortT=**1.000000**、横坡 0↔0 —— 无需 F_BLEND 过渡段 |
| 手性 | 直线，横坡 0，无折面/横坡折角风险 |

## 3. 走线指标（`design_bridge.json`，version CSB1-v1）

| 指标 | 值 |
|---|---|
| 长度 | **2,600 m**（2 m 采样，1,301 截面）|
| 高程 | 10.00 → 46.00（主跨平段 s≈920–1680）→ 20.00 m |
| 纵坡 | 起点 0%、峰值 **+7.01%**（抬升段）、主跨 0%、谷值 **−5.20%**（降坡段）、终点 0% |
| 横坡 | 全程 0（直线）|
| 桥塔 | s=**900 / 1700**（主跨 **800 m**），塔高 **240 m**，双柱间距 2×15.0 m |
| 拉索 | 每塔每侧 20 根，扇形（塔上锚点 30%–96% 塔高），桥面锚点 ±12.2 m，共 **160 根** |
| 桥墩 | **18 根**，间距 90 m，仅引桥段（塔区前后 60 m 与两端 30 m 不设），墩底 y=−14 |
| 末端 PORT_D | `(-4063.307, 20.000, -369.814)`，切线同 PORT_C，纵坡 0 —— 干净断口 |

纵坡全程用 `smoothstep` 一阶连续，起终点导数为 0（见 `design_bridge_sheet.png` 坡度曲线）。

## 4. 效果图与参考图对位

`bridge_effect.png`（Blender EEVEE 渲染，仅预览、不进场景）：
- 两组门式双塔分列画面 x≈0.35 / 0.82，塔高占画面 20%，扇形密索清晰；
- 橙红落日位于两塔之间（画面 x≈0.53），桥面横贯、深蓝海面倒影 —— 构图贴近参考图；
- 注：效果图为**示意**，海面倒影/落日是 Blender 场景元素，Unity 里落日要靠天空盒或后续单独做（见 §6）。

## 5. 文件

| 文件 | 说明 |
|---|---|
| `design_bridge.py` | 走线设计（端口接续/纵坡/塔索墩布点）+ JSON + 走线图，**纯 numpy/matplotlib** |
| `design_bridge.json` | 全线路径、高程/坡度/UV、塔/索/墩坐标（Unity 世界坐标，version CSB2-v2）|
| `design_bridge_sheet.png` | 走线图（纵断面 + 坡度 + 平面）|
| `build_bridge_mesh.py` | Blender 生成器 → `bridge_preview.blend` / `bridge_effect.png` / `bridge_preview.fbx` |
| `bridge_preview.fbx` | **设计预览 FBX**，确认后才装机（装机前要重导、设 layer/collider）|

## 6. 待用户确认的设计选择

1. **走直线跨海**：PORT_C 正前方开阔无柱，直线最简洁、接缝最干净；若想让桥有弧度（参考图略有弯曲感）可改大半径弯，但会引入横坡接缝处理。
2. **桥面标高 46 m / 主跨 800 m / 塔高 240 m**（v2 放大后）：通航净空 44 m，塔高与参考图比例接近；还可继续调。
3. **落日**：效果图里是 Blender 球体。Unity 里要还原「暖色落日」需要：① 天空盒渐变/太阳 sprite（改 GlobalVolume 或加远景 billboard），② 海面材质暖色反射。**这两项是否本轮做，等用户定**（用户红线：HUD/相机/HUD 只读，天空与海面材质不在红线内，但要动先问）。
4. **桥墩入水**：墩底 y=−14（海面下 12 m），参考图高墩入水；末端 y=20 段离海面 18 m，高墩更明显。

## 7. 装机预案（确认后才做）

- 把 `bridge_preview.fbx` 拷到 `Assets/_Game/Environment/...`，`AssetDatabase.ImportAsset(ForceUpdate|ImportRecursive)`；
- 装机脚本**按源 prefab guid 幂等清理**（坑表 §2，别按对象名）；
- Deck layer 9 + MeshCollider、Wall layer 12 + MeshCollider、塔/索/墩无 collider；
- 接缝射线自检（从 PORT_C 外推，f=0 命中新桥 Deck 首面）；
- 复算 `count_tris.cs`（预期新增约 3–5 万 tris）、HUD 7 个非零 `m_SizeDelta`、出生点不变；
- 石柱/路面冲突扫描（前方无柱，预期 0）。

---

## 8. 扁平化风格版（用户 6 条规格，2026-11-30 15:2x）——当前首选

用户嫌 PBR 版材质太光滑、太写实，给出明确 6 条风格规格（见对话）。已实现为独立脚本
`render_stylized.py`（不改走线、不改场景），输出 `bridge_flat.png` / `bridge_flat.blend`：

| # | 规格 | 实现 |
|---|---|---|
| 1 | 关物理光照/实时阴影、全 Unlit 纯色 | `use_shadows=False`，全场景无灯；桥/塔/索/墩用 Emission(1,1,1) 纯白 |
| 2 | 天空纯克莱因蓝 #0A2AA8 | World Background 纯色 `(0.039,0.165,0.659)` strength 1 |
| 3 | 落日纯橙 #FF4500 **圆形**面片、无阴影无反射 | 96 边圆形 NGON 面向相机 + Emission(1,0.271,0)，不收阴影/不反射（不是方片）|
| 4 | 桥纯白 #FFFFFF Unlit、锋利边缘 | Emission 纯白，无贴图无磨损；箱梁/塔用硬边几何 |
| 5 | 海面纯深蓝 + 镜面倒影白桥橙日 + **横向拉丝** | Principled roughness 0.06 + `use_raytracing=True`；Wave BANDS 纹理沿 x 拉长 18× + Bump 扰动法线（横向拉丝，无圆形波纹）|
| 6 | 全局抗锯齿 | `filter_size=1.5` + `taa_render_samples=128` |

视觉复核：克莱因蓝天空/纯白双塔密索/纯橙圆形太阳/海面镜面倒影（白桥+橙日+塔）/横向拉丝全部到位，
两塔完整入画，拉索锐利。**最终交付以 `bridge_flat.png` 为准**（`bridge_effect.png` 为旧 PBR 版，仅存档）。

> 注：这是 Blender 预览图，Unity 装机时要复刻该风格需用 URP Unlit 材质 + 天空纯色 + 海面反射，
> 属装机阶段工作，用户点头后才做。

---

## 9. 装机完成（2026-11-30 15:4x，CSB2-v2）

**用户确认「装机吧，按这版进 Unity」后执行。** 场景 md5 从 `cad8cb2e` → `1579cda5`（唯一一次改动）。

### 装机内容
- **桥 FBX**：`Assets/_Game/Environment/NewTrack/BridgeExt/FBX/bridge_preview.fbx`（6 子网格，9,444 tris）。
  修正了 `build_bridge_mesh.py` 的 `U()` 坐标陷阱（少一个负号导致 x 反号；正确 `Unity→Blender=(-x,-z,y)`，
  新增 `export_fbx_only.py` 只重导 FBX 不重渲染效果图）。
- **实例**：场景根 `Bridge_CableStayed`，桥 6 网格 layer 9（Deck/Body/Wall）/12（塔/索/墩），
  桥面/箱梁/墙 3 个 MeshCollider，纯白 URP Unlit（`M_BridgeWhite`）。
- **落日**：`Bridge_Sun` 96 边圆盘 mesh，纯橙 #FF4500 Unlit（`M_SunOrange`），位置 `(-3600,150,-430)`。
- **倒影**：`Bridge_Mirror` 组（桥体 6 + 太阳，关于 y=2 镜像，scale.y=-1 + pos.y=4）——平面镜面几何法，
  VR 双目稳定、无额外相机/RT。太阳镜像世界坐标 `(-3600,-146,-430)`。
- **风格组**：`RenderSettings.skybox = M_KleinSky`（VRRacing/KleinSky 纯色 #0A2AA8）、`fog=False`、
  `Sea_Surface` 材质换 `M_FlatSea`（VRRacing/FlatSeaStylized 深蓝 + 横向拉丝半透明 alpha 0.8）、
  `QualitySettings.shadows=Disable`、主光 shadows=None。抗锯齿原本 4x 已满足第 6 条。
- **原值记录**：`Assets/_Game/Environment/NewTrack/BridgeExt/ROLLBACK_install.txt`。
- **一键回滚**：`Tools/tmp/revert_bridge_install.cs`（删桥 + 恢复天空/海面/雾/阴影，不删 shader/材质资产）。

### 验证结果
- 接缝射线扫描 off=−2..+2：off<0 命中 `Exit_Deck`、off≥0 命中 `Bridge_Deck`，均在 y=10.000，严丝合缝。
- 三角数：世界 1,228,331（原 1,194,424，+33,907 = 桥9,444 + 镜像9,444 + collider 相关）+ 车 4,941。
- HUD 7 个非零 `m_SizeDelta` 逐字一致（61.4/35.73/39.07/32.34/34.8/61.4/35.73），未被归零。
- Unity 实机截图 `Docs/Preview_20261130_BridgeUnity/final_side.png`、`final_two_towers.png`：
  白色双塔+密索+桥面、圆形橙日、水下白桥/橙日倒影、横向拉丝海面、克莱因蓝天空——与 bridge_flat.png 一致。

### 踩坑（新增）
- FBX 坐标：`U()` 必须是 `(-x,-z,y)`，写成 `(x,-z,y)` 导入后 x 反号（bounds +2768 而非 −2768）。
- 团结引擎枚举：`ShadowQuality.Disable`（不是 None）、`LightShadows.None`。
- 镜像子对象：`Instantiate(child, mirrorParent)` 默认保持世界坐标，必须显式 `localPosition=src.localPosition`
  才经镜像组翻转（否则太阳镜像留在水上 y=150）。
- 离屏截图：`cam.clearFlags=Skybox` 在 URP 离屏相机会让后续几何渲染异常（全蓝）；用 `SolidColor` +
  手动设克莱因蓝背景可正常出图。这是截图工具局限、非场景 bug（隐藏海面 + SolidColor 时桥渲染完全正常）。

---

## 12. 桥场景同步抬高 + 加栏杆 + 统一断面（2026-12-01）

出口段 `PORT_C` 从 y=10 抬到 y=42（见 `../TrackExtB/DESIGN_NOTES_EXIT.md §13`），桥必须跟着抬，否则接缝处 32 m 台阶。

| 参数 | 旧 | 新 |
|---|---|---|
| `PORT_POS[1]`（=PORT_C） | 10 | **42** |
| `Y_START` | 10 | 42（改成 `float(PORT_POS[1])`，不再手写） |
| `Y_DECK`（主跨） | 46 | **78**（离海 76 m） |
| `Y_END`（PORT_D） | 20 | **52** |
| 桥面半宽 `hw` | 10.0 | **11.0**（= 出口段 `Exit_Deck`） |

`design_bridge.py` 现在**直接读** `../TrackExtB/design_exit_final.json` 的 `port_c`，两边标高/切线不会再各写一份而漂移。

### 12.1 桥面断面统一
旧桥只有「路面 ±10 + 箱梁 ±10.98 + 一道**单面**墙叶片 ±10.79」，从桥面这一侧看是**隐形**的，
而且 ±10 到 ±10.79 之间是一条没有顶面的「空槽」—— 这大概就是用户说「桥的边缘要加围栏」的直接观感。
现在与出口段完全同规格：**桥面 ±11.0、防撞墙 0.42 厚（10.58..11.00）实体四面封闭、墙顶栏杆到 1.75 m**。

### 12.2 栏杆 `Bridge_Fence`
与 `Exit_Fence` 同一套参数（横杆 1.32/1.51/1.70、立柱每 4 m、`±10.79`），23,412 quads / 46,824 tris。
接缝处两侧栏杆横向位置相同，能接上。

### 12.3 装机方式（**重要**）
桥场景里的 `Bridge_CableStayed` 是 **FBX 的 prefab 实例**，逐部件材质 override 挂在实例上
（`M_BridgeDeck / M_BridgeBody / M_BridgeWall / M_BridgeTower / M_BridgeCable / M_BridgePier`）。
**不要跑 `Tools/tmp/install_bridge.cs`** —— 那是早期版本，会推倒 root 重建、把材质全刷成单一白色，
而且里面 `Shader.Find("VRRacing/KleinSky")` 已经失效（现在的 shader 叫 `VRRacing/BridgeSky` / `VRRacing/BridgeSea`）。
正确做法：**只替换 FBX 资产**（`AssetDatabase.ImportAsset(ForceUpdate|ImportRecursive)`），prefab 实例自动更新、材质 override 保留；
新增的 `Bridge_Fence` 子物体补一条材质 override → `M_BridgeWall`（否则吃 FBX 自带的 `M_Fence`，是 URP/Lit 的默认外观）。

### 12.4 验收
- 桥面高程（射线）：s=0 → **42.000**、s=400 → 50.919、s=1000 → **78.000**、s=2600 → **52.000**。
- 各子物体 MeshCollider 与 MeshFilter 指向同一新网格（`same=True`）。
- 桥场景 md5 `13eebdc0` → **`3fb338b1`**，diff 66 行（都是 `Bridge_Fence` 的材质/阴影 override）。

---

## 13. 氛围：克莱因蓝落日 → 白天蓝天白云（2026-12-01，**纯氛围改动**）

用户：「把这个场景的蓝色去掉，改成普通的阳光照射，蓝天白云」。

### 13.1 天空（`Shaders/BridgeSky.shader`）
| 项 | 旧 | 新 |
|---|---|---|
| 天顶色 | `#0A2AA8` 克莱因蓝 | **`#4A86C8`** 天蓝 |
| 地平线 | 同克莱因蓝 | **`#C8D8E8`** 近白浅蓝 |
| 渐变指数 | `pow(y, 0.62)` | `pow(y, 0.55)`（地平线附近更亮更长） |
| 太阳仰角 | 5.5° | **50°** |
| 太阳色 | `#FF4400` 橙红 | **`#FFF4E0`** 暖白 |
| 太阳盘半径 / 光晕 | 3.2° / 4.8° | 1.5° / **16°** |
| 云 | 无 | **2 层 fbm4 程序化**（无贴图） |

云的实现要点：
- 视线方向在「云平面」上投影 `uv = d.xz / d.y * scale` → 透视自然收敛，不是贴图平铺。
- 必须 `smoothstep(0.035, 0.22, d.y)` 淡出：`d.y` 很小时 uv 会爆到极大，不淡出就是满地高频噪点。
- 云自身明暗以噪声细节为主，方位只留 ±12% 微调 —— 太阳在车后时，按方位算会让前方整片云发灰。

### 13.2 海面（`M_BridgeSea.mat`）
`_DeepColor #295B8A` / `_NearColor #4785AE` / 太阳倒影带 `_SunStreak 0.55→0.06`（太阳 50° 高时不该有长条倒影）。
`_HorizonColor` 由 streamer 逐帧写成与天空地平线同色，海天交界不留硬线。

### 13.3 光
- 桥场景 `Directional Light` → `euler(50, 272, 0)`、强度 **1.15**、白 —— **与主场景光完全一致**。
  原因：运行时桥场景的灯被 `BridgeSceneStreamer` 全部禁用，照明来自主场景光。
- 天空 `_SunDir = (0.6424, 0.7660, -0.0224)`（= 主场景光的反向），太阳落在**车身后上方**。
  代价：驾驶视角看不到太阳圆盘；好处：光照与天空不再矛盾，也不用去改石林的方向光。

### 13.4 验收
- 三角数 1,218,016 不变；桥场景 md5 `3fb338b1` → `3f682065`（diff 30 行，全是 RenderSettings + Light）。
- 出图 `Docs/Preview_20261201_DaySky/`。

### 13.5 坑
**手改 `.mat` 里的 Color 必须写 sRGB 原值**（Unity 上传 GPU 时才转 linear）。
历史这批材质写的是 `SrgbToLinear` 之后的值 → 双重转换 → 整体偏暗。这也是「桥一直有点暗」的根因之一。

---

## 14. 桥面补车道线（2026-12-01，P1 车道线条目）

用户：「给桥面补车道线，P1 里排着」。

### 14.1 根因
桥面 `Bridge_Deck` 是 **URP/Lit 纯色**（`_BaseColor 0.34`），而且 **FBX 里一个 UV 层都没有**（Unity 里 `uv=0 uv2=0`）。
出口段 `Exit_Deck` / 主赛道 `Road_Deck` 用的是 `M_Track_Asphalt` + `VRRacing/TrackSurface`，
车道线是**着色器程序化**画的：`UV1 = (归一化横向 0..1, 沿路米)`，
`abs(across-0.5) < _LineHalfWidth(0.008)` 且 `frac(along/12) < 0.32` → 中间一条 12 m 周期、3.84 m 实的白虚线。
（`_CurbWidth=0`，所以主赛道/出口段**没有**路缘石带，只有中心虚线。）

所以桥面「没线 + 偏浅」不是参数问题，是**缺 UV1**。

### 14.2 做法
1. `build_bridge_mesh.py` 新增 `RoadGeo`（带 UV 的 Geo），`Bridge_Deck` 顶/底面逐段写入：
   - `UV0 = (横向米 0..22, 沿路米)` —— 沥青贴图铺贴，与出口段同密度（`_TileScale 0.125` → 8 m 一贴）
   - `UV1 = (归一化横向 0=驾驶员左 .. 1=右, 沿路米)` —— 车道线
   - `u=0` 在 **驾驶员左侧**：`side` 向量在 Blender 里是 `(-t.y, t.x)`，转 Unity 后正好指向左，所以 `aL = a - side*hw` 是右侧 → u=22 / uv1.x=1。
2. **v 起点接出口段末端** `UV_V0 = 3803.352`（从 `exit_1300_mesh.json` 的 `along_range_m[1]` 读，不写死）。
   `design_bridge.json` 里自带的 `uv[]` 是从 3804.314 起 —— 那是设计阶段的口径，比出口段实际末端多 0.96 m，
   用它会在这个接缝处让虚线相位跳 1 m，所以**不用它**。
3. `M_BridgeDeck.mat` 换 shader：`deck.shader = M_Track_Asphalt.shader` + `CopyPropertiesFromMaterial(M_Track_Asphalt)`
   （贴图/keyword `_MARKINGS` 一起过来），再把 `_Smoothness` 从 0.12 压到 **0.10**（桥面 2.6 km 掠射高光）。
   材质名保留 `M_BridgeDeck`，prefab override 不用动。

### 14.3 验收
- `Bridge_Deck`：tris **5,200**（1,300 段 × 顶/底各 2 三角），`uv=7548 uv2=7548`，
  `uv2.v=[3803.352, 6403.352]`、`uv2.x=[0,1]`。
- 接缝首截面与 `Exit_Deck` 末截面**四点完全同位**：`(-1474.0930,42,-132.9735)` / `(-1472.1820,42,-154.8903)`，两者全宽均 22.0。
- 桥场景 md5 **不变** `3f682065`（只动了 FBX 资产与材质资产，场景序列化没碰）；主场景 md5 不变 `fe745d52`。
- 桥场景 tris 81,752 → **81,754**（+2，重导入的索引合并差异，可忽略）。
- 出图 `Docs/Preview_20261201_LaneLines/`：`l1/l2/l3` 接缝三机位虚线连续、路面同色；`l4_top_seam` 俯视相位无错位；`l5/l6` 桥中段。

### 14.4 坑
- **Blender 里看不到车道线**是正常的：标线在 Unity 的 `TrackSurface.shader` 里算，Blender 只吃 UV。
  所以 `build_bridge_mesh.py` 的 EEVEE 出图改由 `BRIDGE_SKIP_RENDER=1` 默认跳过（省 1~2 分钟），UV 自检靠脚本末尾的 DIAG 打印 + Unity 出图。
- 重新导入 FBX 不会动 prefab 实例的材质 override（前提是**子物体集合没变**）；这次只是 mesh 数据变化，所以 override 原样保留。
