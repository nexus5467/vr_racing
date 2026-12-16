# START HERE · 2026-12-15 终版 · 法拉利 812 四车定稿 / Sian-P1 试导已全部撤销

> **本文件是当前最新一棒**，新开会话先读它。上一棒：`Docs/Handoff_20261215_Ferrari/START_HERE.md`（法拉利换车细节）；更早 `Docs/Handoff_20261214_RaceCity/START_HERE.md`。
> 细节档案：工程根 `FERRARI_HANDOFF.md` §7/§8；逐日流水 `.workbuddy/memory/2026-12-15.md`；全史 `Docs/Handoff_20261127_v2/HANDOFF.md` / `.workbuddy/memory/MEMORY_ARCHIVE_20261214_full.md`。
> 只讲"现在是什么状态、别踩什么坑、下一步干什么"。

---

## 0. 一分钟速览

- 场景里 **4 辆车（玩家 + AI 1~3）全部是法拉利 812**：S34 物理骨架 + 法拉利视觉，原 G34 渲染体禁用。
- 真方向盘、4 个可滚视觉轮、7 个 Box 碰撞壳已就位；**仪表指针不做了**（用户拍板：以后用速度 UI）。
- 座舱抖动的白蓝色片状物已清除（根因 `logo_car` 挡风玻璃角微型徽标贴脸 5 cm）；驾驶视角抬高 8 cm、前移 20 cm。
- 12-14 成果（银河夜空、桥护栏、城市 AI 发车、12 点传送）全部保持。
- **12-15 下午试导的兰博基尼 Sian / 迈凯伦 P1 已被用户否决并全部删除**：资产、场景引用、切换器、临时截图脚本均已回退，场景 md5 回到法拉利终态 `94e6c84a`。不要再按那个方案做（见 §3）。
- 新增独立场景 `Assets/Scenes/Ocean_Underwater.unity`（水下海洋包，md5 `13127c36`）；赛车主场景/桥场景未动（见 §2.5）。

---

## 1. 硬状态（2026-12-15 16:35 复核）

| 文件 | md5 | 说明 |
|---|---|---|
| `Assets/Scenes/RaceTest_NewTrack_2500.unity` | `94e6c84a` | 主场景；坐姿是 prefab 值，场景无 override |
| `Assets/Scenes/Bridge_Standalone.unity` | `2ea6b44b` | 桥场景（护栏 Box 修复后） |
| `Assets/_Import/Ferrari812/Ferrari812_Race.prefab` | `c421a308` | 法拉利车 prefab（坐姿改后） |
| `Assets/_Import/Ferrari812/Parts/logo_car.asset` | `8200a2c7` | sub3 徽标已清空（7296→0 indices） |
| `Assets/_Game/Vehicles/Ferrari812/Extracted/Fer_SteerWheel.asset` | `70d73e54` | 真方向盘 3934 tris |
| `Assets/_Game/Vehicles/Ferrari812/Extracted/Fer_Interior_NoWheel.asset` | `b859ff51` | 内饰（扣掉方向盘）27523 tris |
| `Assets/Editor/CityRaceStarter.cs` | `efc29f59` | 城市段发车（Editor 程序集，不进 Build） |
| `Assets/Editor/SegmentTeleportHotkeys.cs` | `4c4b9f20` | 12 点传送（Editor 程序集） |

核实状态：`Player Vehicle Switcher` = 原 8 辆原厂车（`carPrefabs[2]=S34_Race`，`initialIndex=2`）；AI Car 1/2/3 全部指 `Ferrari812_Race.prefab`；`Assets/_Import/LamborghiniSian`、`Assets/_Import/McLarenP1` 不存在，Assets 内无残留引用。
编辑器状态：Play stopped、场景 dirty=False、无 `error CS`。

---

## 2. 法拉利终态要点（别推倒重来）

