# START HERE · 2026-12-15 · 法拉利 812 换车完成 / 座舱抖动白片清除 / 视角前移

> **已被取代**：最新终版接力棒为 `Docs/Handoff_20261215_Final/START_HERE.md`（含 Sian/P1 试导撤销后的最终状态）。本文件保留为法拉利换车细节档案。

> **本文件是当前最新一棒**。上一棒：`Docs/Handoff_20261214_RaceCity/START_HERE.md`（城市 AI 发车 / 桥护栏 / 银河夜空 / 12 点传送）。
> 法拉利细节另见工程根 `FERRARI_HANDOFF.md`（第七、八节）。逐日流水见 `.workbuddy/memory/2026-12-15.md`。
> 只讲"当前是什么状态、别踩什么坑、下一步干什么"；更早的全史看 `Docs/Handoff_20261127_v2/HANDOFF.md`。

---

## 0. 一分钟速览

- 场景里 4 辆车（玩家 + AI 1~3）**全部换成法拉利 812**：S34 物理骨架 + 法拉利视觉，原 G34 渲染体禁用。
- 方向盘、4 轮、碰撞壳已就位；**仪表盘指针不做了**（用户 12-15 拍板：以后用速度 UI 代替）。
- 座舱左侧那团**一直抖动的白蓝色片状物已清除**——根因是 `logo_car` 网格里两枚贴在挡风玻璃角的微型镀铬徽标，离相机只有 5 cm。
- 驾驶视角**抬高 8 cm、前移 20 cm**，路面可见范围变大。
- 银河夜空、桥护栏、城市 AI 发车、12 点传送等 12-14 的成果**全部保持**，未回滚。

---

## 1. 硬状态（当前磁盘 md5，2026-12-15 11:xx）

| 文件 | md5 | 说明 |
|---|---|---|
| `Assets/Scenes/RaceTest_NewTrack_2500.unity` | `94e6c84a` | 主场景；本棒**内容未变**（坐姿是 prefab 值，场景无 override） |
| `Assets/Scenes/Bridge_Standalone.unity` | `2ea6b44b` | 桥场景（护栏 Box 修复后） |
| `Assets/_Import/Ferrari812/Ferrari812_Race.prefab` | `c421a308` | 法拉利车 prefab（坐姿改后） |
| `Assets/_Import/Ferrari812/Parts/logo_car.asset` | `8200a2c7` | sub3 徽标已清空 |
| `Assets/_Game/Vehicles/Ferrari812/Extracted/Fer_SteerWheel.asset` | `70d73e54` | 真方向盘 3934 tris |
| `Assets/_Game/Vehicles/Ferrari812/Extracted/Fer_Interior_NoWheel.asset` | `b859ff51` | 内饰（扣掉方向盘）27523 tris |
| `Assets/Editor/CityRaceStarter.cs` | `efc29f59` | 城市段发车（Editor 程序集，不进 Build） |
| `Assets/Editor/SegmentTeleportHotkeys.cs` | `4c4b9f20` | 12 点传送（Editor 程序集） |

编辑器开工时应是 **Play 停止、无编译、场景不脏、Console 无 error CS**（本棒结束时已确认）。

---

## 2. 本棒做完的事

### 2.1 法拉利 812 换车（步骤 1~4 完成）

原本是"S34 物理骨架 + 法拉利视觉"的半嫁接状态，现已补齐：

1. **方向盘**：真方向盘来自 `interior_car` 按位置焊接后的两个连通块（3166t 盘辐 + 768t 轮圈，不是旧脚本切出的 120v 细条）。产物 `Extracted/Fer_SteerWheel.asset`（3934t，pivot 在圆心，`tiltX=17.09°`）；内饰扣件 `Fer_Interior_NoWheel.asset`（27523t）。prefab 内 `Fer_Visual/Fer_SteerWheel` `lp=(-0.381,0.813,-0.090)`、`lr=(17.09,0,0)`，`CarController.SteerWheel` 指向它；`UvcpDriverAdapter` Awake 缓存 `startX=17.09` 自动匹配。旧 `G34_SteerWheel` 只关渲染体。
   - 实测 `steer=+1` 绕轴转 180° 不晃。
