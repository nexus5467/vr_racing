# START HERE · 2026-12-14 下午 · 城市段 AI 比赛 / 桥护栏 / 银河夜空

> 上一棒（同一天上午）：`Docs/Handoff_20261214_NightSky/START_HERE.md`（天空盒 Anime_03_Day、空气墙 788 段、传送门、夜景待定）
> 本文件是**当前最新一棒**。只讲：现在磁盘是什么样、哪些坑不用再踩、下一步该干什么。
> 明细日志：`.workbuddy/memory/2026-12-14.md`（08:4x → 14:4x）

---

## 0. 一分钟速览

本棒六件事，全部落盘：

1. **传送热键** `SegmentTeleportHotkeys.cs`（Play 中 `Ctrl/Shift + 1..9 0 - =` 跳 12 个赛段点，另有菜单版传送面板）。
2. **桥中段传送不再掉海**：桥面是**拱桥**不是线性 42→52，桥中 y 由 47 改 **78**。
3. **银河夜空定稿**：`BridgeSky.shader` 程序化银河（v2，深蓝打底 + 粉紫星云斑 + 连续颗粒星尘），倾角 **62/100**；**星尘亮度归零**（`_StarBrightness: 0`），白色虚线/白点全部消失。
4. **斜拉桥白护栏卡死车 → 已修**：禁用 `Bridge_Wall` 的非凸 MeshCollider，桥两侧加两道平滑 Box 墙 `__Guard_L/R`。桥场景 md5 变了。
5. **城市段 AI 比赛发车**：`CityRaceStarter.cs`，进 Play 自动把玩家 + 3 辆 AI 排成 2×2 起跑线，AI 沿重建的 144 点路线跑 1182.8 m 到传送门。
6. **AI 路线是残缺的（14:40 修正）**：旧 `_center_city.csv` 只有 484 m 就断在路中间；改用 788 段空气墙反推中心线，144 点全程跑通。

主场景**没存过盘**（md5 仍是 `eb2c0744`）；桥场景因护栏修复变成 **`2ea6b44b`**。

---

## 1. 硬状态（磁盘为准）

| 文件 | md5 | 时间 | 说明 |
|---|---|---|---|
| `Assets/Scenes/RaceTest_NewTrack_2500.unity` | **`eb2c0744`** | 12-11 18:22 | 主场景 Build 0，**本棒零改动** |
| `Assets/Scenes/Bridge_Standalone.unity` | **`2ea6b44b`** | 12-14 11:02 | 桥场景，本棒**改了**（护栏碰撞） |
| `Assets/Editor/CityRaceStarter.cs` | `efc29f59` | 12-14 14:41 | 新增，城市段发车 |
| `Assets/Editor/SegmentTeleportHotkeys.cs` | `4c4b9f20` | 12-14 09:36 | 新增，12 点传送 |
| `Assets/_Game/Environment/NewTrack/BridgeExt/Shaders/BridgeSky.shader` | `2331f550` | 12-14 10:43 | 加了银河段（`_NightAmount` 开关） |
| `Assets/_Game/Environment/NewTrack/BridgeExt/Materials/M_BridgeSky.mat` | `a443432b` | 12-14 11:16 | 银河参数定稿 |

两个 `Assets/Editor/` 脚本都在 `Assembly-CSharp-Editor`，**不进 Build**。

---

## 2. 白天基线（延续上一棒，别回滚）

| 项 | 正确值 |
|---|---|
| `RenderSettings.ambientMode` | **Skybox (0)** ← 必须显式写，只改三色无效 |
| `ambientIntensity` / `fogDensity` | **0.58** / **0.00026** |
| `fogColor` | **(0.68, 0.77, 0.90)** |
| `skybox` | `Sky_Anime_03_Day_a.mat`（guid `00dc78e0`） |
| 方向光 | 强度 **3.10**，色 (1, 0.94, 0.83)，角度 **(50°, 272°)** 不要动 |
| `Camera.allCamerasCount` | **2**（Main + Desktop） |
| 空气墙 | `CityTrack_AirWalls/AirWall_0000..0787`，788 段，无 Renderer |
| 桥天空 | `Bridge_Scene_Sky` 用 `M_BridgeSky`，`_Blend` 由 streamer 推；**现在是银河夜景**（`_NightAmount:1`） |

一键回基线：`python .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest`

---

## 3. 本棒做完的事（细节）

