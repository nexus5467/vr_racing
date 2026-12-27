# NEW R14.32 · 独立硬件光线查询

**实机通过。** 在 NVIDIA GeForce RTX 4060 Laptop GPU 上，用 Vulkan 的 `VK_KHR_ray_query` 与 `VK_KHR_acceleration_structure` 实际构建加速结构、从计算着色器发射光线、等待 GPU 完成并读回结果。设备报告 Vulkan 1.4.357，应用使用 1.2 接口和扩展。

![812 车漆外壳的 GPU 命中深度，近处暖色、远处冷色](Depth.png)

上图按返回的射线长度着色。输入仅含游戏的 812 车漆外壳和画面外的校准三角形，黑色区域包括未包含的轮胎、座舱、玻璃和灯具。测试程序独立于团结引擎和正式版。此次没有测整条赛道的光追反射、阴影、GI、降噪、DLSS、VR 或 DXR，也没有单独采集 RT 核心利用率。

## 输入与核验

- 从项目 R10Kit.bytes 的首个网格读取 65,479 个顶点和 118,184 个三角形，去除附带法线与纹理字段。额外放置标靶一个。BLAS 为 8,272,512 字节，单实例 TLAS 为 2,048 字节。
- 每次分派 640 × 360 共 230,400 条光线。首三条为校验，中心命中标靶，第 118,184 号三角形（从零计）距离 4.0，重心坐标 (0.25, 0.5)。第二条横向偏离未命中，第三条仅允许 3 米也未命中。
- 其余 230,397 条为独立主射线，22,439 条命中，207,958 条未命中。反投影所有车壳命中点，最大偏差约 0.002 mm。双精度 CPU 单独检查 24 条命中、24 条未命中，每条对原网格遍历全部三角形，48 条分类一致，最近交点最大距离差约 0.0011 mm。毫米数仅描述两种计算结果的数值一致性。
- 同一命令缓冲内连续分派 13 次，在 GPU 上用时间戳计时。去掉首次，后 12 次中位数 0.281 ms。只含该静态网格的一次计算分派，没有把加速结构构建、读回、显示、完整光照或场景更新成本算入。不能推算为游戏帧率。

## 复验

随附 [GPU 结果与时间戳](Result.json)、[CPU 对照样本](Samples.csv)、[读回数据](readback.raw.gz)、[HLSL](R172Ray.hlsl)、[编译接口](compile_ray.py) 和 [独立测试](raylab.py)。读回为小端 640 × 360 像素，每像素 16 字节，依次为 uint32 三角形索引、float32 距离及两个 float32 重心分量。未命中索引为 0xffffffff。其他字段为零。

Windows x64，在此目录打开 PowerShell。示例以已安装的 Python 3.13、NumPy、可用 Vulkan 运行时以及项目自身依赖为前提。先将环境变量 VR_ASSETS 设为本机工程 Assets 目录。需要重发射线时，再将 DXC_DLL 设为已安装编译器所在的 dxcompiler.dll 文件路径。此次使用团结编辑器安装目录中的 Editor/Data/Tools/dxcompiler.dll。随包未复制厂商 DLL、SDK 或模型本体。

~~~powershell
$mesh = Join-Path $env:VR_ASSETS 'NEW_R10/Resources/R10Kit.bytes'
python -m pip install vulkan==1.3.275.1 numpy
python -B raylab.py $mesh --check
python -B raylab.py $mesh --dxc $env:DXC_DLL --out ./replay
python -B raylab.py $mesh --out ./replay --check
~~~

[光线查询接口](https://docs.vulkan.org/refpages/latest/refpages/source/VK_KHR_ray_query.html)与[加速结构构建接口](https://docs.vulkan.org/refpages/latest/refpages/source/vkCmdBuildAccelerationStructuresKHR.html)使用 Khronos 定义。DXC 编译接口参照 [Microsoft dxcapi.h](https://github.com/microsoft/DirectXShaderCompiler/blob/main/include/dxc/dxcapi.h)。
