# R14 制作文件

## NEW R14.4 环境光、玻璃与脚窝

1. 在本版工程副本中放入 QA/R144Survey.cs 到 Assets/Editor，准备同级目录 VRwork/R14/LightBase，并复制 QA/routeL.csv 到该目录。以团结引擎批处理运行 `-executeMethod R144Survey.Save -quit`。只读测量主场景中的主要地形和建筑包围盒，输出 survey.dat。此中间文件只用于烘焙。
2. 在 Source 目录执行 `python daylight.py <含survey.dat和routeL.csv的目录> R144Light.bytes`。用场景太阳方向、建筑包围盒、岩体和道路三角形，从路面上方 1.6 m 向太阳、左右天空与上方做遮挡检测。沿弧长约 6 m 采一个断面，横向偏移为 −6、0、6 m。滤波后量化为 8 位并保留断面空间位置。桥、海底和终章由 R144CabinLight 根据区域和车体位置处理，无需新增实时阴影贴图。
3. sidekit/panes.npz 保留原车前门玻璃的局部采样，bake_windows.py 读取 R13Windows.bytes，并将侧窗的边缘距离、坐标和前挡布局写入 R144Sides.bytes 所用的几何数据。网格法线在引擎载入时计算。verify.py 覆盖侧窗和原有六份资源。顶棚和足舱都并入 R12Cabins，原有座舱渲染器数量保持不变。
4. 对照使用提交 8a5b7b3 的 R14.3 工程及去掉 LightBase_ 前缀的两份 QA 探针。正式探针运行 R10Inventory.Garage 和 R10Inventory.Left，输出到 VRwork/R14/Light。复测时在本版使用 LightBase_ 对应的同一组探针，把两份脚本中的 LightBase 路径改成 LightSolo，另放一份路线文件，执行 R10Inventory.Left。Camera_14_4.csv 中编号 −1 为全部采样点的汇总。将 routefilm.py 放到 VRwork/R14，读取 Light/left/Travel0000.jpg 至 Travel0799.jpg 和 ../R9/HeadlandMaster.wav 合成展示视频。QA 脚本均位于 Docs，打包前移出 Assets。
5. Driver.csv 中 original_vertices 表示附加顶棚前的固定网格顶点数，已经包含 footwell_vertices。drivercheck.py 复核相对枢轴的运动位置，允许油门和制动踏板与枢轴整体重新定位。以本轮测试时的 12 个眼点复测顶棚视界，转向件与上版逐项一致。

## NEW R14.3 驾驶位

- cabin/NEW_R14_Seats.blend 保存含新部件的驾驶位和转向套件。softtrim.py 按毫米定义皮革软包的凸度、圆角和仪表罩。canopy.py 按车型生成前顶棚和 A 柱，按各车头顶内表面采样补偿内衬曲率，保持原有玻璃和后舱独立。
- contact.npz 由原座舱内饰的局部不透明三角形生成，仅用于离线烘焙。顶点以四分之一毫米为单位保存，已剔除替换的后排和旧赛车座椅。烘焙时从 64 个球面方向按法线半球积分，混合 34 mm 和 135 mm 遮蔽距离，方向盘、后舱仍独立烘焙。体积保持 120 × 72 × 88 个 R8 体素，对前舱固定件按三个尺度滤波并上移 85 mm。动态件不写入固定体积。
- Reports/Driver.csv 里的 original_vertices 是这一版合并顶棚之前的驾驶位顶点数。contact_triangles 仅为烘焙参考面，不会增加游戏绘制量。AO 列统计整个固定网格，包含被遮住的底面。
- 在 Source 下执行 `python drivercheck.py <R14.3的R12Cabins.bytes> <本版R12Cabins.bytes> ../Reports`。脚本检查闭合边、动态部件位置、转向件二进制数据、枢轴和顶棚视野。按 DriverEyes.csv 记录的车体局部眼点，向前左右各 15° 每 1° 测一次，仰角及水平侧向按 0.25° 递增，射线长 1.3 m。结果里 60° 仰角和 85° 水平侧向表示扫描到上限时未命中。
- 历史对照以 992c5f0 为 R14.2 基线。用当前测试探针在其副本中执行 R10Inventory.Review 并单独保留输出。R14.3 的 Garage 会输出 Glance0000 到 Glance1439，复制 glance.py 到 VRwork/R14 下运行可生成驾驶位展示视频。视频为脚本控制的视线移动，镜头在原始司机座位，按每秒 24 帧合成。

- cabin/NEW_R14_Rear.blend 是 R14.2 后舱源文件，按车号分别保存独立的后舱模型。cabin/rear.py 生成座椅与侧围，utility.py 生成双座、竞赛车和货厢。backbake.py 导出 R14Rear.bytes 并写入遮蔽值。mask_back.json 按原车车身网格的顶点数量、材质槽与索引范围标记要隐藏的旧后座。若重新导入原车后顶点顺序发生变化，应重新核对这些范围。
- NEW_R14_812.blend 保存了实际车身网格和分离法线，左右翼子板有独立的顶点组。Blender 中的车漆用于查看模型，游戏的清漆计算在 Assets/NEW_R10/Resources/R10Enamel.shader 中。
- cabin/NEW_R14_Seats.blend 按车型编号保存座舱和单独的转向件。R13_Shadow 和 R13_Response 是网格属性。车身和座舱分别导出。原有主体及部分仪表、拨片、按键和座椅留在项目里，单独打开这两份源文件无法显示整车。
- R14 沿用 R13 车型编号。主场景提供 12 辆可驾驶车辆。其余 8 个编号为可恢复的存档位置，详见 ../Reports/roster.json。

