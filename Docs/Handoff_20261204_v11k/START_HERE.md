# 接力棒 · 石林山体 v11k「全线通车」（2026-12-04 09:2x）

> **这份是当前状态的唯一入口。** 读它 3 分钟就能接手，不用翻旧文档。
> 历史全史（别删，遇到"为什么这样"再查）：
> - 工程总接力棒 `Docs/Handoff_20261127_v2/START_HERE.md`（场景 md5 / 桥 / 红线 / P0-P1 实车验收）
> - 山体线全史 `Docs/Handoff_20261202_Mountain/START_HERE.md`（434 行，§1-§11 = v11h/v11i，§12 = v11k）
>
> **一句话现状**：白模「峰丛天坑」已进主场景，**全线 5,665 m 通车检测 0/0**（无一处顶头、无一处挡路），
> 青山材质已挂。剩下的全是**视觉/体验问题**，不影响车能不能跑。
> **下一步 = 用户实车跑一圈**，然后收拾 G/H 的薄岩片和穿出天花板的石环。

---

## 0. 开新会话第一句话（直接复制）

> 读 `Docs/Handoff_20261204_v11k/START_HERE.md`。
> 先确认三件事：场景 md5 是 `ef498237`、`MountainWhitebox` 根对象在且 22 个子对象全激活、
> 材质是 `M_WB_Green`。然后按 §3 的 P1 开始，先给我 G/H 两个洞口的最新机位图。

---

## 1. 现状快照（先核对这些，对不上就别往下做）

| 项 | 值 | 怎么核 |
|---|---|---|
| 主场景 | `Assets/Scenes/RaceTest_NewTrack_2500.unity` md5 **`ef498237`** | `md5sum` |
| 白模根对象 | `MountainWhitebox`，**22 个子对象全激活** | `_wb_status.cs` |
| 山体网格 | **251,900 顶点 / 503,823 三角**（Mountain 单体） | 同上 |
| 整包体积 | 8.7 MB / 22 对象 | `unity_dump/mountain.bin` |
| 材质 | `M_WB_Green.mat` + `RockWall.shader`（程序化，零贴图） | 同上 |
| 通车检测 | **头顶净空不足 0 处 / 前方岩壁 0 处** | `_drive_probe.py` |
| 场景脏标记 | `dirty=False`（mesh 是资产，场景不用重存） | `_wb_status.cs` |
| 雾 | `fogDensity 0.0012`（**没动过**，见 §3.5） | 场景 yaml 第 22 行 |

**备份**（都能一键还原）
- `Docs/Backup_20261203_Ports/RaceTest_NewTrack_2500.unity.pre_v11i`（12-03 18:20，v11i 之前）
- `Docs/Backup_20261203_Ports/RaceTest_NewTrack_2500.unity.pre_v11k`（12-03 19:08，v11k 之前）
- `Docs/Backup_20261202_Mountain/*.pre_whitebox.unity`（12-02，白模整体落地之前）

**关键数字**
- 山体：半径 1,420 m，最高 1,219 m，坑壁 r=820（严格圆形），天窗台地 y=700，隧道断面 88 m / 外围 52 m
- 沿线分类：**露天 45% / 隧道 4% / 穹顶下 51%**（不是"被埋"，是在空腔里跑）
- 布局：出生点 s=12 → 入场段 5,664.7 m → PORT_B → 主赛道 → 出口段 1,300 m → 跨海桥 2,600 m

---

## 2. 12-03 这一轮做了什么（6 件事，按顺序）

### 2.1 青山材质（用户 12-03 定的方向：不要纯石头，要青山）
- `Assets/.../MountainWhitebox/Shaders/RockWall.shader`（`VRRacing/RockWall`，URP ForwardLit + `UniversalFragmentPBR`）
- `Assets/.../MountainWhitebox/Materials/M_WB_Green.mat`
- 手法：坡度植被遮罩 + world-Y 层理（**距离衰减防摩尔纹**）+ 水痕 + 近似 AO + `PerturbNormalWS` 法线扰动
- **白模无 UV** → 全部程序化/三平面，不要试图加贴图
- 教训：`.mat` 创建时已序列化默认值，之后改 shader 默认值不生效，**必须 `SetFloat/SetColor` 显式写**

