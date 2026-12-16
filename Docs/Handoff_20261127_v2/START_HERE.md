# 接力棒 · 3 分钟接手（2026-12-01 17:20 定稿）

> **唯一需要先读的文件**。读完这 320 行就能开工，细节再翻 `HANDOFF.md`（2,508 行，权威全史）。
>
> **12-02 另开了一条还没收敛的线**：给石林包一座山（「山洞里的石林」）。白模 11 版，
> **12-02 17:2x 已落地到主场景**（根对象 `MountainWhitebox`）。接力棒在
> `Docs/Handoff_20261202_Mountain/START_HERE.md` —— 那条线有自己的下一步和 6 个待修问题。
>
> **有两个场景，别只看第一个：**
>
> | 场景 | 路径 | md5 | 三角数 |
> |---|---|---|---|
> | 主（石林 + 三段路 + 车 + HUD） | `Assets/Scenes/RaceTest_NewTrack_2500.unity` | **`a578541d`** | **1,218,016** + 白模 333,883 |
> | 桥（跨海斜拉桥 + 海面 + 天空） | `Assets/Scenes/Bridge_Standalone.unity` | **`3cc56bbb`** | 81,754（含栏杆 46,824）|
>
> 主场景 md5 从 `fe745d52` 变 `a578541d` 只因 12-02 加了 `MountainWhitebox` 根对象 +
> `BridgeSceneStreamer.hideRoots` 追加一项；备份 `Docs/Backup_20261202_Mountain/RaceTest_NewTrack_2500.pre_whitebox.unity`。
>
> 关键材质 md5：`M_BridgeSky e30d126e` / `M_BridgeSea df504285` / `M_BridgeDeck b05c5d4a`
>
> 打包时 Unity 编辑器可能已关闭、MCP `127.0.0.1:8765` 连不上 —— **这是正常状态，不是故障**。

---

## 0. 最近三笔改动（12-01 下午，全部已存盘）

**① 桥面补车道线（§12.6an）**
桥面原来是 URP/Lit 纯色块，FBX 里**一个 UV 层都没有**。已给 `Bridge_Deck` 补 `UV0/UV1`，
材质换成出口段同款 `TrackSurface` 着色器 + `M_Track_Asphalt` 贴图，中心虚线 12 m 周期、
**UV v 从 3803.352 接出口段实际末端**（不是设计 JSON 的 3804.314，差 0.96 m 会看出相位跳）。
`_Smoothness` 压到 0.10。**两个场景 md5 均未变**（只动 FBX 资产 + 材质资产）。

**② 修「运行后一片灰白啥也看不见」（§12.6ao）**
不是相机、不是没渲染。根因：主场景**内存里的 `RenderSettings` 被桥场景整套值覆盖且没保存** ——
`skybox=M_BridgeSky`（`_Blend=0` 正好输出均匀灰白）、`fogDensity 0.0012→0.0001`、雾色/环境光全变桥侧值。
成因是 `BridgeSceneStreamer` 在 `Awake` 抓「石林原值」快照、退出时还原；只要有一次退出 Play 没走完还原，
下次就把**桥的值当石林原值**抓下来，自锁死循环。
已 `OpenScene` 重载恢复 + **给 streamer 加了防脏自检 warning**（只改 C#，场景 md5 不变）。
顺手修了 `M_BridgeSky/M_BridgeSea` 的 `_SunDir` 被误抄成 `_SunColor` 的 y/z（太阳只有 40.7°、方位全错）。

**③ 桥场景「单独 Play」开关（§12.6ap）**
桥天空 `_Blend`、海面 `_Alpha` 静态值都是 0（等 streamer 推），单独 Play 就是灰白空场。
新增 `BridgeStandalonePreview.cs` + 桥场景根对象 `BridgeScenePreview`：
`Awake` 先找 `BridgeSceneStreamer`，**找到就 `enabled=false` 让位**；找不到才 `_Blend=1 / _Alpha=1 / _HorizonColor=SrgbToLinear(#C8D8E8)`。
相机改到主跨侧上方 `(-2829.04, 260, 440.48)`，`fov 55`，双塔入画。
**双向实测过**：单独 Play 生效、主场景 Additive 加载时 `enabled=False` 且不碰 `M_ColdSky`/`fogDensity`。

