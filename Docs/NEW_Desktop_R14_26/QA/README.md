# NEW R14.26 · 怎样核对结果

所有测试使用团结 2022.3.62t20。归档保存测试代码与实测记录，正式 Windows 程序不包含这些入口。比赛、画面采集与性能测试各自独立。输入由测试程序提供，车辆由游戏控制器驱动。没有通过传送到其他车身上来制造碰撞。

## 测试类型

- ShipRun166 为 Windows 测试程序的 16 场回归。用 812，从城市跑到云港停妥。主线沿用同一控制策略，启动时选择难度、车数和对抗。默认走主桥，Right 走右侧跳台，AltParkLeft 走海底右侧接高架。标准及激烈的对抗测试使用桌面 Standard，SoftPark 另测舒适保护。每 50 ms 的模拟时间更新驾驶目标，约 5 Hz 记录位置和速度。无画面测试中的零镜面数不作为性能依据。
- 轻松、标准与挑战的八车标准对抗轨迹依次保存在 Reports/Track0.csv、Track1.csv、Track2.csv。其余十三条存放在本目录同名的压缩轨迹中。Reports/Impacts.csv 与十六份摘要按相同测试取值。sides、rears 与 rubs 是玩家受到的侧撞、追尾和轻擦判定，carhits 另记 AI 互碰，slides 与 recoveries 记录 AI 失稳及回正。peak 是玩家单次累计速度变化的峰值，单位 m/s。sparks、smoke 是发射粒子数，scuffs 为写入划痕槽次数，sounds 为触发声源次数。它们不表示同时存活的数量。
- 两次以 Film 命名的测试额外采集 20 Hz 跟车录像与 48 kHz 立体声。时间表见 Reports 下的两份 _take.csv。CrossOuterRear 逐渐进入相邻车辆的通道，随后回正，OuterSide 则在左车道与前车并排后靠近。最终各截取九秒。两镜均为游戏内事件，不使用后期碰撞特效。
- Tour166 是八车激烈档的独立 30 Hz 录制。取十二段各六秒，跟车和侧拍只为记录画面。主片录制早于两处极端贴靠的最后限位调整。最终的两段大桥专项及十六场回归另用修正后的控制器。原始帧和混音缓存留在采集工作区。成片及逐帧数据随资料交付。
- XR166 三组头姿与控制状态检查覆盖选车、改装、入座、单次长按和车数切换。XRWild166Park 另在八车激烈档模拟开启 VR 成绩牌与接触保护，检查玩家反馈、分段计时与整场停车。此测试仍由桌面相机采集，不能代替真实的双眼渲染、手柄和舒适度验收。模拟的车体保护不会把桌面展示相机改成真实头显相机。
- 首次后台编辑器快放 50 ms 模拟步长时，车辆进入海底前场景还未准备好，记录保留在 Reports/EditorFastReplay.txt。复跑使用 30 Hz 并在桥面加载期间限制测试程序墙钟推进速度。未改变正式游戏的加载逻辑。复跑中场景加载完成的帧号为 11719，进入海底在第 12567 个模拟步。十六场 Windows 回归都通过该段。极慢存储和异常倍速仍可能触发加载问题。
- Perf166 为另九场离屏渲染，强制绘制同一驾驶位与实际后视镜。各次串行启动，首批六场部分时段有编辑器或构建任务在运行。完成构建后又复测六车标准、八车激烈和八车标准各一场。该组用于辨认长帧，不能隔离所有后台负载，也不能把这些数据换算成 VR 帧率。

## 重算示例

从 QA 目录运行。需要 Python 3、NumPy 和完整工程。引擎安装、网格复建与可选浏览器依赖见各模块说明。

```sh
python performance166.py
python ../Source/Drivers/verify.py "<工程>/Assets/NEW_R10/Resources/R164Line.bytes" ../Reports/Track0.csv ../Reports/Track1.csv ../Reports/Track2.csv
python ../Source/Drivers/hulls.py "<工程>/Assets/NEW_R10/Resources" ShipRun166WildOuterRearPark_track.csv.gz ShipRun166WildSidePark_track.csv.gz
python ../Source/Race/verify.py "<编辑器>/Editor/Data"
python ../Source/Models/verify.py "<工程>/Assets"
python web166.py .. --embed-only
```

构建测试脚本依赖完整工程。R162Check 负责进入指定场景，Tour 和 XRFull 是两个分别替换 R162Runner 的脚本，EntryTemplate 配合 R147Check 使用。不要把不同入口同时放进正式工程。独立测试程序需要上一轮全程路线导出的 routeL.csv 和 right.csv，可从 NEW_Desktop_R14_24 的 Source/Course 取得。