### 2.2 八个洞口命名 A–H + 统一机位
- 机位脚本 `.workbuddy/_wb_ports50.py`（洞外 55 m 车内视角）→ `unity_shots/ports50/`
- 拼图 `unity_shots/ports50/grid50_v11k.png`（4×2，左上角标 A–H）
- **出口方向要用 s+55，不是 s-55**（坑过一次）

### 2.3 定位遮挡源：是 `Viaduct_*`，不是 `Arch_*`
用户报"E/F/G/H 被多余的灰模挡住"。射线拾取确认是 v11g 加的高架桥体，护拱 `Arch_*` 无辜。

### 2.4 v11i：洞口修复四个动作（脚本 `gatebox_v11i.py`，全部可用环境变量回退）
1. **桥避让**：`Viaduct_*` 挪出洞口正前方
2. **洞口广场 `PZ2`**：r=62 圆管把洞口前削出平台
3. **岩厚自适应 `PZ2_MINOV=78`**：岩厚不够就退回 `flare`（G 处岩厚只有 40 m，硬挖会挖穿山脊）
4. **岩檐并入隧道** + 去掉小洞护拱（88 m 洞才留 `Arch_`，22 → 只剩 4 个拱）

### 2.5 一次事故（用户当场指出"螺旋赛道直接变残疾"）
- **原因**：用 `GameObject.Find` 隐藏 5 个根对象做对照截图，恢复时 `Find` 返回 null（**不搜未激活对象**）
- **规矩**：恢复/查找一律用 `GetRootGameObjects()` 或 `Resources.FindObjectsOfTypeAll`，**永远不要用 `GameObject.Find` 做恢复**

### 2.6 v11k：把"车能不能开"做成硬指标 → 根因是 SUBSURF（本轮最重要）
- 现象：以为"整条螺旋被外坡吞了"，实际用 BVH 扫出来只有两处真堵：
  **arc 4101–4133（E 口，前方 1.2 m 有岩壁，28 m 长）**、**arc 4651–4667（G/H 口，前方 0.3 m）**
- 根因：布尔留下大量**非平面 n-gon**，`SUBSURF(SIMPLE)` 给 n-gon 插**面心顶点**，面心能偏 **10~20 m** → 洞口前凭空长出一面岩壁
- 修法（v11k 核心就这一条）：**细分前先 `TRIANGULATE`**（`SHORTEST_DIAGONAL` / `BEAUTY`）+ 把细分提到通行检测之前
- 结果：`CLEAR final bad=0`，一刀补刀都不用。代价 333,883 → 503,823 三角
- 验收器新增 `_drive_probe.py`：**改完山必须跑到 0/0**，否则不算做完

---

## 3. 接下来做什么（按优先级，每条给改哪里）

### 3.1 【P0】用户实车跑一圈 —— 只有他能做
开了就知道还差什么。重点跑：**s 4101–4133（E 口）**、**s 4651–4667（G/H 口）**、过接缝后桥面虚线相位与栏杆挡视线。
不要替他跑，也不要替他判断"能过就没事"。

### 3.2 【P1】G/H 薄岩片（唯一还没解决的山体几何问题）
- **H**：一片**对角薄岩片**横在门口（`grid50_v11k.png` 右下）。洞能过，但难看。可以直接切。
- **G**：山脊只有 **40 m 厚**，洞口还能**透出一线海**。`saddle` 切割体形态未改。
- 改哪里：`gatebox_v11k.py` 里 `saddle` 定义（`GORGE_HALF=(300,96,300)` 附近）+ `PZ2_MINOV` 自适应分支
- **要用户拍板**：saddle 改**带层理的错台**，还是整段**旋到 150° 空方位**？改错台不改山形，旋方位会动大形（D3 未定稿，别擅自改）

