# 接力棒 · 城市赛段落地 + 卡顿归因（2026-12-07 09:2x）

> **这份是当前状态的唯一入口。** 读它 3 分钟就能接手。
> 上游全史（遇到"为什么这样"再查）：
> - 工程总接力棒 `Docs/Handoff_20261127_v2/START_HERE.md`（场景 md5 / 桥 / 红线 / P0-P1 实车验收）
> - 山体线 `Docs/Handoff_20261204_v11k/START_HERE.md`（白模 v11k，全线 5,665 m 通车 0/0）
> - VR/输入/音频 `Docs/Handoff_20261204_VR/START_HERE.md`
> - 出口洞口 `Docs/Handoff_20261204_ExitPortal/START_HERE.md`
>
> **一句话现状**：六分街（`MainCityStreet.glb`）已作为**城市赛段**落地在山旁边 ——
> 200 m 宽切片 1,660,132 tris，拆成 **24 个渲染体**（`CityGroup_00..23`），
> 地台/堤墙/路面/人行道四件套已建成，街面统一抬到 **y=32.10**。
> **编辑器卡顿已定位并修掉**（不是面数，是 1151 个材质槽的 Inspector 重绘，1839 ms → 10 ms）。
> **剩下的最大缺口 = 路面和赛道没有接上**（440 m 直路两端断头），这个必须改山体白模。

---

## 0. 开新会话第一句话（直接复制）

> 读 `Docs/Handoff_20261207_CityStreet/START_HERE.md`。
> 先确认三件事：主场景 md5 是 **`ff27d1eb`**、场景里有 `CityGroups` 根 + `CityGroup_00..23` 共 24 个渲染体、
> `CitySite_Deck/Road/Sidewalk/Seawall` 四件在。然后告诉我你想走哪条：**接路面（改白模）** 还是 **继续城市视觉**。

---

## 1. 现状快照（对不上就别往下做）

| 项 | 值 | 怎么核 |
|---|---|---|
| 主场景 | `Assets/Scenes/RaceTest_NewTrack_2500.unity` md5 **`ff27d1eb`** | `md5sum` |
| 场景文件 | 902,410 B / mtime **12-04 22:46**（城市拆分后存过一次） | `ls -l` |
| 桥场景 | `Bridge_Standalone.unity` md5 `3cc56bbb`（**本轮未动**） | `md5sum` |
| 城市根 | `CityGroups`，24 个渲染体 `CityGroup_00..23` | `grep -c "m_Name: CityGroup_"` = 24 |
| 地台四件 | `CitySite_Deck` / `CitySite_Road` / `CitySite_Sidewalk` / `CitySite_Seawall` | 同上 grep |
| 城市面数 | **1,660,132 tris / 1,151 submesh / 224.9 万顶点** | `_city_frame.cs` / `_group_bounds.cs` |
| 城市包围盒 | X 1249.7–1495.3 / Z −161.6–241.6 / 街面 **y=32.10** | `_group_bounds.cs` |
| 山体面数 | 541,203 tris（`MountainWhitebox` 25 对象） | `_tri_count.cs` |
| 全场景 | **3,449,546 tris**（城市占 48%） | 同上 |
| 选中城市代价 | **10.1 ms**（拆分前 1839 ms） | `_pick_cost.cs` |
| 城市资产 | `Assets/_Game/Environment/NewTrack/CityStreet/` **560 MB** | `du -sh` |

> ⚠️ **md5 变了**：12-04 17:4x 的 `a491d43c` 是白天+6 光柱那版；城市拆分后 22:46 存盘，现在是 **`ff27d1eb`**。
> 旧的 `a491d43c` 只出现在更早的文档里，别拿它当基准。

**备份（都能一键还原）**
- `Docs/Backup_20261204_CityAssets/`（95 MB / 4 项）：`CityStreet_Pilot.fbx`(20M) `CityStreet_Ground.fbx`(21M) `CityStreet_Wide_singlemesh_backup.fbx`(55M) + `.fbm` 两个 —— 拆分前的单体城市
- 场景本体备份见上游 docs（12-04 那批 `Backup_20261204_*`）

---

## 2. 这一轮做了什么（4 件事，按时间）

### 2.1 音频（已收敛，可忘）
- Realtek 驱动 **6.0.9484.1（2023/2/21，ProblemCode 0）**，两个音频服务 Running，**驱动无问题**。
- 真因是**默认输出端点停在 `扬声器 (Realtek)`**。已把 **Console/Multimedia/Communications 三角色全切到 `耳机 (Realtek)`**。
- **插拔会自动切换**（`.workbuddy/_audiowatch.py` 实测：拔耳机 0.3 s 内端点消失 + 三角色同帧回退扬声器，插回自动切回）。**拔耳机不会静音，不用手动切。**
- 脚本：`_setaudiodev.py "耳机 (Realtek"` / `--restore`（只设 role 0、1，role 2 要单独补）。
- 遗留：VR 里进头显仍需音量合成器给 `Tuanjie.exe` **单独**指 Oculus 虚拟声卡，**别切全局默认**（不戴头显整机哑）。

