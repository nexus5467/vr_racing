# NEW R14.21 · 复现和实测边界

游戏工程使用团结引擎 2022.3.62t20。临时测试代码归档为文本，正式版没有注册自动驾驶或走测入口。请在测试副本中按需启用，切勿把多个同名 R161Runner 同时放入工程。输出目录为工程同级 VRwork/R14，事先创建该目录并放入 routeL.csv。

## 白模到实装

1. 以 R161Check.cs.txt 为 Assets/Editor/R161Check.cs，Verified.cs.txt 为 Assets/R161Runner.cs。以 -batchmode -force-d3d11 -executeMethod R161Check.Walk 进入测试副本。使用真实车轮碰撞和项目原固定步长。以输入脚本寻路，分岔夹具先对正入口、落地静置，再给定一次入口初速度。之后由油门、制动、转向和游戏的底盘物理完成各段。整程走测从城市出发，无入口注速。
2. White.cs.txt、Tune.cs.txt 和 Suite.cs.txt 分别保留早期 51 组白模、38 组调校和 86 组初验的运行器。首版白模沿用原终章材质，未加新港岛和路牌。早期几何和阻尼已被最终版本替换，旧运行器仅供查阅。Source/Tracks 中有阶段汇总，White161.csv.gz 与 Verified161.csv.gz 是固定步记录。Verified 最终 86 行与 Suite 一致。
3. Vehicles.csv 的 no_wheels_s 表示连续四轮无接触的最长秒数。takeoff_z 和 landing_z 以根坐标记录离地和初次接地的位置。悬挂行程按每轮从伸长到压缩的 0–1 比例，avg_compression 是接地后 0.33 秒内的四轮平均峰值，max_corner 是单轮峰值，rebound_min 是 0.09–0.55 秒的平均最低值。settle_v 是 0.85–1.36 秒内车体世界垂速最大绝对值，包含道路坡度。lost_again 统计首次接地后四轮再次同时离地的固定步数。fall 人工将车身放到路面下，验证复位，不用该行衡量悬挂。
4. 以 Reel.cs.txt 代替 Runner 采集四段画面及原声。其日志命名 Reel161.log。将 film161.py 放在 VRwork/R14 并运行 `python film161.py Reel161`，需 NumPy、PyAV。四段各 420 帧，按音频缓冲边界裁齐或补零并短淡化，统一增益。没有修改各段内部的时间速度。画面录于最终倒车补板和输入保护微调之前，飞行动力学保持一致。
5. R147Check.cs 与 EntryTemplate.cs.txt 用于三次展厅模拟，模板替换 __ID__ 为 0、5、10，__RUN__ 为对应 XR161_编号，__FILM__ 为 false。先隔离 Library/R156ProfileQA 中的测试档，测试结束后还原。XRTEST DONE 中的 frames=0 指关闭展厅视频输出。另用合成机位验证 R161Flight 对车身倾斜的传递与玩家主动偏航。没有接入实体头显。
6. Windows 走测以 R161Builder.cs.txt 为 Editor/R161Builder.cs，将 PC_NAME 改为任意独立测试目录，配合 R161Probe.cs.txt 为 Assets/R161Probe.cs。初始场景是比赛，另含大桥和海底。上一版探针 OriginalProbe.cs.txt 用于 1887ef52 对照。运行正常显示的窗口，示例命令为 `Perf.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -force-d3d11 -r160probe "D:\Samples" Final161_1 1 -logFile "D:\Samples\Final161_1.log"`。采样目录需有 routeL.csv。名称以 Left 和 Right 结尾时分别测试观景与飞跃，其余沿主路。Trip161Right 取精细档 2，Trip161Left 取节能档 0。它们只作通行回归，不纳入同档性能表。
7. 在本目录执行 `python forkperf161.py --complete`，读取 PerformanceRaw 下脱敏的 5 轮数值记录及运行参数复算对照。临时切换脚本时若引擎首次加载仍引用旧编译清单，等待恢复并复核最终干净的 BuildTools 日志后再打包。

详见上一级 Reports 目录的实测记录及 Source 中的分项说明。
