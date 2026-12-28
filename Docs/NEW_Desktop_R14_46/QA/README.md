# NEW R14.46　回归与复算

建议先看[总览](../README.md)和[操作说明](../快速上手.txt)。这里的脚本只供复核，运行正式版不需要安装 Python 或编辑器。

## 离线复算

在这个目录用 Python 3.11 或更高版本运行下列命令，只读取同包数据，不需要联网。

```text
python -B verify186.py
python -B mountain186.py
python -B performance186.py
python -B captures186.py
```

- verify186.py 复核 [海底近车](../Reports/Ocean186.csv) 22 行、[座舱与声源](../Reports/Motion186.csv) 11 行、[后台循环间隔](../Reports/TestLoop186.csv) 11 行。海底分路比较车辆到两支中心线的空间距离，差值不到 12 米时按交会区处理。Raw186 中的 R164Line.bytes.gz 只保留复算所需的两段中心线。
- mountain186.py 复核[山路车距](../Reports/Mountain186.csv)。每 0.2 秒取样，segment 为 1。visible 是车辆激活位。近车的三维和沿路距离都不超过 80 米，前车还需沿路领先超过 2.5 米。entry10 指过门后前 10 秒。空窗为连续未满足条件的样本数乘以 0.2，不能由此判断眼睛实际看见了哪辆车。
- performance186.py 复核[各路段帧耗](../Reports/Perf186.csv) 24 行。wall_ms 是测试循环间隔，draw_ms 仅计相机绘制调用。按每组 0.05 秒模拟步长推进，实际耗时取主机计时。后台 640×360 快跑与 1600×900 主相机连续绘制分开记录，不能混合推算帧率。
- captures186.py 从四次连续绘制中找出海底超过 16.67 毫秒的间隔，按全程里程与每四步一次的车辆观测匹配。48 个样本和各自最近的截图里程采样相差 0–3 步。海底本段的 metres 和总里程 m 含义不同，使用后者进行配对。[读取逐项结果](../Reports/Captures186.csv)
- Raw186 含基准和修订版轨迹、驾驶输入、整程计时和观测。接触专项在[独立报告](../Reports/Contact186FinalRearWildChasePark.txt)中，未计入 11 场主表。车距明细的最长空窗按采样网格计算。Racecraft186.csv 的定距跟车仅考察 0、1 号车和 2 至 17 公里的指定范围。

## 需要原工程的检查

[参数清单](Inputs186.txt) 中每行首列是用例编号，余下是测试程序参数。替换日志文件和输出目录占位符，每次使用独立日志。R162Builder.Make 按 VR168_DIR 指定的输出位置构建 Windows 诊断程序，包含展厅、城市赛道、独立桥段、海底隧道。R162Probe、R162Timings、R147Runner 与编辑器脚本仅供诊断，日常运行无需复制进 Assets。旧基准探针以 txt 保留。源程序和资源依赖原工程的团结编辑器、场景、录音库、URP 包和资源设置。

[正常上车](../Reports/Board186Verify.txt)和[快捷上车](../Reports/Board186Fast.txt)、八组键盘输入和三次模拟入座在首个候选版完成。之后仅改 AI 出弯速度判断。修订版重新执行 11 场整程、侧撞专项、两组新版连续绘制和 812 三连弯。模拟姿态检查不使用头显。键盘记录是脚本输入。慢速脚本故意拉开车距。

[动力声音](../Source/Motion/README.md)覆盖 3,456 个合成块，限幅只针对动力声源，混音总线仍需单测。[鳍部与声音](../Source/Effects/README.md)覆盖五段既有发声、七档更新率与三档相对速度。[弯道回追](../Source/AI/README.md)记录模拟道路自检方法。Source/AI/Corner186.ps1 的相对路径按协作仓库目录解析，单独使用评审压缩包时需要提供相同结构的工程源码。

## 发布核对

移除诊断脚本后，编辑器缓存过期引用曾报 CS2001，首轮虽返回成功仍未采信。重新刷新并构建后 0 错误。23 条着色器警告包含传送门、部分车漆和内饰、URP 及海洋材质，详见[完整警告列表](../Reports/Build186.txt)。检查正式程序集包含本轮功能，且排除专用诊断类型。运行包有 201 项文件，逐项与构建目录和说明文件核实。解压后再启动一次。

[测试构建](../Reports/Bench186_Revision.txt) · [正式启动](../Reports/Launch186.txt) · [解压启动](../Reports/VerifyExtract186.txt) · [Windows 包 SHA-256](../Reports/Windows_14_46_SHA256.txt)
