# NEW R14.34 · 车身工坊

本轮新做展厅、玩家和 AI 三套车辆精度策略。812 在近景和驾驶位采用不同的局部重新拓扑车壳，沿用原始材质通道与车体坐标。精修前车身、车门、灯具和格栅，更新展台光照、石面光追滤波和入水段调度。

[交互评审](Review.html)　[快速上手](快速上手.txt)　[变更清单](QA/changes174.txt)　[资源说明](CREDITS.txt)

## 先看展厅

在第一排靠近红色 812，按 F 预览改装，按 E 上车。按 R 切换展台反射，工坊里的 R 仍是还原。入口按 Enter 直达 812。进入发车位按 N 选城市雨夜八车，V 切换视角，F7 切换画质。

- [近景车身](Frames/NewFront.png)　[前轮拱](Frames/NewArch.png)　[引擎盖](Frames/NewHood.png)　[几何验证](Source/Body/README.md)　展厅车壳 167,490 面，驾驶版 133,584 面。分别替换了 24,489 和 13,367 个原三角面。原 118,184 面车壳留作远景、低画质与能力不满足时的回退。改动只影响渲染，保持碰撞与悬挂设置。原有部分转向包络仍无法以静态检查保证完全无接触。
- [开门](Frames/NewDoor.png)　[关门](Frames/NewSeam.png)　[上缘补形](Source/DoorFix/README.md)　[锁芯与背衬](Source/SeamFix/README.md)　用原车独立锁件校准位置，按七对断开边界制作同色背衬。近景外壳和铰链实例使用相同网格并在开门期间锁定精度。门仍依靠现有开合结构与裁剪，极斜的角度可能见到薄边。
- [大灯内部](Frames/NewLens.png)　[进气格栅](Frames/NewGrille.png)　[光学与渲染](Source/Studio/README.md)　展台反射覆盖 812 下方石面，贴近车辆静止后暂停额外射线。局部样本分辨率从 320 × 256 提高到 400 × 320，单次更新更重。赛道和 VR 保持原有渲染路径，未启用全景光追。
- [12 车分级](Reports/Tiers174.csv)　[驾驶位检查](Reports/Driver174.txt)　[模型与切换条件](Source/LOD/README.md)　展厅实测 12 款车各自切换三档轮系。玩家座舱视角隐藏外轮系。AI 的 5 套模型会按相机、玩家相对距离和近车预算切换。仅 812 新做独立的两套高精度车壳，其他车型以轮组和可见零件分级为主。三种场合没有各复制一份完整车辆工程。

## 性能与回归

[窗口实测](Reports/GPU174.md)　[完整分段](Reports/Bridge174.md)　[关键位置](Reports/Marks174.csv)　[镜面分组](Reports/Mirrors174.csv)　[激烈对抗复测](Reports/Repeat174.csv)

硬件为 i7-12650H、RTX 4060 Laptop。城市雨夜 2560 × 1440 极致、原生、八车驾驶位，窗口每版两段共 772 帧，固定模拟步长，按真实时钟取游戏出帧率。平均 GPU 取 D3D11 查询时间戳，未测屏幕最终呈现帧数。旧版 212.68 FPS 和 4.631 ms，新版 212.51 FPS 和 4.635 ms，接近持平。初次合并阶段数据见 [初测](Reports/InitialGPU174.csv)。不能外推整场比赛或头显帧率。

海底使用 1600 × 900 均衡档八车驾驶位离屏重放。沿用原入水门槛和伴游独立控制。先处理主光、车灯索引与天空切换，继而加入后视镜预热与父组分批激活。详见[首轮方案](Source/Stream/README.md)、[第二次调整](Source/StreamV2/README.md)和[时序检查](Reports/Checks174.txt)。

706–834 米区间三组 P99 均下降。834 米处由 8.30–8.64 毫秒降到 2.46–2.83 毫秒。更宽的 570–950 米区间三组 P99 均有回退，836–1200 米的镜面刷新帧仍偏重。激烈对抗在 594 米测到单帧 38.494 毫秒，原样保留。前一帧恰有对手间接触。相机绘制、纹理队列和 GC 数据不能解释全部异常时间，尚无法确定根因。同一二进制、同一工况追加两趟重放，594 米分别为 2.372 和 1.986 毫秒，整个 570–950 米窗口的最慢帧分别为 6.776 和 6.823 毫秒，均未复现那次异常。相关明细见 [慢帧](Reports/Slow174.csv) 和 [分段复测](Reports/Repeat174.csv)。初次合并结果另见 [初测帧时间](Reports/InitialBridge174.csv)。

[正式构建](Reports/Windows.txt)　[解压启动](Reports/Extracted.txt)　[运行包校验](Reports/Windows_14_34_SHA256.txt)　[竞速](Reports/Race.csv)　[正常上车](Reports/Board174Verify.txt)　[快速上车](Reports/Board174Fast.txt)

十场测试覆盖四、六、八车及三档难度和对抗。第二次调整后重新跑了四、六、八车各一场、三组分段性能和两种上车流程，其他竞速及逐车驾驶位抽查保留本轮较早的样本。74 辆次完赛入库，8 次失控全部恢复，未覆盖侧撞。编辑器模拟 [812](Reports/Seat174_0.txt)、[PG86](Reports/Seat174_9.txt)、[GMS](Reports/Seat174_11.txt) 入座、改装、仪表、起步保护和视角恢复。未配置 OpenXR，实体头显与手柄未验收。

加入和移出临时脚本时，编辑器曾先读取旧脚本清单，刷新后已重新构建。最终四场景 Windows 版未包含拍摄、计时或测试控制探针，测试临时存档路径已还原。

Git 检出需拉取 LFS。完整解压后打开 Review.html。评审包的 QA 目录支持下列离线复算，需要 Python、Pillow，网页自动检查另需 Playwright 和 Chrome。

~~~powershell
python -B -X utf8 recheck174.py
python -B -X utf8 repeat174.py --check
python -B -X utf8 web174.py --check
~~~
