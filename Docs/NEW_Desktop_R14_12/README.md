# NEW R14.12 · 港湾车展灯光与清漆

[灯光短片，23 秒，静音](NEW_R14_12_Lighting.mp4)　[812 模拟上车，约 15 秒，游戏原声](NEW_R14_12_Entry.mp4)　[互动对照页](Review.html)　[操作说明](快速上手.txt)

本轮在展厅内更新 12 辆车的前后灯组件、车漆和展位照明。车手靠近并看向车辆时，展位提亮，解锁触发琥珀色双闪，再转入常亮迎宾状态。走到车尾可以看后灯内部结构和地面的红光。比赛场景中的车灯、后视镜和驾驶物理沿用上一版。

拉取 Git LFS 文件后，在浏览器打开本目录的 Review.html。每辆车提供 10 组 R14.11 与 R14.12 的同机位对照，包括熄灯、双闪、迎宾、车头、车尾、侧面清漆和开门。拖动分隔线看新旧差异，或切到“只看新版”。页面下方可播放两段视频。

![12 车迎宾前灯](All_head.jpg)

## 这轮新做的部分

- 依据原有灯片和车壳曲面制作透镜、反光罩、导光条及分段灯具，保留各车型原有轮廓。812 的投射透镜沿原灯筒轴线对准，V8 快背保留四圆灯，拉力车保留中央辅助灯。PG86 停车时跳灯盖闭合，白光由前杠灯发出。
- 车尾分别拟合左右侧曲面，组成边框、红色灯带、灯珠阵列和转向灯。原始灯片作为衬底，停止整块发光。修正了 812 的车牌受尾灯颜色影响、拉力车的原饰板遮住灯片等问题。
- 车漆分开计算彩色底漆和清漆，反射展厅原有顶灯、窗格和两侧的长条灯。亮色漆面保留高光余量，PG86 与 S34 在有色涂装区域单独增强清漆。812 前保险杠下唇的上沿原先穿入外壳，已在展厅网格副本上将命中的 8 个顶点下移 4.5 毫米。
- 每个展位添加一暖一冷两条悬挂柔光灯，灯面约 3.6 米 × 0.14 米，离地约 3.55 米。车漆、后视镜与展台地面使用相同灯位。地面受光根据车型灯距、解锁时序和观察位置估算。未增加实时反射摄像机或逐车实时阴影灯。
- 全部前灯合计 48,506 个三角面，后灯合计 95,494 个。每车前后各一个渲染器，同类共享材质。前灯保持显示，后灯细节在超过 16 米后隐藏，回到 14 米以内恢复。24 根灯条连同吊装件合并为一份网格，共 2,928 个三角面。以上是资源统计，实际帧率还需用目标设备测量。

![12 车迎宾尾灯](All_tail.jpg)

## 画面对照

| 车辆 | 原版 | 新版 |
| --- | --- | --- |
| 812 GTS | [前灯](Frames/old_head00.jpg) · [尾灯](Frames/old_tail00.jpg) | [前灯](Frames/new_head00.jpg) · [尾灯](Frames/new_tail00.jpg) |
| V8 FASTBACK | [前灯](Frames/old_head01.jpg) | [前灯](Frames/new_head01.jpg) |
| ELECTRIC GT | [尾灯](Frames/old_tail02.jpg) | [尾灯](Frames/new_tail02.jpg) |
| RALLY HATCH | [尾灯](Frames/old_tail05.jpg) | [尾灯](Frames/new_tail05.jpg) |
| PG86 | [前灯](Frames/old_head09.jpg) | [前灯](Frames/new_head09.jpg) |
| S34 | [尾灯](Frames/old_tail10.jpg) | [尾灯](Frames/new_tail10.jpg) |
| 展厅全景 | [原版](Frames/old_hall.jpg) | [新版](Frames/new_hall.jpg) |

## 验证和局限

[原版基准](Reports/Before152.txt) · [12 车灯光巡检](Reports/Final152.txt) · [812 左舵](Reports/XR152_0.txt) · [PG86 右舵](Reports/XR152_9.txt) · [媒体与资源校验](Reports/Checks.txt) · [Windows 构建及启动](Reports/Windows.txt) · [本机试玩包校验值](Reports/Windows_14_12_SHA256.txt)

团结引擎 2022.3.62t20、Windows、D3D11。对照画面隐藏界面提示。灯光短片用脚本控制展厅观察机位，690 帧，以每秒 30 帧编码。812 的演示使用模拟头姿、模拟确认按键和原项目音频，457 帧，48 kHz 双声道，赛道段使用桌面相机。两段均为 1440 × 810 的单眼画面。录制帧率不能用于推算 VR 性能。当前没有可用的 OpenXR 运行时，真实双眼显示、立体高光闪烁和帧率仍待设备验证。

反射和地面光斑使用近似计算。812 翼子板、门缝附近的高光仍受原有法线影响。拉力车、Targa 和宽体车从斜角看，原灯筒边缘可能有少量弧形遮挡。

## 资源和复测

1. Source/apertures.npz 保存了拟合使用的灯片和相邻局部网格。安装 NumPy、SciPy、scikit-image 后，在独立输出目录中运行 python 路径/front.py 与 python 路径/tail.py，可重建 R152FrontOptics.bytes 与 R152TailFit.bytes。本轮已逐字节校验生成结果。正式资源位于 Assets/NEW_R10/Resources。
2. 展厅入口是 Assets/Scenes/NEW_R147_Showroom.unity。工程副本中将 QA/R147Check.cs 放入 Assets/Editor，再选择一种测试脚本放入 Assets。用 -batchmode -force-d3d11 -executeMethod R147Check.Walk 启动，测试会自行退出。
3. 灯光巡检使用 QA/R152Runner.cs，输出位于工程同级 VRwork/R14/After152。若需静音短片帧序列，在 VRwork/R14 内创建空文件 tour152.flag。视频运镜只存在于测试脚本中。
4. 模拟上车使用 QA/EntryTemplate.cs.txt，替换 __ID__ 为 0 或 9，__RUN__ 为输出目录名，__FILM__ 为 false，保存为 Assets/R147Runner.cs。选择 0 和 true 可生成 812 画面与原始立体声音频。正式构建不包含测试脚本。