2. **轮子**：4 个视觉轮随 WheelCollider 滚动（`VehicleController.VehicleIsVisible` 依赖 `BaseViews[]`，新 `body_car`/`interior_car` 已赋回）。悬空空转 rpm≈970 正常。
3. **碰撞**：17 个 `G34_*` MeshCollider 保留对象但 `enabled=false`；根级 `Fer_Colliders/B0_Rear..B6_Nose` 7 个 Box（宽 1.78~1.94，底 y≈0.14，顶 0.73~1.26）。实测直行 2.5 s 走 5.07 m、刹车可停。
4. **AI 车**：AI Car 1~3 整体换成法拉利 prefab 实例（inactive；root 仅 Rigidbody/CarController/CarLighting/VehicleDamageController/RaceAIControl，删掉 G923/Keyboard/DriverInputRouter/UvcpDriverAdapter/遥测/FFB 等；补 RaceAIControl + 原 AIConfigAsset）。CityRaceStarter 照常发车，AI1/AI3 5 s 跑 55 m；AI2 后排队起步慢属旧行为。

**玻璃**：`windshield_car` / `Object30605_car` 已禁用（双层玻璃包住相机会让 URP alpha 异常、看不清）；车窗用 `M_GlassClear/Dark`。

### 2.2 座舱抖动白片（用户截图反馈，本棒新修）

- **现象**：第一人称左窗/后视镜前出现白蓝色片状物，持续抖动，遮挡左后视镜与路面。
- **定位法**：逐渲染体排除截图（`.workbuddy/_fer_elim.cs` → `screenshots/elim/`），锁定 `Fer_Visual/logo_car` 的 **submesh 3（M_Chrome）**。
- **根因**：`logo_car.asset` sub3 全部 **2432 tris** 是挡风玻璃左右角的微型镀铬徽标，中心 x≈±0.42 / y≈1.02 / z≈−0.76。原相机锚点 `(−0.38,1.00,−0.80)` 距左徽标仅约 5 cm → 近距离渲染 + TAA 放大成剧烈抖动的白片。
- **修法**：sub3 `SetTriangles(empty)`（7296 → 0 indices），`SaveAssets` + `ImportAsset(ForceUpdate)`。车身其余贴标保留。
- **验证**：修复后 `screenshots/elim/00_baseline.png` 白片消失、左后视镜恢复；`logo_sub3_0.png` 与 `no_logo_car.png` 逐字节一致。

### 2.3 坐姿前移抬高

- `FirstPerson_CameraPos`：`(−0.38, 1.00, −0.80)` → **`(−0.38, 1.08, −0.60)`**（抬高 8 cm、前移 20 cm）。prefab 和场景 4 辆车锚点都改了；`Player Target` 仍 `(0,0,0)`。
- 效果：路面与引擎盖可见范围明显变大，方向盘仍完整可见（候选对比图 `screenshots/elim/seat_*.png`）。
- 注意：这是 **prefab 值**，场景文件本身没变（无 override），所以主场景 md5 仍是 `94e6c84a`。改坐姿要改 prefab，别只在场景里拖。

### 2.4 仪表盘 —— 用户已拍板不做

- 车本身**有**仪表盘：`Fer_Interior_NoWheel` 里两枚圆形仪表盘面一直在，透过方向盘能看到。
- "没接"的只是**会动的指针**：原 S34 的 `Speed_Arrow`/`RPM_Arrow` 小网格随旧车禁用；法拉利仪表指针做在盘面几何/贴图里，没有可单独驱动的网格。
- **用户决定：不弄了，以后速度弄个 UI 就行**。别再花时间接指针；要做的是加一个速度 UI（HUD 现在是 ScreenSpaceOverlay，VR 里看不到，见 §4）。

---

## 3. 必须保持的基线（12-14 成果，别回滚）