1. **方向盘**：`Fer_SteerWheel.asset` 来自 `interior_car` 按位置焊接的两个连通块（3166t 盘辐 + 768t 轮圈），pivot 在圆心 `(-0.381,0.813,-0.090)`，`tiltX=17.09°`；prefab 内 `Fer_Visual/Fer_SteerWheel` `lr=(17.09,0,0)`，`CarController.SteerWheel` 指向它；`UvcpDriverAdapter` Awake 缓存 `startX=17.09` 自动匹配。旧 `G34_SteerWheel` 只关渲染体。实测转向 180° 不晃。
2. **轮子**：4 个视觉轮随 WheelCollider 滚动。`VehicleIsVisible` 依赖 `BaseViews[]`——禁旧渲染体后必须把新 `body_car`/`interior_car` 赋回。
3. **碰撞**：17 个 `G34_*` MeshCollider 保留但 `enabled=false`；`Fer_Colliders/B0_Rear..B6_Nose` 7 个 Box（宽 1.78~1.94，底 y≈0.14）。直行/刹车实测正常。
4. **AI 车**：3 辆 inactive 的法拉利实例，删掉输入/FFB/遥测组件，补 `RaceAIControl` + 原 AIConfigAsset。CityRaceStarter 正常发车；AI2 起步排队慢属旧行为。
5. **玻璃**：`windshield_car` / `Object30605_car` 禁用（双层玻璃包住相机 URP alpha 异常）；车窗用 `M_GlassClear/Dark`。
6. **白片**：`logo_car.asset` sub3（M_Chrome）2432t 是挡风玻璃两角微型镀铬徽标，原相机距左徽标仅 ~5 cm → TAA 放大成抖动白片；sub3 已清空，其余贴标保留。别恢复。
7. **坐姿**：`FirstPerson_CameraPos` = **`(-0.38, 1.08, -0.60)`**（prefab 值，4 辆车一致），`Player Target` = 0。
8. **仪表**：盘面在 `Fer_Interior_NoWheel` 里可见，但无可驱动指针；用户已拍板不做，改做速度 UI。

---

## 2.5 新场景：水下海洋包（2026-12-15 16:4x 导入）
- 来源 `D:/model/Unity_Ocean Environment Pack_v2.0_水下海底海洋珊瑚鱼群场景/`；正式入口 `Assets/Scenes/Ocean_Underwater.unity`（md5 `13127c36`，4.7 MB，从包内 `Scene_Ocean.unity` 另存的副本，包内原场景未改）。
- 资产在 `Assets/Davis3D/OceanEnvironmentPack/`：主包 Textures（560 MB，保留原始 meta GUID）+ 包内 `URP Patch` 的 39 材质 / 10 shader / 38 prefab 等；**没有导入 HDRP 版本资产**。工程体积 +约 630 MB。
- URP14 兼容已修（原文件备份 `Docs/Backup_20261215_OceanImport/Shaders|Scripts/`）：7 个 shader 删 Unity6-only include、14 处 `OUTPUT_SH4`→`OUTPUT_SH`、7 处 `ApplyShadowClamping`→内联反转 Z clamp、`PlayerController.linearVelocity`→`velocity`。结果：10/10 shader OK、无 `error CS`、`Assembly-CSharp.dll` 已重编译。
- 验证图 `screenshots/ocean_check_final.png`：水下光照、鲨鱼/水母/珊瑚/海草正常，无粉色材质。场景 23 根对象（鱼群、6 鲨鱼、水母、水面、气泡、地形、环境音等）。
- 注意：相机名 `Camera`，**无 MainCamera 标签、无 XR Origin/Rig**——VR 里看需另接 XRI 并检查 SPSI shader。包内 LightingData 与当前团结版本不兼容（警告，可忽略或重烘焙）；岩石凸包 256 面警告属源模型问题。别让这个场景污染赛车主场景 RenderSettings（沿用 §6-7 原则）。

## 3. Sian / P1 试导：已撤销，别重做（2026-12-15 下午）

- 曾把 `D:/model/car/Lamborghini_Sian` 和 `D:/model/car/McLaren_P1` 按法拉利流程导入：切轮、配材质、做 prefab、接三车切换（C 键）、AI 换车，并做了若干验证图。
- **被用户否决的原因**：Sian 随附贴图没有绿色车漆（需手工配色）；P1 源模型**只有外壳、没有内饰**，座舱里整片白壳怼脸。试过调坐姿（只会看尾翼）、削面（车顶被挖穿）、玩家专用 prefab 关 7 块网格（座舱干净但玩家车外观有洞、仍无仪表台）——都不可用。
- **最终状态**：用户要求"全删了"。已删除两车的 `Assets/_Import` 目录、`Assets/_Game/Vehicles/LamborghiniSian/`、所有相关 prefab/网格/方向盘资产、临时脚本与截图、3 个试验备份目录；场景从 `Docs/Backup_20261215_ThreeCars/` 恢复（该备份目录也已清掉），md5 `94e6c84a`；切换器回到原 8 车，AI 全法拉利。
- **教训**：外部 FBX 车没有完整内饰/材质时不要硬改成玩家车；再考虑换车前先确认模型自带内饰和可用车漆贴图，并先评估成本。

