# R12 复测与重新制作

## 运行时

工程沿用 Assets/NEW_R10 的文件与原 GUID。R12Coach.cs 按原车型识别结果选择网格组，并配合 R10Fleet、R11Cabins 和 R11Heritage 控制装配。运行时资源为 Resources 下的 R12Finish.shader、R12Cabins.bytes 与 R12Grain.bytes。右键观察位于 Assets/_Game/Scripts/View/DesktopCockpitCamera.cs。

## 模型与纹理

将 Source 中的 Python 文件、Mounts.json 和 panels.json 放入一个空工作目录。前者记录在游戏中取得的车辆坐标和安装基准，后者记录仪表和出风口尺寸。使用带 NumPy、SciPy 以及 bpy 5.1.2 的 Python 运行以下命令。

```
python bake.py
python grain.py
```

输出 NEW_R12.blend、R12Cabins.bytes、R12Grain.bytes 和 triangles.csv。Blender 文件按车型划分集合，只包含新增零件。装配设计使用毫米，工程顶点使用米。网格数据按固定件和方向盘或车把随动件分组。每顶点 16 字节，包含浮点位置、压缩法线和材质编号。纹理为 512 × 512 的线性 RGBA 数据。

## 编辑器测试

在独立工程副本中，将 R10Probe.cs 放入 Assets，R10Inventory.cs 放入 Assets/Editor。建立与工程同级的 VRwork/R12 目录，并将同目录下的 routeL.csv 复制到其中。使用 2022.3.62t20 编辑器，在工程未被占用时逐项运行。

```powershell
& $editor -batchmode -force-d3d11 -projectPath $project -executeMethod R10Inventory.Garage -logFile $log
```

- R10Inventory.Garage 循环全部 20 辆车。驾驶位、车门与中控截图、环视和试车帧输出到 garage 目录。每次测试会覆盖同名测试输出。
- R10Inventory.Look 通过编辑器虚拟鼠标发送右键拖动与松开，记录相机相对座位的偏转与回正误差。
- R10Inventory.Left 使用 routeL.csv 读取左支路，按路线速度、方向与横向偏差向车辆控制器提供驾驶输入。
- R10Inventory.Layout 用于测量车身网格和安装坐标。R11 参考帧来自接入 R12 前的游戏副本，保留当时的背景交通状态。
- 执行入口会自动退出。发布前移出两份测试脚本及其 meta，避免测试代码进入正式工程。

## 视频

使用 PyAV 编码，工作目录为 VRwork/R12。环境中另需已有的 VRwork/R9/HeadlandMaster.wav 母带用于环视配乐。在 VR_Art 下建立 R12_NEW 目录后，运行 python film.py tour drive。图鉴可直接在本地浏览器打开，视频不依赖测试脚本。
