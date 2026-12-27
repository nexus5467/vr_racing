# NEW R14.36 ｜ 港湾车展

[互动实拍对比](Review.html) · [快速上手](快速上手.txt) · [Windows 构建清单](Reports/Windows.txt) · [运行包 SHA-256](Reports/Windows_14_36_SHA256.txt) · [历次署名](CREDITS.txt)

本轮从 R14.35 提交 `f1b3eed7297a01e9578b26bb0a159c44e4495489` 继续制作。检查分支为 `art/new-desktop-r14`。检出完整的 Git LFS 文件后，本地打开 Review.html，保留同目录的 data.js、Frames、Reports 和 QA。游戏运行程序和交付 ZIP 留在本机。协作仓库含本轮工程改动及评审源文件。

![港湾车展实拍](Frames/NewFront.png)

## 先看车门，再坐进去

1. 在左侧 812 车门前，比较[旧把手](Frames/OldHandle.png)、[第一轮试装](QA/InitialHandle.png)及[本版近景](Frames/NewHandle.png)。两侧旧深槽与独立凸片拆掉，按每侧 12 条原车边界重新构面。原有门轴和驾驶侧释放动作保留。副驾固定把手和锁芯压圈不随驾驶门移动。凹槽上沿的亮暗过渡已复拍，强光下还可见细拼缝。17 档释放角的离线握把采样通过，未覆盖所有极端角度或损伤状态。
2. 沿门板走到[后翼子板](Frames/NewHaunch.png)和[尾段](Frames/NewTail.png)。展厅版车身从 167,490 增至 184,466 面，玩家驾驶版从 133,584 增至 143,812 面。近景加密集中在凹槽、前后翼子板、腰线和尾部，保留低档回退。[812 几何报告](Source/Body/README.md)
3. 从[前挡外侧](Frames/NewGlass.png)看向方向盘，再比较原位[关门](Frames/NewShut.png)和[开门](Frames/NewOpen.png)。环境采样使用实际展厅建筑及灯具，清漆层衰减和底层亮片随视角变化。振幅受像素覆盖率约束。近距离桌面 PC 额外读取不透明画面，按两层玻璃的厚度估算折射。该路径不覆盖透明物体之间的多次折射。座舱补光根据开门侧、门角和表面朝向改变。新皮纹在方向盘、门板、座椅和中控用料之间共享。[材质和光照复验](Source/Studio/README.md)
4. 观察 [PG86](Frames/NewCoach.png) 的窗胶、轮眉和保险杠导流件，[S34](Frames/NewSky.png) 的灯罩、中冷器和前铲，以及 [GMS](Frames/NewGms.png) 的格栅、灯框和牵引耳。三辆车的展厅附件各合并为一批，近景启用。第一版日志中 S34 灯罩偏差为 23.512 毫米，发现是参考点常量有误。用实测点更正后，三车展厅校验误差均小于 0.1 毫米。实车驾驶位不绘制外部批次。装饰不参加碰撞、损伤变形或物理牵引。[三车实测说明](Source/Coach/README.md)
5. 在[车展大厅](Frames/NewHall.png)向外看，可见新增加的退台楼群、临水塔楼和渡轮码头。近景环境采样与展台光追独立。按 R 仅切换桌面 812 石材地面局部硬件反射。采集内容不含其他车辆和 UI，快速走动或切换展位可能产生短时反射变化。

三个玩家车外视角各拍摄 14 张，均确认装配。评审包选取以下六张实拍。

| 车型 | 行驶中的外观 | 停车近景 |
|---|---|---|
| PG86 | [左前方](QA/Facets176Photo9_RunFront.jpg) | [灯与格栅](QA/Facets176Photo9_StandNose.jpg) |
| S34 | [左前方](QA/Facets176Photo10_RunFront.jpg) | [灯与中冷器](QA/Facets176Photo10_StandNose.jpg) |
| GMS | [左前方](QA/Facets176Photo11_RunFront.jpg) | [灯与牵引耳](QA/Facets176Photo11_StandNose.jpg) |