---

## 4. 必须保持的基线（12-14 成果，别回滚）

| 项 | 正确值 |
|---|---|
| 主场景 skybox | `Sky_Anime_03_Day_a.mat`（guid `00dc78e0`） |
| `RenderSettings.ambientMode` | **Skybox (0)** 显式写；`ambientIntensity` 0.58 |
| `fogDensity` / `fogColor` | `0.00026` / `(0.68,0.77,0.90)` |
| 方向光 | 强度 3.10，色 (1,0.94,0.83)，角度 **(50°,272°)** |
| 生效 URP 资产 | `Quality URP Config`（Ultra） |
| 空气墙 | `CityTrack_AirWalls/AirWall_0000..0787`，788 段，无 Renderer |
| 桥天空 | `M_BridgeSky`，`_NightAmount:1`、`_StarBrightness:0`、倾角 62/100 |
| 桥护栏 | `Bridge_Wall` MeshCollider 禁用 + 根级 `__Guard_L/R` 两道 Box |
| 城市 AI 发车 | `CityRaceStarter.cs` 默认开，进 Play 自动 2×2 排位 |

一键回光照：`/d/python/python.exe .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest`

---

## 5. 红线（动前先问用户）

- 车辆**物理/代码**、`S34_Race.prefab`、输入、FFB、`RacingSettings.asset`、HUD、相机 rig、`Track_2500_Greybox` 整体只读。
- 法拉利是"S34 物理 + 法拉利视觉"，只改视觉层与 Transform/ref；不要动 `UvcpDriverAdapter` 的物理参数。
- 别跑 `RacingTestSceneBuilder.cs`；`Assets/CyberpunkTrack/` 是别的会话死代码，**别跑**，确认无用后整目录删。
- 别点 `FerrariInteriorSurgery.cs` 菜单（切件方案已弃用）。
- 不要再导入/接入 Sian、P1 或类似无内饰模型（见 §3）。

---

## 6. 坑（高频）

1. **Play 中改材质会回写 `.mat` 磁盘**：调参停 Play → Edit 磁盘 → `ImportAsset(ForceUpdate)` → 只读脚本验证。测试脚本绝不 `SetFloat` 倾角/颜色。
2. **改完 Editor 脚本确认真编译**：`grep "error CS" %LOCALAPPDATA%\Tuanjie\Editor\Editor.log` + `stat Library/ScriptAssemblies/Assembly-CSharp-Editor.dll`。有 `CS1626`（`yield` 不能进 try-catch）时 DLL 卡旧版，"改了没效果"是假象。新写 `.cs` 须 `AssetDatabase.ImportAsset(ForceUpdate)` 才生成 .meta 并编译。
3. **`EditorApplication.update` 在 Play 下不执行**；按键/按帧逻辑走运行时 MonoBehaviour 协程。
4. **同路径 `.asset` 可能 Unity 缓存旧版**（磁盘新、Load 旧）：ForceUpdate / 换路径 / 重启编辑器。
5. **相机贴到微小几何会放大成抖动大片**：逐渲染体排除截图定位，别猜。
6. **连续 Play/Stop 会 OOM 崩编辑器**（`XRPackageInitialization` 全库扫描）；长测定期重启。
7. **Play 后一片灰白** = 桥氛围污染主场景 RenderSettings → `OpenScene` 重载，**绝不保存**。
8. **点物体后编辑器假死** = MeshRenderer 材质槽太多（城市单网格曾 1151 槽），已拆 24 组，别回退。
9. **SPSI 立体渲染**：进画面 shader 必须有 `UNITY_VERTEX_OUTPUT_STEREO` 三件套 + instancing；头显未连时 `XRSettings.stereoRenderingMode` 是假值。
10. **153 万 tris 全量连通块扫描会卡死编辑器主线程**（union-find + 字典）；`unity_job cancel` 对不轮询脚本无效，只能 Stop-Process 重启。大网格只做逐三角分类/包围盒。
11. 削面/关网格修座舱会挖穿外观，别再走这条路（见 §3）。