### 3.1 传送热键（`SegmentTeleportHotkeys.cs`）

- `[InitializeOnLoad]` 监听 `playModeStateChanged`，进 Play 自动挂运行时驱动 `__SegTeleportDriver__`（HideInHierarchy + DontDestroyOnLoad）。
- **按键必须在运行时 `Update()` 里读**。放 `EditorApplication.update` 读不到键（编辑器帧 ≠ 游戏帧）——这是 v1 "按了没反应"的根因。
- 修饰键：**Ctrl 或 Shift**（Alt 会激活 Windows 菜单栏抢焦点）。
- 菜单：`VR Racing/Teleport/传送面板`（EditorWindow，12 按钮，不依赖键盘）、`VR Racing/Teleport/打印赛段传送点表`。
- 12 点坐标见 §6。只改运行时 `Rigidbody.position/rotation` 并清速度，退出 Play 自动回滚，零场景残留。

**关键修复「传送后看不见路」**：`BridgeSceneStreamer.Swap()` 过 PORT_C 接缝后把 `hideRoots` 的 **渲染体全关、只留 collider**。传送回主赛段时没 `Restore()` → 车站在路上却只看到海天。现在 `Apply()` 里非桥点先反射读 `_swapped`，为 true 就调 `st.Restore()`。

### 3.2 桥中段传送点掉海

桥面实测高度剖面（seam 起算 d）：`d=0→42.0, 400→50.9, 600→64.5, 800→75.7, 1000~1600→78.0(平顶), 1800→76.2, 2200→57.8, 2600→52.0`。
桥中点 (-2768.20,-256.90) 投影 d≈1300 正在平顶 → **y 从 47 改为 78**（+0.8 抬升 = 78.8）。PORT_D 的 52 本来就对，未动。

### 3.3 银河夜空（当前状态）

- `BridgeSky.shader` 里银河段挂在 `_NightAmount`（0 = 白天基线，1 = 银河）。合成顺序：`bridgeSky = lerp(bridgeSky, night, _NightAmount)`，**放在雾混合之前** → 石林侧 `_Blend=0` 仍是雾色，驶上桥 `_Blend=1` 才显银河，streamer 零改动。
- v2 重做要点（推翻了 v1 的左蓝右粉分区）：深蓝打底（Zenith 0.015/0.025/0.10、Mid 0.06/0.08/0.26、Horizon 0.30/0.16/0.34 粉紫云），粉紫改成中频噪声**斑块**（`pinkBlotch`）而不是沿带渐变；星尘弃离散星点改**连续 vnoise 阈值颗粒**（TAA 不拖线）。
- 定稿参数：`_GalaxyTiltX: 62`、`_GalaxyTiltY: 100`、`_GalaxyWidth: 0.2`、`_NightAmount: 1`、**`_StarBrightness: 0`**。
- 星尘归零原因：车机小画面里离散/颗粒星点被 TAA 拖成白色短划线，用户两次要求清掉。银河带/星云/亮脊/深蓝底全保留。要恢复星点改 `_StarBrightness` 0.9 即可（但会再出现虚线，不建议）。
- 交付图：`screenshots/sky_no_streaks2.png`、`sky_final.png`、`galaxy_deliver_view.png`。

### 3.4 斜拉桥白护栏卡死车（已修，落盘）

- **根因**：`Bridge_Wall`（prefab `Bridge_CableStayed` 下）用整片**非凸 MeshCollider**（20800 面横梁式护栏）。车头凸碰撞体高速撞入后从横梁缝隙钻进去被咬死：20 m/s 撞 → 车中心穿到 lat=10.10 停住，反向 12 m/s 只挪 0.18 m。
- **修法（视觉与碰撞分离）**：保留 `Bridge_Wall` 网格 + 渲染；**prefab override 关掉它的 MeshCollider**（`m_Enabled: 0`，不改 prefab 本体）；桥场景根级加两道平滑 Box 墙：
  - `c=(-2768.2,0,-256.9)`、`d=(-0.9963,0,-0.0869)`、`r=cross(up,d)=(-0.087,0,0.996)`
  - 每道 `pos = c + r*(±8.5) + up*62`，`rot = LookRotation(d, up)`，`size = (1.0, 48, 2610)`（桥平面是直线，一道长 box 盖全桥）
