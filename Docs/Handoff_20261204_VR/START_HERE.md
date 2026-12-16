# 接力棒 · VR 三连修（输入 / 右眼 / 声音）2026-12-04 11:2x

> **这份是当前状态的唯一入口。** 3 分钟能接手。
>
> **一句话现状**：G923 方向盘已能开（根因是**编译失败**，不是硬件）、VR 右眼背景已修（**SPSI 立体宏**）、
> VR 无声已修（**Windows 默认音频设备**，已切到 Oculus）。
> 三件都改完了，**但都还没在头显里实机验收** —— 这是下一步唯一要做的事。
> 山体那条线没动，仍是 v11k 全线通车（详见 `Docs/Handoff_20261204_v11k/START_HERE.md`）。
>
> 历史全史（别删）：
> - 工程总 `Docs/Handoff_20261127_v2/START_HERE.md`（场景 md5 / 桥 / P0-P1 实车验收）
> - 山体线 `Docs/Handoff_20261202_Mountain/START_HERE.md`（§1-§11 = v11h/v11i，§12 = v11k）
> - 山体现状 `Docs/Handoff_20261204_v11k/START_HERE.md`（v11k 通车 0/0、G/H 薄岩片待办）

---

## 0. 开新会话第一句话（直接复制）

> 读 `Docs/Handoff_20261204_VR/START_HERE.md`。
> 先按 §1 核对四项状态（场景 md5 `ef498237`、程序集 dll 是今天 09:56、5 个 shader 已加立体宏、默认音频设备是 Oculus）。
> 然后别急着改代码 —— 等我戴头显跑一圈，把 §3 的实机验收结果告诉你。

---

## 1. 现状快照（对不上就先查，别往下做）

| 项 | 值 | 怎么核 |
|---|---|---|
| 主场景 | `RaceTest_NewTrack_2500.unity` md5 **`ef498237`**（**未变**，本轮没存过场景） | `md5sum` |
| 桥场景 | `Bridge_Standalone.unity` md5 **`3cc56bbb`** | 同上 |
| 程序集 | `Library/ScriptAssemblies/Assembly-CSharp.dll` = **12-04 09:56**（编译成功） | `ls -l` |
| 输入脚本 | `G923DriverInput.cs` md5 **`61ada3bd`**（legacy 版 + 补 2 个属性） | `md5sum` |
| 立体 shader | 5 个全改：`ColdSky` `BridgeSky` `DistantRidge` `SeaWater` `BridgeSea`（10:27–10:28） | 见 §2.2 |
| 默认音频 | Console/Multimedia/Communications **三个角色全 = 耳机 (Oculus Virtual Audio Device)** | `python .workbuddy/_audiodev.py` |
| 山体 | 白模 22 对象全激活，通车检测 **0/0** | `_wb_status.cs` / `_drive_probe.py` |
| 场景脏标记 | 每次 Play 后会 `isDirty=True` —— **绝对不要保存** | — |

---

## 2. 本轮（12-04 上午）做了什么，四件

### 2.1 G923 方向盘完全没反应 → **根因是编译失败，不是硬件**（最重要的一条）

**我走过一段弯路，下个会话别重走**：先判过「设备不发 HID 报告、建议退换」，又改过 `G923DriverInput.cs` 走 Logitech SDK，两次都错。

**真凶**：`UI/RacingHud.cs` 调用 `wheelInput.ThrottleRestValue` / `BrakeRestValue`，而 `Input/G923DriverInput.cs` 只有 `PedalRestValue`
→ **CS1061 编译错误** → `Assembly-CSharp.dll` 卡死在 **12-02 08:46** → 之后两天的所有改动从未进过 Play。
legacy 工程里 HUD 用的是 `PedalRestValue`，两边能对上，所以 legacy 一直好使。

**处理**（已完成）：
1. `G923DriverInput.cs` 从 legacy **回滚**（错误 SDK 版备份在 `.workbuddy/G923DriverInput.sdk_version.bak.cs`）
2. 补两个属性：`ThrottleRestValue => pedalRestValue` / `BrakeRestValue => pedalRestValue`，换算逻辑一行没动
3. 全项目 `wheelInput.*` 引用逐个核对，无其他缺失成员
4. 结果：dll 变成 **12-04 09:56**，Play 后 `[G923DriverInput] bound 'G923 Racing Wheel ...'`，**用户确认能开了**