## 体验和性能

| 项目 | 验收实况 |
|---|---|
| 正式版 | 团结引擎 2022.3.62t20，Windows x64，4 场景，0 错误。检查正式程序集、插件与资源。入口距离约 7.8 米，局部环境采集在约 6.6 米内启动。初版检测脚本在入口误要求近景功能立即启动，已拆分为入口和测试版近景两项验证。解压运行包后启动 12 车展厅并核对 Vulkan 局部反射 |
| 发车到入库 | [10 场脚本回归](Reports/Race.csv)，含四、六、八车及三档难度与对抗，共 74 辆次完赛、10 场玩家入库，8 次失控恢复，未采到玩家侧撞 |
| 车辆 | 全部 12 款车驾驶位与轮组远近分级、[常规上车](Reports/Board176Verify.txt)及[快速路径](Reports/Board176Fast.txt)通过 |
| 头显相关 | [812](Reports/Seat176_0.txt)、[PG86](Reports/Seat176_9.txt)、[GMS](Reports/Seat176_11.txt)模拟 XR 入座、转头、改装、车门、雨夜和车数切换。检查了模拟状态下关闭新增桌面采集与折射。没有安装或配置 OpenXR，未实测实体设备 |
| 桌面 | i7-12650H、RTX 4060 Laptop、D3D11，1440p 原生、极致画质、雨夜八车，关闭垂直同步和 DLSS。两版各 772 帧，前台应用循环 212.13 → 207.99 FPS，GPU 均值 4.644 → 4.735 毫秒，循环 P99 6.098 → 6.475 毫秒。未获得显示器实际呈现率 |
| 海底 | 1600 × 900 均衡档八车离屏重放，三工况、两顺序，旧版和新版各 14,718 个海底帧。1,202–4,450 米的纹理管理均值下降 34.2%，完整海底该阶段下降 22.2%。纹理峰值增约 1.33 MiB。海底整帧均值 2.877 → 3.091 毫秒，不能认定全程更快 |

第一轮 1440p 测试窗口未获得焦点，保留[原始摘要](Reports/InitialGPU176.md)。正式比较使用前台三次检查均通过的[重测数据](Reports/GPU176.md)。这是短程样本。海底预算首版会随物件数量增加过早退出，修订版按实时巡检周期决定是否恢复。反序干地组出现三帧超过 16.67 毫秒，其中 642 米一帧为 41.517 毫秒，另两帧在出水前。测试日志、主机调度和提交等待均可能影响结果。参见[长帧分析](Reports/Findings176.md)、[首轮汇总](Reports/Streaming176.csv)、[反序汇总](Reports/Retry/Streaming176.csv)和[帧间隔表](Reports/Repeat176.csv)。

## 复核入口

[交付资产](QA/changes176.txt) · [展厅日志](Reports/Gallery176New.txt) · [十二款车分级](Reports/Tiers176.csv) · [解压启动验证](Reports/Extracted.txt)

新增类和移除探针时，编辑器旧清单曾产生缺失脚本及新类未识别错误。刷新后重新构建。最终将皮纹函数返回值显式初始化，复编完成后该函数的未初始化警告消失，并重新跑了 [812 模拟入座](Reports/SeatRecheck176.txt)。[复拍差异](Reports/SeatComparison176.txt)包含两次运行的动态雨滴与灯光变化。桌面测时、对照图片与赛事回归取自初始化写法修订前的同轮测试版。既有仪表路径仍有整数运算与 CabinFace 相关编译警告，见[独立编译记录](Source/Studio/Shaders.txt)。

在 QA 目录运行 `python -B recheck176.py` 复算桌面、海底与反射缓冲数据。图像检查需要 Pillow 和 NumPy。运行 `python -B web176.py --check` 复验离线交互，需要 Playwright 及 Chrome。评审文件的相对路径与 SHA-256 记录在同目录 SHA256SUMS.txt。
