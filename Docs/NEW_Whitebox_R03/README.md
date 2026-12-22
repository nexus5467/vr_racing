# NEW · R03 ｜ 云港群岛与保速穿门

**从 R02 的 `cef0009` 继续制作。** 这一版更新了浮空城、驾驶舱和原版传送门。没有改写原场景文件。城市和石林继续使用 [R02 的两层资产](https://github.com/nexus5467/vr_racing/tree/cef0009788389652e64058d466af88f0ec694904/Docs/NEW_Whitebox_R02)，雪山及行车路线已包含在 R03 终章里。

[下载试装包](NEW_R03_Whitebox.unitypackage) · [12 秒穿门测试](NEW_R03_HollowRift_12s.mp4) · [20 秒驾驶位预览](NEW_R03_Driver_20s.mp4) · [Blender 源文件](Blender) · [12 台车与 812 附件](Blender/Cars) · [资产来源](CREDITS.txt)

![浮岛群](Frames/Panorama.jpg)

## 在项目里试装

1. 使用带 Git LFS 的 R03 分支。下载单个文件时请确认拿到完整二进制文件。本项目使用团结引擎 2022.3.62t16，此包由 2022.3.62t20 和 URP 导出并复核。
2. 打开 `Assets/Scenes/RaceTest_NewTrack_2500.unity` 的副本，在 Assets → Import Package → Custom Package 导入 `NEW_R03_Whitebox.unitypackage`。导入只写入 `Assets/NEW_R03/`，没有自动布景或保存场景的操作。
3. 在活动场景中停用已有的 `NEW_R02_Finale` 和 `NEW_R02_HollowRift_Ocean`。如果使用更早版本的 DawnRun，也要避免两层路面重叠。保留原城市门 `HollowRift_VFX` 和螺旋起点的装饰门。
4. 打开 **Tools → VR Racing → NEW R03**，先选 **1 - Place finale after ocean**，再选 **2 - Reuse original HollowRift with road speed**。两步都可单独撤销。只做第 1 步也能沿路连续行驶。
5. 若仅导入美术包，需要同时采用本分支的 [HollowRiftTeleportVR.cs](https://github.com/nexus5467/vr_racing/blob/3c5103dee69c40c01d780c651c47c2a8143a84c9/Assets/HollowRift_VFX/HollowRiftTeleportVR.cs) 和 [PortalBoxTrigger.cs](https://github.com/nexus5467/vr_racing/blob/3c5103dee69c40c01d780c651c47c2a8143a84c9/Assets/HollowRift_VFX/PortalBoxTrigger.cs) 才有保速功能。旧脚本缺少相应开关时，菜单会提示并撤回生成操作。完整本地 ZIP 另附 Source/PortalSpeed.patch，已切换到 R03 分支的工程无需重复应用。可查看[菜单源码](Source/NEW_R03_Setup.cs)。

## 原门怎样保持车速

新增的海底门复制场景中现有的 `HollowRift_VFX`，保留材质、着色器和子物体。入口在 `trunk_out` 里程 1,843.421 米，距海底终点约 32 米。出口设在终章 96 米的直路，落点高出路面 0.35 米。新门关闭测试热键和额外球形检测，只使用原来的触发盒。预演参数为前摇 0.35 秒、黑屏 0.10 秒、淡出 0.33 秒。

- `preserveRoadSpeed` 默认关闭。安装菜单只给新增的海底门打开它，既有城市门仍保留原行为。
- 发生同场景位移的那一刻，取刚体在入口路面内的速度大小，沿出口正前方写回。保留平面速率，消除侧滑方向、垂直分量和自旋。倒车穿入也会朝出口正向驶出。跨场景加载未做速度传递。
- 若连续两帧都在触发盒之外，补测两帧间的轨迹是否穿过门面。换车和超出位移阈值的跳转不参与补测。蓄力期间换车时不会把新车拖到出口。

| 入口驾驶位 | 穿过后的直道 |
| --- | --- |
| ![原版裂隙](Frames/Rift_Approach.jpg) | ![出口](Frames/Rift_Exit.jpg) |

**验证范围**　[11 个 Play Mode 工况](Reports/gate_playmode.csv)覆盖静止、60 / 150 / 300 km/h、贴边、侧滑、下落、90° 转向出口、原停车模式、门外通过、跨帧和换车。表内黑屏前速度为 -1 的行表示没有触发。另一次[逐帧录像记录](Reports/gate_movie.csv)以 30 fps 分别记录 120 和 240 km/h 两次穿门，各 6 秒。测试使用原项目的裂隙核心材质、遮罩着色器和更新后的脚本。测试车是无动力、无重力的匀速刚体，入口使用临时直路，未加载完整海底、粒子系统或赛车动力学。测试工程为车辆切换、键盘和头显接口提供了替代依赖。

## 从驾驶位区分浮岛

![夜间驾驶位](Frames/Driver_Isles.jpg)

11 座岛和 9 座连桥延续上一轮的地形结构。两座帆顶空港、三座退台山城、两座温室、两处鲸像小岛、一座观星院和一座尖塔主城形成不同的远景轮廓。观星院的位置经过拉力车左侧 A 柱遮挡检查后调整。平面里程 4,000 米处冲线，保留原 500 米缓冲段，之后新增 [73 米长的观景停车台](Frames/Overlook.jpg)。停车台有路面、侧墙和末端防护，未加入自动刹车或结算逻辑。

| 帆顶空港 | 观星院 |
| --- | --- |
| ![港区](Frames/Windport.jpg) | ![天文穹顶](Frames/Observatory.jpg) |
| 退台山城 | 穹顶温室 |
| ![层叠聚落](Frames/Terraces.jpg) | ![穹顶植物园](Frames/Garden.jpg) |

Gemini 协助筛选了公开参考。空港采用横向悬挑与分层基座，参考 [安特卫普港务大楼](https://www.zaha-hadid.com/architecture/port-house/)。退台聚落参考 [Habitat 67](https://www.safdiearchitects.com/projects/habitat-67)，穹顶群参考 [伊甸园计划](https://www.edenproject.com/about-us/architecture) 和 [格里菲斯天文台](https://griffithobservatory.org/exhibits/samuel-oschin-planetarium/)。参考建筑用于研究轮廓，各岛建筑主体为本次建模。外部构件来自 [Poly Haven 的 CC0 资源](https://polyhaven.com/license)，包括码头、起重机、门和鲸像。详细出处见 [sources.json](Reports/sources.json)。

## 车辆与近距离细节

| 回正标记、缝线与拨片 | 挡把与中控 |
| --- | --- |
| ![方向盘](Frames/Wheel_Detail.jpg) | ![中控](Frames/Shift.jpg) |
| 经典车驾驶位 | 跑车驾驶位 |
| ![经典车](Frames/Car_ClassicV8Fastback.jpg) | ![跑车](Frames/Car_Hypercar.jpg) |

- 在 `Assets/NEW_R03/Prefabs` 中使用 `NEW_R03_Car_*`。保留四轮、方向盘父节点 `Steering_Wheel` 和眼位 `DriverEye`。转向控制绑定父节点，按键和拨片跟随旋转。车身上的仪表、出风口和中控保持固定。
- 三种轮圈截面和外形适配 12 台车。不同车型采用圆形或横格出风口、实体换挡结构或旋钮等。中控曲线从终章路线采样，表盘、按键和中控暂为静态几何。模型未绑定行车控制、遥测与选车逻辑。
- 原 812 使用单独的 `NEW_R03_F812_AddOn`。在 `Ferrari812_Race` 副本中将它放到 `Fer_SteerWheel` 下，本地位置和旋转归零，缩放为 1。附件包含左右旋钮、按钮及拨片，未附原车网格。不要与 R02 拨片叠装。需在原车上核对转动间隙。
- 12 台完整车辆采用 [vinish.dev Sports Cars](https://vinish.dev/free-3d-models/sports-cars/) 的 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 模型，请保留 [作者及改动说明](CREDITS.txt)。

## 美术和技术边界

- [视野抽样](Reports/driver_eye.csv) 使用 64 毫米瞳距和眼高 ±60 毫米三档。36 组正前方都通视。±15° 范围每度取样，各车型三档眼高的通视数与 R02 相同，原车仍存在局部遮挡。检查不含 812 附件。
- [路线检查](Reports/route_checks.json) 对 2 至 4,498 米每隔 2 米检查路中、±5 和 ±9 米处，共 11,245 个路面点。未发现漏面或受测景观侵入路面以上 4 米范围。未将玻璃罩棚、护栏和标线计入景观障碍。
- [引擎检查](Reports/tuanjie.txt) 包含 14 个预制体、两层碰撞、落点、停车台 504 个路面点、末端护栏、车辆层级和模型引用。[模型统计](Reports/inventory.csv) 是未剔除时的总量，不能据此判断 VR 帧率。
- 20 秒预览按路线在两个区段各取 10 秒，夜空与照明为预览设置。白模仅包含基础明暗材质，玻璃温室和瀑布仍是几何表现。尚未验收完整赛事、头显双目、实时帧率、最终材质、照明或 UE 导入。
