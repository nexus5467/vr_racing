# 接力棒 · 出口段洞口（2026-12-04 14:3x）

> **这份是当前状态的唯一入口。** 山体几何这一条线的最新一棒，接在 v11k 之后。
>
> **一句话现状**：出口段（坑壁→外坡→跨海桥那 1,300 m）现在真的有洞了 ——
> 坑壁处一个护拱、穿山 250 m 内衬洞身、跨海桥侧一个护拱 + 明挖路堑。
> 主赛道和出口段通车检测都 **0/0**。**还没实车跑过。**
>
> 上一棒：`Docs/Handoff_20261204_v11k/START_HERE.md`（山体 v11k 全线通车）
> 工程总史：`Docs/Handoff_20261127_v2/START_HERE.md`（红线 / 接缝 / 桥）

---

## 0. 开新会话第一句话（直接复制）

> 读 `Docs/Handoff_20261204_ExitPortal/START_HERE.md`。
> 先核场景 md5 是不是 **`358b66d4`**（这份接力棒之后场景存过一次，`ef498237` 是旧的），
> `MountainWhitebox` 应该有 **25 个子对象**，其中 `ExitBore` / `ExitArch_637` / `ExitArch_886` 是本轮新增。
> 然后别改几何 —— 先跑一遍看洞口好不好看。

---

## 1. 现状快照（对不上就先查）

| 项 | 值 | 怎么核 |
|---|---|---|
| 主场景 | md5 **`358b66d4`**（**本轮存过场景**，因为新增了 3 个子对象） | `md5sum` |
| 白模根对象 | `MountainWhitebox`，**25 个子对象全激活** | `_wb_status.cs` |
| 山体网格 | **265,608 顶点 / 531,239 三角**（v11k 是 251,900 / 503,823） | 同上 |
| 新增对象 | `ExitBore`(4096 tri, `M_WB_Tunnel`) / `ExitArch_637` / `ExitArch_886`(各 244 tri, `M_WB_Built`) | 同上 |
| 通车检测·主赛道 | **0 / 0** | `_drive_probe.py` |
| 通车检测·出口段 | **0 / 0** | `_exit_probe.py` |
| 场景脏标记 | `dirty=False`（刚才存过） | `_wb_status.cs` |
| 桥场景 | `3cc56bbb`（本轮没动） | `md5sum` |

**备份**：`Docs/Backup_20261204_ExitPortal/RaceTest_NewTrack_2500.unity.pre_exitportal`（= `ef498237`，本轮之前）。
回滚 = 把它拷回去 + 删掉 `MountainWhitebox` 下那 3 个新子对象。

---

## 2. 这一轮到底修了什么

### 2.1 问题（先探测后动手，别猜）

出口段路径 `Docs/Design/TrackExtB/design_exit_final.json`（1,300 m，0.5 m 一个点）从坑心 r=212 向外：

| 位置 | 发生了什么 |
|---|---|
| `s 641 / r=820` | 正面撞上坑壁（环状崖，从 y=−64.5 一直到 260） |
| `s 646–886` | 路面在山皮**底下**跑 240 m（头顶岩最厚 442 m） |
| `s 946 / r=1125` | 顶穿外坡，路面从山皮里钻出来 |

**根本问题：这一段山体一刀没切。** 原脚本只给出口段画了路面 ribbon（`road_ribbon`），
没有任何 `tube()` / 布尔。所以：坑内看是一面绿墙（车头直接怼墙），坑外看是路面钻进山皮，两头都没有洞口。

山体是**单面壳**（`RockWall.shader` 默认 Cull Back），壳里是空腔 ——
路面在山皮底下时，抬头看见的是**天空**（背面剔除），所以「洞内看天」是必然的，必须补内衬。

### 2.2 做法（`gatebox_v11l.py` = v11k + 四件，全部可用 `SKIP_EXIT=1` 关掉）

| 对象 | 做什么 | 参数 |
|---|---|---|
| `holeX`（切口，不导出） | 沿出口路径切圆管，打通坑壁 + 洞身 | `d 598–912, R=34, lift=14, ext=20` |
| `cutX`（切口，不导出） | 洞口外明挖路堑，给洞口一个端面 | `d 886–968, 梯形 hw 16/40, z −4..70` |
| `ExitBore`（导出） | 洞身内衬，**法线朝内** | `d 634–888, R=26, lift=14` |
| `ExitArch_637` / `ExitArch_886`（导出） | 两端护拱 | `rin=27, rout=39, thick=14, lift=14` |

新增材质 `M_WB_Tunnel.mat`（`RockWall` 派生）：关掉植被 / 层带 / 水痕 / 法线起伏，
色 0.38 灰、`_SmoothRock 0.04` —— 直接用 `M_WB_Green` 会变成「波纹铁皮管」。

### 2.3 两个必须记住的尺寸约束

1. **开凿半径必须给位移留余量。**
   位移 `dsp1 strength=14` + `dsp2 strength=9`（CLOUDS，mid 0.5）会把洞壁往外/往里推 ±11 m 左右。
   第一次用 `R=26`（对齐自动隧道的 52 m 断面），实测洞壁被压到 **~24 m**，
   和内衬 `R=24` 同半径 → 岩石从内衬里穿出来，洞内全是岩石幕布。
   **34 m 开凿 + 26 m 内衬**，留 8 m 余量（位移后仍有 ~5 m）才干净。
