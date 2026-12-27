# NEW R14.35 · 轮胎、制动盘与轮毂

展厅近景和玩家车辆复用 12 款轮系及现有材料槽。新增一张 256 × 512、RGBA8 线性图集，含手工构造的字形、浮雕方向和橡胶微粒。原始数据 512 KiB，含完整 mip 链的纹理约 683 KiB，所有轮组共用。脚本不依赖字体文件。VR RACING、TUBELESS、RADIAL 以及每款车自己的产品系列名称沿胎壁排布。改装轮圈后，系列名仍由车型决定。高速旋转时逐渐减弱字样和细颗粒，避免闪动。

动态轮胎以现有车轮接地法线、载荷、侧倾和压缩量控制胎肩鼓出与胎面贴合。压缩快于回弹，悬空时释放。轮胎材质随湿度降低漫反射并提升表面反射。制动盘按每个车轮的制动正功累计本场使用痕迹，摩擦环、钻孔、氧化边缘和热色分开处理。磨损仅用于显示，不改变抓地、热量或制动能力。静态展车保持初始表面状态。轮毂反射增加切向方向的亮带，保留自选金属颜色。

经济档略去浮雕和橡胶微粒采样。AI 车辆保留轻量几何与材料，按车型支承面约束胎底，近景提供胎肩、轮缘和高光。AI 未新增独立轮胎物理或逐盘磨损。湿地倒影的 AI 胎底和主画面使用相同的局部修正。没有新增渲染相机或轮组绘制批次。

## 独立检查

[接地数据](Contact.csv)基于 12 款轮系的 3 套真实网格，在归一化半径 325 毫米下，分别取 29 个旋转角、3 组载荷及 3 组倾斜角，共 9,396 次。使用网格顶点和位移公式复算支撑面。最后三列统计离平面 0.7 毫米内的胎面顶点前后跨度，粗网格会低估连续面积。该检查不含运行中的悬挂解算和地形误差。

[D3D11 阶段检查](D3D11.txt)覆盖普通、双眼和倒影路径。运行中可读取 R155Wheels.SidewallReady、Wear(i)、Compression(i) 与 BrakeHeat(i)。实体头显需另验。

在 Windows 上用 Python 复核。素材重建需要 NumPy 和 SciPy。着色器检查读取工程中的 URP 头文件及系统 D3DCompiler。

~~~powershell
$Resources = Join-Path $Assets NEW_R10/Resources
python -B mould175.py $Resources/R175Mould.bytes
python -B pressure175.py $Resources
python -B compile175.py $Assets R155Rim.shader
python -B compile175.py $Assets R162Rival.shader
~~~
