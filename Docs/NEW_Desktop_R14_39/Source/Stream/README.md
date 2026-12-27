# R14.39 海底唤醒与逐帧复核

## 改动范围

上轮十二场都在海底 696 米开始分批唤醒。R14.38 C 首轮干地激烈的 22.4934 毫秒仅出现一次，同工况反序重放为 3.3600 毫秒。原日志仅足以把其中约 19.6 至 20.0 毫秒定位到 waveStart 标记之后、主动相机绘制之前。这段包括同步日志、协程、其他脚本和可能的线程等待，无法确定是哪一项造成。另一场 176 米的长帧以物理模拟为主，未改物理。

正式游戏在原有发车预热期间建立海底协程，将实际迭代器推进至首个空挂起点。此时未读取车辆位置，未改变队列或场景对象，也没有在 Unity 中启动该协程。仍待车达到原投影与高度条件后才启动，首帧直接启用第一组。未完成预热、途中加载或重入时使用同帧启动的原路径。已登记的队列物件额外保存父组序号，提前唤醒的前三个候选静态组在各自前 48 项内先排除其他组的对象，以减少重复查找 Transform。仍会复核实际父组和启用状态。车辆切换、距离阈值、原分帧和时间配额、物理、镜面、XR 与画质参数保持原设置。场景运行中外部脚本跨父组挪动物件时可能错过提前唤醒机会，正常队列仍处理。

带 -r160probe 参数的诊断场次使用预留 128 个事件的内存列表。R161 EVENT 的帧号、实时钟、时长和数量按事件发生时保存，在 Application.quitting 时依原顺序格式化并写出。退出后触发的清理事件仍能直接记录。其余日志的相对行号会变化。要等进程正常结束后再读取，强制结束可能丢失未写事件。正常游戏不创建该列表。正式工程无需 R162Probe.cs。诊断版应在 R162Probe.LateUpdate 读取 drawStart 之前调用 VRRacing.Desktop.R161Trace.BeforeProbeDraw()。

## 编译和复算

Compile179.ps1 从工作区根目录执行，复用现有 Windows Player 编译响应，覆盖同路径 R161Trace.cs 与 OceanTunnelStreamer.cs，排除测试专用 R162Probe.cs。独立编译结果见 Compile179.log。编译响应、Stream.check.dll 和 Stream.check.pdb 仅供本机核查。

verify179.py 在内存中读取本机历史 R14.38 的 12 场，核对移植后的报告列及旧界限计算。额外插入六组人工时间仅验证新字段的计算，详见 ModelCheck.txt。此检查不写性能数据，不能代替 R14.39 的实机运行。

从 R14_39 工作目录执行以下命令，使用 Python 3.10 以上版本，无第三方依赖。

~~~powershell
$qa='VR_Art/R14_39_NEW/QA'
$rep='VR_Art/R14_39_NEW/Reports'
python -B -X utf8 Stream/Source/frames179.py --inputs VRwork/R14 --archive "$qa/Raw179" --out $rep
python -B -X utf8 Stream/Source/frames179.py --retry --inputs VRwork/R14 --archive "$qa/Repeats" --out "$rep/Retry"
python -B -X utf8 Stream/Source/repeat179.py --qa $qa
python -B -X utf8 Stream/Source/roads179.py --qa $qa --out "$rep/Road"
python -B -X utf8 Stream/Source/Wave179.py VRwork/R14 --out $rep
~~~

首轮用 Perf179Old 和 Perf179New，反序用 Perf179OldRetry 和 Perf179Retry。每个前缀后接 Night、Dry、Wild。直接复算压缩归档时，将 frames179.py 的 --inputs 指向 Raw179 或 Repeats，去掉 --archive 并另设输出目录。反序仍需 --retry。repeat179.py 加 --check 可对比现存 Repeat179.csv。Wave179.py 可直接传 QA 目录代替 VRwork/R14。

路面沿用 R178 ROAD，海底沿用 R176 STREAM 和 R177 REEF。Repeat179.csv 计数阈值沿用 11.111 与 16.667 毫秒，其他逐帧表为 11.11 与 16 毫秒。全程排除开局 120 个准备样本。所有离屏结果均不等同于显示器实显、独立 GPU 耗时或头显帧率。

## Wave179.csv 新增字段

旧版保留原 16 列界限估算，以下拆分字段仅新版有值。事件实时时钟保留到微秒，差值以毫秒表示。

| 字段 | 计时范围 |
|---|---|
| reserved | 1 表示使用发车预热的迭代器，0 表示现场创建 |
| gateToMarkMs | 满足入口条件并记录 waveGate 后，至协程内 waveStart 标记 |
| markToRootMs | waveStart 至第一个父组处理完成 |
| firstRootMs | 首个父组 SetActive 及相邻计时，已包含在 markToRootMs 中 |
| rootToYieldMs | 父组完成至协程首次让出并返回调用处 |
| yieldToLateMs | 调用返回至流送器 LateUpdate 末尾 |
| lateToDrawMs | 流送器末尾至诊断相机调用前标记 |
| postMarkToDrawMs | 从 waveStart 到诊断相机调用前标记的合计，不含 gateToMarkMs |

minPostMark 与 maxPostMark 延用原方法，取相邻帧标记、相机绘制和整段 LateUpdate 估算界限。新标记直接记录到相机调用前，原界限的终点还包含绘制计时和主时间戳之间极少量探针操作。不要把分段、合计和界限叠加。各段包含可能的系统等待，不能仅据这些数值断定 CPU 代码是根因。