| 项 | 正确值 |
|---|---|
| 主场景 skybox | `Sky_Anime_03_Day_a.mat`（guid `00dc78e0`） |
| `RenderSettings.ambientMode` | **Skybox (0)**，必须显式写；`ambientIntensity` 0.58 |
| `fogDensity` / `fogColor` | `0.00026` / `(0.68,0.77,0.90)` |
| 方向光 | 强度 3.10，色 (1,0.94,0.83)，角度 **(50°,272°)** 不动 |
| 生效 URP 资产 | `Quality URP Config`（Ultra），不是 Performance |
| 空气墙 | `CityTrack_AirWalls/AirWall_0000..0787`，788 段，无 Renderer |
| 桥天空 | `M_BridgeSky`，`_NightAmount:1`（银河）、`_StarBrightness:0`（星点已清零）、倾角 62/100 |
| 桥护栏 | `Bridge_Wall` MeshCollider 禁用 + 根级 `__Guard_L/R` 两道 Box |
| 城市 AI 发车 | `CityRaceStarter.cs` 默认开，进 Play 自动 2×2 排位 |

一键回光照基线：`python .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest`

---

## 4. 红线（动前先问）

- 车辆**物理/代码**、`S34_Race.prefab`、输入、FFB、`RacingSettings.asset`、HUD、相机 rig、`Track_2500_Greybox` 整体只读。
- 法拉利嫁接里：物理沿用 S34，**只改视觉层与 Transform/ref**；不要动 `UvcpDriverAdapter` 的 physics 参数。
- 别跑 `RacingTestSceneBuilder.cs`；`Assets/CyberpunkTrack/` 是别的会话死代码，**别跑**，确认无用后整目录删。
- 别再点 `FerrariInteriorSurgery.cs` 的菜单（切件是错的，Apply 未执行，已弃用）。

---

## 5. 坑（本棒相关 + 通用高频）

1. **Play 中改材质会回写 `.mat` 磁盘**：调参必须停 Play → Edit 磁盘 → `ImportAsset(ForceUpdate)` → 只读脚本验证。测试脚本绝不 `SetFloat` 倾角/颜色。
2. **改完 Editor 脚本确认真编译**：`grep "error CS" %LOCALAPPDATA%\Tuanjie\Editor\Editor.log` + `stat Library/ScriptAssemblies/Assembly-CSharp-Editor.dll`。有 `CS1626`（`yield` 不能放 try-catch）时 DLL 卡旧版 → "改了没效果"全是假象。
3. **`EditorApplication.update` 在 Play 下不执行**；按键/按帧逻辑走运行时 MonoBehaviour 协程。
4. **`yield return` 不能进 try-catch**（CS1626）。
5. **同路径 `.asset` 可能有 Unity 缓存旧版**（磁盘新、Load 旧）：ForceUpdate / 换路径 / 重启编辑器。他方 AI 切件错误就是这个坑。
6. **相机贴到微小几何上会放大成抖动大片**（本棒白片根因）：排查用逐渲染体排除截图，别猜。
7. **连续 Play/Stop 会 OOM 崩编辑器**（`XRPackageInitialization` 全库扫描）：长测定期重启编辑器。
8. **Play 后一片灰白** = 桥场景氛围污染主场景 RenderSettings → `OpenScene` 重载，**绝不保存**。
9. **桥单独 Play 灰白** = `BridgeScenePreview` 被删/禁。
10. **点物体后编辑器假死** = MeshRenderer 材质槽太多（城市单网格曾 1151 槽），已拆 24 组；别回退。
11. **SPSI 立体渲染**：进画面 shader 必须有 `UNITY_VERTEX_OUTPUT_STEREO` 等三件套 + instancing；`XRSettings.stereoRenderingMode` 头显未连时是假值，别拿它判断。

---

## 6. 回滚