> 再往前的 12-01 改动（倒序）：白天天空（§12.6am）→ 交替缺口修复（§12.6al）→ 出口段抬到 y=42 + 加栏杆（§12.6ak）→ B 口接缝修平（§12.6aj）。
> 11-30：跨海桥设计 → 首次装机被「赶快还原」全量回滚 → 改成独立场景 → Additive 流式切换 → 天空/海面氛围。

---

## 1. 一句话现状

「巨石环界」VR 赛车（团结引擎 2022.3.62t16 + URP 14.2.0-t1 + OpenXR / Quest 2）：

石林主赛道 2,500 m + 入场段 v12（5,664 m，550 m 高空下来）+ 出口段 B1a（1,300 m，**高架到 y=42 后平飞**）
→ `PORT_C` 接 **跨海斜拉桥 2,600 m**（独立场景，Additive 加载，天空/雾/海面沿途渐变）。

**Play 里能连续跑通，切换无跳变、颜色正确。但整条线一次都没实车开过；桥场景更是全新。**

---

## 2. 双场景架构（别重推，用户明确要求独立场景）

```
主场景 RaceTest_NewTrack_2500 (永远在跑)
 ├─ Player Car / 相机 rig / HUD / RacingSettings   ← 红线
 ├─ Track_2500_Greybox (2,420 m)                   ← 只读
 ├─ EntryApproach_550m (v12, 5,664.7 m)
 ├─ ExitApproach_1300m (1,300 m) + ExitPiers (16 墩，墩底 y=−14)
 ├─ StoneForest_Pillars / SkyRings / Sea_Surface / RingGates / Preview_Ground …
 └─ BridgeSceneStreamer  ← 主场景唯一新增根对象（删掉即完全还原）
        │  along > −400  → LoadSceneAsync("Bridge_Standalone", Additive)
        │  along >  −60  → 关掉 7 个石林侧根对象的 Renderer（collider 保留，车不掉）
        │                   ⚠ 不含 ExitApproach_1300m / ExitPiers（含了就缺口，见 §12.6al）
        │                   ⚠ 另有 EndsAtSeam() 安全阀，止于接缝的物体拒绝隐藏
        └  along −650→−50 插值 _Blend / _Alpha / fogDensity / fogColor / 环境光三色

桥场景 Bridge_Standalone (Additive，自带 Camera/Light/AudioListener 加载后被关掉)
 ├─ BridgeScenePreview (BridgeStandalonePreview.cs，12-01 加)
 │    单独 Play 时把天空 _Blend / 海面 _Alpha 拉满；检测到 streamer 就 enabled=false
 ├─ Bridge_CableStayed  (FBX 实例，6 网格；Deck/Body/Wall 带 MeshCollider)
 │    ├─ Bridge_Deck   5,200 tris  ← M_BridgeDeck（TrackSurface + 沥青 + 中心虚线，带 UV）
 │    ├─ Bridge_Body / Bridge_Wall (0.42 实体四面)
 │    ├─ Bridge_Tower / Bridge_Cable
 │    └─ Bridge_Fence  46,824 tris（1.15 实体墙 + 钢管栏杆到 1.75）
 └─ Sea_Surface_Bridge  (14000×14000, y=2, Transparent + ZWrite Off)
```