**教训（写进骨头）**：以后「改了没效果 / 参数不生效」，**第一件事看 `Library/ScriptAssemblies/Assembly-CSharp.dll` 的时间戳**，别查逻辑。
grep 编辑器日志 `C:\Users\20964\AppData\Local\Tuanjie\Editor\Editor.log` 里的 `error CS`。

对照工程 `D:\Unity\vr_racing_legacy`（同一引擎/同一 InputSystem，方向盘正常）以后还能当参照物用：
`ProjectSettings.asset`(`activeInputHandler:2`) / `InputManager.asset` / `manifest.json` / `RaceTest.unity` **与 current 逐字节相同**。

### 2.2 VR 右眼能看到物体但背景没颜色 → **SPSI 立体宏**

**根因**：OpenXR 用 **Single Pass Instanced**，而全部**背景类** shader 都没写立体渲染宏。
物体全有宏、背景全没有 —— 与「右眼只缺背景」精确对应。

真正的开关在 `Assets/XR/Settings/Open XR Package Settings.asset` → **`m_renderMode: 1`**。
（`XRSettings.stereoRenderingMode` 报 MultiPass 是**假象**，头显没连时的默认值；`Oculus Settings.asset` 里的 `MultiPass` 也是死配置，loader 没挂它。）

**修法**（照抄本项目已验证可用的 `TrackSurface.shader`，5 个文件同改）：
```hlsl
#pragma multi_compile_instancing
// Attributes 加：  UNITY_VERTEX_INPUT_INSTANCE_ID
// Varyings  加：   UNITY_VERTEX_OUTPUT_STEREO
vert:  UNITY_SETUP_INSTANCE_ID(input);  UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
frag:  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
```

| 改了的文件 | 材质 |
|---|---|
| `Distant/ColdSky.shader` | `M_ColdSky`（主场景天空，用户看到的那个） |
| `Distant/DistantRidge.shader` | 远山 |
| `Distant/SeaWater.shader` | 海面（只改 ForwardLit，ShadowCaster 没动） |
| `BridgeExt/BridgeSky.shader` | `M_BridgeSky` |
| `BridgeExt/BridgeSea.shader` | 桥海面 |

MCP 重新导入后 5 个全部 `ShaderHasError=False` / `supported=True` / `BAD=0`。

**备份 `Docs/Backup_20261204_Stereo/` 只有 4 个文件**（`ColdSky.shader` `BridgeSky.shader` `M_ColdSky.mat` `M_BridgeSky.mat`），
`DistantRidge` / `SeaWater` / `BridgeSea` 三个**没有原件备份**。要回滚只能靠 diff —— 三个的改动方式和 ColdSky 完全一样，风险低但要知道这事。

**若实机仍不行**：下一步开 `M_ColdSky.mat` 的 `m_EnableInstancingVariants`（现在 0，故意没动）；
再不行就改成几何天穹（走普通物体路径，一定双眼正常，代价是不再「无视 far clip」）。

### 2.3 VR 里没声音 → **Windows 默认播放设备指向显示器**

根因很朴素：Console / Multimedia 两个角色都是 `HP ZR2440w (NVIDIA HDMI)`，只有 Communications 是 Quest → 声音全进显示器，头显里一声没有。
项目侧已排除（`AudioManager.asset` 与 legacy 逐字节相同、`AudioListener.volume=1`、28 个 AudioSource 全正常、`dspTime` 在走）。

**已执行**：三个角色全部切到 `耳机 (Oculus Virtual Audio Device)`，`hr=0`。

**⚠️ 副作用**：不戴头显时**整台电脑没声音**（微信、浏览器全哑）。用户 11:1x 反馈「我没听见，现在也没带头显欸」—— 正是这个副作用。