### 2.2 六分街导入（glTF 切片 → Blender → Unity）
- 源 `D:\ZZZ-Extract\Exports\MainCityStreet\MainCityStreet.glb`：**2,058,005 tris / 105,276 节点 / 1,415 材质**，根节点带 `scale=0.01`，×100 后真尺寸 **492×437×167 m**。
- **不能直导**（Blender 10 万节点会挂，23 分钟 CPU 归零）。
- 解法：`.workbuddy/_glb_slice.py` 在 **glTF 层切片**（只重打包用到的 accessor/bufferView/texture，把 ×100 烘进节点矩阵），再 `_city_pilot2.py` 用 Blender join 成单网格导 FBX。
- 切片参数：**沿 Z 轴 200 m 宽窗口**（axis=2），得到 **4,047 节点 / 1,660,136 tris / 1,137 材质 / 318 贴图**。
- Blender 2 m 16 s → FBX 54.1 MB → Unity 导入 45.7 s / **1 个 Renderer**。

### 2.3 卡顿归因（★ 关键教训）
- 用户报"编辑界面时不时卡住，可能是面数太高"。**实测否掉了面数说**：渲染 6.3 ms，很稳。
- 真因：**单个 MeshRenderer 挂 1,151 个材质槽**，选中它时 Inspector 每帧重绘全部材质球 = **1,839 ms/帧**。
- 修法：`.workbuddy/_city_split.cs` 在 Unity 里**按 submesh 50 个一组**拆分（收集索引 → 压缩顶点 → 复制 pos/normal/uv/color32/tangent → `CreateAsset`）。
- 结果：6.9 s 生成 `CityGroups` + `CityGroup_00..23`，**24 渲染体 / 1,151 submesh / 面数与包围盒逐位不变**。选中代价 **10.1 ms（180× 改善）**。
- Blender `separate(type='MATERIAL')` 试过，**不可用**（O(1151×166 万)，8 分半没跑完，RAM 4 GB）。

### 2.4 地台四件套（城市落地的承载）
- `CitySite_Deck`（X 1220–1580 / Z −180–260，**顶面 y=32**）、`CitySite_Seawall`、`CitySite_Road`（**X=1520 ± 5.5，y=32.05**）、`CitySite_Sidewalk`。
- 材质都在 `CityStreet/Materials/`（只有 8 个，程序化的）：`M_City_Deck`(0.33) / `M_City_Seawall`(0.28) / `M_City_Pavement`(0.46) / `M_City_Road`(0.15)。
- 城市自带地面在**局部 y=+14.2**（顶点直方图主峰，**不是 bbox.min.y**）→ 按主峰对齐堤面 +0.1。**这是踩过的坑，别改回去。**

### 2.5 贴图补齐 + 拆单栋试验（用户已叫停）
- 134 个材质缺 `_BaseMap`、`_BaseColor` 全 0.906 灰 → 用 `_city_mat2tex_wide.json`（576 个唯一材质名→贴图名）按"原名 → 去后缀"两级匹配补齐。**复查：缺 0**。
  - 教训：之前报"1151/1151 全修好"是**错报**（统计"处理了多少"而不是"还缺多少"）。**必须按"缺什么"反向复查。**
- 单栋抽取：`Arcade_01.001` 8,055 tris / 4 submesh，世界包围盒与 GLB 推导逐位一致，4 个材质原名全命中。
  - 卡在"UV 是否与城市同栋逐点一致"未定论（最近点差 0.19 m，`.003` 材质被多栋共用）。
  - **用户叫停，已删干净**。脚本保留：`_city_cut.py` + `_city_cut_build.cs`（按根节点直读 POSITION/NORMAL/TEXCOORD_0/COLOR_0 + 索引，套世界矩阵输出 `cut.bin`）。
  - **坐标映射（重要）**：`Unity世界 = GLB(米) + (1377.30, 31.23, 19.59)`，**轴向无翻转**。

---

## 3. 城市赛段的当前形态

```
CityGroups (父)
├─ CityGroup_00 … CityGroup_23   ← 24 个渲染体，每体 ≤50 材质槽
CitySite_Deck      ← 地台，顶 y=32，X 1220–1580 / Z −180–260
CitySite_Seawall   ← 堤墙
CitySite_Road      ← 440 m 直路，X=1520±5.5，y=32.05
CitySite_Sidewalk  ← 人行道
```
- 城市街面 **y=32.10**（比地台顶高 0.1，防 z-fighting）。
- 城市本体：X 1249.7–1495.3 / Z −161.6–241.6，约 **246 × 403 m**。
- **路是断头路**：`CitySite_Road` 两端各有约 220 m 无接续，**没有和主赛道/入口段连通**。这是最大缺口。

---

## 4. 城市专属坑（踩过的，别重踩）