| 项 | 值 |
|---|---|
| 出生点 | `Player Car @ (632.4941, 549.2746, 1051.2290)`（入场段最高处 s=12，编辑态）|
| `PORT_B`（入场段→主赛道） | `(-202.345, 60.632, 62.039)`，T=(-0.863082,-0.053638,-0.502208)，横坡 11.3479° |
| `PORT_C`（出口段→桥） | `(-1473.138, **42.000**, -143.932)`，T=(-0.996219, 0, -0.086878)，横坡 0、纵坡 0 |
| `PORT_D`（桥末端） | `(-4063.307, **52.000**, -369.814)`，干净断口，纵坡 0，**等下一站** |
| 海面 | `y = 2` |
| Build Settings | index 0 = 主场景，index 2 = `Bridge_Standalone`（**两个都要在**，否则 Additive 加载失败）|
| 无敌开关 | 根对象 `VehicleGodMode`（反射压 `DamageFactor=0`），删物体即还原 |
| 全长 | 主 2,420 + 入场 5,665 + 出口 1,300 + 桥 2,600 ≈ **11.5 km**（出生点→桥末端 ≈ 9.6 km）|

---

## 3. 接下来做什么（按顺序，别跳）

### P0 · 实车跑一趟（唯一阻塞项，只有用户能做）

从出生点直接 Play，一路跑到桥末端，**一次验收 5 件事**（约 9.6 km）：

1. **v12 入场段走线**：上支 S 形已根治（拐点 0、minR 203 m），确认高速段不飘、末 400 m 不被弹起；
2. **主赛道磨平段**：s=5645…5740「减速带」已消（振动 −77 %），确认没有新的低频缓坡（会晕）；
3. **出口段**：跨线 3.06 m 净空、+10.2 % 短坡、11° 横坡，抬到 y=42 后纵坡改缓（−2.0/−1.4/−1.0/0 %），脚感是否可接受；
4. **★ 接缝与切换**：
   - 距接缝 650 m 起天色/雾开始变淡，**有没有察觉到的跳变**；
   - 400 m 处后台加载桥场景，**有没有卡顿**；
   - 60 m 处石林渲染被关掉，**车不能掉**（collider 保留）、**路面不能出现缺口**（§12.6al 已修）；
   - 过接缝后**桥面沥青 + 中心虚线相位要接得上**（12-01 刚补，最需要人眼验），桥面发白程度（掠射高光）；
5. **高架两侧新栏杆**：1.15 m 实体墙 + 钢管到 1.75 m，从车内看会不会挡视线。

> **用户反馈没来之前，别动车辆物理、走线、桥的几何尺寸。**

### P1 · 桥场景视觉打磨（剩 5 条）

- [ ] **① 桥体去灰蓝**：塔/索/箱梁/防撞墙全是 URP/Lit（`0.94 / 0.86 / 0.72 / 0.90`），
      **吃蓝环境光 → 发灰蓝**。要纯白得改 Unlit，或把环境光蓝压掉。
      （桥面已换沥青，这条现在**只针对塔/索/梁/墙**，别再动 `M_BridgeDeck`。）
- [ ] **② 白桥倒影**：海面现在**完全没有桥体倒影**（`_SunStreak` 白天已压到 0.06，太阳带基本没了）。
      做法择一：a) 桥几何在 y=2 镜像一份 + 半透明材质，海面 `_Alpha` 上限降到 ~0.75；
      b) 海面 shader 里按桥的屏幕空间轮廓加竖直亮带（贵、随视角漂）。**推荐 a**（VR 双目稳定，无额外 RT）。
- [ ] **③ 斜拉索加粗**：索是亚像素宽，远处走样成点阵（MSAA 4x 仍存在）。
- [ ] **⑤ 接缝雾门 / 淡入**：目前靠雾密度插值硬扛，PORT_C 可加局部体积雾或屏幕淡入。
- [ ] **⑥ 回程（桥 → 石林）**：`Restore()` 只在 ContextMenu，倒着开回去**不会**自动还原。需按 `along` 反向插值。
- [x] **④ 桥面车道线**：12-01 完成（§12.6an）。

### P2 · 更远的事

- **哥特渡槽城进 Unity**：Blender 主教堂已到「能看」程度（`Docs/Design/GothicCity/gothic_cath.blend`，
  564×480×443 m），但仍是白模 + 程序化材质。**要不要做、接到哪一站，等用户定。**
  ⚠ 它是独立美术资产，和赛道走线无关，别直接塞进赛道。