开关脚本 `.workbuddy/_setaudiodev.py`：
```bash
python _setaudiodev.py            # 只列设备
python _setaudiodev.py Oculus     # 切到 Oculus（自动把原设备存进 _audiodev_last.json）
python _setaudiodev.py --restore  # 还原到切换前
```
Win11 上 `CLSID_CPolicyConfigClient {870AF99C-...}` 激活会返回 `0x80040154`，
**必须用 Vista 版 `{294935CE-F637-4E7C-A41B-AB255460B862}`，`SetDefaultEndpoint` 在 vtable 第 12 位**。

### 2.4 「跑起来抖」—— 已查过，**用户明确说不解决**，别再投入

- 现象只在桌面视图看得到；**VR 里面不抖**，用户 11:0x 亲口说「抖的问题不用解决了，vr 是没问题的」
- 已排除：帧率（用户给 Profiler 截图 184.8 FPS / CPU 5.4ms / 2.4M tris）、`RaceTest.unity` 同工程不同场景**不抖**
- **重要**：曾计划「方案 A 重生成 `track_2500_greybox`」，但 MCP 实读发现 `Road_Deck` 的 MeshFilter 和 MeshCollider
  **都用 `Road_Deck_Bfix`**（20,805 v / 22,390 tris），接缝法线差中位 **0.131°**，>2° 只有 6 条 —— **方案 A 打错目标，已停手**。
  如果以后重启这个话题，先从那 6 条 >2° 的边查起，别再重跑 greybox。

---

## 3. 下一步（就一件事：实机验收）

### 3.1 【P0】戴头显跑一圈，四项验收
1. **右眼**：天空 / 远山 / 海面 左右眼颜色是否一致（桥场景也进去看一眼，那里有 `BridgeSky` + `BridgeSea`）
2. **声音**：引擎声、风噪、涡轮是否在头显里
3. **方向盘**：转向 / 油门 / 刹车线性度、中点是否偏（`-wheeldebug` 启动参数能打六轴原始值）
4. **HUD**：VR 里大概率看不到 —— 见 §4.2

### 3.2 【P1】等用户点头才动的两件事
见 §4。

### 3.3 山体线待办（不冲突，想动就按 v11k 那份走）
G/H 薄岩片、石环穿天花板、E/F 路堑壁、雾 `0.0012` —— 全在 `Docs/Handoff_20261204_v11k/START_HERE.md` §3。

---

## 4. 等用户拍板（别自己定）

| # | 事项 | 选项 |
|---|---|---|
| 1 | **VR 下 `Desktop Camera` 还 enabled** | ① 在 VR 模式禁用整个 `Desktop Camera`（省一份渲染）② 只禁用它的 `AudioListener`（修双 Listener 空间音频错位）。**相机 rig 属红线，动前必须问** |
| 2 | **`HudOverlay` 是 `ScreenSpaceOverlay`** → VR 里不显示 | ① 不动（当前用户没提）② 改 WorldSpace 挂到相机前。HUD 属红线 |
| 3 | **换成 Oculus 后整机无声** | ① 忍着 ② `--restore` 回显示器 ③ 音量合成器只给 `Tuanjie.exe` 指定输出（Win11 最优） |

---

## 5. 工具与命令（本机专用）

```bash
# Unity MCP（会话里没注册 unity 工具时用直连脚本）
codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing
/d/python/python.exe .workbuddy/_runscript.py .workbuddy/_xxx.cs "label"   # 跑编辑器脚本，首选
/d/python/python.exe .workbuddy/_mcpcall.py <tool> '<json>'                 # 15 个工具，--schema 看参数

# 音频设备（只读 / 可切 / 可还原）
/d/python/python.exe .workbuddy/_audiodev.py
/d/python/python.exe .workbuddy/_setaudiodev.py Oculus|Realtek|--restore

# 编译状态
ls -l --time-style=+%m-%d_%H:%M Library/ScriptAssemblies/Assembly-CSharp.dll
grep "error CS" "C:/Users/20964/AppData/Local/Tuanjie/Editor/Editor.log" | tail -20
```

