# START HERE · 2026-12-14 · 天空盒 / 夜景待定 / 空气墙与传送门

> ⚠️ **这不是最新一棒**。同一天下午的进展（银河夜空定稿 / 桥护栏修复 / 城市段 AI 比赛发车 / 传送热键）见
> **`Docs/Handoff_20261214_RaceCity/START_HERE.md`**，请从那里读起，本文当历史参考。
>
> 上一棒：2026-12-11 全天（建筑铺设 → 空气墙重建 → 传送门 → 场景污染恢复 → 天空盒 → 夜景试渲）
> 本文件只讲**现在磁盘是什么样、哪些结论不用再试、下一步该干什么**。历史细节见 `.workbuddy/memory/2026-12-11.md`。

---

## 0. 一分钟速览

- 主赛道现在是**可交付的白天版本**，天空盒已从 `M_DaySky` 换成 **`Sky_Anime_03_Day`**（蓝天 + 大块积云），光照数值全部保持原基线未动。
- 城市赛道空气墙**已重做**：788 段贴真实路缘，不再切弯、不再横穿路面、两端封口。
- `HollowRift_VFX` 传送门**真能传送**了（城市赛道尽头 → 螺旋赛道起点），落地实测 1.15 s 生效；螺旋起点另有一个**纯装饰**复制体。
- 夜景：主赛道试了 4 套、桥场景试了 2 套，用户结论是**"都不好看，先记着，以后再说"** → 本轮**没有实施**任何夜间方案。§5 是留给下一棒的技术结论，别从头摸。
- 本轮没有构建、没有改代码逻辑（只新增了一个 `PortalBoxTrigger.cs`）。

---

## 1. 硬状态（磁盘为准）

| 文件 | md5 | 修改时间 | 说明 |
|---|---|---|---|
| `Assets/Scenes/RaceTest_NewTrack_2500.unity` | **`eb2c0744`** | 12-11 18:22 | 主场景，Build 0，3.94 MB |
| `Assets/Scenes/Bridge_Standalone.unity` | **`3cc56bbb`** | 12-01 16:49 | 桥场景，**本轮完全没保存** |
| `Assets/HollowRift_VFX/PortalBoxTrigger.cs` | — | 12-11 10:36 | 本轮新增，2.7 KB |

> ⚠️ md5 `eb2c0744` 和 12-11 日志里记的 `35881177`（15:35 换天空盒后）不一样。
> 18:22 有一次**非本会话记录**的存盘（16:21 有人跑过 `_inspect_allcars.cs` 看 `AllCars.prefab`）。
> 已逐项抽查当前文件：`AirWall_` **788** 段、`HollowRift_VFX` **2** 个、天空盒 guid 指向 anime03、`m_FogDensity: 0.00026`、`m_AmbientMode: 0`、雾色 .68/.77/.90、`CitySite_Buildings_Random` 在 → **内容与预期基线一致**，按等价基线对待。
> 若怀疑被夹带改动：`Docs/Backup_20261211_Skybox/RaceTest_NewTrack_2500.unity.bak` 是换天空盒前那一版（md5 `09a7ccf5`），可逐段 diff。

---

## 2. 必须保持的白天基线

改任何氛围前先对一遍，这几项被别的会话"回滚成 Unity 默认值"过两次：

| 项 | 正确值 |
|---|---|
| `RenderSettings.ambientMode` | **Skybox (0)** ← 必须显式写，只改三色无效 |
| `ambientIntensity` | **0.58** |
| `fogMode / fogDensity` | ExponentialSquared (3) / **0.00026** |
| `fogColor` | **(0.68, 0.77, 0.90)** |
| `skybox` | `Assets/BeautifulSky/CubeMap/Materials/Sky_Anime_03_Day_a.mat`（guid `00dc78e00c2ddd8499d52adf9111dda2`） |
| Directional Light | 强度 **3.10**，色 **(1, 0.94, 0.83)**，角度 **(50°, 272°)** ← 角度不要动 |
| 相机 | `Camera.allCamerasCount == 2`（Main + Desktop）。超过 2 个说明有调试相机没删，会抢 Game 视图 |
| 空气墙 | `CityTrack_Placed/CityTrack_AirWalls/AirWall_0000..0787`，共 788，全无 Renderer |
| 传送门 | `HollowRift_VFX`（城市尽头）+ `HollowRift_VFX_SpiralStart`（螺旋起点，纯装饰） |
| 建筑 | `CitySite_Buildings_Random` 下 550 个实例（落位表 555 行，5 个当时实例化失败，属既知） |

