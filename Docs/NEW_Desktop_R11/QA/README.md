# 桌面回归

在单独的测试副本中，将 R10Probe.cs 放进 Assets，将 R10Inventory.cs 和 R10Size.cs 放进 Assets/Editor。建立与工程目录同级的 VRwork/R11 和 VRwork/R11/shape，复制本目录的 right.csv 与 routeL.csv 到 VRwork/R11。关闭该测试副本编辑器后，以团结编辑器依次运行，每次指定一个入口。

```powershell
& $editor -batchmode -force-d3d11 -projectPath $project -executeMethod R10Inventory.Garage -logFile $log
```

- R10Inventory.Garage 会依次切车，记录静态、外部和动态画面，并保存每台车 60 张行驶帧。通过条件包括每辆仅有一个驾驶位总成、转向和接地有效、车辆有位移，切回 812 后原总成恢复。
- R10Inventory.After 和 R10Inventory.Left 分别走右线和左线。输出前缀是 after 和 left，保留模拟时间、路径、混音与相机耗时。行车测试在等待海底场景加载时可放慢墙钟时间。日志终点应为 STUDY FINISH m=4432 chimes=1。
- R10Inventory.Orbit 生成近景镜头和三档镜面测试，验证天气开启和恢复，截图在 studioOrbit。R10Inventory.NewStudio 可单独拍静态近景。
- 这些入口自行退出。R10Size.Export 用于提取建模输入，请额外使用 -quit。打正式包前，将上述三个脚本及其 meta 移出 Assets。

本次实测使用原车默认座位。测试不会穷举玩家调座、碰撞翻滚、所有转向角、所有车型跑完全程或低配显卡。