## 重建与对照

使用 Python 3.13、bpy 5.1.2、NumPy 2.5.5 和 SciPy 1.18.1。输入来自 R13 提交 `1d252be6da729acdf77fb1e6137a21da7d290142` 和本版工程，两个目录都需要完整的 LFS 对象。用下面的命令在临时目录中重建并逐字节比较，参数分别指向两个版本的 Assets/NEW_R10/Resources。

```text
python verify.py <R13资源目录> <R14资源目录>
```

1. 车身使用 R13 版本的 R10Kit.bytes 作为 R13Kit.bytes。运行 refine.py。reference.npz 保存原有轮拱修形前的几何基准。panels.py 对左右前轮外缘分别拟合，再以实际边界生成卷边和回折。refine.py 在连续可见曲面内分割较长的边，保护分缝和尖锐倒角。输出 R14Kit.bytes 在游戏中沿用 R10Kit.bytes 的名字和 GUID。blender.py 生成可编辑的车身文件。
2. cabin/bake.py 由 handwheel.py、seat.py 和 tailor.json 生成握圈、辐条、侧翼和玻璃边条，复用 R13 的闭合放样和环境遮蔽工具。尺寸单位为毫米。执行前请在副本中工作，脚本会写出同名 blend。cabin/apply.py 的两个参数分别是 R13 资源目录和临时输出目录，生成 R12Cabins.bytes、R13Field.bytes 和 R13Park.bytes。最后一份数据控制驾驶位隐藏的原雨刮及三款原车的方块座椅。
3. district.py 用 R13 的 R10Places.bytes 和输出文件路径作为参数。sites.json 保存按街道、墙面和地形射线取得的安装点和法向。原有场景块完整保留，新增数据写在末尾。道路净距按采样点估计，仅用于美术摆放。
4. film.py 与 steering.py 读取测试工具输出的环拍和驾驶位序列，以 PyAV 19.1.0 编码。音乐使用已有的 HeadlandMaster.wav，本地工作目录为 VRwork/R14，音频位于 ../R9，视频放入 ../../VR_Art/R14_NEW。

## 游戏内测试

在测试工程副本中，将 ../QA/R10Probe.cs 放入 Assets，将 ../QA/R10Inventory.cs 放入 Assets/Editor，将 ../QA/routeL.csv 与 right.csv 放入工程同级的 VRwork/R14/Light 文件夹。运行团结引擎 2022.3.62t20，使用 `-batchmode -force-d3d11 -projectPath <工程路径> -executeMethod R10Inventory.Garage -logFile <日志文件>`，进入播放模式后测试工具会自动退出。

- Garage 使用编辑器虚拟键盘注入 W、D、A、S、空格，条件包括挡位变化、脚刹、手刹、转向轴对齐和可见转角大于 5°。切换到追尾视角检查座舱额外部件的隐藏情况，再切回 812。按键时长固定，不等同于打满方向。
- Orbit 从前轮拱、灯组和整车三个距离录制环拍，检查 3 档后视镜及阵雨。随附视频录于本轮车身和场景改动完成后、方向盘细调之前。
- Left 使用自动路线控制器，执行左支路到云港的终点检查。相机计时包含强制同步读回，和头显帧率或日常平均帧率的测法不同。
- 发布构建在不含测试脚本的副本中进行，测试脚本和生成器只放在 Docs 下。

## 握圈测量

以提交 323df74 中的 R12Cabins.bytes 为初版对照，sections.json 保存每个转向件内的握圈起始位置。运行下列命令复核主体截面。812profile.json 是早期的参考轮廓，修订版由 handwheel.py 定义圆弧和底部过渡。游戏内方向盘视角测试及运行记录见 QA。Before_ 前缀的两个文件用于单独的 R13 副本，放入测试工程前去掉文件名前缀，准备同级的 VRwork/R14/Base13 目录及路线输入。

```text
python roundcheck.py <初版R12Cabins.bytes> <修订版R12Cabins.bytes> Sections.csv cabin/sections.json
```


## R14.1 内饰材质

Resources/R14Interior.asset 保存三个既有贴图的引用。由 R14CabinSurface.Prepare 在编辑器创建，提交的工程已包含引用。R14Surface.hlsl 在物体局部坐标中采样，使用 A、G 两个通道解码法线方向，R 通道控制粗糙度。高档和标准档开启，节能档跳过新增贴图采样。皮革和短绒保留不同的表面起伏与边缘光。仪表刻度、挡位、灯条使用已有的遥测数据。DashboardSlots 使用原车层次，切换到外部视角时 8 款 R08 车恢复原有车身和近景材质。

要复现 R14.1 后舱基线，请在 ca1d72a 工程副本上使用去掉 PriorCabin_ 前缀的两份测试文件和 R10Inventory.Review，输出位置是 VRwork/R14/RearBefore/review。R14.2 及之后在 R10Inventory.Garage 录制每辆车的回头实拍。测试脚本只在编辑器验证时加入，打包前移出 Assets。

本次随附的 steering.py 从 VRwork/R14/Interior/garage 读取转向序列。如按上面的通用探针设置复测，将 garage 放在该子目录下，或将脚本的相对路径指向新的采集目录。
