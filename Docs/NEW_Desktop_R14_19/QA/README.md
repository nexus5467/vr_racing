# NEW R14.19 · 复现与验收

使用团结引擎 2022.3.62t20 Windows 版与 D3D11。拉取所有 Git LFS 文件，使用测试用工程副本。在工程同级建立 VRwork/R14 和 VR_Art/R14_19_NEW，routeL.csv 放入 VRwork/R14。测试需要图形和音频设备，采集结束后移出所有临时脚本再构建。上版基线为 e4eed109。

## 驾驶和展厅

R159Check.cs.txt 复制为 Assets/Editor/R159Check.cs。每次只装一个测试，将相应 .cs.txt 文件另存为 Assets/R159Runner.cs。用 -batchmode -force-d3d11 和 -executeMethod R159Check.Walk 启动。日志按脚本中的输出目录同名保存于 VRwork/R14。展厅入口需把 R159Check 中的场景名 RaceTest_NewTrack_2500 换为 NEW_R147_Showroom。

| 测试 | 目的 |
| --- | --- |
| TrimBefore / TrimAfter | 使用同一套驾驶位、握圈、踏板、换挡机构、门板及中控对照。按车型从转向轴、CAB3 枢轴表取得位置 |
| OldTrim / AltTrim | 单独复查脚窝。对比时在测试副本临时装入上版 R12Cabins.bytes 和 R12Finish.shader。04、06、08 的座椅前缘会挡住原机位，用 wellC 的同机位对照，其余采用 OldTrim 的 carpet 机位 |
| HallBefore / HallAfter | 检查迎宾、门槛、落座和关门。每辆车另通过 180 个模拟计时步检查门边停留 |
| Cockpit | 原控制器驾驶，按展位顺序每车 180 帧、每个特写 60 帧。检查速度、挡位、方向盘、踏板和换挡响应。812 先由实际油门带入一挡，要求第 60–119 帧内发生 1→2 升挡并且右拨片拉动。踏板镜头的近裁面只在特写时调整，截图后立即恢复 |
| Beam | 全车在隧道道路上验证自动、关闭、近光、远光及刹车独立响应。812 固定机位检查像素差，其余车先向前行驶到约 43 km/h 避免静止时自动挡把制动识别为倒车。禁用组件后检查全局着色参数复位 |
| LightsBefore / Drive | 左支路跟线控制，保持原车物理与场景切换。每秒 20 次固定采样，在 12 个路段各截取三秒。Drive 记录每步的车灯和适应量，另每六步采集路面与座舱状态。驾驶细节的静态对照在各自最终版本采集，夜间全程采用 812 |
| FlatAfter | 12 辆车使用相同油门、制动和转向输入，在独立平路与 35 mm 缓坡上检查声音和路感。30 Hz 采样，每车 347 帧，声音与上一版 FlatAfter158 对照。四个附加声音层为合成器内部推子前的均方根幅度，不能与最终扬声器声压直接比较 |

## 模拟入座与独立启动

替换前面的两个脚本，改用 R147Check.cs 与 EntryTemplate.cs.txt，后者另存为 Assets/R147Runner.cs。将 __ID__、__RUN__ 和 __FILM__ 依次替换为 0 / XR159_0 / true、5 / XR159_5 / false、10 / XR159_10 / false，调用 R147Check.Walk。脚本模拟头姿及按钮，检查入座、取消、灯光、点火、改装、座舱组数、动力声和车灯绑定。仅批处理使用 Library/R156ProfileQA 下的临时配置。开始模拟前隔离上次的批处理测试配置，结束后恢复。未覆盖实体头显设备。

构建前移出 Runner、Check 及对应 meta 并刷新，使用 VRRacing.EditorTools.BuildTools.BuildWindowsPlayer。编辑器替换测试脚本或首次导入类时旧增量清单可能短暂引用已移出的文件。验证最终构建日志、导入资源清单和独立启动日志。

## 数据复查

- 从 VRwork/R14 执行 sound159qa.py 处理新旧 48 kHz 双声道混音。前后两版使用相同增益，头尾分别为 12 和 18 毫秒的短淡入淡出。频谱按加速第 3–6 秒左右声道均值、4096 点 Hann 窗、50% 重叠的 Welch 方法统计。
- film159.py Drive159、film159.py Cockpit159 与 movie159.py XR159_0 用 PyAV 编码录屏。影片每段按真实采样数对齐，整体调整播放电平。固定采样率不代表实时帧率。原始未压缩采集缓存未提交。
- web159.py 可指定审阅目录。--embed-only 读取遥测和四层信号，正常调用验证图片、声音、影片及交互。依赖 Python 3、NumPy、SciPy、PyAV、Playwright 和 Chrome。
- 独立微基准的编译方法见 AudioBench.cs.txt。此处的 Unity 桩只用于离线运行，不能放进游戏。
- 录音重建时把对应原始文件放到 Source/Audio/raw158，文件名和 SHA-256 见同目录 recordings.json。运行 bank159.py 后以 Samples.txt 校验生成的 12 份字节资源。沿用 R158VoiceXX 文件名，以保留原资源引用。各轨区间、频带和循环接头相关值见 Layers.csv。
