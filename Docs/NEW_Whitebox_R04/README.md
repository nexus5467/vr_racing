# NEW · R04 ｜ 云港航线与驾驶舱

基于 R03 的 `75a4203` 制作。R04 包含独立终章、12 台车辆白模、812 控制附件和飞艇航线组件。沿用 R03 的保速传送代码，未修改原比赛场景。城市和石林继续使用 [R02 叠加层](https://github.com/nexus5467/vr_racing/tree/cef0009788389652e64058d466af88f0ec694904/Docs/NEW_Whitebox_R02)。

[试装包](NEW_R04_Whitebox.unitypackage) · [驾驶位 24 秒](NEW_R04_Driver_24s.mp4) · [保速穿门 12 秒](NEW_R04_HollowRift_12s.mp4) · [Blender 源文件](Blender) · [B 站教程筛选](Bilibili.md) · [素材署名](CREDITS.txt)

![空港群岛](Frames/Panorama.jpg)

**对照方式**　下载完整目录后，用浏览器打开 [Compare.html](Compare.html)。拖动分界线对比两轮的驾驶位、直道、全景和拉力车。页面只读取本地图片，单独下载 HTML 无法加载相邻文件。GitHub 的文件页显示源码。

## 试装

1. 通过 Git LFS 取回此分支的二进制文件。在场景副本中使用 Assets → Import Package → Custom Package 导入试装包。新资产都在 `Assets/NEW_R04/`。原项目基于团结引擎 2022.3.62t16，本包在 2022.3.62t20 与 URP 下制作、回读和检查。
2. 使用 `Assets/Scenes/RaceTest_NewTrack_2500.unity` 的副本作为活动场景。停用已有的 R02、R03 终章与海底传送门，以及更早期的重复 DawnRun 路面。保留原城市门 `HollowRift_VFX`。
3. 打开 **Tools → VR Racing → NEW R04**，选择 **1 - Place finale after ocean** 放置路线。如需保速穿越，再选择 **2 - Reuse original HollowRift with road speed**。两个操作可以分别撤销，不会自动保存场景。
4. 门使用同场景传送。保留黑屏时沿路面运动的速率，把车头和速度对准出口，清除自旋、侧滑方向和垂直速度。出口设在终章里程 96 米。使用 main 上的旧工程时，仅导入美术包不含保速开关，需另取[原门两处脚本更改](https://github.com/nexus5467/vr_racing/commit/3c5103dee69c40c01d780c651c47c2a8143a84c9)。本分支已包含这些更改。
5. `NEW_R04_Car_*` 保留车身、四轮、`DriverEye` 和 `Steering_Wheel`。附件 `NEW_R04_F812_AddOn` 沿用 R03 的拨片和按钮，单独挂到原 `Fer_SteerWheel` 下，位置与旋转归零、缩放为 1。未重做原 812 的整套座舱。

## 空港与飞行路线

| 直道视野 | 货运码头 |
| --- | --- |
| ![驾驶位](Frames/Driver_Isles.jpg) | ![货运码头](Frames/Harbour.jpg) |
| 近景邮艇 | 断层岩拱 |
| ![邮艇](Frames/Airship.jpg) | ![天然拱洞](Frames/Shelf.jpg) |

- 保留 11 座岛、9 座连桥和 R03 的建筑区，重做 11 个独立岛体。主要断层、偏心裂口和贯通拱洞由体积场生成。原本反复放置的岩石改为少量局部装饰。岛体和台地都有远景替代网格。
- 空港增加连续栈桥、轨道货车、行李、木箱、木桶、系泊桅杆和泊位。邮艇主体、尾翼、吊舱与发动机为本轮原创。可单独打开 [邮艇模型](Blender/NEW_R04_Mailship.blend)。
- 三艘飞艇由 [R04CloudRoute](Source/R04CloudRoute.cs) 驱动，另有一艘靠泊。可在预制体上修改半径、周期和上下浮动，或停用组件。航线相对终章本地原点移动，只有装饰功能，不参与赛车物理。Blender 终章包含对应的 64 秒关键帧，较短的两条航线在时间轴末端不会同时回到起点。
- 按三条路线各采样 720 个位置，对每艘飞艇使用包住整船的球体，抽查与固定高模表面的距离，并比较各路线采样位置组合。[航线记录](Reports/air_routes.json)中最小固定景物间距约 44 米，艇间约 70 米。更改航线或岛位后需重新检查。
- 驾驶视频从平面里程 3,478 米开始，以 40 m/s 连续取样 24 秒。夜空及临时灯光来自预览工程，导入包不替换原场景照明。预览模拟了驾驶眼位和飞艇路径，未接入玩家控制。

## 驾驶舱

| 经典车菱格软包 | 拉力车分段靠垫 |
| --- | --- |
| ![菱格](Frames/Trim_Car_ClassicV8Fastback.jpg) | ![座椅](Frames/Trim_Car_RallyHatchback.jpg) |
| 跑车靠背 | 驾驶侧车门 |
| ![跑车](Frames/Trim_Car_Hypercar.jpg) | ![车门](Frames/Door.jpg) |

在 [12 台车](Blender/Cars) 的原始座椅表面测量靠背、坐垫和头枕。按车型加入菱格、横向分段或人字形起伏、嵌边、针脚、安全带导向件、锁舌、扣座、车门拉手和储物槽。靠近车辆才显示新增细节。饰件、按钮和仪表为静态美术几何，未绑定遥测、车门铰链、约束系统或选车控制。

## 几何与性能

| 测量项 | R03 | R04 |
| --- | ---: | ---: |
| 终章全部高模三角面 | 2,756,739 | 1,456,242 |
| 终章网格实例 | 429 | 166 |
| 终章双级 LOD 组数 | 18 | 44 |
| 拉力车全部高模三角面 | 183,848 | 214,128 |
| 六机位合并耗时中位数 | 1.4005 ms | 1.3196 ms |
| 六机位合并耗时第 95 百分位 | 3.4981 ms | 3.2415 ms |

测试在 RTX 4060 Laptop、D3D11、URP、1600 × 900、4× MSAA、垂直视场 72°、单方向光且关闭阴影的编辑器中完成。每次包含一辆拉力车和一套终章。取 6 个固定机位，第一轮 R03/R04/R04/R03，第二轮倒序机位并反转版本顺序。每组预热 8 次，再记录 18 次，合计每版 432 次。测量对象为手动调用 Camera.Render 和单像素同步回读的总时间。视锥及 LOD 数值是按包围盒估算的赛道几何，未计车辆。不能从这些耗时推导真实 VR 帧率。

**仍需关注**　3,904 米处 R04 的第 95 百分位由 1.5346 ms 增到 1.7088 ms，2,240 和 3,780 米处也有小幅增加。两轮较慢样本的波动明显。需在实际头显、完整海底与玩家车辆控制器同时运行时复测，重点看转头和接近浮岛的瞬间。

[对比汇总](Reports/comparison.csv) · [第一次样本](Reports/render_samples.csv) · [第二次样本](Reports/render_repeat.csv) · [几何清单](Reports/inventory.csv) · [测试方法源码](Source/R04Bench.cs)

## 回归检查

- [引擎回读](Reports/tuanjie.txt) 覆盖 14 个预制体、354 个网格渲染器引用、44 组双级 LOD、三条航线的半圈位移及闭合、碰撞层、门落点和停车台。
- [驾驶位](Reports/driver_eye.csv) 采用 64 毫米瞳距和基准、±60 毫米三档眼高。12 台车 36 组双眼前方通视，左右 15° 内逐度的通视数量和 R03 相同。原车型局部遮挡仍在，812 不在此次范围内。
- [路线](Reports/route_checks.json) 每隔 2 米，沿中线及左右 5、9 米共 11,245 点检查路面和上方 4 米内的受测障碍。未发现漏面或景物侵入。停车台另有 504 点碰撞复核。
- [保速测试](Reports/gate_playmode.csv) 复跑 11 个工况。[穿门录像](NEW_R04_HollowRift_12s.mp4) 和 [360 帧记录](Reports/gate_movie.csv) 分别覆盖 120、240 km/h。使用原裂隙核心和遮罩、测试直道、无重力匀速刚体，未加载完整比赛、原海底粒子及 XR 依赖。
- 车辆底模来自 [vinish.dev](https://vinish.dev/free-3d-models/sports-cars/)，分发请保留 [CC BY 4.0 署名及改动说明](CREDITS.txt)。码头、货物和局部岩壁等选用 [Poly Haven CC0](https://polyhaven.com/license)，具体见 [来源清单](Reports/sources.json)。本轮仍是白模，尚未进行最终 PBR 贴图、体积雾、光追和 UE 导入。