- 效果：车贴墙停在 **lat≈7.08**（车半宽 ~1.4 m），撞得住、给反向速度能退回 4.30，**不再卡死**。
- 用户当时问"路面是不是变窄了"：桥面几何 **±11.05 没变**，变的是"能钻进去的极限"从 ±10 收到 ±7.08 —— 这是正常的。
- 回滚：删 `__Guard_L/R` + 把 `Bridge_Wall` 的 MeshCollider `m_Enabled` 改回 1，或用 `Docs/Backup_20261214_BridgeWall/Bridge_Standalone.unity.bak` 整体覆盖。

### 3.5 城市段 AI 比赛发车（`CityRaceStarter.cs`）

- 3 辆 AI Car 在场景里默认 `activeInHierarchy=False` 且 `AIPath = NULL`（场景里根本没有 AIPath），直接进 Play 不会动。
- 进 Play 后 driver 协程：`WaitForSeconds(0.5)` → `SetupRace()` → `yield null ×3` → `AlignProgress()`。
- 起跑线 2×2：`basePos=(1551.34, 3.4, 252.03)`，`dir=(-0.76,0,0.65)`，`right=(0.65,0,0.76)`，`yaw=-49.3`；slots 玩家 `(0,-2.6)` / AI1 `(0,+2.6)` / AI2 `(-7,-2.6)` / AI3 `(-7,+2.6)`。
- 菜单：`VR Racing/Race/城市段发车（开｜关｜立即发车）`。默认**开**，进 Play 自动发车；不想要就点「关」。
- **AI 三件必做（缺一就停车不动）**：
  1. **先摆位置再 `SetActive(true)`** —— 反了会被 Unity 的 `Start` 覆盖进度；
  2. `car.CarControl = ctrl` —— 车进 Play 前非激活，`Awake` 没跑过；
  3. **同时设 `ProgressDistance` 和 `ProgressPoint = path.GetRoutePoint(prog)`** —— 只改进度会被 `FixedUpdate` 用旧终点进度点推回 `prog=485` 判定 Finished 停车。
- 运行时反射调 `CachePositionsAndDistances()` 重建 AIPath 内部缓存（`AddComponent` 时列表是空的，`Awake` 已过）。

### 3.6 AI 路线：从空气墙反推（14:40 修正）

- **旧路线是错的**：`_center_city.csv` 只有 21 点 / 484 m，断在 `(1411.8, 443.0)`，而传送门 `HollowRift_VFX` 在 `(1233.5, 5.9, 498.8)` —— **差 185 m**，AI 停在马路中间。城市实际地图是贯穿全城的 8 字回环。
- **正确数据源**：788 段空气墙正好沿赛道两侧铺开（`y=4.3`，段距 2.9 m）。按名字排序，相邻间距 >8 m 处断开 → 链长 `[1,1,392,1,393]`，取两条最长链（392 / 393 段），**反向配对**（`A[i] ↔ B[last-i]`）取中点 = 中心线。**同向配对中位错 182 m，反向配对中位 23.85 m 才对。**
- 处理链：中心线总长 1181.5 m → 每 **6 m** 重采样 → 向下射线取路面 y（全部命中 `Road@2.84`）→ 三点曲率限速 `v = sqrt(6R)` clamp **[5, 26] m/s**，前视 3 点取 min 提前刹车 → 最终 **144 点 / 1182.8 m**，终点正对传送门。
- 验证：125 s 长测三车**全部跑完全程**（AI1/AI3 `fin=True` 到 1183，AI2 到 1135 仍在跑），发夹弯降到 7 m/s，直道 12–20 m/s。
- 图：`screenshots/city_route_full.png`（绿线 144 点 + 出生点 + 传送门）、`city_ortho.png`、`cityrace_grid.png`、`cityrace_running.png`。

---

## 4. 硬结论 / 本棒新坑