一键恢复光照：`python .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest`（显式写 ambientMode=0 + 三色 + 雾 + 天空盒 + 太阳 + `DynamicGI.UpdateEnvironment()`）。

---

## 3. 本轮做完的五件事

### 3.1 空气墙重建（已保存）
旧 950 段 `Wall_L/R_###` 按中心线 + 固定偏移生成 → 急弯内侧被拉成直弦横切路面、两端开口、另有孤立墙散在空地。
新做法：取 `Road` **顶面（y=2.84）三角形的边界边**（只属 1 个三角形）串成唯一闭环 788 点 = 真实路缘，再 miter 外偏 `0.85 m`（0.55 路缘 + 0.25 半厚 + 0.05 余量）。
- 每段 `BoxCollider size=(0.5, 3.0, 段长+0.10)`、`pos.y=4.30`（底 2.80 / 顶 5.80）、`yaw=atan2(dx,dz)`，相邻共享偏移点 → 无缝链。
- **关键技巧**：`|n_prev+n_next| < 0.80` 视为近反向儒角 → 改用单边法线，否则平分线会在凹槽尖端推出 2.4 m 的"牙"；否则 `k = 1/max(0.40, m·n_prev)` 且 `k ≤ 2.0`。
- 验收：压路面积 7730 m²(AABB) → **3.81 m² / 6 面**（仅两处死胡同尖端，车开不进去）；路面 26,846 m²，全程可跑 **20.3 m** + 双侧路缘；玩家车到最近墙面 **7.50 m**。
- 两端已封口。将来若 A/C 端接 streamer，删掉 `AirWall_0394` 附近几段即可。

### 3.2 传送门接通（已保存）
- 根因：`HollowRiftTeleportVR.teleportDestination` 原来是 **NULL** → 只播黑屏特效不位移；原触发半径 3.5 m 在 22 m 宽路面上贴边会漏触发。
- `Portal_Destination_SpiralStart` 空物体 `(632.49, 548.94, 1051.23)` eulerY **310.9**，已写入落点。
- 新增 `PortalBoxTrigger`（盒按门朝向定义，`halfWidth=13 / halfDepth=3.5 / halfHeight=8`，2 s 冷却；用点乘算局部坐标，**不用 `InverseTransformPoint`**，因为传送瞬间门会缩放）。
- 复制体 `HollowRift_VFX_SpiralStart` `(637.78, 552.01, 1046.65)` yaw 310.9 —— **删掉了传送脚本与触发盒** = 纯装饰（用户选择：不做回程门，避免刚落地二次触发）。
- 实测：车 `(1233.51,3.2,502.6)` → 1.15 s 后到落点，eulerY 310.9。
- 螺旋起点真值：路面 y=548.924，轴向 yaw 310.9°，纵坡约 9%。`Docs/Design/TrackExt/design_h550w_v12.json` 的 P0 `(641.5,550,1043.4)` **不在网格上**，以网格实测为准。

### 3.3 场景被另一会话污染 → 已恢复（已保存）
10:59–11:12 另一会话做"赛博朋克夜景改造 + 8 个回滚脚本"，回滚不彻底：删了我的 788 墙换来 800 段老墙、光照"恢复"成 Unity 默认（太阳 1.0 纯白 60°/120°、雾 0.005、雾色 .60/.60/.65、`M_SkyBox_Day`）。14:11 又变暗一次（ambient 被改成 Trilight 冷蓝、太阳 0.45 蓝白、雾 0.0045 深紫）。
处理：先 `cp` 备份 → `EditorSceneManager.OpenScene(..., Single)`（**脚本 API 不弹保存提示，静默丢弃脏改动**）→ 再用 `_restore_day_light.cs` 显式写回。
**教训**：① 别盲目 Ctrl+S；② 回滚脚本爱把光照还原成 Unity 默认，正确基线必须显式写。

### 3.4 天空盒包导入 + 换上 Anime_03_Day（已保存）
`D:/model/Beautiful Sky 1.0.unitypackage`（176 MB）→ `Assets/BeautifulSky/`（171 MB，146 个资产）。
- **36 套天空 × 2 形态**：`CubeMap/`（`Skybox/Cubemap`，fileID 103）+ `Panoramic/`（`Skybox/Panoramic`，fileID 108，多一个 `_Rotation`）。
- 命名 `Sky_{Anime|LowPoly}_{NN}_{Day|Night|dusk|morning|Rain}_{a|b|c}`。
- **全是内置 Skybox 着色器，无自定义 shader、无动效**（用户问过）。URP 下直接用，拖进 Lighting 面板即可。
- 换盒后实测亮度几乎不漂（路面 118.6→119.0、建筑 136.3→138.4，0–255 均值），故 `ambientIntensity` **没动**。
- 视线检查：车视角 / 180 m 高空朝太阳 / 抬头 55° 均无立方体面接缝、无重复云纹、无可见太阳盘。
- 对照表 `screenshots/sky_contact_sheet.png`（36 张缩略图）。

