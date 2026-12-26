# NEW R14.17 · 复现与检查

## 工程与采样

使用团结引擎 2022.3.62t20、Windows x64、D3D11。获取所有 Git LFS 文件。使用工作副本，旁边建 VRwork/R14 和 VR_Art/R14_17_NEW，采集程序以工程目录为起点向上一级寻找 VRwork/R14。将 routeL.csv 放入该目录。画面和声音采样需要启用图形与音频。

1. 使用 [R157Check.cs.txt](R157Check.cs.txt) 作为编辑器入口，放到 Assets/Editor/R157Check.cs。每次只将一个测试文件复制到 Assets/R157Runner.cs。通过批处理启动编辑器并调用 R157Check.Walk，工作完成由测试代码退出，各次日志按下表命名保存在 VRwork/R14。展厅检查要把入口中的 RaceTest_NewTrack_2500 换成 NEW_R147_Showroom。
2. 基线取 R14.16 提交 2a4e7f17153712a06582e8f7cf5c3eaa863db1d3。主体对照照使用了同一批已有的测试改装配置。测试时 812 为蓝色，拉力车安装了灯架。批处理只读写 Library/R156ProfileQA 下的测试配置。模拟上车另用干净的批处理配置，测试后恢复原有测试配置。
3. 脚本操纵 PG.ICarControl 的油门、制动和转向。在平路上按 30 Hz 采样 347 帧，以静止帧 19 为基准。角度用车身方向向量投影计算。正俯仰为抬头，正侧倾为右侧抬高。另记录 114 帧短坡数据，取最后 14 帧的高度中位数作为回稳高度。城市侧拍采用更短的加速和制动段。全程采用 20 Hz 固定采样，跟随左支路中心线给出操纵指令，保留游戏的刚体、场景切换和触发器。该测试没有测量实时帧率。

| 脚本文件 | 日志 | 用途 |
| --- | --- | --- |
| Before.cs.txt / After.cs.txt | Before157.log / After157.log | 起跑区车身相片。旧版此脚本的城市行驶段会遇到路侧设施，只取静态照 |
| HallBefore.cs.txt / HallAfter.cs.txt | HallBefore157.log / HallAfter157.log | 12 辆展车的开门、等待、合拢与清理 |
| FlatBefore.cs.txt / FlatAfter.cs.txt | FlatBefore157.log / FlatAfter157.log | 拉开车距的独立平路和缓坡测试，录制同输入混音 |
| Drive.cs.txt | Drive157.log | 812 左支路全程和 10 个片段 |
| Ride.cs.txt | Ride157.log | 城市起跑处三车侧面跟拍 |

模拟头显检查单独使用 R147Check.cs 与 EntryTemplate.cs.txt。将后者的 __ID__、__RUN__、__FILM__ 分别替换为车型编号、运行目录名和布尔值，保存到 Assets/R147Runner.cs。依次用 0 / XR157_0 / true、5 / XR157_5 / false、10 / XR157_10 / false，调用 R147Check.Walk。单次执行完成后确认 XRTEST DONE errors=0。构建前移出临时测试代码并刷新工程。本轮切换脚本时曾有旧增量编译清单找不到移出的测试文件或未列出新类的诊断，刷新后重新构建，最终四场景构建未复现。Windows 构建入口是 VRRacing.EditorTools.BuildTools.BuildWindowsPlayer。

## 数据和声音

将这里的 Python 脚本复制到 VRwork/R14，从该目录执行。需要 Python 3、NumPy、SciPy；影片使用 PyAV，离线页验证使用 Playwright 和浏览器。先在 VR_Art/R14_17_NEW 下创建 Sound 与 Reports，复用同名审阅页。文件夹内的声音为实际游戏混音。WAV 统一短淡入淡出，未逐条归一化。

- ride157qa.py 读取两套平路、缓坡数据核对日志，生成 Suspension.csv 和逐帧数据。motion157page.py 将 30 Hz 数据写进离线审阅页。
- sound157qa.py 检查并导出双声道 WAV，对 3 至 6 秒的左右声道均值用 4096 样本 Hann 窗、50% 重叠的 Welch 方法统计能量。回火事件受控制器触发影响，可在重复运行时变化。
- film157.py Drive157、film157.py Ride157 和 movie157.py XR157_0 分别生成三段 MP4。原始连续画帧及浮点录音留在采集环境。影片只用于画面和音效演示，WAV 作为原电平对照。
- web157.py 检查正式对照页、图片、录音、影片和窄屏交互。AudioBench.cs.txt 顶部说明了如何单独运行音频微基准。其编译桩只供离线测试使用。

## 812 几何

使用 [body157.py](../Source/body157.py) 传入 R14.16 的 Assets/NEW_R10/Resources 和一个独立输出目录。再运行 [body157check.py](../Source/body157check.py) 检查前后两个目录。可选的第三个参数为工程旧模型导出的 shape/004.dat，用于额外的透镜和背板余量检查。该中间采样未随资料分发。前两项足以重建并核对三个资源的哈希。