- Unity 进程名是 **`Tuanjie.exe`**（不是 Unity.exe）。注意 `C:\Program Files\Tuanjie\Tuanjie AI\...\hub\tuanjie.exe` 是 **Hub**，不是编辑器。
- 几何/ctypes 一律用 `/d/python/python.exe`（PATH 里的 python 没 numpy）。
- 沙箱里 `Add-Type` 被禁（不能在 PowerShell 里编译 C#）；`Start-Process lghub.exe` 会 `spawn EPERM`，要拉 G HUB 让用户手动双击。

---

## 6. 红线（下个会话也别动）

- 车辆物理/代码、`S34_Race.prefab`、输入逻辑、FFB、`RacingSettings.asset`、HUD、**相机 rig**、`Track_2500_Greybox` 整体只读 —— 要动先问
  （本轮唯一例外：`G923DriverInput.cs` 补 2 个只读属性，不动 `Read()`）
- **不要运行 `RacingTestSceneBuilder.cs`**
- **恢复/查找对象永远不用 `GameObject.Find`**（不搜未激活对象 → 会把赛道关掉），用 `GetRootGameObjects()` / `Resources.FindObjectsOfTypeAll`
- 山体只动 Blender 脚本，不在 Unity 里手改 mesh
- 场景脏了先 `OpenScene` 重载，**绝对不要保存**（灰白事故见旧接力棒 §12.6ao）

---

## 7. 本轮新坑

1. **「改了没效果」先看 dll 时间戳**。一个 CS1061 让整个工程跑了两天的旧程序集，期间所有"验证"全是假的。
2. **HID 设备只在状态变化时上报**。静止=0 报告。我拿静止状态的 0 报告判过"设备死了"，结论全废。
   `joyGetPosEx` 恒 32767 是 DirectInput 缓存默认值，同样不能当判据。
3. **`XRSettings.stereoRenderingMode` 在头显没连时是假值**。要判 SPSI 得看 `Open XR Package Settings.asset` 的 `m_renderMode`。
   SPSI 下**任何**进画面的 shader 都要有立体宏，天空/海面这种"背景"最容易漏。
4. **Win11 上 PolicyConfig 只有 Vista 版 CLSID 能用**，`SetDefaultEndpoint` vtable 索引是 12。
5. **改默认音频输出是全局操作**，会连带整机。切之前先存原设备（脚本已自动存 `_audiodev_last.json`）。
6. **离线编译验证走不通**：`Assembly-CSharp.csproj` 的 HintPath 指向旧 `D:\Unity\Editor\Data\Managed\UnityEngine`，机器上也没有 `dotnet`。只能让编辑器自己编。

---

## 8. 文件索引

**本轮改的（4 个文件 + 1 份备份）**
| 文件 | 改动 |
|---|---|
| `Assets/_Game/Scripts/Input/G923DriverInput.cs` | 回滚 legacy 版 + 补 `ThrottleRestValue`/`BrakeRestValue` |
| `Assets/_Game/Environment/NewTrack/Distant/Shaders/ColdSky.shader` | 加 SPSI 立体宏 |
| `Assets/_Game/Environment/NewTrack/Distant/Shaders/DistantRidge.shader` | 同上 |
| `Assets/_Game/Environment/NewTrack/Distant/Shaders/SeaWater.shader` | 同上（ForwardLit） |
| `Assets/_Game/Environment/NewTrack/BridgeExt/Shaders/BridgeSky.shader` | 同上 |
| `Assets/_Game/Environment/NewTrack/BridgeExt/Shaders/BridgeSea.shader` | 同上 |
| `Docs/Backup_20261204_Stereo/` | 4 个原件备份（见 §2.2 的缺件说明） |

**诊断脚本（`.workbuddy/`，全部只读）**
`_hidprobe.py` / `_hidall.py`（HID 报告统计，**最有用的那个**）/ `_joytrace.py`（轴变化追踪）/
`_audiodev.py`（读默认设备）/ `_setaudiodev.py`（可切可还原）/ `_camera_audit.py` / `_cam_audit_live.py` /
`_colliders.py` / `_scene_tree.py` / `_road_geo.py`

**山体/桥/场景**：见另两份接力棒。**今日详细记录**：`.workbuddy/memory/2026-12-04.md`
