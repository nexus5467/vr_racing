# NEW R14.49　如何复核

复核已归档数据使用 Python 3 标准库。从本文件所在目录执行下列命令。默认只读，重新生成表格才需要加 --emit。

```powershell
python -B verify189.py
python -B mountain189.py
python -B viewport189.py
python -B controls189.py
python -B realtime189.py
python -B ../Source/Motion/CompareYaw189.py Raw189 Raw189 --strict
```

## 常速测试

- [启动参数](Inputs189.txt) 中首列为用例名，余下为运行参数。Real189UHDHighNightPark 和 Real189UHDUltraNightPark 选用 0 号 812 驾驶位，八车、城市雨夜开局、常速自动驾驶，按路线进入后续天气。只渲染一台主视相机，后视镜按游戏刷新预算更新。运行时没有截图、视频编码或渲染目标回读。分别串行跑完整局。
- 隐藏窗口参数 1920 × 1080。检查 R189 OFFSCREEN、CONFIG 和 COMPLETE 记录，主相机逐帧输出 3840 × 2160，原生 2× MSAA，DLSS 关闭，vSync 关闭，90 FPS 上限。脚本确认引擎时钟为单倍和 captureDeltaTime 为零。前 3 帧等待隐藏窗口状态确认，之后主相机逐帧绘制。绿灯后的第一个完整间隔至冲线样本计算均值。FPS 取帧数除以实耗秒数。发车前与入库各自列出。
- 原始样本位于 Raw189 下的 .csv.gz。wall_ms 为相邻采样点的真实间隔，含应用限速和等待。render_cpu_ms 是包围主相机提交的 CPU 墙钟耗时，可能包含等待，不代表全部主线程时间。gpu_ms 由 D3D11 渲染线程事件包围 Camera.Render，含实际在两个标记之间执行的子通道及可能的排队空隙。计时跨度不同，三者不可相加或直接相减。CPU、GPU 同一行不一定解释同一长帧。此方法不测显示器实际呈现、头显合成器和双眼负担。
- [Clock189.c](Clock189.c) 使用 32 槽异步时间戳和 disjoint 查询，读取时不强制刷新。值为零表示尚未返回、无标记或无效，GPU 分布过滤零值，保留有效样本数。仅用于两条 Real 路径。原有的分渲染段 Screen 专项需要别的计时库，本版未运行。使用 Zig 编译可执行 `zig cc -target x86_64-windows-gnu -O2 -shared Clock189.c -o Clock189.dll`，仅放在诊断程序 Perf.exe 旁。正式运行包不含此库。
- [重点区间](../Reports/Gates189.csv) 以累计赛程 15102 米与 18056 米为中心，统计前后各 60 米的全部样本。穿门可能跨过部分里程。前版 [历史记录](../Reports/Historical189.csv) 两组工况不同，仅供定位。计时起点排除进程启动、展厅及自动上车。时间序列用每秒分桶，窗口值和分位数直接由原始样本计算。

## 回归和重建

- 11 场 Tour 为固定模拟步长功能回归，按 5 Hz 留下车群轨迹。每一帧实际是否被遮挡不能从投影或距离得出。Contact 为单独碰撞专项。Perf 的隧道与利维坦截图来自渲染诊断，独立镜头不可用来估算驾驶视角覆盖。Keys 使用脚本输入，记录 120 Hz 物理步。Seat 是编辑器模拟入座、转头和仪表检查，不连接实际设备。
- 同一团结引擎主工程临时挂入 R162Probe.cs、Editor/R162Builder.cs、NEW_R10/Runtime/R162Timings.cs。诊断期临时给 R10Fleet 添加 ProbeRearMs 和 ProbeRearFrame，在后视镜渲染前后记录 Stopwatch 差值及帧号。用 MixInstrument189.txt 替换 R09Soundscape.cs 仅记录加载时间，原文件见 MixOriginal189.txt。设置 VR168_DIR 至输出根目录后执行 R162Builder.Make。上车验证另用 Editor/R147Check.cs 和 R147Runner.cs，将 VR168_WORK 指向输出目录，给测试车库指定独立空白存档。正式构建前撤出全部插桩并验证原文件。
- AI 离线复查脚本需要协作分支的实际运行源码和完整 R164Line.bytes。把 Raw189 下 Tour188 开头的轨迹解压到临时目录，向 replay189.ps1 传入 -SourceFile、-AssetRoot 和 -TrackRoot。请用完整工程的 Assets/NEW_R10 作为 AssetRoot。归档里用于轨迹复核的 R164Line.bytes.gz 仅包含所需路段。海底 UV 和着色器复核需完整工程 Assets，参见 [近景复核](../Source/Effects/README.md)。


## 本轮复测过程

Base_Real189 开头的两份 CSV 是首次 4K 计时，Real189 开头的两份是相同配置复测。两轮间加入了海底首显分帧、星门分层和附加诊断。初测脚本保存在 Base_Probe189.txt。复测仅在海底路段读取纹理队列计数，urp_cpu_ms 指主相机开始与结束回调之间的时长。加测计数本身也有开销。两趟复测的 R189 STREAM 以及 gate.fields 记录可从 Reports 下对应的实测日志摘要读取。Perf189PortalActiveFullHDNightPark 用于复测星门画面。重复名字的 Keys 和三个车数代表用例在最终反打调校后重跑。其余常规回归、展厅入座和生物独立机位在本轮较早构建完成，两个 4K 档位的最终全程使用最后一版运行源码。
