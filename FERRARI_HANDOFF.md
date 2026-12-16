# 法拉利 812 嫁接 S34 — 接力棒

> 创建时间：2026-12-15
> 状态：Editor 脚本已就绪，待在 Unity 里执行菜单 + 验证
> 上次进度：方向盘 mesh 已切出 (7371 tris)，但方向盘/碰撞体/坐姿/AI 车均未替换

---

## 一、任务背景

法拉利 812 已导入 (`Assets/_Import/Ferrari812/Ferrari812_Race.prefab`)，是 **"S34 骨架 + 法拉利视觉 mesh"** 的半嫁接状态。UVCP 车辆控制已挂好，视觉 mesh 也齐了，但以下 5 件事没做：

| # | 问题 | 原因 |
|---|------|------|
| 1 | 座舱视角看不到方向盘 | 法拉利方向盘 mesh 还合在 `interior_car` 里没切；CarController.SteerWheel 还指向 S34 的 `G34_SteerWheel` |
| 2 | 仪表盘没有指针 | 仪表盘盘面没从 interior 切出；没接 DashboardInsideCar |
| 3 | AI 车还是白色 S34 | 场景里 3 辆 AI 车没换法拉利 |
| 4 | 碰撞体还是 S34 的 21 个 MeshCollider | 套在更长更矮的法拉利车身上，撞墙判定会怪 |
| 5 | 坐姿偏前偏高 | FirstPerson_CameraPos 还是 S34 的 `(0.408, 1.082, -0.184)`，需改成法拉利左驾偏低位置 |

## 二、已完成

### FerrariInteriorSurgery.cs — Editor 工具脚本
**位置**: `Assets/_Game/Editor/FerrariInteriorSurgery.cs` ✅ 已编译通过

菜单：
| 菜单项 | 做什么 |
|--------|--------|
| `VR Racing/Ferrari Extract Wheel+Dash` | 从 interior_car 按位置区域切出方向盘/仪表盘/座椅 mesh，存到 `Assets/_Game/Vehicles/Ferrari812/Extracted/` |
| `VR Racing/Ferrari Apply SteeringWheel To Prefab` | ①删 G34_SteerWheel ②建新方向盘 GameObject 挂新 mesh ③调 FirstPerson_CameraPos 到 (-0.30, 1.10, -0.10) ④反射设置 CarController.SteerWheel |
| `VR Racing/Ferrari Delete S34 Colliders` | 删掉 prefab 里所有名字含 "G34" 或 "S34" 的 Collider GameObject |
| `VR Racing/Ferrari Measure Seat` | 估算法拉利驾驶座位置并打印 |

### 切出的 mesh
**路径**: `Assets/_Game/Vehicles/Ferrari812/Extracted/`

| 文件 | 数据 | 备注 |
|------|------|------|
| `Ferrari_SteeringWheel.asset` | 7371v/7371t c=(-0.17,0.79,0.08) s=(0.86,0.30,0.46) | ⚠️ x=0.86 偏胖，可能吸了车门饰板碎片 |
| `Ferrari_Dashboard.asset` | 1691v/1892t c=(0.05,1.01,0.13) s=(1.36,0.33,0.53) | 可能混了挡风玻璃饰板 |
| `Ferrari_Seats.asset` | 4312v/4210t c=(0.04,0.47,-0.12) s=(1.45,0.54,1.58) | 座椅位置合理 |

### 切出原理
interior_car mesh 在 Blender 里是碎片状态（4829 个 loose parts），Union-Find 不可用。改用**坐标区域筛选**：
- **方向盘 zone**: x -0.55~0.00, y 0.65~0.95, z -0.25~0.20, size.x/y < 0.60
- **仪表盘 zone**: y 0.88~1.18, z -0.30~0.40, |x| < 0.90, size.y < 0.35

## 三、硬约束（绝对不能碰）

- **UVCP 车辆控制不许动**：CarController / Rigidbody / WheelCollider / 输入适配器 / FFB 等脚本代码和 prefab 参数全部保持原样
- 只能在场景侧接线、在 Editor 里操作 GameObject 层级和 Transform

## 四、下一步操作清单

### Step 1: 验证切出的 mesh
Unity 里打开 `Assets/_Game/Vehicles/Ferrari812/Extracted/`：
- 点 `Ferrari_SteeringWheel.asset` → Inspector 下方 Preview 窗口 → 旋转看是不是真的方向盘
- 如果是乱碎片 → 调区域阈值（isWheelZone / isDashZone 的 bounds），重跑 Extract
- 如果还可以 → 继续

### Step 2: 应用方向盘到 prefab
菜单：`VR Racing → Ferrari → Apply SteeringWheel To Prefab`
Console 会打印删了什么、加了什么。**贴 Console 输出**。

### Step 3: 删 S34 碰撞体
菜单：`VR Racing → Ferrari → Delete S34 Colliders`
删完后**需手动加新碰撞体** —— 用 6~10 个 BoxCollider 拼出车壳轮廓（未自动化）。

