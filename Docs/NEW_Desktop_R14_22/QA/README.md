# NEW R14.22 复测指南

测试均为脚本驾驶。120 Hz 固定物理步与录屏帧率、性能回放帧率是三个不同的量。游戏本体和测试资料分开交付。测试脚本只应放入工程的独立副本，避免将探针编入正常发行包。

## 直接核对归档

在本目录使用 Python 3。前三项使用标准库，最后一项可选，需要 Playwright 和 Chrome。

~~~text
python power162.py
python performance162.py --complete
python web162.py .. --embed-only
python web162.py ..
~~~

- StockTorque.csv.gz 为 32f13c08 基线。RaceTorque.csv.gz、fixed.csv.gz 和 pace.csv.gz 来自定稿的 Verified162，分别为传动记录、玩家物理步和对手轨迹抽样。后者不用于直接计算同飞秒数。Power162.txt 是传动开发时的另一次检查，表格采用定稿复测。Races.csv 中 lane0 至 lane2 依次为三名对手的选择，-1、0、1 分别为左、中、右。P 为过线名次，split 为与第一名的秒差。fall 组在复位检查结束时终止。
- Reports/Film.csv 的 sequence 为 0 至 3，对应四段各 420 帧。air 和 rival_air 是玩家与任一对手腾空标记。飞跃实录和 110 组测试的渲染步长不同，以各自记录为准。
- 五轮桌面性能记录在 PerformanceRaw。性能数据、车辆动力和试车页可以离线重建。Source 子目录另有车队、港区与计时分析的验证脚本。
- web162.py 的完整检查覆盖 15 张原图、两张动力图、12 种车型、15 种窗口宽度和四处视频跳转。FrameViewer.html 可导入游戏 F9 记录，格式见 FrameViewer.md。

## 编辑器复跑

团结引擎 2022.3.62t20，Windows x64、D3D11。在工程同级建 VRwork/R14，留出录屏空间。将 R162Check.cs.txt 复制为 Assets/Editor/R162Check.cs，以下每次只选择一份脚本复制为 Assets/R162Runner.cs。重新导入后用 -batchmode -force-d3d11 -executeMethod R162Check.Walk 启动，另传工程和日志路径。脚本运行完成后自行退出。

| 脚本 | 运行对象 | 核对项 |
| --- | --- | --- |
| Stock.cs.txt | 32f13c08 | 旧传动匹配试跳 |
| Verified.cs.txt | 本轮 | 110 组、抓地、复位、队形与终点顺序 |
| CityQA.cs.txt | 本轮 | 原城市三车自动驾驶、休眠恢复、完成状态 |
| Race.cs.txt | 本轮 | 1440×810 画面与引擎双声道输出 |

录制后把 film162.py 放入上述 VRwork/R14，确保工程同级的 VR_Art/R14_22_NEW 目录已建立。在 VRwork/R14 使用 PyAV 和 NumPy 运行 `python film162.py Race162`。原始帧和浮点声音不随本包重复归档，须先录制。片段各自对齐到 14 秒，片头片尾做短淡入淡出，统一增益。未以视频生成器替代驾驶画面。

展厅回归另用 R147Check.cs 与 EntryTemplate.cs.txt。替换 __ID__ 为 0、5 或 10，__RUN__ 为 XR162_0、XR162_5 或 XR162_10，__FILM__ 为 false，保存为 Assets/R147Runner.cs。编辑器入口为 R147Check.Walk。使用空白测试工程副本的 Library/R156ProfileQA，保持与玩家改装档隔离。这里验证模拟输入、头姿、车库到发车的状态保持和组件数量，不能评估双眼舒适度。

## 独立客户端回放

将 R162Probe.cs.txt 放到 Assets/R162Probe.cs，将 R162Builder.cs.txt 放到 Assets/Editor/R162Builder.cs 并将 PC_NAME 换成运行目录名，使用 -executeMethod R162Builder.Make -quit 构建三场景测量版。将 routeL.csv 放入可写的记录目录。旧版使用 OriginalProbe.cs.txt，另存为 Assets/R161Probe.cs。首轮优化使用 TestProbe.cs.txt，另存为 Assets/R162Probe.cs。需要细分诊断时才加入 R162Timings.cs.txt 并传 -r162detail。保留计时探针的运行不计入普通两轮对照。

~~~text
Perf.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -force-d3d11 -r160probe "D:\Samples" Final162_1 1 -logFile "D:\Samples\Final162_1.log"
~~~

第二轮改为 Final162_2。支路功能验证改用 Trip162Left 0、Trip162Right 2，都是从城市开到终章的回放，后者另存仪表与场景截图。测试车根据路径前视与车速发送转向、油门和刹车输入。每个渲染帧模拟 0.05 秒，关闭垂直同步。报告以预热后相邻采样间隔为准。右路抓图和模拟头姿与计时对照分开。移除探针后如遇上次导入缓存仍引用临时脚本，重新导入并再次编译，检查最终构建日志。正式发行通过 VRRacing.EditorTools.BuildTools.BuildWindowsPlayer 构建四场景，移除上述探针并从展厅启动。
