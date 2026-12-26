# NEW R14.18 · 重放和验收

使用团结引擎 2022.3.62t20 的 Windows 编辑器和 D3D11，拉取 Git LFS 实体文件。下述测试需启用图形与音频。正式构建前移出测试代码并刷新。测试目录与游戏目录平行，避免把采集素材导入引擎。

## 批处理流程

- 在工程的同级目录准备 VRwork/R14 和 VR_Art/R14_18_NEW，将 routeL.csv 放到 VRwork/R14。用此处 R158Check.cs.txt 作为 Assets/Editor/R158Check.cs，选一份场景测试复制为 Assets/R158Runner.cs，使用批处理的 -executeMethod R158Check.Walk 入口。每次仅安装一份采集脚本。日志与生成的同名目录放在 VRwork/R14。
- 起跑线相片用 Before.cs.txt、After.cs.txt，分别运行于上一版 e7f2494d 与本版，日志 Before158.log、After158.log。展厅采集用 HallBefore.cs.txt、HallAfter.cs.txt，入口场景改为 NEW_R147_Showroom，输出 HallBefore158、HallAfter158。为保持画面一致，前后两次使用同一套编辑器测试改装配置。蓝色 812 与装灯架的拉力车来自该配置。相片包括车门限位和座椅、脚窝、门槛灯光响应。
- FlatAfter.cs.txt 在独立平路上用控制器接口注入相同的起步、左右打方向、收油和制动输入。每车 30 Hz 采集 347 帧，接着以约 11 m/s 的初速通过 4 m 长、35 mm 高的余弦坡。比较项为前版 FlatAfter157 与此次 FlatAfter158。完整混音用游戏内 AudioRenderer 采集到双声道浮点文件。新旧声音都保留胎噪、环境、收音机等原有混音内容。机械对照的仪表读数来自本版，采样位置与音频块边界有毫秒级量化差。
- Mechanics.cs.txt 以驾驶位执行完整加减速，验证 12 车仪表、踏板、挡位、方向盘和路面信号，产出 Mechanics158。Cockpit.cs.txt 另外检查 12 台车，选取 812、Electric GT、Rally Hatch、PG86 录制 720 帧。摄影用短焦距和专用近裁面观察脚窝，结束后立即恢复。812 由实际油门带入一挡，再检查第 60–119 帧内是否真实升二挡及右拨片拉动。旧三车分别验证驾驶位下剔除 53 个旧挡把三角面。
- Drive.cs.txt 输出 Drive158，按 routeL.csv 在正式赛道的左支路跟线，采用原车辆刚体、控制器、通道触发器和计时，不修改车速或手动设置挡位。记录 10 个连续的三秒片段，另外每 6 个采集时钟步写一行接触状态。前后轴计数为接缝事件累计值。大桥、海底、终章的接缝是按世界坐标分段的感知效果；轮胎接地、侧滑、悬挂速度来自物理系统。
- VR 检查用 R147Check.cs 作为编辑器入口和 EntryTemplate.cs.txt 作为 Assets/R147Runner.cs。替换 __ID__、__RUN__、__FILM__，依次使用 0 / XR158_0 / true、5 / XR158_5 / false、10 / XR158_10 / false。入口为 R147Check.Walk。检查眼位重对齐、取消与重新入座、门开等待、迎宾灯、点火和改装带入赛道。单次结束应有 XRTEST DONE errors=0。模拟姿态与按钮没有经过真实头显设备。仅批处理使用 Library/R156ProfileQA 的临时配置，本轮测试结束恢复原测试配置。
- 正式构建入口为 VRRacing.EditorTools.BuildTools.BuildWindowsPlayer。编辑器替换脚本时旧的增量清单可能临时报告已移出的测试源码或尚未登记的新类，刷新后以最后一份完整构建和独立程序日志验收。

## 媒体与检测

在 VRwork/R14 运行本目录同名的 Python 3 脚本。声音对比用 sound158qa.py，影片用 film158.py Drive158、film158.py Cockpit158、movie158.py XR158_0。依赖 NumPy、SciPy 与 PyAV。影片是 1440 × 810 的单视角实机输出，固定采样时钟，按整部影片统一调整增益，剪切处短淡入淡出。音量比较以 WAV 为准。

使用 web158.py 检查发布页，依赖 Playwright 与 Chrome。--embed 由 Reports/Telemetry 内的 12 份本版 motion CSV 更新页面。AudioBench.cs.txt 的文件头列出了独立编译方法。测试桩不应放进游戏工程。

## 模型和录音资源

[812 重建与几何检查](../Source/812_几何重建与验收.md)说明主体网格处理。录音改编见 [RECORDINGS.md](../RECORDINGS.md)。在 Source 下建立 raw158 文件夹，按 recordings.json 的文件名保存对应录音原件并核对散列。field158.py 用于解码和分析，执行 bank158.py 生成三段带交叠接头的 PCM 纹理。以 Reports/Samples.txt 核对导入资源。源音频本身、原始连续帧和采集缓存未附在 Git 中。
