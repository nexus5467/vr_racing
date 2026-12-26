# NEW R14.24 · 复核与采集说明

## 建议先看

- 打开上一级的 Review.html 查看分段成绩、三档对照、十五张截图和可跳转实录。想比较自己电脑的帧时间可使用 FrameViewer.html，操作见 FrameViewer.md。
- Reports/Race.csv 来自 Ship164Easy、Ship164_1 和 Ship164Pro 三次独立回放。每个 t 列为单段秒数。Ship164_2 和 Ship164_3 用于标准档复测。主路线轨迹为 Reports/Track0.csv 至 Track2.csv，另外两次分路测试的压缩轨迹位于本目录。
- Reports/Parking.csv 记录十二台车的第二轮辅助入库，Parking.csv.gz 为逐步采样。Reports/Manual.txt 与 Manual.csv 记录另一轮无辅助测试。脚本通过 Input System 发送虚拟键盘状态，完成刹停、P 键展示和退出，再调用游戏的返回方法，测试重新进入展厅后按 Enter 选车并用 W 发车。未测试真人操作和所有手柄组合。
- 三组 XR164 日志为模拟追踪和输入状态。含十二次切换的一组还检查车辆配置继承、单套相机与音频。脚本切换 XR 布局，无法代替真机光学和跟踪验证。Windows.txt 为正式构建和独立启动时的检查。

## 在资料副本中复算

在本目录执行以下命令。需要 Python 3 和 NumPy。最后一条命令使用已保存的截图、结果和视频引用生成页面。如需浏览器检查，安装 Playwright 与可用的 Chrome 后去掉 --embed-only。

```sh
python performance164.py --complete
python ../Source/Course/build.py ../Source/Course check.bytes
python ../Source/Drivers/verify.py check.bytes ../Reports/Track0.csv ../Reports/Track1.csv ../Reports/Track2.csv Trip164ParkRight.csv.gz Trip164AltParkLeft.csv.gz
python web164.py .. --embed-only
```

计时器的单元测试和车库复建另见 Source/Race 与 Source/Finish。工程内测试探针仅供核对采样和控制方法，未打进 Windows 正式程序。不同探针沿用同名入口，不应同时放入工程。测试模式隔离成绩，避免覆盖玩家纪录。

## 性能与录像

桌面采样使用同路线、相同驾驶位和画质。PerformanceRaw 包含上一版三次、开发版两次和正式候选版三次运行的数据。回放按固定模拟步长推进，报告统计实际帧间隔。盘山与山口的优化涉及分帧扫描、分批设置路侧细节、天空材质衔接及桥梁远近模型的提前准备。桥头局部回退保留在表内。

Tour.cs.txt 与 film164.py 是一次独立拍摄所用的采集和编码脚本。原始 2160 帧及音频缓存留在采集工作区，资料包提供成片、关键帧、Reports/Tour.csv 和采集摘要。按每秒 30 帧、48 kHz 立体声编码。请用分段采集表核对片中时间，剪辑跨越未收录的路段。片中的跟车与侧拍由测试工具控制，实际 VR 比赛保持驾驶位。
