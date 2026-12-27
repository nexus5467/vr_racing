# NEW R14.27 · 复测

交付包含团结引擎桌面测试程序的源码模板、原始读数、评审页面和复算工具。正式 Windows 玩家程序排除测试脚本。测试只在工程副本中进行。

## 不依赖引擎的检查

* 在本目录运行 `python performance167.py`，从 PerformanceRaw 中的压缩数据重新生成帧间隔表。Python 3.11 或更新版本即可。
* 运行 `python web167.py --embed-only` 可用已归档的 CSV 重新生成 Review.html。移除参数后，脚本用 Playwright 和本机 Chrome 做交互、章节跳转与布局检查。页面自身离线可用。
* 在 Source/Grip 中用 `python compare.py ../..` 可将三份后轴恢复摘录与对应的日志、压缩采样交叉检查。Source/Drivers 中的 verify.py、hulls.py、wake.py 用工程内的赛道和车身资源复算位置与间距，详见该目录 README。Source/Damage 下的几何检查同样需要原始资源。
* 校验根目录 SHA256SUMS.txt 时以解压后的原始字节为准。Windows 包哈希另见 Reports。检查前请先取回全部 Git LFS 文件。

## 读数约定

- 三种难度下的基础八车赛分别写入 Reports/Track0.csv、Track1.csv、Track2.csv。其余 19 场使用本目录 ShipRun167 开头的 track.csv.gz。位置每秒约 5 点。原始试跑的同名 .txt 摘录见 Reports。
- 典型场次另保留 pilot.csv.gz，每个控制帧一条，20 Hz。方向、侧滑角、偏航角速度、前后轮系数、AI 尾流计数及凹陷峰值均来自游戏对象。碰撞后的实际稳定时间使用物理步计时。Recovery.csv 从首次冲击前 3 帧截取到冲击后 28 帧。
- Handling.csv 中 contacts 为玩家物理响应次数，first 为第一个纳入试验的冲击帧，settled 为第一次回稳秒数，recovery 为日志末次恢复计时，负值表示没有对应读数。counter 是符合方向和幅度阈值的累计秒数。rear 是后轴最大临时损失比例。maxTowMps 为尾流给目标速度增加的峰值，maxDentMm 为本场目标形变深度峰值。lights 是玩家灯损位掩码。dents 计触发事件，live 为最后一次绘制的有效损伤数量。
- AllCars.csv 的 old、new 列分别对应上版与本轮，delta 为新版用时减旧版用时，时间以秒计。0 至 6 依次为城市、盘山、石林、山口、大桥、海底、终章。普通回归以相同循迹器和速度上限运行，多程序并发产生的耗时不作性能结论。多车数性能测试使用专门的渲染回放，前四组逐个运行，同机还有编辑器检查等后台进程。构建与压缩结束后单独复测的第五组为 Perf167WildClean。
- 测试运行输出名称中的 Park 表示等到车库结算。Four、Six 选车数，默认八车。Easy、Pro 选难度，默认标准。Calm、Wild 选对抗，默认标准。Soft 触发桌面舒适保护。Rear、Side、Outer、Cross 是大桥接近工况。EarlyCounter、Counter、Neutral 分别表示 50 毫秒和 100 毫秒开始短暂反打及回中对照。20 Hz 的采样使时间落在离散帧上。

## 引擎复跑

使用团结 2022.3.62t20、Windows 64 位和 D3D11。在工程副本中移除模板的 .txt 后缀，把 R162Builder 和 R162Check 放入 Assets/Editor，R162Timings 放入 Assets/NEW_R10/Runtime，R162Probe 放入 Assets。建立与工程同级的 VRwork/R14 临时目录。用编辑器批处理执行 R162Builder.Make 构建三场景独立测试程序。示例参数如下，将 DATA_DIR 换成可写的绝对输出目录。

```
Perf.exe -batchmode -force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -r160probe "DATA_DIR" ShipRun167Park 1 -r167car 0 -logFile "DATA_DIR/ShipRun167Park.log"
```

车辆编号为 0 至 11。BaseProbe 用于上版代码的基线测量，与 R162Probe 二选一。Tour 和 XRFull 需分开作为 Assets/R162Runner.cs，在编辑器执行 R162Check.Walk。XRFull 模拟 VR 界面标志和接触保护，未接入真实头显。展厅用 R147Check 与 EntryTemplate，模板内的 ID、RUN、FILM 分别替换为车型编号、输出名、false，保存为 Assets/R147Runner.cs 后执行 R147Check.Walk。请使用独立的 QA 展厅存档，避免与日常调车记录混用。

film167.py、contacts167.py、wake167.py 需要 PyAV、NumPy 和重新录制的原始 JPEG 序列、采样时间表与浮点立体声。交付包只保留成片与复算所需的表格，不含中间影像序列。脚本默认从上述临时目录运行，输出到项目同级的 VR_Art/R14_27_NEW。