2. **护拱 `rin` 必须大于内衬半径。** `rin=25` < 内衬 26 时拱圈插进内衬，口沿出现一圈破口状亮块。
   现在 `rin=27 / rout=39`，正好套在内衬外面。

### 2.4 验收

```bash
# 出口段（新增，对等于 _drive_probe.py，只是路径换成 design_exit_final.json）
cd /d/Unity/vr_racing
"D:/steam/steamapps/common/Blender/blender.exe" -b -P Docs/Preview_20261202_Mountain/_exit_probe.py
# 期望：净空不良 0 点 / 前向阻挡 0 点 -> PASS

# 主赛道（必须复跑，确认新切口没破坏原隧道）
cd Docs/Preview_20261202_Mountain
"D:/steam/steamapps/common/Blender/blender.exe" -b -P _drive_probe.py
# 期望：0 / 0
```

`_exit_probe.py` 会把 `ExitBore` 也算进 BVH —— 内衬被岩体挤穿的话这里能看见。

---

## 3. 已知遗留（都不影响通车）

| 级别 | 事项 | 说明 |
|---|---|---|
| P1 | **洞内纯黑** | 主光 `euler(50,272)` 进不去，URP 环境光也很低。要加灯带/点光，属 v11k §3.6「坑内纯黑」同一件事 |
| P2 | `Viaduct_*` 在洞口外侧悬空 | 老问题（v11k §3.7）。导出时排除最省事，22 → 9 对象，**但先确认和公路网格是否共用顶点** |
| P2 | 护拱外径与不规则岩面交错处有局部碎面 | 岩面位移不规则，拱圈和岩面的交线是锯齿状的。可接受，想干净得掏场坪 |
| P3 | 出口段路面在洞内有桥墩 | `ExitPiers` 间距 75 m 在洞里穿出来，被路面挡着基本看不见 |

---

## 4. 管线（改几何必跑，一次约 2 分钟）

```bash
cd /d/Unity/vr_racing          # 必须工程根目录启动，import_fbx 走相对路径
EXPORT_MESH=1 SKIP_RENDER=1 "D:/steam/steamapps/common/Blender/blender.exe" \
  -b -P Docs/Preview_20261202_Mountain/gatebox_v11l.py > Docs/Preview_20261202_Mountain/_run.log 2>&1

/d/python/python.exe .workbuddy/_runscript.py .workbuddy/_wb_update.cs "import v11l"
/d/python/python.exe .workbuddy/_wb_regreen.py      # Mountain + ExitBore -> M_WB_Green
/d/python/python.exe .workbuddy/_tunnelmat.py       # ExitBore -> M_WB_Tunnel（必须在 regreen 之后）
/d/python/python.exe .workbuddy/_exitshots.py       # 12 张出口机位 -> unity_shots/exit_v11l/
```

**注意顺序**：`_wb_update.cs` 会把 `M_WB_*` 开头的材质重置成 `M_WB_Rock`，
所以 `_wb_regreen.py` 和 `_tunnelmat.py` 每次都要跟在后面重跑。

**关于存场景**：本轮**必须存**（新增 3 个子对象，不存就丢）。存之前先核
`RenderSettings.skybox = M_ColdSky`、`fogDensity = 0.0012`、场景里没有残留 `WB_Cam`。
本轮存前核过、存后重载验过（25 子对象全在、dirty=False）。备份已放在 `Docs/Backup_20261204_ExitPortal/`。

---

## 5. 红线（不变）

- 车辆物理/代码、`S34_Race.prefab`、输入、FFB、`RacingSettings.asset`、HUD、相机 rig
- `Track_2500_Greybox` 整体只读（接缝局部 override 例外）
- **不要运行 `RacingTestSceneBuilder.cs`**
- **恢复/查找对象永远不用 `GameObject.Find`**（不搜未激活对象），用 `GetRootGameObjects()`
- 山体只动 Blender 脚本，不在 Unity 里手改 mesh

---

## 6. 文件索引

| 文件 | 用途 |
|---|---|
| `Docs/Preview_20261202_Mountain/gatebox_v11l.py` | **当前有效脚本**（v11k + 出口段四件） |
| `Docs/Preview_20261202_Mountain/gatebox_v11k.py` | 上一版，回滚用（`SKIP_EXIT` 那一整段删掉就是它） |
| `Docs/Preview_20261202_Mountain/_exit_probe.py` | **出口段验收器**（净空 + 前向 + 埋深区间） |
| `Docs/Preview_20261202_Mountain/_exit_bore.py` | 量洞身实际断面（打 12 条径向射线），排查「岩体穿内衬」用的 |
| `Docs/Preview_20261202_Mountain/_drive_probe.py` | 主赛道验收器（v11k 起就有） |
| `.workbuddy/_exitshots.py` | 出口段 12 个机位（含车内视角 + 回看洞口） |
| `.workbuddy/_tunnelmat.py` | 建/更新 `M_WB_Tunnel.mat` 并挂到 `ExitBore` |
| `.workbuddy/_wb_regreen.py` | Mountain + ExitBore 挂 `M_WB_Green` |
| `unity_shots/exit_v11l/` | 本轮全部机位图（`ex_f560` 坑内侧洞口 / `ex_f700` 洞内 / `ex_b1030`·`b1120` 海上回看） |

**日志**：`_v11l3.log` = 最终那次（`CLEAR final bad=0 OK`，265,608 v / 531,239 t）。
`_v11l.log` / `_v11l2.log` 是前两次试错（R=26 / 拱 rin=25），**数字别拿来对照**。