### 3.5 夜景试渲（**未实施**，仅试验）
主赛道 4 组（`_night_demo.cs` + `_night_cfg.txt`）：

| 组 | 天空盒 | 观感 |
|---|---|---|
| A | `Anime_02_Night_b` + amb 0.34 / sun 0.55 | 满月 + 云，最好看 |
| B | `Anime_01_Night_b` + amb 0.26 / sun 0.42 | 深蓝大块积云，星空不显 |
| C | `Anime_02_dusk_b` + amb 0.42 / sun 1.15 暖橙 14° | 日落暖光，最有电影感 |
| D | `Anime_19_Night_a` + amb 0.30 / sun 0.50 | 冷蓝月光 + 稀疏星 |

四宫格 `screenshots/night_compare_sheet.png`。
桥场景 2 组（`_bridge_look.cs` + `_bridge_night_cfg.txt`）：最佳 `Sky_Anime_16_Night_b`（月亮压在桥塔上），`screenshots/bridge_night_sheet.png`。

**用户判定：都不好看 → 不落地。** 试完全部 `EditorSceneManager.OpenScene` 重载回白天，两个场景都没保存（桥仍是 `3cc56bbb`）。

---

## 4. 硬结论（别重试的坑）

1. **夜景压不暗的根因不是环境光**：`ambientIntensity` 从 0.34 压到 0.12，建筑几乎不变。真凶是 `Assets/UniversalVehicleController/Graphics/URP/PostProcess/Day_Profile.asset` —— `Tonemapping ACES` + `LiftGammaGain lift=(0.9387,0.9644,1.0)` + Bloom + WhiteBalance，挂在 weight=1 的 `GlobalVolume_p1`。**换夜景必须先有 Night_Profile**，否则永远是"蓝天的白天"。另外城市没路灯，夜景要真像得布灯或发光窗。
2. **桥的天空不是天空盒**：`BridgeSky.shader` 程序化生成，`_Blend` 由 `BridgeSceneStreamer` 沿行进距离推（0 = 石林雾色 → 1 = 蓝天）。换成静态立方体贴图 = **丢掉这套过渡**。
3. **`M_BridgeSea._Alpha` 静态是 0** → 编辑器里海面完全不画。试渲必须用 `renderer.material`（实例）设 1，**别用 `sharedMaterial`**。
4. **落日倒影靠 `_SunDir`**（还要 `_SunStreakAngle / _SunStreak / _SunColor`）。不喂就完全没有倒影；`_SunStreakAngle=4` 像橙色地毯，11 仍硬边 → **只适合正对太阳的机位**（既有 P1 债）。
5. **月亮方位可以反算**：`Panoramic/Textures/*.png` 是等距圆柱，最亮团块中心 `u,v` → `az=(u-0.5)*360`、`el=(0.5-v)*180`；方向光 `eulerY=az+180`、`eulerX=el`。
6. **不要用 `python -c "内联 C# 带双引号"`** —— shell 吃引号导致脚本静默失败（相机没动、截图重复）。一律 `.cs` 文件 + 文本配置传参。
7. `SphericalHarmonicsL2` 在编辑器脚本里 `get_Item` 会抛 Invalid index，别用它读环境光。
8. 临时相机用完必须删，并复核 `Camera.allCamerasCount == 2`（本轮清掉过 7 个残留相机在抢 Game 视图）。
9. `EditorSceneManager.OpenScene(..., Single)` 可用于丢弃脏改动，但**先 cp 备份**。

---

## 5. 悬而未决：夜景怎么接（用户："先记着，以后再说"）

用户当时选过「贴图淡入」，但看到效果不满意 → **当前没有任何实施，不要自己开工**。等用户重新提出时，摆两条路：

- **A 贴图淡入**：桥场景保留 `BridgeSky` 程序化 → 到夜间段淡入夜景立方体贴图。改动小，但两套天空会有过渡色差，且丢一点 streamer 氛围插值。
- **B 给 `BridgeSky.shader` 加夜间配色**（`_NightHorizon / _NightZenith / _MoonDir`，由 streamer 多推一个 `_NightBlend`）。一致性最好，工作量中等，**推荐**。

