# NEW R14.23 · 新做云港追逐

[打开离线试车册](Review.html)　·　[观看 56 秒引擎实录](NEW_R14_23_Rivals.mp4)　·　[驾驶与 VR 按键](快速上手.txt)　·　[帧时间报告](Reports/Performance.md)

![蓝色 812、橙红色 V8 和银色拉力车分流](Frames/hero.jpg)

## 进入比赛

从展厅按 Enter 快速试驾 812，或走到其他展车附近按 E。终章出现三色路牌时，想观察攻防可以保持主路直行，给后车留出并排空间。沿蓝箭头上高架能看到车站、灯塔和缆车。沿橙箭头把车速稳定在 140–150 km/h，尝试与对手同时飞跃。实际时机由双方速度和入弯顺序决定。

蓝色 812 是技术型，橙红色 V8 FASTBACK 更积极找超车空隙，银色 RALLY HATCH 倾向留出更宽的车距。三车采用工程已有的独立网格、轮径与车轴参数。空间音效分别使用 812 Superfast、Mustang GT 和 WRX STI 的既有调制录音。车队在终章前段按玩家进度保持可见，靠近分岔时独立选线、积分车速并在合流后判定名次。城市赛段的三辆原车保持原有逻辑。

## 同一处并线

| 桌面 Standard | 模拟防撞保护 |
| --- | --- |
| ![标准模式侧擦](Frames/touch.jpg) | ![保护模式留出空间](Frames/defend.jpg) |
| 812 与 V8 最小横向中心距 2.18 米，短暂横向反馈约 0.26 m/s | 相同对照工况下最小横向中心距 3.64 米，玩家额外受力为零 |

仅在桌面 Standard 模式的主桥安全直道、姿态与速度合适时，允许并车轻擦。反馈从车身质心施加，约 0.18 秒内横向速度变化上限为 0.28 m/s。对手用运动学选线、车身包络和预测避让，没有完整双刚体碰撞。手动逆向冲撞或极端横切仍可能穿插。玩家轮胎和悬挂保留原求解。

F10 或长按左手柄次键提前选择模式。Soft VR、Bridge assist 和检测到头显时由对手避让。即便选择 Standard，检测到 XR 激活也会禁用对手推力。空中与落地段不施加侧擦反馈。模拟保护测试只验证逻辑和状态，本机缺少可用 OpenXR 运行时，未实测双眼观感、舒适度和稳定帧率。

## 录像与浮岛

影片为 1440×810、30 fps、单眼画面和引擎立体声，固定步长录制。00:00 主路跟拍，约 00:05.7 并线轻擦。00:14 切左路驾驶位。00:28 右路给油飞跃。00:42 右路外侧跟拍，约 00:48.6 可见两车同时腾空。实拍、性能与定向测试相互独立。

![云港岩层与瀑布](Frames/water.jpg)

六处瀑布、错层岩壁、水雾与三层近云沿用同一套月光和空气透视。港区增添了候车棚、灯箱、柜台信息板、木板条和场站细节。双向缆车与装卸机继续各自运行。F7 三档最多绘制 1 / 3 / 4 组几何。节能档不绘制新增的透明雾层。可对照[修改前](Reports/BeforeCloud.jpg)与[同机位修订后](Reports/Cloud.jpg)。

## 复测摘要

- [170 组车辆工况](Reports/Vehicles.csv)全部通过，其中 110 组自然完赛、12 组人为坠落复位、48 组定向攻防及保护对照。自然完赛组记录 14 次对手完成超车、32 次误判后修正、7 次桌面轻擦。定向接近有 11/12 组实际发生侧擦，保护对照全部零推力。详见[事件统计](Reports/DriverSummary.csv)、[逐车记录](Reports/Drivers.csv)与[竞速记录](Reports/Races.csv)。
- 最后调整入场预热与雾层后，[追加 37 组检查](Reports/ReleaseCases.csv)全部通过，含十二车飞跃、并线和保护对照。抓地恢复与空中转速另见[动力表](Reports/Powertrain.csv)。实际赛道影像的动作标记见[逐帧采样](Reports/Film.csv)。
- 独立三场景测量版脚本从城市跑到终章。三次[主路](Reports/Page163_1.txt)均 P2，[左路节能档](Reports/Trip163PageLeft.txt)与[右路精细档](Reports/Trip163PageRight.txt)均 P3，五趟无复位。右路入坡判定速度 145.43 km/h，飞行 0.808 秒，同飞 0.55 秒。另见[海底渲染](Reports/Trip163PageRight_reef.png)、[起跳时驾驶位](Reports/Trip163PageRight_jump.png)和[终点](Reports/Trip163PageRight_rank.png)测试图，左上角保留探针数据。
- 主路均衡档三趟峰值中位数，桥头从 15.26 到 6.11 ms，大桥全段从 15.46 到 10.98 ms，终章入口从 12.04 到 6.72 ms。全程 P95 中位数从 3.28 到 3.30 ms。赛道前期的引擎分配量增加约 17 MiB，盘山段仍出现 18.93 ms 长帧。开发期间另一个贴图对照进程在第三趟停止响应，原因未定，已撤回该试验配置。详见[性能取舍和未完成试验](Source/Timing/README.md)。
- 模拟头姿回归覆盖 [812](Reports/XR163_0.txt)、[拉力车](Reports/XR163_5.txt)及 [S34](Reports/XR163_10.txt)，检查入座与发车，拉力车另测连续切换 12 次。正式 Windows 包从展厅启动，移除了测量与测试脚本。

## 工程与复核

[对手车模](Source/Models/README.md) · [车手策略](Source/Rivals/README.md) · [浮岛生成](Source/Harbor/README.md) · [复测说明](QA/README.md) · [F9 分析](FrameViewer.html)

[客户端构建与启动](Reports/Windows.txt) · [资源说明](CREDITS.txt) · [Windows 压缩包摘要](Reports/Windows_14_23_SHA256.txt) · [试车包校验](SHA256SUMS.txt)

工程与评审文件位于协作分支 art/new-desktop-r14。打开试车册前请确保本目录已下载 Git LFS 文件实体。Windows 可执行版单独打包。
