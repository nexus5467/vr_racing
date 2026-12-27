# NEW R14.29 · 测试说明

本轮在原团结工程中迭代。外部脚本、构建与交付均保存在 E 盘。项目规则按正式版本保留三个交付包系列。必要的基准数据、回放脚本和验证结果独立保存，不依赖旧测试可执行程序。

## 离线复核

使用 Python 3.11。先用根目录 SHA256SUMS.txt 按字节核验，再在评审包的副本上运行复算，避免覆盖交付文件。

- QA/performance169.py 读取 PerformanceRaw 的控制帧和玩家循环分项计时，重算 Reports 下的 Performance.csv、LongFrames.csv、Streaming.csv 及性能报告。
- QA/web169.py 从原始汇总重新生成离线评审。加 --check 参数用 Playwright 与 Chrome 校验三段视频、同步仪表、十二幅制动图、七组机位与二十种窗口宽度。普通浏览只需双击 Review.html。
- Source/Thermal/road.py 与 Source/Effects/audit.py 复算同一批 51 份路测样本。热循环台架采用受控功率，仅用于测试保护、积分、冷却与衰减。Source/Body 的几何复算须另有项目模型，按其 README 操作。
- 未附游戏大体积中间帧和浮点音频，video169.py 用于重录后复现。每片 360 帧，edit.csv 与压缩 heat.csv 按同一个 tick 关联。声压、轮胎受力与显示帧率不能从画面中反推。

## 回放方法

使用团结 2022.3.62t20，Windows Mono，D3D11。复制 QA 的 R162Probe.cs.txt、R162Timings.cs.txt、R162Builder.cs.txt，去掉最后的 .txt，依次置于测试工程的 Assets、Assets/NEW_R10/Runtime、Assets/Editor。编辑器执行 R162Builder.Make。环境变量 VR168_DIR 指向本轮独立工作目录，BenchFinish 为测试输出名，DATA_DIR 指向工作目录内的 VRwork/R14，在此解压 routeL.csv.gz 与 right.csv.gz。示例命令如下。

```
Perf.exe -batchmode -force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -r160probe "DATA_DIR" Run169SkidFlickCar09 1 -r167car 9 -logFile "DATA_DIR/Run169SkidFlickCar09.log"
```

- 车型参数从 0 到 11。Old169Skid 为 R14.28 的基线版本。Run169Skid 含 Power、Coast、Keys、Flick。前两项在 0.15 秒分别给满油或松油，0.45 秒收手刹。Keys 以满舵脉冲模拟键盘。Flick 额外在约 0.35 至 0.85 秒保持手刹并反向输入。前三个弯在里程 50、116、233 米附近触发，326 米附近结束。偏移是相对参考线的距离，并不代表距离路缘的净空。之前卡墙、离地和未成功换向的预试不计作通过。
- Heat169BrakeCar00、09、11 在大桥上做七次加速和重刹，记录 117.5 秒，每 50 ms 写一组四轮数据。Glow、Grip 和 Fade 是归一化参数。道路记录未达到刹车盘红热阈值。PG86 的 174°C 是配置的模型保护上限。
- Ship169 开头的专项用例以及 Full169 逐车全程均启动入库流程。C# 测试程序自动核对三秒发车、两次传送、分岔及飞跃、榜单、冲线锁定与停车。普通功能测试并发执行，耗时不作为帧率成绩。Perf169 开头的性能回放额外使用 -r162detail，独立逐场运行。
- 造型和动态画面由脚本控制车辆和观察相机。City 车外跟拍与驾驶位摄像机的视差不同。渲染程序后续对烟雾交地处做了渐隐优化，最终录像和性能测试使用更新后版本，四轮计算与全部操控输入一致。首版理论和快速调校试验不替代正式回归。
- 展厅使用 R147Check.Walk 和 EntryTemplate，设置 VR168_WORK 指向回放目录。0、9、11 号车模拟入座、选装和发车。相关测试只覆盖软件模拟，不安装或调试 OpenXR。编译与运行分别检查。探针退出后重新刷新并构建，正式版使用 VR_RACING_BUILD_DIR 指定独立绝对路径。首轮增量编译仍有过期探针引用，重建后最终日志无编译和着色器报错。保留旧工程默认菜单行为。