无论哪条，前置条件是同一件：**先做 `Night_Profile`（可控曝光 + 去 lift + 压 Bloom）**，否则夜景永远发灰。城市夜景还需要发光窗 / 灯带，这块 P2 一直挂着。

---

## 6. 回滚

| 备份目录 | 内容 | 回滚动作 |
|---|---|---|
| `Docs/Backup_20261211_Skybox/` | `RaceTest_NewTrack_2500.unity.bak`（md5 `09a7ccf5`，换天空盒前） | 拷回去，或只把 `RenderSettings.skybox` 指向 `Assets/_Game/Environment/NewTrack/StoneForest/Materials/M_DaySky.mat` |
| `Docs/Backup_20261211_AirWalls/` | 重建前的空气墙状态 | 整体替换场景文件 |
| `Docs/Backup_20261211_PreReload/` | 重载前（md5 `4b36fcb4`，含传送门） | 整体替换 |

桥场景本轮零改动，无需回滚。

---

## 7. 脚本索引（`.workbuddy/`）

| 脚本 | 用途 |
|---|---|
| `_run_cs.py <file.cs> [summary]` | 通过 unity-mcp 执行编辑器脚本（最常用） |
| `_mcpcall.py <tool> '<json>'` / `--schema` | MCP 单工具直连（会话里没注册工具时用） |
| `_restore_day_light.cs` | **光照被污染时一键回基线**（雾/雾色/ambient/天空盒/太阳） |
| `_gen_walls.py` → `_airwall_apply.cs` → `_airwall_verify.cs` | 空气墙生成（Python 算 + 校验）→ Unity 落地 → 复核 |
| `_del_oldwalls.cs` / `_airwall_rebuild.cs` | 删旧 950 段 / 重建 |
| `_portal_setup.cs` / `_rift_copy.cs` | 传送门落点 + 螺旋起点复制体 |
| `_sky_apply_anime03.cs` / `_sky_save.cs` / `_cam_pose.cs` | 换天空盒 / 存盘 / 摆相机拍照 |
| `_night_demo.cs` + `_night_cfg.txt` | 主赛道夜景参数试渲（key=value 传参） |
| `_bridge_map.cs` / `_bridge_probe.cs` / `_bridge_look.cs` + `_bridge_night_cfg.txt` | 桥场景结构探测 / 试渲 |
| `_back_to_race.cs` | 从桥场景切回主场景（不保存） |
| `_scene_state.cs` / `_state_probe.cs` / `_check_stray.cs` | 场景状态扫描（根对象 / dirty / 残留） |

MCP 服务没起时（`curl 127.0.0.1:8765` 无响应）先跑：
`codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing`
（`codely.exe` 在 `C:\Program Files\Tuanjie\Tuanjie AI\Tuanjie Cowork\cli\bin\win32-x64\`）

---

## 8. 建议下一步

1. **先问用户这一棒想干什么**。夜景用户明确说"以后再说"，别自作主张接 §5。
2. 若继续视觉：**Night_Profile + 城市发光窗** 是夜景唯一有意义的前置（P2 → 若要做夜景就升 P1）。
3. 若回到玩法：**P0 实机验收**一直没做 —— 戴头显跑一圈（右眼背景 / 头显内声音 / 方向盘线性度 / HUD 可见性）；出口段净空横坡、接缝切换、桥面虚线相位与高光。
4. 城市资产债没动：560 MB，VR 上 Quest2 前必须 decimate + 318 张贴图打图集；`Docs/Preview_20261204_CityStreet/` 1.6 GB 待清。
5. ⚠️ `Assets/CyberpunkTrack/`（`CyberpunkTrackBuilder.cs` 33 KB + `CyberHoloSign.shader`）是**别的会话留下的死代码**，没挂进任何场景，**别跑它**；确认无用后可整目录删。

---

## 9. 新会话开工 5 条

```bash
cd /d/Unity/vr_racing
# 1) 场景 md5 对不对
md5sum Assets/Scenes/RaceTest_NewTrack_2500.unity      # 期望 eb2c0744
# 2) 编辑器在不在 / MCP 通不通
curl -s -m 2 -X POST http://127.0.0.1:8765/mcp -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"c","version":"1"}}}'
# 3) 看 dirty / 根对象 / 相机数（有异常先别存盘）
python .workbuddy/_run_cs.py .workbuddy/_check_stray.cs stray
# 4) Game 视图发暗 / 发灰 → 先恢复光照再判断
python .workbuddy/_run_cs.py .workbuddy/_restore_day_light.cs rest
# 5) 拍照取证（临时相机记得删）
python .workbuddy/_run_cs.py .workbuddy/_cam_pose.cs shot
```
