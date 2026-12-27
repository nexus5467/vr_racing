# NEW R14.28 · 复测说明

本目录提供验证用脚本和参数。游戏安装包不含 R162Probe、R162Timings、R147Runner 等测试代码。主工程始终只有一份，独立程序按参数复用。旧版测试数据和本版资源不同，使用独立对照程序。初版联调和最终着色器复验采用独立输出目录以免覆盖仍在运行的文件。

## 在解压后的评审目录复算

使用 Python 3.11。运行 QA/performance168.py 可从归档的帧记录重建 Reports 下的性能和加载表。QA/web168.py 生成离线页面，加 --check 会通过 Playwright 与 Chrome 测试三条实录播放、十二车五机位对比、滑角曲线、对抗筛选及二十种窗口宽度。直接浏览 Review.html 无需 Python。

Source/Drift/compare.py 使用 72 份带来源摘要的压缩采样，逐弯核对 216 次输入。Source/Drivers/reproduce.py 复核七场代表性近接轨迹，chain.py 可进一步检查连撞。Source/Finish 中的几何检查还需要项目网格，材质变体检查需在有相应工具的环境运行。请参考各自 README。评审包不含中间录像帧、完整游戏资产或开发工程。视频脚本需要从机内回放重新取得原始图像和浮点音频。

## 在团结引擎中重放

测试版本为 2022.3.62t20，Windows 64 位 Mono，Direct3D 11。R162Probe.cs.txt、R162Builder.cs.txt、R162Timings.cs.txt 去掉 txt 后缀后，分别位于主工程的 Assets、Assets/Editor、Assets/NEW_R10/Runtime。仅用于独立测试，发布前移出引擎导入范围。指定 VR168_DIR 为本轮输出目录，R162Builder.Make 写入其中的 BenchFinish。将 routeL.csv.gz 和 right.csv.gz 解压至该目录下的 VRwork/R14，以下 DATA_DIR 表示此输出位置的绝对路径。

```
Perf.exe -batchmode -force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -r160probe "DATA_DIR" Last168SkidPowerCar00 1 -r167car 0 -logFile "DATA_DIR/Last168SkidPowerCar00.log"
```

- 车型编号 0 至 11。SkidPower 和 SkidCoast 在约 50、116、233 米以相同输入开始，起漂 0.15 秒后分别给满油或松油。0.45 秒松开手刹后短暂反打。Keys 使用键盘式满舵脉冲，Flick 测试持续手刹下转向另一侧。使用 PG.ICarControl 输入，未模拟真人反应时间。
- Ship168 开头的完整竞速回放记录 20 Hz 位姿，Park 要求冲线与入库。Four、Six 控制车数，其余默认八车。Easy、Pro 调节难度。Wild、Calm 调节对抗。Chain 和 Rejoin 包含二次转向，方向主动接近对手，不会强制触发碰撞。
- Perf168 开头的回放启用驾驶视角渲染，独立逐场采集。普通功能测试并发产生的数据只用于路线和交互。性能汇总保留初次六车场异常，不作帧率承诺。旧版预试首次未找到路线表，补齐两份表后重新启动，失败记录与本轮完整记录分开。
- 展厅脚本 EntryTemplate 由 R147Check.Walk 进入。VR168_WORK 是本轮录制目录。车型 0、5、10 模拟展厅接近、上车、选装和进入比赛。未安装或调试 OpenXR。
- 批处理正式发布使用 VRRacing.EditorTools.BuildTools.BuildWindowsPlayer，可将 VR_RACING_BUILD_DIR 指定为独立绝对路径，编辑器菜单默认输出保留原值。首次从测试切到正式构建时增量编译仍引用移出的探针。重新导入并再次构建，最终日志无编译或着色器错误。已从正式压缩包独立解压启动。
- 预试中六车合流、S34 满舵和 GMS 持续手刹换向均有失败，已修正。最终漂移统计取 Last168 前缀。812 和两辆对照车补拍使用最终着色器，其他九辆没有使用该 812 专用折边修正。全程竞速与手刹专项分开。新旧版的有意差异、帧间插值问题与近距造型限制保留在技术说明。
