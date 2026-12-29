# NEW R14.52　如何复核

复核已归档数据使用 Python 3 标准库。从本文件所在目录执行下列命令。默认只读，重新生成表格才需要加 --emit。

```powershell
python -B start192.py
python -B verify192.py
python -B mountain192.py
python -B viewport192.py
python -B controls192.py
python -B realtime192.py
```

## 常速测试

- [启动参数](Inputs192.txt) 中首列为用例名，余下为运行参数。Real192UHDHighNightPark、Real192UHDUltraNightPark、Real192UHDHighRepeatNightPark 和 Real192UHDUltraRepeatNightPark 选用 0 号 812 驾驶位，八车、城市雨夜开局、常速自动驾驶，按路线进入后续天气。只渲染一台主视相机，后视镜按游戏刷新预算更新。运行时没有截图、视频编码或渲染目标回读。分别串行跑完整局。
- 隐藏窗口参数 1920 × 1080。检查 R192 OFFSCREEN、CONFIG 和 COMPLETE 记录，主相机逐帧输出 3840 × 2160，原生 2× MSAA，DLSS 关闭，vSync 关闭，90 FPS 上限。脚本确认引擎时钟为单倍和 captureDeltaTime 为零。前 3 帧等待隐藏窗口状态确认，之后主相机逐帧绘制。绿灯后的第一个完整间隔至冲线样本计算均值。FPS 取帧数除以实耗秒数。发车前与入库各自列出。
- 原始样本位于 Raw192 下的 .csv.gz。wall_ms 为相邻采样点的真实间隔，含应用限速和等待。render_cpu_ms 是包围主相机提交的 CPU 墙钟耗时，可能包含等待，不代表全部主线程时间。gpu_ms 由 D3D11 渲染线程事件包围 Camera.Render，含实际在两个标记之间执行的子通道及可能的排队空隙。计时跨度不同，三者不可相加或直接相减。CPU、GPU 同一行不一定解释同一长帧。此方法不测显示器实际呈现、头显合成器和双眼负担。
- [Clock192.c](Clock192.c) 使用 32 槽异步时间戳和 disjoint 查询，读取时不强制刷新。值为零表示尚未返回、无标记或无效，GPU 分布过滤零值，保留有效样本数。仅用于 Real 常速路径。原有的分渲染段 Screen 专项需要别的计时库，本版未运行。使用 Zig 编译可执行 `zig cc -target x86_64-windows-gnu -O2 -shared Clock192.c -o Clock192.dll`，仅放在诊断程序 Perf.exe 旁。正式运行包不含此库。
- [重点区间](../Reports/Gates192.csv) 以累计赛程 185 米、14812 米、15102 米与 18056 米为中心，统计前后各 60 米的全部样本。四处沿用上次评审的观测窗口。[长帧上下文](../Reports/Spikes192.csv) 收录绿灯至冲线超过 16.67 毫秒的各帧和前后各两帧。穿门可能跨过部分里程。[跨版本记录](../Reports/Matched192.csv) 使用原生 4K 高画质和极致画质，本次高画质、极致各跑两趟。HighRepeat 对照上版第二趟高画质。同一档位的两次运行分别对照上版对应趟次。另列 125 到 245 米、14950 到 15225 米以及 15102 米前后 10 米的测量结果。计时起点排除进程启动、展厅及自动上车。时间序列用每秒分桶，窗口值和分位数直接由原始样本计算。

## 首次绘制对照

- 六次沿用同一诊断程序，窗口、原生 4K 和高画质设置相同。诊断构建临时令 R147Catalogue 的 PrepareDisplay 调用受 -cold192 参数控制。带此参数关闭预热，不清空文件系统或显卡缓存。顺序为关、开、开、关、关、开。前 183 帧单独结束。正式版无此参数。计时从引擎实时时钟起点至第一次离屏驾驶机位完成绘制，不含系统启动进程到引擎起点的耗时，未测物理显示延迟。
- [对照表](../Reports/First192.csv) 保留六行原始时间和两项分组中位数。hall_s 指展厅提前执行的开销，first_render_ms 是驾驶机位首次调用，engine_elapsed_s 是包含预热在内的引擎用时。常规上车和快捷上车使用不同的独立脚本。
- 连续漂移、急刹、碰撞和长帧的模拟输入及断言见 R147Runner.cs。各组在 60、72、90、120、144 Hz 下检查，桌面实车运动用 Keys 数据单独比对。未启动 OpenXR。

## 回归和重建

- 11 场 Tour 为固定模拟步长功能回归，按 5 Hz 留下车群轨迹。每一帧实际是否被遮挡不能从投影或距离得出。Contact 为单独碰撞专项。Perf 的隧道与利维坦截图来自渲染诊断，独立镜头不可用来估算驾驶视角覆盖。Keys 使用脚本输入，记录 120 Hz 物理步。Seat 是编辑器模拟入座、转头和仪表检查，不连接实际设备。
- 同一团结引擎主工程临时挂入 R162Probe.cs、Editor/R162Builder.cs、NEW_R10/Runtime/R162Timings.cs。诊断期临时给 R10Fleet 添加 ProbeRearMs 和 ProbeRearFrame，在后视镜渲染前后记录 Stopwatch 差值及帧号。用 MixInstrument192.txt 替换 R09Soundscape.cs 仅记录加载时间，原文件见 MixOriginal192.txt。设置 VR168_DIR 至输出根目录后执行 R162Builder.Make。上车验证另用 Editor/R147Check.cs 和 R147Runner.cs，将 VR168_WORK 指向输出目录，给测试车库指定独立空白存档。正式构建前撤出全部插桩并验证原文件。
- [AI 复演](../Source/AI/Duel192.html) 的对照轨迹来自 R14.51，提取时用 Raw192 中 Tour191 对应的轨迹。离线验证使用完整工程 Assets/NEW_R10 和 R164Line.bytes。评审包中的 R164Line.bytes.gz 为复核所需的路线片段。