- **PORT_D 之后接下一站**：`(-4063.307, 52.000, -369.814)` 干净断口。
- **全柱体检**：按「平面净距 + 柱顶高度」双判据扫 380 柱 × 3 条路。
  `Pillar_211` 下沉后离路面只 0.05 m（在桥下），以后挪路容易再撞。
- **550 m 悬空段支撑**：设计时明确暂缓，等实车后定。
- **Quest 2 降密**：1.218 M tris 远超真机预算。旋钮 `MAX_STEP_M` 0.70→1.2 或 `TOL_FOLD` 1.5→4 mm
  （代价：末段横坡渐变处重现 4~6 mm 起伏）。
- **AI 航点**：`AIPath` 已删，全线 11.5 km，需按三份 design json 拼合后重生成。
- **根治 `build_greybox.py` 端口对齐**（首末各 K 圈平滑收敛）未做；
  `revert_deck_mesh.cs` 的 `TARGET` 还需补 `_Bfix` 档。

---

## 4. 怎么看（三种看法）

**A. 只看几何（30 秒，零改动）**
- 桥：双击 `Assets/Scenes/Bridge_Standalone.unity` → 选中 `Bridge_CableStayed` → Scene 视图按 **F**。
  **直接按 Play 也能看**（12-01 已装 `BridgeScenePreview`，全景机位在主跨侧上方）。
- 高架：打开主场景 → Hierarchy 搜 `ExitApproach` → 按 **F**。下面是 `Exit_Deck / Exit_Wall / Exit_Fence`。

**B. 把车挪过去直接开（推荐）**
打开主场景，选中 `Player Car`，Play **之前**改 Transform：

| 想看什么 | Position | Rotation Y |
|---|---|---|
| 完整过渡（天色变淡 → 加载 → 切换） | `-775.8, 47.5, -83.1` | `-95` |
| 只看接缝切换 | `-1323.7, 42.8, -130.9` | `-95` |

按 Play，`W/↑` 油门、`S/↓` 刹车、`AD` 转向、空格手刹、`左Shift` 加速。
⚠ y 给的是路面 +0.5 m，车会自己落地，正常。**这是编辑态改动，退出 Play 不会还原** ——
看完 `Ctrl+Z` 撤销或 `File → Revert Scene`，**全程别按 Ctrl+S**。

**C. 全流程**：从出生点 Play 跑到桥末端 ≈ 9.6 km，真正的实车验收路径。

---

## 5. 开工三步

```bash
# 1) 拉起 Unity MCP（编辑器要开着、项目已加载）
codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing

# 2) 连通性自检（返回 http=200 即可）
curl -s -m 5 -o /dev/null -w "http=%{http_code}\n" -X POST http://127.0.0.1:8765/mcp \
  -H "Content-Type: application/json" -H "Accept: application/json, text/event-stream" \
  -d '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"probe","version":"1"}}}'

# 3) 跑一段编辑器脚本
/d/python/python.exe Tools/tmp/mcp_call_tool.py exec_editor_script Tools/tmp/state_snapshot.cs "场景快照"
```

