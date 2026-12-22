# NEW R13 · 资源与复测

## 资源位置

运行时文件在 Assets/NEW_R10 下。R13Cockpit.cs 负责车辆切换、机械响应、玻璃与接触阴影。R12Coach.cs 读取座舱网格与轴心，R10Fleet.cs 负责车后相机。R13Light.hlsl 和 R13Motion.hlsl 在共享的着色器目录。R13 更新了 R12Cabins.bytes 的内部格式以沿用原 GUID，需与本分支的读取代码配套。

NEW_R13.blend 可在 Blender 中检查每辆车独立的座舱零件和方向盘扩展。主车身、仪表底座等原项目资源仍在工程。对象按原编号分集合排列，R13_Shadow 和 R13_Response 两个点属性分别表示遮光量和机械通道。最终材质在引擎着色器中。生成器是几何源文件，直接改动 blend 后重新跑 bake.py 会覆盖同名文件，手工改模时另存一份。

## 离线重建

验证环境为 Python 3.13.17、bpy 5.1.2、NumPy 2.5.5、SciPy 1.18.1。先拉取 Git LFS 资源，在本目录运行 `python verify.py`。脚本在临时文件夹运行生成器，比较三份运行数据、33 个网格的拓扑和雨刮遮罩索引。若只拿到此文档包，可把游戏工程的 Assets 绝对路径作为第一个参数。

1. 将 Source 复制到工作目录。运行 `python bake.py`，读取 forms、cockpit、special、motion、occlusion、panels 和 Mounts。输出 NEW_R13.blend、triangles.csv、R13Field.bytes、R13Cabins.bytes。将后两份分别安装到 Resources/R13Field.bytes 和 Resources/R12Cabins.bytes，保留现有 meta。CAB3 为 20 个固定编号，每项包含 15 个轴心以及座舱和方向盘两段数据。顶点步长 18 字节，位置使用米，压缩法线之后是材质号、遮光值和动作编号。
2. 运行 `python lenses.py`，由 Fit.npz 中保存的镜框定位与前挡三角面生成 R13Windows.bytes。812 保留已有的专用玻璃。雨刮遮罩直接沿用 Resources/R13Park.bytes。原车网格拓扑没有变化时无需重新采样。
3. 如更换原车网格，parking.py 使用 scan.py 与 survey.py 读取原车的 datum/NN.dat 和 NN.tsv 测量文件。这些中间文件没有随包复制。需要完整的原版 20 车测量时，可在单独的 R12 工程副本中使用该版的 R10Inventory.Layout，再将生成的 datum 文件夹放到 parking.py 旁。检查新的网格命名、子网格槽位和连通分量筛选条件再更新遮罩。只运行本版的 Layout 会得到精简车单的测量。

## 运行回归测试

在独立测试工程副本中，把 ../QA/R10Probe.cs 放入 Assets，R10Inventory.cs 放入 Assets/Editor。将 ../QA/routeL.csv 与 right.csv 放入工程同级的 VRwork/R13 文件夹。输出均写入该文件夹，复测时使用空的输出目录并复制路线输入。用团结引擎命令行指定 `-batchmode -force-d3d11 -projectPath <工程目录> -executeMethod R10Inventory.Garage -logFile <日志路径>`。探针会从播放模式自行退出。换用 `R10Inventory.Left` 可复测 812 左支路。打包使用不含探针的工程。QA 目录在 Assets 之外。

视频生成使用 PyAV 19.1.0。film.py 以 VRwork/R13 为工作目录，读取 Garage 产生的 garage/GearNNNN.jpg 与 RainNNNN.jpg 序列。配乐来自 VRwork/R9/HeadlandMaster.wav，雨声来自测试工程 Resources/R11Drizzle.wav。输出目录为 VR_Art/R13_NEW。若使用不同的项目文件夹，可修改脚本中的输入和输出路径。运行 `python film.py controls rain` 编码并复查帧数、时长和音轨。
