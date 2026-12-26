# NEW R14.25 · 实测与复核

## 分开看三类数据

1. **比赛与停放**。报告中 Final165 开头的记录由团结 Windows 测试程序生成，使用键盘式油门、制动与转向输入。每 0.05 秒更新驾驶目标，原玩家车辆走物理系统。五名对手沿赛道里程和坡面计算车身位置。每四次更新输出一次轨迹，约 5 Hz。脚本没有瞬移车辆来制造接触。非绘制测试只验证比赛状态、车辆行为和事件调用。
2. **画面与计时**。Perf165 为单独的六车 A/B 对照。后台最小化时会跳过画面输出，测试主动把驾驶位相机渲染到离屏目标。FrameTimingManager 的 GPU 单项读数未能采到，未把零当作测量结果。对照只切换加载方案，记录在海底右岔间距的最后一次局部修正之前。性能结论限于此控制条件。没有将程序启动或录像编码计入比赛帧耗时。
3. **直线调校**。在隔离的水平碰撞路面上逐车稳定起步，模拟帧率 30 Hz。满油门 12 秒后制动，记录首次达到各速度的时间、12 秒末车速及约 100 至 4 km/h 的制动距离。负的时间值表示在观察期内未达到目标。原始 Stock165 与 Tune165 含每辆车一组前后对照，精度受采样间隔、轮胎打滑、换挡等影响。表中 torque 列为原车的静态参数，运行时调校按车速作用于传动扭矩。数值仅用来平衡游戏，不能作为原厂参数或实车成绩。

## 回放索引

| 报告条目 | 主要检查 |
|---|---|
| Final165EasyPark / Final165Park / Final165ProPark | 六车三档同一条主路，起步锁定、两个传送门、七段结算、后车陆续到达、全部泊车 |
| Final165FourPark | 标准四车、三个侧位、最终排名 |
| Final165ParkRight | 终章右侧飞跃、落地、合流 |
| Final165AltParkLeft | 海底右岔及终章左侧高架 |
| Final165Duel | 桌面 Standard 可接触对照，驶过终点后继续至减速段 |
| Final165BattleDuelPark | 在大桥安全段逐渐向旁车靠拢，检查对手反应 |
| Cut165 | 单独摄制的 30 Hz 引擎录像，含驾驶位和外部观察镜头、原始游戏音频 |
| XR165 | 模拟头姿、展厅交互、改装、座舱、车数与难度操作 |
| Windows | 四场景 Windows 构建和独立启动，检查程序集及资源 |

R162Probe.cs.txt 是独立程序测试入口。需使用完整工程、两份道路导出和匹配的 Editor 构建工具。路线 CSV 可从上一轮文档 Source/Course 取得。Strip 和 Tour 两个脚本分别替换编辑器测试入口 R162Runner，EntryTemplate 配合 R147Check 使用。文件按测试分开保存，不要同时把所有入口导入项目。选择与成绩测试使用隔离记录。

## 复算

在本目录执行下列命令，可由记录重算性能表、检查轨迹及生成试车册。需要 Python 3 和 NumPy。页面完整的浏览器测试还需 Playwright 和 Chrome。路径参数按本地检出位置调整。

```sh
python performance165.py
python ../Source/Drivers/verify.py "<工程>/Assets/NEW_R10/Resources/R164Line.bytes" ../Reports/Track0.csv ../Reports/Track1.csv ../Reports/Track2.csv Final165AltParkLeft_track.csv.gz Final165ParkRight_track.csv.gz
python ../Source/Race/verify.py "<团结编辑器>/Editor/Data"
python ../Source/Lighting/check.py "<工程>/Assets"
python web165.py .. --embed-only
```

原始 2160 帧和立体声缓存位于录制工作区。film165.py 用于有采集文件的环境，交付资料包括成片、镜头采集表和截图。比赛计时页面引用独立程序的统一输入数据，与录像帧率、选路和接触设置不同。司机在车内看到的文字和车外特写来自同一次录像。实体 VR 的双眼焦距、舒适度和帧率仍需硬件复测。