| 用途 | 路径 |
|---|---|
| 场景快照（根对象 / 三角数 / 出生点） | `Tools/tmp/state_snapshot.cs`（**有两个假警报**，见 §6.9）|
| 三角数复算（**以此为准**） | `Tools/tmp/count_tris.cs` |
| 脏标记 + RenderSettings 体检（**灰白屏排查就用这个**） | `Tools/tmp/check_dirty.cs` |
| HUD 关键帧体检（**每次 SaveScene 后必跑**） | `Tools/tmp/hud_sizedelta_audit.py` |
| 自动化截图（**带 sRGB 编码，正确**） | `Tools/tmp/shot_atmo_v2.cs` |
| 同机位 A/B 出图（只切材质） | `Tools/tmp/ab_lane_lines.cs` |
| 桥场景天空出图 | `Tools/tmp/verify_bridge_sky.cs` |
| 自动化截图（**没编码，暗 3~4 倍，别判颜色**） | `Tools/tmp/drive_atmo2.cs`、`diag_atmo_live.cs` |
| 拍照前重载场景（丢弃 Play 脏态） | `Tools/tmp/reload_scene.cs`、`Tools/tmp/revert_main_rs.cs` |
| 只重导桥 FBX（不碰场景） | `Tools/tmp/import_bridge_fbx.cs` |
| 装/改桥面材质 | `Tools/tmp/fix_bridge_deck_mat.cs` |
| 石柱穿路扫描（建模式离线） | `Docs/Design/TrackExtB/find_pillar_clashes.py` |
| 出口段几何 / 走线 / 桥墩 | `Docs/Design/TrackExtB/{exit_frames,design_exit_final,plan_piers,build_exit_mesh,build_pier_mesh}.py` |
| 桥走线 / 网格生成 / 只重导 FBX | `Docs/Design/BridgeExt/{design_bridge,build_bridge_mesh,export_fbx_only}.py` |

几何脚本用 **`/d/python/python.exe`**（PATH 里的 python 没 numpy）；Blender `D:\steam\steamapps\common\Blender\blender.exe`。
`build_bridge_mesh.py` 的 EEVEE 出图默认跳过（`BRIDGE_SKIP_RENDER=1`），**Blender 里看不到车道线是正常的**（标线在 Unity shader 里算）。

---

## 6. 这轮真踩的坑（前 3 个会直接浪费你半天）

1. **离屏截图必须手动做 sRGB 编码，否则一切颜色判断都是错的。**
   项目是 Linear 色彩空间。`RenderTexture` 和 Game View back buffer 读回来**都是 linear 原值**（0.5 进 0.5 出），
   直接 `EncodeToPNG` 比真实屏幕**暗 3~4 倍**。用户说「太暗」时差点去调场景色，其实是这个。
   `L2S(x) = x <= 0.0031308 ? x*12.92 : 1.055*pow(x, 1/2.4) - 0.055`

2. **`SaveScene` 会把 HUD 的 `m_SizeDelta.x` 写成 0。已发生 3 次。**
   根因：**Play 态跑过之后内存里的 HUD override 就被污染成 0**，此时任何保存都会落盘。
   固定流程：**Play 验证结束 → 立刻 `OpenScene` 重载丢弃内存脏态 → 再核落盘值**。
   正确值（7 个非零）：`0, 61.4, 35.73, 0, 39.07, 0, 32.34, 0, 0, 34.8, 0, 61.4, 0, 35.73`
   ⚠ `Docs/Backup_20261128_ExitPre` 那份是**全 0 的坏快照，别当基线**。

3. **颜色值的 sRGB / linear 语义分三种，搞混一定出错：**
   - 手改 `.mat` 里的 `Color` → 写 **sRGB 原值**（Unity 上传 GPU 才转 linear）；写 linear 会双重转换变暗。
     **历史值就是被双重转换过，这就是「桥发闷」的根因。**
   - `Material.SetColor` / 代码里 `SetColor` → 喂 **linear**（`#C8D8E8 → SrgbToLinear`）。
   - `RenderSettings.fogColor` → 读出来**已经是 linear**，不要再转。

4. **Play 退出后一定要看一眼 `RenderSettings`**。`BridgeSceneStreamer` 的 `_orig*` 是运行时快照，
   一次没还原干净就会把桥氛围当石林原值，之后越跑越脏，**表现是「一片灰白」且看起来毫无关联**。
   排查口诀：`skybox 是不是 M_ColdSky`、`fogDensity 是不是 0.0012`。不对就 `OpenScene` 重载，**绝不保存**。
   （§12.6ao；streamer 已加 warning 自检）

5. **天空盒立方体面接缝会把大范围渐变放大成斜硬边** → 天空里不能做大范围渐变。
   落日光晕必须角度硬截止，不能靠 `pow(dot,N)` 的长尾。