### 3.3 【P1】石环 `sky_rings.fbx` 穿出天花板
- 现象：`drv_4667.png` 洞顶那一片**椭圆形石环**是 `stone_rings` 实例按老的"直筒+平顶"摆的位，现在穹顶收成拱 → 穿出来
- 三选（等用户拍）：① 整体下移/缩小到拱顶内；② 挂穹顶做钟乳石；③ 减数量
- 和山体骨架无关，**改实例偏移就能解决**，不用重跑 Blender

### 3.4 【P2】E/F 洞口前的路堑壁仍是垂直切面
真实盘山道会做 **1:1.5 边坡**；现在直上直下，也没有护栏。改 `traverse`/`gorge` 那段的切面角度。

### 3.5 【P2】雾把远山吃掉（**至今未改**）
`fogDensity 0.0012` 是按"石林尺度几百米"调的：**900 m 外山只剩 ghost，3 km 外全白**。
玩家从 5.6 km 入场段开过来，前面 80% 路程看不见那座山。
两条路：A) 全局降到 `3e-4`（1 分钟，近处冷雾观感一起变淡）；B) 只给山体做雾减免（写进 `RockWall.shader`，更干净）。
**先做 A 出对比图给用户看方向**，再决定要不要 B。

### 3.6 【P2】坑内纯黑 / 天窗光柱没做
主光 `euler(50,272)` 进不了洞。每个天窗一束 Spot 或自发光柱 + 体积光。URP 阴影距离现在 150 m，不适配这个尺度。

### 3.7 【P3】`Viaduct_*` 还在（13 个对象）
已挪开不挡洞口，但视觉上多余（真实赛道自带支撑）。最省事是**导出时直接排除**，22 → 9 对象。
注意：它和公路网格是否共用顶点还没确认，**别盲删**。

---

## 4. 等用户拍板的 4 件事（别自己定）

| # | 事项 | 选项 |
|---|---|---|
| 1 | **D3 山形是否定稿** | 用户 12-02 说"定稿再说"→ 现在只修问题不动大形 |
| 2 | **G 的 `saddle`** | 改带层理错台 / 旋到 150° 空方位 |
| 3 | **石环冲突** | 下移到拱内 / 挂穹顶当钟乳石 / 减数量 |
| 4 | **雾的做法** | A 全局 3e-4 / B 只对山体减免 |

---

## 5. 管线与验收（改完山必跑）

```bash
# 1) 重新生成山体（必须 cd 到工程根目录！import_fbx 用相对路径 Assets/...）
cd /d/Unity/vr_racing
EXPORT_MESH=1 SKIP_RENDER=1 "D:/steam/steamapps/common/Blender/blender.exe" \
  -b -P Docs/Preview_20261202_Mountain/gatebox_v11k.py > Docs/Preview_20261202_Mountain/_run.log 2>&1

# 2) 通车终检：必须 0/0，否则不算做完
cd /d/Unity/vr_racing/Docs/Preview_20261202_Mountain
"D:/steam/steamapps/common/Blender/blender.exe" -b -P _drive_probe.py

# 3) 导入 Unity（就地更新 22 个子对象，场景 md5 不变）
cd /d/Unity/vr_racing
/d/python/python.exe .workbuddy/_runscript.py .workbuddy/_wb_update.cs "import v11k mesh"
/d/python/python.exe .workbuddy/_wb_regreen.py      # 更新脚本会把材质重置成 M_WB_Rock，必须补这一步
```

**耗时**：v11k 一次全跑约 **20 分钟级**（三角化 + 细分 + 3 轮布尔），别拿 v11h 的"100 秒"估时。
**调试开关**：`CLEAR_DRY=1`（只检测不切）/ `NO_CLEAR=1` / `NO_DSP=1`（不位移做对照）/ `DIAG_DRIVE=1 D0=… D1=…`（打印逐点净空）