| 备份目录 | 内容 | 回滚 |
|---|---|---|
| `Docs/Backup_20261215_LogoSeat/` | 改徽标/坐姿前的 `logo_car.asset` + prefab + 主场景 | 整体覆盖三文件 |
| `Docs/Backup_20261215_FerrariFinish/` | 换车完成态的 prefab + 主场景（改坐姿前） | 覆盖 |
| `Docs/Backup_20261215_FerrariSurgery/` | 他方 AI 切件前的原始状态 | 仅在需退回半嫁接态时用 |
| `Docs/Backup_20261214_BridgeWall/` | 桥场景原护栏（`3cc56bbb`） | 覆盖桥场景 |
| `Docs/Backup_20261214_GalaxyV2/` | 银河 v2 前 shader + mat | 覆盖 |

钢性开关：徽标白片 → `logo_car.asset` sub3 恢复 7296 indices（用备份更快）；坐姿 → prefab `FirstPerson_CameraPos` 改回 `(−0.38,1.00,−0.80)`；银河 → `_NightAmount=0`；城市发车 → 菜单「城市段发车（关）」；空气墙 → 删 `CityTrack_AirWalls` 整根。

---

## 7. 待办（按优先级）

- **P0 只能用户实机验收**：戴头显跑一圈——右眼背景 / 头显内声音 / 方向盘线性度 / 新坐姿舒适度 / HUD 可见性；出口段净空横坡、接缝切换、桥面虚线相位与高光。
- **P0 速度 UI**（接替仪表盘指针）：用户明确"以后速度弄个 UI"。注意 `HudOverlay` 现在是 ScreenSpaceOverlay，**VR 里看不到**——要进头显得换成 WorldSpace 或 camera-attached canvas。
- **P1 城市 AI 比赛**：无名次/计时 UI；AI2 后排队起步慢（25 s 才 82 m）；AI 只跑城市段（传送门只传 `Player Car`，桥是独立场景）。
- **P1 城市债**：资产 560 MB（FBX 55 + Meshes 262 + fbm 244），约 36 MB 无用切线；`Docs/Preview_20261204_CityStreet/` 1.6 GB 待清；上 Quest2 前必须 decimate + 318 贴图打图集。
- **P1 桥体视觉**：去灰蓝（Unlit 倾向）、白桥倒影、斜拉索加粗、接缝雾门。
- **P2 夜景**：用户曾评"都不好看，先记着"；前置是 `Night_Profile`（`Day_Profile` 的 ACES + lift 才是压不暗的真凶）。细节见 `Docs/Handoff_20261214_NightSky/START_HERE.md` §5。
- **P2 洞内布灯**；光柱是假体积（additive 网格），穿柱整屏加亮，待实车确认。
- **作废**：螺旋段巨剑+巨人（用户否决）；「桌面视图抖动」（VR 里没有，不修）；仪表盘指针（用户 12-15 拍板不做）。

---

## 8. 新会话开工 5 条

```bash
cd /d/Unity/vr_racing
# 1) 关键 md5 对不对（主 94e6c84a / 桥 2ea6b44b / prefab c421a308 / logo_car 8200a2c7）
md5sum Assets/Scenes/RaceTest_NewTrack_2500.unity Assets/Scenes/Bridge_Standalone.unity \
  Assets/_Import/Ferrari812/Ferrari812_Race.prefab Assets/_Import/Ferrari812/Parts/logo_car.asset
# 2) MCP 通不通（服务活着但无 session 也正常）
curl -s -m 2 -X POST http://127.0.0.1:8765/mcp -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}'
#   没起就跑：codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing
# 3) 编辑器状态（应 stopped / 不脏 / 无 error）
python .workbuddy/_mcpcall.py unity_editor '{"action":"get_state"}'
# 4) 场景有异常残留先查
python .workbuddy/_run_cs.py .workbuddy/_check_stray.cs stray
# 5) Game 视图发暗发灰 → 先恢复光照再判断
python .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest
```

**Footnote**：`python` = `/d/python/python.exe`；进程名 `Tuanjie.exe`；日志 `%LOCALAPPDATA%\Tuanjie\Editor\Editor.log`。