1. **`SetFloat` 会写回 `.mat` 磁盘**：`exec_runtime_script` 里 `sky.SetFloat(...)` 改的是材质 **asset 本身**，退出 Play 把运行时值写回磁盘。**调参脚本末尾不要"还原"，改磁盘必须 停 Play → Edit → `_reimport_mat.cs`（`AssetDatabase.ImportAsset` ForceUpdate，不 SetFloat）**。本棒被这个坑污染过两次倾角（55 / 66/75）。
2. **改完 Editor 脚本必须确认真的编译了**：`grep "error CS" %LOCALAPPDATA%/Tuanjie/Editor/Editor.log` + `stat Library/ScriptAssemblies/Assembly-CSharp-Editor.dll`。有 `CS1626`（`yield return` 不能放 try-catch）时 DLL 停在旧版 → 一切"改了没效果"都是假象。
3. **`EditorApplication.update` 在 Play 模式下不执行**，`delayCall` 嵌套也不可靠 → 需要按帧/按键的逻辑一律走运行时 MonoBehaviour 协程。
4. **`cam.WorldToScreenPoint` 必须在 `targetTexture` 还挂着时调用**，先置 null 再投影会把路线按 GameView 尺寸缩小（第一次叠加图缩成一小团）。
5. **`BridgeSceneStreamer` 隐藏渲染体只留 collider**（§3.1），任何"把车传回主赛段"的脚本都要先 `Restore()`。
6. **桥面是拱桥**，任何桥上的坐标/相机高度都必须实测，不能按 PORT_C→PORT_D 线性插值。
7. **连续 Play/Stop 会把编辑器玩到 OOM**（12-14 10:25 崩过一次：`XRPackageInitialization` 在 PlayModeStateChanged 里 `AssetDatabase.FindAssets` 全库扫描，GFX 分配器 461MB/511MB 上限再申请 24MB 失败）。**长时间测试要定期重启编辑器**。
8. **ShaderLab `[Header(...)]` 里不能含 `=`**，Float 默认值也别写负数（`-95`），否则 `Parse error: unexpected $undefined ... TVAL_ID`，整个 shader 编译失败且 SHADER 名为空。用 `Range(-180,180)` + 材质里写实际值。
9. **AI 后排队会起步慢**：AI2 在 `(-7,-2.6)` 被前车挡，25 s 才 82 m，之后正常追上。属既知，不是 bug。
10. **桥/主场景互斥**：`BridgeSceneStreamer.hideRoots` **不能含** `ExitApproach_1300m` / `ExitPiers`（有 `EndsAtSeam()` 安全阀）。

---

## 5. 回滚

| 备份目录 | 内容 | 回滚动作 |
|---|---|---|
| `Docs/Backup_20261214_BridgeWall/` | `Bridge_Standalone.unity.bak`（md5 `3cc56bbb`） | 整体覆盖桥场景 |
| `Docs/Backup_20261214_GalaxyV2/` | 银河 v2 前的 shader + mat | 覆盖两个文件 |
| `Docs/Backup_20261214_GalaxySky/` | 更早一版（蓝粉分区） | 覆盖 |
| `Docs/Backup_20261214_VaporSky/` | 蒸汽波试验（已否决，无残留） | 仅存档 |
| `Docs/Backup_20261211_Skybox/` | 主场景换天空盒前（`09a7ccf5`） | 整体覆盖 |

钢性开关：银河 → `M_BridgeSky._NightAmount = 0`（立刻回白天程序化蓝天）；星点 → `_StarBrightness`；城市发车 → 菜单「城市段发车（关）」；空气墙 → 删 `CityTrack_AirWalls` 整根。

---

## 6. 12 个赛段传送点（`Ctrl/Shift + 键`）

| 键 | 位置 | x / y(含+0.8) / z | yaw |
|---|---|---|---|
| 1 | 城市起点 | 1551.34 / 3.49 / 252.03 | −27.5 |
| 2 | 城市尽头 | 1411.75 / 3.64 / 443.00 | −72.9 |
| 3 | 螺旋顶 | 642.41 / 550.72 / 1047.49 | −49.1 |
| 4 | 螺旋中 | 4.58 / 416.17 / 448.66 | 123.6 |
| 5 | 螺旋下 | 196.93 / 221.13 / 503.22 | 96.2 |
| 6 | PORT_A | −302.18 / 51.63 / −36.94 | −149.9 |
| 7 | 主赛道中点 | −117.51 / 28.58 / 158.79 | −167.5 |
| 8 | PORT_B | −204.30 / 62.83 / 68.52 | −103.3 |
| 9 | 出口中点 | −825.73 / 47.19 / −83.79 | −95.0 |
| 0 | PORT_C | −1472.80 / 42.80 / −140.22 | −95.0 |
| − | 桥中（拱顶） | −2768.20 / 78.80 / −256.90 | −95.0 |
| = | PORT_D | −4063.31 / 52.80 / −369.81 | −95.0 |

