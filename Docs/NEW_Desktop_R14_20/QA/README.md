# NEW R14.20 · 验证方法

## 桌面实机和采样

使用团结引擎 2022.3.62t20。Windows 性能程序以比赛为起始场景，另含桥与海底。发布的四场景游戏从展厅开始，移除了临时测试脚本。两套程序使用相同工程画面资产。

1. 在单独的测试工作副本中启用 Player Settings 的 Frame Timing Stats。旧版使用基线 89e2771a 和 OldProbe.cs.txt，新版使用 R160Probe.cs.txt。把对应文件复制为 Assets/R160Probe.cs。探针仅在独立版和指定命令行参数下运行。
2. R160Builder.cs.txt 中 PC_NAME 是构建目录名，在两份副本中分别换成 PCBefore160 和 PCAfter160。作为 Assets/Editor/R160Builder.cs，以 R160Builder.Make 构建测试程序。将 routeL.csv 放入可写的采样目录中。
3. 正常打开窗口，保持游戏可见。示例命令为 `Perf.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -force-d3d11 -r160probe "D:\Samples" BalancedReal160 1 -logFile "D:\Samples\BalancedReal160.log"`。隐藏窗口或无图形模式可能跳过渲染。没有镜面更新、没有有效 GPU 计时的试跑不计入本报告。
4. 旧版 BeforeReal160 和 WarmOld160 均用 1，新版依次用 BalancedReal160 1、EconomyReal160 0、HighReal160 2 和 WarmNew160 1。正常完赛日志需包含 ROUND BENCH done=True。无保存切档，垂直同步关闭，固定物理回放步长只用来对齐进度。各进程中的相邻采样真实间隔独立计量。
5. 本目录运行 `python perf160.py --complete` 重新计算四组汇总。另运行 `python paired160.py` 复算均衡档再次启动的记录。前一个脚本仅依赖标准库，后一个脚本需要 NumPy。运行 `python optics160.py` 需 NumPy 和 Pillow，用于从 Road 中固定区域复核亮度变化。
6. `python web160.py .. --embed-only` 将当前性能 CSV 嵌入离线页面。去掉 --embed-only 会以 Playwright 和本地 Chrome 做完整检查。手工验证头显帧间隔的方法见 FrameViewer.md。

## 编辑器复核

在测试工作副本放入 Assets/Editor/R160Check.cs 和一个 Assets/R160Runner.cs。后者依次选择 Before.cs.txt、Drive.cs.txt 或 Beam.cs.txt，不同时安装。用 R160Check.Walk 进 Play 模式，QA 输出放在工程上级目录 VRwork/R14。旧版与新版的 routeL.csv 相同。Before 仅保存各位置的静帧及少数电影帧。Drive 每处另取 60 帧，用 PyAV 在测试输出目录运行 `python film160.py Drive160`，将 20 段驾驶位素材以 20 fps 编码。音频按引擎立体声缓冲边界拼接、淡入淡出和统一增益，片段间有跳切。

Beam 以固定光位比较灯光，将直接日照压低至原来的 15%，并在测试期间把场景内的 AI Car 1 暂时放在前方约 8.2 米。采用精细档依次关闭、近光、远光。测试后退出播放模式。每辆车还会检查自动开灯、灯光开关、制动和切换释放。左摇杆长按用模拟 72 Hz 和 90 Hz 的时间步检查触发次数。合成时间步不提供头显性能数据。

入座回归用 R147Check.cs 搭配 EntryTemplate.cs.txt，替换 __ID__、__RUN__ 和 __FILM__ 为车辆槽号、记录名和 false。保留沙盒存档备份，分次运行 XR160_0、XR160_5 和 XR160_10。该脚本模拟头手姿态、重定位和上车状态机。完成后移出测试脚本并恢复沙盒。没有使用实体头显。
