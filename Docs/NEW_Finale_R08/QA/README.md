# NEW R08 · 团结引擎批处理复测

这里保留测量时的核心代码和两份路线。交付版本将临时路径改到工程根目录下的 R08_QA，去掉了分段跳点、首次安装和临时调试代码。实际跑通两条线时，均从城市正常出生点出发。脚本只在独立批处理编辑器运行，测试后会退出该进程。

## 环境与运行

1. 使用已拉取全部 Git LFS 资源的 R08 工程副本。确认编辑器未占用该副本。在 Assets 下放入 R08Probe.cs，在 Assets/Editor 下放入 R08Trial.cs。两个文件均置于 UNITY_EDITOR 条件编译中。
2. 在工程根目录创建 R08_QA。复制本目录中的 left.csv 或 right.csv 到 R08_QA/stages.csv。每行存储段号、世界位置 x、y、z 和局部限速（米／秒）。跑另一线前先保存前一次的 drive.csv。
3. 执行下面的示例。路径按安装目录调整。由测试脚本自己在完成或中断后关闭批处理，命令行不要附加 -quit。

```powershell
$editor = 'C:\Program Files\Tuanjie\Hub\Editor\2022.3.62t20\Editor\Tuanjie.exe'
$project = (Get-Location).Path
$job = Start-Process -WindowStyle Hidden -FilePath $editor -ArgumentList "-batchmode -force-d3d11 -projectPath `"$project`" -executeMethod R08Trial.Drive -logFile `"$project\R08_QA\drive.log`"" -PassThru
$job.WaitForExit()
$job.ExitCode
```

| 入口方法 | 记录 |
| --- | --- |
| R08Trial.Drive | 通过项目原车的控制接口输入转向、油门、刹车。固定 20 次画面更新和 120 次物理步进每模拟秒，每约 0.2 秒写入 drive.csv。可选创建空文件 R08_QA/film.flag 输出 11 组 5 秒序列，左右路线均输出至 rightfilm |
| R08Trial.After | 进入主场景后让原车在隔离的平面复测 14 组键盘组合，记录至 after.csv。起始速度由实验设置，真实触发速度以首行 t=0 的记录为准 |
| R08Trial.Before | 输入序列相同，输出 before.csv。要复现旧版，先在另一份工程副本恢复 R07 原有的 KeyboardDriverInput.cs 和 ArcadeDriftController.cs。方法名本身不会替换代码 |
| R08Trial.Garage | 在起点调用场景中的切车器，逐辆检查 12 台车的方向、轮胎和起步，记录至 garage.csv。起点附近有 AI，检查结果应结合采样图片排除其他车辆的干扰 |

## 读数边界

- 路测按设计路线、原始路面中心点和终章里程数据提供参考方向，起点、穿门和场景载入由原游戏完成。脚本读回刚体位置并控制车辆，路测中不逐帧重设车辆位置。驱动控制器时，依赖真实按键的方向盘动画和附加仪表可能与自动驾驶输入不同步。
- 测试加速时每进入一帧会模拟 0.05 秒。为了给实际磁盘时间，桥上距起点 150 米以后、海底仍在异步载入时，脚本会每次休眠 12 毫秒。运行版未插入这项等待。路测完成只说明本机此次路线能走通，不能保证所有硬件都不会掉帧或漏载。
- 键盘测试用虚拟键盘，设置只影响测试中的输入系统副本。平面试验车在每组输入之前重置到同一起点与姿态。对照指标采用车辆朝向与水平速度方向之间的带符号夹角，触发阈值取绝对值。测试不接管用户真实键盘。
- 观察到 STUDY FINISH 表示到达终章 4,432 米位置，chimes=1 表示脚本调用了一次到站提示。批处理模式没有录制系统声音。请结合原始 CSV 和分段尾行核对。