6. **橙 + 蓝在线性空间 lerp，中间必然经过粉紫。** 调比例救不了。
   三招一起用：光晕改暖白偏黄、一律 `lerp` 不用 `add`、过渡带收窄 + **先融地平线再叠倒影**。

7. **海面「横向拉丝」不能用 `log(距离)` 做相位** → 会得到一圈圈**同心圆环**（用户明令禁止）。
   要**世界空间沿 Z 的平行直线** + 100 m 切段随机错相；段内扰动须远小于条纹间距。
   倒影带宽必须**按角度** `dist*tan(半角)`，固定米数在贴水时整屏全橙。

8. **全局设置不在场景文件里。** `RenderSettings`（天空盒/雾/环境光）和 `ProjectSettings`（阴影质量）都是独立的，
   只还原场景文件根本不动它们。回滚要单独核对：skybox / fog / shadows / 主光 shadows。

9. **桥 FBX 的坐标修正是镜像变换（det = −1）→ 所有桥材质必须双面。**
   `U() = (-x,-z,y)` 让模型面朝内，URP Lit 必须 `_Cull=0` + `_DOUBLE_SIDED`，否则只见轮廓线。
   **另外：Blender 里自建网格顶点是 Unity 坐标，`from_pydata` 前必须 `to_bl()`**，否则 FBX 轴变换
   `(-x,z,-y)` 会把它翻成镜像 —— 模型在、tris 对、画面看不见。

10. **`state_snapshot.cs` 有两个假警报**：① `Road_Deck_flat1 -> MISSING`（它按对象名找 asset，
    flat1 是 MeshFilter 上的 asset）；② `TOTAL_ACTIVE` 多算 —— **以 `count_tris.cs` 的 1,218,016 为准**。

11. **不要用 `LoadScene` 硬切场景。** 车/相机/HUD 都在主场景。正确做法是 Additive + 关 `Renderer.enabled`
    （**collider 必须保留**，车才不会掉）。

12. **外部改过场景文件后 Unity 会弹「modified externally」模态框**，MCP 会被挡住：
    调 `unity_dialog {action:"click", button:"Reload"}`。

13. **`exec_editor_script` 会强制切回 Edit Mode**。Play 态取状态/推车必须用 `exec_runtime_script`。

14. **接缝类「三角凸起」= 端点环被扭转**，判据看「同一 f 行的左右缘差」，别看绝对值。
    两个口必须各存一套 mesh：`*_seamfix` = A 口，`*_Bfix` = B 口 —— `seam_fix2.cs` 会覆盖 A 口那批，别直接重跑。

15. **跨场景拼 UV 要接「实际末端」而不是「设计末端」。**
    桥的设计 JSON 自带 `uv[]`（3804.314）比出口段实测末端（3803.352）多 0.96 m；
    虚线周期 12 m，差 1 m 接缝处就肉眼可见一个短间隔。续相位一律读**上游段的实际网格数值**。

16. **替换 FBX 只走 `AssetDatabase.ImportAsset(ForceUpdate|ImportRecursive)`**，别跑早期装机脚本
    （`install_bridge.cs` 是旧版且 `Shader.Find("VRRacing/KleinSky")` 已废）。
    子物体集合没变时，prefab 实例的材质 override 会原样保留。
    ⚠ `FindObjectsOfType` 循环里 `DestroyImmediate` 父物体会抛 `destroyed but still trying to access`，先收集再统一销毁。

17. **给「从场景」加运行时代码，必须先判断「主场景在不在」**（`FindObjectOfType<BridgeSceneStreamer>()`），
    加完**实测两条路径**：单独 Play 生效、主场景加载时让位。

> 其余老坑（挪柱只查平面净距、包围球假阳性、跨线净空必须用真实顶点量、`np.interp` 拼接按索引切、
> 幂等清理按 prefab guid 不按对象名、Blender clip_end 默认 100 m ……）见 `HANDOFF.md` §13 坑位总表（13.1–13.10）。

---

## 7. 红线（只读，要动先问用户）