---

## 7. 回滚备份

| 目录 | 内容 | 用途 |
|---|---|---|
| `Docs/Backup_20261215_FerrariFinish/` | 换车完成态 prefab + 主场景（改坐姿前） | 回退法拉利换车 |
| `Docs/Backup_20261215_LogoSeat/` | 清徽标/改坐姿前 `logo_car.asset` + prefab + 主场景 | 回退白片修复/坐姿 |
| `Docs/Backup_20261215_FerrariSurgery/` | 他方 AI 切件前的半嫁接态 | 仅退回半嫁接时用 |
| `Docs/Backup_20261214_BridgeWall/` | 桥场景原护栏（`3cc56bbb`） | 覆盖桥场景 |
| `Docs/Backup_20261214_GalaxyV2/` | 银河 v2 前 shader + mat | 覆盖 |

钢性开关：徽标白片 → `logo_car.asset` sub3 恢复 7296 indices（用备份更快）；坐姿 → prefab `FirstPerson_CameraPos` 改回 `(-0.38,1.00,-0.80)`；银河 → `_NightAmount=0`；城市发车 → 菜单「城市段发车（关）」；空气墙 → 删 `CityTrack_AirWalls` 整根。

---

## 8. 待办（按优先级）

- **P0 用户实机验收**：戴头显跑一圈——右眼背景 / 头显内声音 / 方向盘线性度 / 新坐姿舒适度 / HUD 可见性；出口段净空横坡、接缝切换、桥面虚线相位与高光。
- **P0 速度 UI**（替代仪表指针）：用户明确"以后速度弄个 UI"。`HudOverlay` 是 ScreenSpaceOverlay，**VR 里看不到**，得改 WorldSpace 或 camera-attached canvas。
- **P1 城市 AI 比赛**：无名次/计时 UI；AI2 起步慢；AI 只跑城市段（传送门只传 `Player Car`，桥是独立场景）。
- **P1 城市债**：资产 560 MB（FBX 55 + Meshes 262 + fbm 244），约 36 MB 无用切线；`Docs/Preview_20261204_CityStreet/` 1.6 GB 待清；上 Quest2 前必须 decimate + 318 贴图打图集。
- **P1 桥体视觉**：去灰蓝、白桥倒影、斜拉索加粗、接缝雾门。
- **P2 夜景**：`Night_Profile` 是前置（Day_Profile 的 ACES + lift 压不暗）；细节见 `Docs/Handoff_20261214_NightSky/START_HERE.md` §5。
- **P2 洞内布灯**；光柱是假体积（additive 网格），穿柱整屏加亮，待实车确认。
- **作废**：螺旋段巨剑+巨人（用户否决）；桌面视图抖动（VR 里没有）；仪表指针；Sian/P1 三车方案（用户否决）。

---

## 9. 新会话开工 5 条

```bash
cd /d/Unity/vr_racing
# 1) 关键 md5（主 94e6c84a / 桥 2ea6b44b / prefab c421a308 / logo_car 8200a2c7）
md5sum Assets/Scenes/RaceTest_NewTrack_2500.unity Assets/Scenes/Bridge_Standalone.unity \
  Assets/_Import/Ferrari812/Ferrari812_Race.prefab Assets/_Import/Ferrari812/Parts/logo_car.asset
# 2) MCP 通不通（服务活着但无 session 也正常）
curl -s -m 2 -X POST http://127.0.0.1:8765/mcp -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}'
#   没起就跑：codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing
# 3) 编辑器状态（应 stopped / 不脏 / 无 error）
/d/python/python.exe .workbuddy/_mcpcall.py unity_editor '{"action":"get_state"}'
# 4) 场景异常残留检查
/d/python/python.exe .workbuddy/_run_cs.py .workbuddy/_check_stray.cs stray
# 5) Game 视图发暗发灰 → 先恢复光照再判断
/d/python/python.exe .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest
```

**Footnote**：`python` = `/d/python/python.exe`；进程名 `Tuanjie.exe`；日志 `%LOCALAPPDATA%\Tuanjie\Editor\Editor.log`。