## NEW R14.52 新增检查

- [海底分项计时](../Reports/Aux192.csv) 以 Stopwatch 包围后视镜嵌套绘制、车漆嵌套绘制和海底裁切 Update。均为 CPU 墙钟时间，包含等待。嵌套绘制属于驾驶相机时间的一部分，禁止相加。零值表示该帧没有动作或计时器分辨不出。中位、P99 和峰值使用正值样本，高画质的局部车漆采样默认关闭。same_frame 是同一海底帧两个嵌套绘制均有正计时的次数。cruise、staggered、quiet 依次记录镜面放慢刷新、局部倒影延后、非紧急对象退出延后。仅正式帧分析采用此计时，正式版不包含探针。
- 五个 .Probe192.txt 为临时替换的源码。连同 R162Probe.cs、构建器和计时源文件用于复现。首次诊断构建中的静态成员访问错误已更正，再次构建通过。正式构建已还原五个文件。首帧实验最初两次与单核 AI 复演短暂重合，没有与其他游戏或显卡任务并跑，记录为本机小样本。
- R147Runner.cs 新增 34 秒持续换向、接触抖动与回落检查，测量的是辅助信号，未测主观眩晕。每辆车另有三组各五档刷新率的检查，结果在 Reports 下 Seat192_ 开头的文本。
- observe 数据尾部增加两只利维坦左右主眼的角度、瞬膜和肌肉强度，共八列。指令角度和几何可见性分别验证。

## 帧时间定义

- render_thread_ms 记录 D3D11 渲染线程收到两次插件事件的系统计时器间隔，包含提交等待和回压，不能当成 GPU 独占时间。urp_cpu_ms 是引擎主相机开始和结束回调之间的间隔，pre_urp_ms 是调用前到开始回调的间隔，context_begin_ms 是到渲染上下文开始的间隔。后两项包含重合部分。post_urp_ms 记录相机结束回调至上下文结束。数组在赛前分配，比赛中不读取 GPU 查询结果，不写逐帧文件。
- [逐帧记录](../Reports/Gates192.csv) 包括当前帧内海底裁切器开启与关闭的对象数 starts、stops，以及纹理加载队列 pending、loading。它们只能反映采样时点。时间戳不足以给引擎中的等待指定具体责任对象。[窗口结果](../Reports/Window192.csv) 提供海底扩大区间及各档最慢帧对照。
- [追视动作](../Source/Effects/Response192.html) 和[逐次记录](../Source/Effects/events192.csv) 来自 11 组 Tour 和一组 Perf 的观察采样。原始数据在 Raw192 下的 observe 表。水下镜头来自 Perf192NewAltPark 和 Perf192NewLowPark，穿门十帧来自 Perf192PortalActiveFullHDNightPark。R192 STREAM 的 light 是座舱生物光全局参数峰值。
- [车群轨迹](../Source/AI/Duel192.html) 包括场次统计和案例。离线注入工况不混入游戏场次。[812 车壳和夹层玻璃](../Source/Motion/README.md) 附两套网格的变化和离线检查方法。
- 运行和评审使用同一份主工程。构建诊断包后移除探针，再构建正式四场景程序，校验后者不含 R162Probe、R162Timings、R147Runner 或 Clock192.dll。游戏本身没有捆绑开发脚本、离线分析或原始日志。


## 辅助信号前后对照

[复演脚本](Comfort192.ps1) 直接编译 [上版](Comfort191.txt) 与 [本版](Comfort192.txt) 的辅助结构体，前者提取自 R14.51，后者提取自本版 VrCockpitRig.cs。用正式程序 VRRacing_Data/Managed 目录的 UnityEngine.CoreModule.dll 提供相同的数学函数。使用独立 PowerShell 7 进程，执行 `./Comfort192.ps1 -Managed <Managed目录> -Output <临时CSV>`。每种频率分别模拟 6 秒。转向工况在前四秒每秒侧滑 0.74 秒，碰撞工况在最初 0.48 秒每隔 0.11 秒接通一次，急刹工况分别在 0–0.65 秒和 1.00–1.46 秒接通。此处测量内部辅助强度，无法换算眩晕程度。游戏回归与实车运动数据另计。
## 同一时段追加的 R14.51 对照

[批次对照](../Reports/Session192.csv) 中 R14.51 repeat 是本轮完成四次测试后，将改动清单中的 18 个游戏文件暂时切回已核实的 de913c53 版本、使用相同计时插桩构建的单独对照。之后主工程已恢复。第二个版本需要不同二进制。计时器和自动输入沿用本轮配置，R192 日志标签表示计时版本。原版对照的诊断代码见 [ControlProbe192.cs.txt](ControlProbe192.cs.txt) 及 PriorHooks，新增动作指标在旧版不可用。命令行与本轮第一次极致相同，输出目录隔离。首次尝试因缺少 routeL.csv 在起跑前异常，已停止，不计结果。复制并核验两条路线后重跑，唯一完整原始对照为 Raw192/Control192.csv.gz。

四趟同档配对数据与单独对照不合并。历史记录来自 R14.51 两趟高画质、两趟极致画质。检测单帧尖峰要区分相邻帧。CPU 主线程、渲染线程、GPU 可能有多帧排队，相关性无法证明因果。