### Step 4: 进场景验证
打开 `Assets/Scenes/RaceTest_NewTrack_2500.unity`：
- 法拉利 prefab 拖进场景（或替换现有车辆）
- Play 看驾驶舱视角和方向盘位置
- 不对就手动调 Transform

### Step 5: 处理 AI 车（没写脚本）
场景里 3 辆 S34 AI 车需手动换成法拉利 prefab。

### Step 6: 仪表盘指针（待后续）
盘面切出后需接 `DashboardInsideCar`（UVC 自带）。还没开始。

## 五、MCP 连接（已放弃）

CoplayDev/unity-mcp v10.0.0 在 Package Manager Add from git URL 时报错，用户放弃。手动工作流可行。

## 六、关键路径

| 资产 | 路径 |
|------|------|
| 法拉利 prefab | `Assets/_Import/Ferrari812/Ferrari812_Race.prefab` |
| interior 原始 mesh | `Assets/_Import/Ferrari812/Parts/interior_car.asset` |
| 切出的 mesh 输出 | `Assets/_Game/Vehicles/Ferrari812/Extracted/` |
| Editor 工具脚本 | `Assets/_Game/Editor/FerrariInteriorSurgery.cs` |
| 主场景 | `Assets/Scenes/RaceTest_NewTrack_2500.unity` |

---

## 七、2026-12-15 更新：步骤 1~4 已完成（另一会话接手）

> 上面"下一步操作清单"里的 Step 1~5 已由后续会话完成，**不要再去点 `FerrariInteriorSurgery.cs` 的菜单**（它的切件是错的，Apply 也未执行）。

- **方向盘**：真方向盘 = `interior_car` 里按位置焊接后两个连通块（3166t 盘辐 + 768t 轮圈），不是之前切出的 120v 细条。
  已生成 `Assets/_Game/Vehicles/Ferrari812/Extracted/Fer_SteerWheel.asset`（3934t，pivot 在圆心，tiltX=17.09°）
  和 `Fer_Interior_NoWheel.asset`（已从内饰扣掉方向盘，27523t）。
  prefab 里新增 `Fer_Visual/Fer_SteerWheel`，`CarController.SteerWheel` 已指向它；旧 `G34_SteerWheel` 只禁了渲染体。
- **碰撞**：17 个 `G34_*` MeshCollider 只禁用（对象保留），根级新增 `Fer_Colliders/B0_Rear..B6_Nose` 7 个 BoxCollider，按 body 切片贴轮廓。
- **AI 车**：`AI Car 1..3` 已整体替换为法拉利 prefab 实例（inactive，root 仅 Rigidbody/CarController/CarLighting/VehicleDamageController/RaceAIControl），实测 CityRaceStarter 能正常发车跑通。
- **坐姿**：`FirstPerson_CameraPos` localPosition = `(-0.38, 1.00, -0.80)`，`Player Target` = `(0,0,0)`。
- **仪表**：仍为 S34 `Dashboard_NewCar`（指针），未改；这是唯一剩下的项。
- 当前 md5：场景 `94e6c84a`，prefab `7e012e2f`；备份 `Docs/Backup_20261215_FerrariFinish/`。

---

## 八、2026-12-15 补修：座舱抖动白片 + 驾驶视角

**现象**：第一人称左窗/后视镜处出现白蓝色片状物并持续抖动，遮挡左后视镜与路面。

**定位**：逐渲染体排除截图（`screenshots/elim/`）确认来源是 `Fer_Visual/logo_car` 的 **submesh 3（M_Chrome）**。`Assets/_Import/Ferrari812/Parts/logo_car.asset` 的 sub3 共 2432 tris，全部是挡风玻璃左右角的微型镀铬徽标（中心 x≈±0.42、y≈1.02、z≈−0.76）。原相机锚点 (−0.38,1.00,−0.80) 距左徽标仅约 5 cm，近距离渲染 + TAA 放大成剧烈抖动的白片。

**已做**：
1. 清空 `logo_car.asset` 的 submesh 3：`SetTriangles(new int[0], 3)`，7296 → 0 indices（两枚微型徽标被移除，车身其余贴标保留）。`AssetDatabase.SaveAssets()` + `ForceUpdate` 重导入。
2. prefab 与场景中 4 辆车的 `FirstPerson_CameraPos` 由 (−0.38,1.00,−0.80) 改为 **(−0.38,1.08,−0.60)**：抬高 8 cm、前移 20 cm。路面可见范围明显增大，方向盘仍完整可见。

**验证**：修复后重渲染 `screenshots/elim/00_baseline.png`，白片消失、左后视镜恢复正常；`logo_sub3_0.png` 与 `no_logo_car.png` 逐字节相同。

**状态**：mesh md5 `8200a2c7`，prefab md5 `c421a308`，场景仍 `94e6c84a`（相机锚点是 prefab 值，场景无 override）。备份：`Docs/Backup_20261215_LogoSeat/`。仪表盘指针仍未处理。
