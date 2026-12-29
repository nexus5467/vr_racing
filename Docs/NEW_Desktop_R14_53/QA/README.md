# NEW R14.53　复核方法

在本目录用 Python 3 复算随包日志与原始 CSV。默认只读，--emit 重新生成结果。

```powershell
python -B verify193.py
python -B mountain193.py
python -B viewport193.py
python -B controls193.py
python -B start193.py
python -B realtime193.py
```

## 同一时段交替驾驶

[执行顺序](../Reports/Paired193.txt) 按每组先 R14.52 后 R14.53 排列，画质顺序为高、极致、高、极致。每台程序完全退出后等 4 秒再运行下一台。每版覆盖 4 场。这个顺序能避开相隔数小时的旧记录，仍有先后次序、系统缓存和后台负载影响，不做因果推断。四次驾驶配对，未筛除长帧较多的场次。

两套测试程序由同一份团结引擎主工程在两次修改之间构建。上版取协作提交 97c9ac0f 的实际内容，本版包含 14 项改动。[计时源码](Clock193.c) 按相同方式插入两版。对照版探针为 [ControlProbe193.cs.txt](ControlProbe193.cs.txt) 和 PriorHooks；新版为 [R162Probe.cs](R162Probe.cs) 与同目录 .Probe193.txt 文件。新旧探针仅在新功能额外观测列、计数器输出上有区别。R193 前缀代表测量协议，旧版实测用 Raw193 内 Prior193 和 Reports 中同名文本标记，新版使用 Real193。启动时双方都用 Real193 的标签以免改变脚本路径。CSV 和日志均来自本次构建。

- [启动脚本](Paired193.ps1) 在原测试目录 VRwork/R14 下运行，使用父级工作区的 Control/Bench 和 Bench 两个诊断程序，不在评审包内执行。正式运行包中没有这两个测试程序和时钟 DLL。保留两版探针、路线和独立 [参数](Inputs193.txt) 供重建。分别将诊断源放入主工程 Assets，R162Builder.cs 在 Editor，R162Timings.cs 在 NEW_R10/Runtime。按文件名用对应 .Probe193.txt 临时替换相关源，设置 VR168_DIR 后执行 R162Builder.Make。用 Zig 以 `zig cc -target x86_64-windows-gnu -O2 -shared Clock193.c -o Clock193.dll` 生成插件，仅放在测试程序旁。
- 812，八车城市雨夜开局，七段赛道约 22.59 km。D3D11，隐藏窗口为 1920 × 1080，驾驶相机离屏目标每帧保持 3840 × 2160，原生 2× MSAA，DLSS 和 vSync 关闭，90 FPS 上限，时间倍率为 1。无截图、录屏或目标回读。正式比赛区间从绿灯后的首个完整间隔至冲线帧，包含冲线帧。格位等待与冲线后入库另列。平均帧率按采样帧数除以实耗秒数。
- [八趟数据](../Reports/Session193.csv) 包含每趟全程与海底的统计。[四处配对](../Reports/Matched193.csv) 分别在 185、14812、15102、18056 米前后各 60 米统计。各次极值可能不在相同里程。Raw193 中保留 .csv.gz，解压后可检查每一帧。[长帧现场](../Reports/Spikes193.csv) 包含新版超过 16.67 毫秒的帧及其前后各两帧。

## 帧计时

- wall_ms 按相邻 LateUpdate 中手动主相机绘制后的采样时刻计算。pre_update_ms 从上一帧的采样点至本帧探针 Update，包含游戏循环尾部、限帧等待、固定步进与更早执行的脚本。update_to_camera_ms 为该 Update 到手动绘制前的间隔。两项都不能单独当作 CPU 忙碌时间。
- render_cpu_ms 含相机提交及其等待，dispatch_ms 记录开始计时事件的提交。camera_mcycles 为调用前后同一 Windows 主线程的周期计数差，单位百万周期，包含原生调用。频率会变，不能直接换算成毫秒，也不能由其单独判断阻塞来源。
- GPU 开始和结束标记包围 Camera.Render，采用 32 槽 D3D11 异步时间戳及 disjoint 查询。没有强制等待回读，零值从 GPU 统计分布排除。render_thread_ms 为渲染线程两次收到插件事件的间隔。GPU 标记包含相关子通道与可能的队列间隙，不含屏幕呈现、合成器和真实头显双眼开销。
- [分项记录](../Reports/Cost193.csv) 内镜面、局部车漆反射和海底裁切为独立 Stopwatch 计时，单位毫秒。停用或本帧未刷新为 0，镜面和局部反射均嵌套在相机绘制里，分项不能相加。长帧分类允许重叠。cruiseAll、gapsAll、spareAll 是全程决策计数，出现在 Full 与 Ocean 两行，但不能相加。paint_cpu_ms 在高画质为零，局部车漆采样只在极致档启用。

## 功能回归与边界

- 11 场 Tour 为固定 0.05 秒模拟步长的功能测试，5 Hz 的车群轨迹和观察采样用于检查局部交互。Contact 为独立碰撞专项。Perf 对照相片与常速驾驶分开拍摄，海底近景相机位于隧道外。[利维坦](../Source/Effects/README.md) 记录嘴部、鳃盖、排水和尾流驱动值，数值不等于实际流量或可见面积。[AI](../Source/AI/AI193.md) 单独区分完整比赛与独立复演。[812](../Source/Motion/README.md) 列出法线、反光和折射检测。
- [首次绘制](../Reports/First193.csv) 为独立诊断启动。开关顺序为关、开、开、关、关、开。-cold193 临时关闭 PrepareDisplay。未清理系统和驱动缓存。以首次驾驶机位绘制结束的引擎实时时钟为总时间。正式版本不含这一开关。
- [VR 辅助复演](Comfort193.ps1) 使用两版同源瞬态控制代码和本版 Bend193。以 6° 车身侧倾波形作为输入，固定舒适档，连续换向及急弯指定相同外围负载，撞后使用衰减波形。前两条曲线是两版模拟后的剩余侧倾绝对值，最后一条显示额外抑制比例。复算可用独立 PowerShell 7 执行 `./Comfort193.ps1 -Managed <VRRacing_Data/Managed路径> -Output <临时CSV>`。另有 34 秒持续换向与接触、复位检查。三辆车的模拟验收使用 [R147Runner.cs](R147Runner.cs)，给 VR168_WORK 指定独立目录，未使用实体头显或更改 OpenXR。

## 补充记录

[严重长帧与海底窗口](../Reports/Focus193.csv) 取两版全程超过 33.33 毫秒的帧，并合入 15042 至 15162 米内超过 16.67 毫秒的帧。按 frame 去重解读。检查 GPU、提交和采样之前的间隔时，请避免将并行时段重复相加。

[单独的线程试验](../Reports/Worker193.csv) 在八趟交替测试结束后另跑新版极致画质一次，唯一的执行配置差异是增加 `-job-worker-count 8`。见 [引擎确认](../Reports/Worker193.txt) 和 Raw193/Worker193.csv.gz。此参数未写入正式运行包。