车辆物理/代码、`S34_Race.prefab`、输入、FFB、`RacingSettings.asset`、HUD、相机 rig、`Track_2500_Greybox` 整体
（接缝局部 override 例外）。

**不要运行 `RacingTestSceneBuilder.cs`。**
**不要把桥塞回主场景** —— 用户明确要求独立场景，装过一次被「赶快还原」了。
**不要再提「螺旋段巨剑 + 巨人」** —— 11-30 09:23 用户否决，已作废。
**先出设计稿/效果图再动场景** —— 用户反复强调的规矩（桥和哥特城都是这条流程走过来的）。
**别按 `Ctrl+S` 保存运行态** —— 会把 `RenderSettings` / HUD override 的脏值永久写进场景。

---

## 8. 备份与文档

| 备份 | 主场景 md5 | 内容 |
|---|---|---|
| `Docs/Backup_20261130_BridgeInstall/` | `cad8cb2e` | 桥**首次装进主场景之前**（回滚就用它）|
| `Docs/Backup_20261130_BridgeStream/` | `1dc92bd0` | 流式切换落地后（含桥场景 + BuildSettings）|
| `Docs/Backup_20261130_BridgeAtmo/` | `1dc92bd0` | 氛围填充前 |
| `Docs/Backup_20261201_Handoff/` | `7ab7448f` | 12-01 打包基线（提亮后）|
| `Docs/Backup_20261201_SeamB/` | `7ab7448f`→`3033b8a2` | B 口接缝修平之前 |
| `Docs/Backup_20261201_Raise/` | `3033b8a2`→`ee98085f` | 出口段抬高 + 栏杆之前（**最全**：两场景 + 两 FBX + 设计 JSON）|
| `…/RaceTest_NewTrack_2500_preFixGap.unity` | `ee98085f` | 修「交替时路面消失」之前 |
| `Docs/Backup_20261201_DaySky/` | `bf89a73b` / 桥 `3fb338b1` | 改白天天空之前（两场景 + 2 shader + 2 材质）|
| `Docs/Backup_20261201_LaneLines/` | `fe745d52` | 桥面补车道线之前（旧 FBX / 旧 `M_BridgeDeck.mat`）|
| `Docs/Backup_20261201_StandalonePreview/` | `fe745d52` / 桥 `3f682065` | 加单独 Play 开关之前 |

今轮出图：`Docs/Preview_20261201_LaneLines/`（`AB_laneline.png` 同机位 A/B、`SUMMARY_laneline.png`）、
`Docs/Preview_20261201_GreyFix/`（g1 出生点 / g2 高架 / g4-g5 桥面）、
`Docs/Preview_20261201_StandalonePreview/p1_standalone.png`（桥全景）。

文档：
- `HANDOFF.md` §12.6ap = 单独 Play 开关（最新）；§12.6ao = 灰白屏；§12.6an = 桥面车道线；
  §12.6am = 白天天空；§12.6al = 交替缺口；§12.6ak = 抬高 + 栏杆；§12.6aj = B 口接缝。**§13 = 坑位总表**
- `Docs/Design/BridgeExt/DESIGN_NOTES_BRIDGE.md` = 桥走线/体量/装机（§14 = 车道线）
- `Docs/Design/BridgeExt/DESIGN_NOTES_ATMO.md` = 天空/海面/渐变 + §10 亮度排查（**必读**）
- `Docs/Design/TrackExtB/DESIGN_NOTES_EXIT.md` = 出口段走线/纵坡/桥墩
- `Docs/Design/GothicCity/` = 哥特渡槽城（未进 Unity）

---

## 9. 开新会话的第一句话（直接复制）

> 读 `Docs/Handoff_20261127_v2/START_HERE.md`，先核对主场景 md5 是不是 `a578541d`（1,218,016 tris + 白模 333,883）、
> 桥场景是不是 `3cc56bbb`（81,754 tris），然后告诉我 P0/P1 你建议从哪条开始。
> 注意桥场景不能整个搬回主场景，也不能按 Ctrl+S 保存运行态。