桥上两点需要 `Bridge_Standalone`：脚本先把车放到 PORT_C 前 300 m 触发 streamer（`preloadDistance=400`），反射等 `_loadDone`，超时 15 s 兜底。

---

## 7. 脚本索引

| 脚本 | 用途 |
|---|---|
| `.workbuddy/_run_cs.py <file.cs> [summary]` | 执行编辑器脚本（最常用） |
| `.workbuddy/_mcpcall.py <tool> '<json>'` / `--schema` | MCP 单工具直连 |
| `Assets/Editor/CityRaceStarter.cs` | 城市段发车（编译进 Assembly-CSharp-Editor） |
| `Assets/Editor/SegmentTeleportHotkeys.cs` | 12 点传送 + 面板 |
| `.workbuddy/_rescue.py` | 手动把 AI 推到指定进度（设 progress + progressPoint，100% 有效） |
| `.workbuddy/_aiprog.py` / `_ai_state.cs` / `_ai_probe.cs` | AI 进度与状态打印 |
| `.workbuddy/_airwall_dump.cs` / `_airwall_probe.cs` | 空气墙坐标导出 / 复核 |
| `.workbuddy/_city_ortho.cs` | 正交俯拍 + 世界→屏幕投影（叠加路线用） |
| `.workbuddy/_bridgewall_{diag,verts,repro,hit,proto,fix}.py` + `_bridgewall_fix.cs` + `_bridgewall_finaltest.py` | 护栏诊断 / 复现 / 修复 / 端到端验证 |
| `.workbuddy/_reimport_mat.cs` | 只 `ImportAsset(ForceUpdate)`，不 SetFloat（避免写回污染） |
| `.workbuddy/_final_sky_test.py` | 只读验证银河参数，不改任何 float |

MCP 没起（`curl 127.0.0.1:8765` 拒绝连接）先跑：
`codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing`
（`codely.exe` 在 `C:\Program Files\Tuanjie\Tuanjie AI\Tuanjie Cowork\cli\bin\win32-x64\`）

---

## 8. 待办（按优先级）

- **P0 只能用户实机验收**：戴头显跑一圈（右眼背景 / 头显内声音 / 方向盘线性度 / HUD 可见性）；AI 同场时的观感与名次显示（现在**没有**名次 UI）。
- **P0 AI 比赛还缺的东西**（用户下一步很可能要）：
  1. **只跑城市段**：AI 到传送门就停（传送门只传 `Player Car`，跨海桥是独立场景）；
  2. 无名次/计时 UI；
  3. AI2 后排队起步慢。
- **P1 城市债**：资产 560 MB；VR 上 Quest2 前必须 decimate + 318 张贴图打图集。`Docs/Preview_20261204_CityStreet/` 1.6 GB 待清。
- **P1 桥体视觉**：去灰蓝（Unlit 倾向）、白桥倒影、斜拉索加粗、接缝雾门。银河是否要打散星光/加流星 → 用户未表态。
- **P2 夜景**（用户："都不好看，先记着"）：前置必须是 `Night_Profile`（`Day_Profile` 的 ACES + lift 是压不暗的真凶，不是环境光）+ 城市发光窗/路灯。细节见 `Docs/Handoff_20261214_NightSky/START_HERE.md` §5。
- ⚠️ `Assets/CyberpunkTrack/`（`CyberpunkTrackBuilder.cs` + `CyberHoloSign.shader`）是别的会话留下的死代码，**别跑**；确认无用后整目录删。

---

## 9. 新会话开工 5 条

```bash
cd /d/Unity/vr_racing
# 1) 两个场景 md5 对不对（主 eb2c0744 / 桥 2ea6b44b）
md5sum Assets/Scenes/RaceTest_NewTrack_2500.unity Assets/Scenes/Bridge_Standalone.unity
# 2) MCP 通不通（400 + No valid session ID = 服务活着，正常）
curl -s -m 2 -X POST http://127.0.0.1:8765/mcp -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}'
# 3) 看 dirty / 根对象 / 相机数（有异常先别存盘）
python .workbuddy/_run_cs.py .workbuddy/_check_stray.cs stray
# 4) Game 视图发暗发灰 → 先恢复光照再判断
python .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest
# 5) 城市段 AI 比赛：直接进 Play 就会自动排好 2×2 发车（菜单可关）
```