---

## 6. 红线（下个会话也别动）

- 车辆物理/代码、`S34_Race.prefab`、输入、FFB、`RacingSettings.asset`、HUD、相机 rig
- `Track_2500_Greybox` 整体只读（接缝局部 override 例外）
- **不要运行 `RacingTestSceneBuilder.cs`**
- **恢复对象永远不用 `GameObject.Find`**（不搜未激活对象 → 会把赛道关掉）
- 山体只动 Blender 脚本，不在 Unity 里手改 mesh
- 场景脏了先 `OpenScene` 重载，**绝对不要保存**（详见旧接力棒 §12.6ao 的灰白事故）

---

## 7. 本轮新踩的坑（旧坑 12 条见旧接力棒 §7）

1. **Blender 空间里的"横向"不是 `(0,1,0).cross(t)`**：`PATH` 是 Unity 坐标（Y 上），`U2B()` 换到 Blender（Z 上）后横向必须用 `(0,0,1).cross(t)`。用错等于沿上下取样，检测恒为 0（这就是 `bad=0` 假通过的原因）。但 `tube()/flare()` 里那段 `(0,1,0)` 是**对的**（那边算 Unity 坐标），别一起改。
2. **`Object.ray_cast()` 在 SUBSURF 之后会整体 miss**，`view_layer.update()` 救不回来 → 自建 `BVHTree.FromPolygons` 直接读 `mt.data`。
3. **位移之后再布尔会把山炸成 94 个顶点**（EXACT 解算在自交网格上崩）→ 所有布尔必须在位移之前。
4. **布尔后的 n-gon 不能直接 SUBSURF**（会插面心顶点偏 10~20 m）→ 先 `TRIANGULATE`。
5. **Blender 必须从工程根目录启动**（FBX 相对路径），在 `Docs/Preview_.../` 下启动会静默中断。

---

## 8. 文件索引

**脚本（`Docs/Preview_20261202_Mountain/`）**
| 文件 | 用途 |
|---|---|
| `gatebox_v11k.py` | **当前有效脚本**，默认参数 = 现在的山 |
| `gatebox_v11i.py` | 上一版，保留可回退（不含三角化修复） |
| `_drive_probe.py` | **主验收器**，读 `.bin` 建 BVH 扫通车性 |
| `_probe_bin.py` | `.bin` 解析 + 竖向净空（被其他脚本 import） |
| `_view_bin.py` | 不跑管线，直接把 `.bin` + 红色中心线渲环绕图 |
| `_probe_inside.py` | 奇偶穿越判定（**结论不可信**，薄壳会误判） |

**Unity 侧（`.workbuddy/`）**
`_mcpcli.py` / `_mcpcall.py`（MCP HTTP 直连）、`_runscript.py`（跑编辑器脚本，推荐）、
`_wb_update.cs`（就地更新 mesh + 清孤立子对象）、`_wb_regreen.py`（挂回青山材质）、
`_wb_status.cs`（查场景/mesh/材质状态）、`_wb_drive.py`（9 个车内视角）、`_wb_ports50.py`（8 洞口机位）

**图**：`unity_shots/ports50/grid50_v11k.png`（8 洞口）、`unity_shots/drive/`（车内视角）、`unity_shots/check/`（山体+红线对照）、`unity_shots/green/`（青山材质）

**日志**：`_v11k3.log` = 最终那次导出（`CLEAR final bad=0 OK`，251,900 v / 503,823 t）。`_v11k.log` / `_v11k2.log` 是废弃的中间版本，**不要拿来对照数字**。

**工具环境**
- Blender `D:\steam\steamapps\common\Blender\blender.exe`；几何用 `/d/python/python.exe`（PATH 里的没 numpy）
- unity-mcp：`codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing`
- Unity 进程名是 **`Tuanjie.exe`**；日志 `C:\Users\20964\AppData\Local\Tuanjie\Editor\Editor.log`（`grep "error CS"`）