1. **别把 105k 节点的 GLB 丢进 Blender** —— 先 `_glb_slice.py` 在 glTF 层切。
2. **根节点 `scale=0.01`** —— 世界坐标只有 4.9 m 是假象，×100 才是米制 492 m。
3. **切片默认按"节点中心"筛选会漏地面** —— 主路面中心在窗口外，要 `bbox` 模式（包围盒相交）+ `keepRegex`。
4. **程序化建面必须校验绕序**，否则法线朝 −Y 被背面剔除，地面看不见：
   ```csharp
   static int[] Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) =>
       Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0
         ? new[]{0,1,2, 0,2,3} : new[]{0,2,1, 0,3,2};
   ```
5. **城市自带地面的高度看顶点直方图主峰，不是 bbox.min.y**（差 14 m，会出"一块灰板横穿楼腰"）。
6. **Inspector 卡 ≠ 面数高** —— 看材质槽数。单 Renderer 槽数 >200 就该拆。
7. **`AssetDatabase.ForceSynchronousImport`** 拆完必须调，否则网格资产落盘滞后、重开场景丢引用。
8. **`Meshes/` 里 24 个 `.asset` 是网格本体（262 MB）**，删 FBX 前先确认它们不引用外部数据。

---

## 5. 待办 / 待拍板

**P0 — 只能由你（用户）拍板**
1. **路面怎么接场段？** 三个方向：
   - A：把城市当**独立支线**（跟桥一样做 additive 场景 + streamer），主赛道不打断 —— 改动最小，但"城市赛段"变成可选支线。
   - B：**改山体白模**，在入口段侧向开一个城市出口 + 在城市端接一段连接路 —— 工作量最大，但真成一段赛程。
   - C：**只做视觉背景**，车不上城市路 —— 最快，城市纯当景。
2. **要不要按栋编辑？** 需要重新导 FBX（**不 join**：154 栋楼独立 + 零碎合并成"杂项"），方案 B。

**P0 — VR 实机**
3. 戴头显跑一圈：右眼背景 / 头显内声音 / 方向盘线性度 / HUD 可见性。
4. **166 万面 / 1,151 draw call 上 Quest 2 必炸** —— 要 decimate + 贴图集（318 张贴图打图集）。

**P1 — 技术债**
5. **资产体积 560 MB**：`CityStreet_Wide.fbx` 55 MB + `Meshes/` 262 MB + `CityStreet_Wide.fbm/` 244 MB。其中约 **36 MB 切线数据**对无正常贴图的材质无用，可删重导。
6. **`Docs/Preview_20261204_CityStreet/` 占 1.6 GB** —— 全是过程截图，你要不要清？
7. **`Docs/Preview_20261207_Cut/`** 8.6 MB（拆栋试验截图 + `cut.bin`），未清。

**P2 — 视觉**
8. 城市去灰蓝（改 Unlit/去 metcap）、夜景灯光、路缘石与车道线。

---

## 6. 脚本索引（都在 `.workbuddy/`，`/d/python/python.exe` 或 Unity MCP 跑）

| 用途 | 脚本 |
|---|---|
| GLB 看规模 | `_glbinfo.py` / `_glbinfo2.py` |
| **glTF 层切片** | `_glb_slice.py <in> <out> <axis 0/1/2> <v0> <v1> [scale=100] [center|bbox] [keepRegex]` |
| Blender 导 FBX | `_city_pilot2.py`（env `CITY_GLB` / `CITY_FBX`） |
| **Unity 按材质拆分** | `_city_split.cs`（★ 24 组的来源） |
| 建地台四件 | `_city_import_group.cs` |
| 补 `_BaseMap` | `_city_fixmat.cs` / `_city_fixmat3.cs` + `_city_mat2tex_wide.json` |
| 单栋抽取 | `_city_cut.py` + `_city_cut_build.cs`（已弃用但可复用） |
| 性能/选中代价 | `_perf_probe.cs` / `_pick_cost.cs` / `_frame_probe.cs` |
| 包围盒/面数 | `_group_bounds.cs` / `_tri_count.cs` / `_city_frame.cs` |
| 场景状态 | `_scene_state.cs`（dirty 标记等） |
| 音频切设备 | `_setaudiodev.py "耳机 (Realtek"` / `--restore` |
| 音频插拔监听 | `_audiowatch.py` |

Unity MCP：`codely.exe serve unity-mcp --http --http-port 8765 --unity-project-path D:/Unity/vr_racing`
→ 会话里没注册工具时走 `.workbuddy/_mcpcli.py` / `_mcpcall.py <tool> '<json>'` / `_run_cs.py <file.cs>`。

---

## 7. 红线（复述，不商量）

- 车辆物理/代码、`S34_Race.prefab`、输入、FFB、`RacingSettings.asset`、HUD、相机 rig、`Track_2500_Greybox` 整体 **只读**（接缝局部 override 例外）。要动先问。
- **不要跑 `RacingTestSceneBuilder.cs`。**
- **Play 后一片灰白** = 主场景 RenderSettings 被桥场景氛围污染。处理：`OpenScene` 重载，**绝不保存**。
- 凡进画面的 shader 必须有 SPSI 三件套 + `multi_compile_instancing`（模板照 `TrackSurface.shader`）。
