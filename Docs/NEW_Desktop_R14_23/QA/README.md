# NEW R14.23 · 复测与归档

这是一组团结引擎脚本走测、驾驶位帧间隔和固定机位的原始记录。使用 Windows x64、团结引擎 2022.3.62t20 与 D3D11。复跑脚本放在独立工程副本中。不要把测试脚本、测试存档或诊断组件留在发行包。

## 从交付包复算

在 QA 目录执行以下命令。前三个脚本和网页离线重建仅用 Python 3 标准库。网页浏览器验证还使用 Playwright 与 Chrome。

~~~text
python traffic.py
python performance163.py --complete
python power163.py
python web163.py .. --embed-only
python web163.py ..
~~~

- traffic.py 检查三个车型槽位、三种驾驶风格、误判后的修正、主桥施力范围、受保护工况、车身近似重叠、同飞和 510 条轨迹的纵向单调性，生成 DriverSummary.csv。表内 ordinary 包含 main 与 normal，子组不可再相加。
- Drivers.csv 按每个玩家车型和工况统计。attack 是决定进攻，pass 是完成超车，defence 是开始防守，mistake 与 recovery 是走宽和回正，yield 是主动避让，touch、rub、push 分别为侧擦、发声、真实施力。dv_mps 是单次横向速度变化的最大累计绝对值。z_min_gap_m 是纵向相差小于 2.05 米时的最小横向中心距，999 表示没有满足条件的并行样本。peakY 为主桥窗口内记录到的最大垂向速度绝对值。behaviours 为按 ActionCode 汇总的位掩码。
- Races.csv 的 lane0 至 lane2 依次对应 812、V8、拉力车，-1、0、1 分别是左高架、主桥、右跳台。P 为玩家名次，split 为与头车的秒差。fall 组在复位时结束。pace.csv.gz 是对手轨迹抽样，fixed.csv.gz 为玩家物理记录，同飞秒数以引擎直接累计结果为准。
- 动力表对比 R14.22 的 Verified162 与本轮 Checked163。保留旧列名 StockTorque 与 RaceTorque。给油工况在空中保持 83% 油门，滑行工况在空中松油。抓地恢复时间是接地倍率到 0.999 的时间。Electric GT 采用控制器等效转速。
- FrameViewer.html 另可载入游戏 F9 记录。新旧性能报告保留每趟长帧，见 Source/Timing/README.md。

## 编辑器记录

在工程同级目录准备 VRwork/R14。将 R162Check.cs.txt 作为 Assets/Editor/R162Check.cs。每次只选一份下列文件作为 Assets/R162Runner.cs，重新导入后使用 -batchmode -force-d3d11 -executeMethod R162Check.Walk，另传工程和日志路径。脚本在结束后退出。文件名沿用上一轮测试入口。

| 脚本 | 输出目录 | 覆盖 |
| --- | --- | --- |
| Checked.cs.txt | Checked163 | 170 组连续复测。12 车自然工况、额外主桥标准工况、12 次坠落和四种定向场景 |
| Road.cs.txt | Road163 | 最终性能与雾层调整后追加 37 组。12 车各做飞跃、标准侧擦机会、保护对照，再加 812 普通主路 |
| Movie.cs.txt | Movie163 | 4 × 420 帧以及引擎输出的双声道浮点样本 |

1. 先从局部 z 2804 米静置起步，给定入口速度，之后按前视方向、油门和刹车控制。定向场景仅固定驾驶机会与模式，轻擦仍受速度、位置和车身姿态限制。ConfigureTest 仅在编辑器中编译。
2. 脚本走测用 120 Hz 固定物理步，通常每个渲染帧推进 0.05 秒，影片另用 1/30 秒。两组出现的驾驶时机可以不同。影片没有调用定向配置。用 PyAV、NumPy 在工程同级 VRwork/R14 下运行 `python film163.py Movie163`，输出到 VR_Art/R14_23_NEW。影片保留游戏声音，分段对齐到 14 秒，边缘加短淡化，统一增益。原始 1680 张图片与浮点混音需先重录。本包提供编码后的 MP4、独立实拍选帧及 Film.csv。
3. 展厅另用 R147Check.cs 及 EntryTemplate.cs.txt。占位符 __ID__ 取 0、5、10，__RUN__ 分别为 XR163_0、XR163_5、XR163_10，__FILM__ 为 false。输出到 Assets/R147Runner.cs，编辑器脚本放入 Assets/Editor，启动 R147Check.Walk。用独立 Library/R156ProfileQA，模拟头姿和按键，核对入座与发车。模拟保护组只检验受保护时的逻辑，未连接真实头显。

## 独立 Windows 客户端

PageProbe.cs.txt 放入 Assets/R162Probe.cs，R162Builder.cs.txt 放入 Assets/Editor/R162Builder.cs，将 PC_NAME 替换为测量版输出目录名。R162Timings.cs.txt 是按需计时器，只有同时指定 -r160probe 与 -r162detail 才安装计时。使用 R162Builder.Make 构建三场景走测版。旧对照采用提交 72e3f955 的同一套测量程序，见 BaseProbe.cs.txt。中间三组用 R162Probe.cs.txt。PageProbe.cs.txt 另记录贴图预算与加载状态。将 routeL.csv 复制到可写的记录目录。

~~~text
Perf.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -force-d3d11 -r160probe "D:\Samples" Page163_1 1 -logFile "D:\Samples\Page163_1.log"
~~~

第二、三轮使用 Page163_2 和 Page163_3。支路功能验证分别改为 Trip163PageLeft 0 和 Trip163PageRight 2。脚本从城市开始，经盘山、石林、山口、大桥、海底、终章后停车。录屏与测量分开。发行时移除所有探针、Runner 与临时构建器，重新导入后通过 VRRacing.EditorTools.BuildTools.BuildWindowsPlayer 构建四场景，从展厅启动。
