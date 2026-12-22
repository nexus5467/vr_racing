# NEW · R07 ｜ 云港终点站、海底与原车内饰

[增补包](NEW_R07_Whitebox.unitypackage) · [终章视频 20 秒](NEW_R07_Harbour_20s.mp4) · [利维坦游动 8 秒](NEW_R07_Swim_8s.mp4) · [同机位对照](Compare.html) · [材质浏览](MaterialLibrary/Browse.html) · [建模源文件](Blender)

本轮从 [R06 提交 68d04b6](https://github.com/nexus5467/vr_racing/tree/68d04b6b1dec8afca2661dc044ae3ddfc7f6ab8e/Docs/NEW_Whitebox_R06) 继续。R07 是分项增补包。云港和石林依赖已安装的 R06 对应场景层。车内曲面和海底功能能在含原车或利维坦的原工程中单独运行。之前完成的主赛道、雪山、岛屿、地标、飞艇、车辆及传送门没有重复打包。

![云港终点站](Frames/Station.jpg)

## 快速试装

通过 Git LFS 拉取本目录的大文件，或从 GitHub 文件页下载完整的 [NEW_R07_Whitebox.unitypackage](NEW_R07_Whitebox.unitypackage)，大小为 7,409,777 字节。团结引擎选择 Assets → Import Package → Custom Package。原项目为 2022.3.62t16，验证使用 2022.3.62t20 与 URP。在编辑模式打开场景副本，设为活动场景，再使用 **Tools → VR Racing → NEW R07**。

| 菜单 | 在哪里运行 | 操作 |
| --- | --- | --- |
| 1 · Add market and tram | 比赛场景副本 | 先用 [R06 安装说明](https://github.com/nexus5467/vr_racing/blob/68d04b6b1dec8afca2661dc044ae3ddfc7f6ab8e/Docs/NEW_Whitebox_R06/README.md) 第 3 项安装终章。R07 可识别完整 NEW_R06_Finale，或已挂 NEW_R06_SkyDistricts 的 NEW_R04_Finale。在该根节点下增加云港。 |
| 2 · Fit armour | Ocean_Tunnel_Track 场景副本 | 选中 Hero_MoonHarvest_Leviathan_Main 实例，生成躯干、上颌、下颌的蒙皮附加件。保留原动画和控制器。建议只给主角装配。 |
| 3 · Round the selected 812 | 比赛场景副本 | 选中玩家 Ferrari812_Race。保留原 10 个材质槽，替换该实例的 interior_car 网格引用。原始网格保留，R06 方向盘、座椅和开关继续沿用。 |
| 4 · Grow natural details | 比赛场景副本 | 需要活动的 NEW_R06_Forest，增加崖壁细节与迎风松。 |
| 5 · Place ocean gardens | Ocean_Tunnel_Track 场景副本 | 依赖世界坐标不变的原版 Ocean_SeabedTerrain，增加海床珊瑚带。 |

导入不会自动修改场景。菜单不自动保存，场景操作可以撤销。第 2、3 项按本地原件生成网格并保存在 `Assets/NEW_R07_Generated/`，撤销场景操作时已生成的资产文件会保留。若原车网格或骨架经过另行更换，应先核对兼容性。海底场景副本不会自动替换正式比赛的串流目标。

[安装脚本](Source/NEW_R07_Setup.cs) · [内饰曲面](Source/R07Curves.cs) · [蒙皮拟合](Source/R07Reef.cs) · [缆车运动](Source/R07CloudTram.cs)。这些源文件已包含在试装包内。请勿另行重复复制到 Assets。

## 终章优先

在终点直道两侧增加 14 段悬挑站台、钟楼、缆车塔、发车时刻牌和街铺。在 R06 的 5 座岛沿外廊上补住宅、茶摊、果铺、邮局、行李和室外座位。缆车横跨终点前方，往返 58 米跨度，周期为 30 秒。它只做场景运动。没有给玩家相机、车速或刚体增加移动逻辑。

| 终点站与店面 | 岛沿候船区 |
| --- | --- |
| ![沿街市集](Frames/Market.jpg) | ![空港住宅](Frames/Terrace.jpg) |

[终点入口](Frames/Arrival.jpg) · [缆车站](Frames/Tram.jpg) · [住宅与遮阳棚](Frames/Lodging.jpg) · [终章全景](Frames/Panorama.jpg)

## 海底与利维坦

| 原版模型参照 | R07 新增鳞甲 |
| --- | --- |
| ![原版](Frames/OldCrown.jpg) | ![新版](Frames/Crown.jpg) |

头部增加眼周护缘、颌缘细齿、颈侧甲片和短棘。躯干增加背部鳞列、胸鳍纹理、腹部鳃褶和侧线结节。三个附件在本地按原模型绑定空间拟合到对应骨架，保留原游动片段。附件设计稿与 Blender 文件为静态绑定姿态，实际随动效果请看 [8 秒引擎预览](NEW_R07_Swim_8s.mp4)。

在海底出口段新增 67 组带远近模型的扇形珊瑚、层状珊瑚、海绵状结构、贝壳和礁石。沿原地形向下检测落点，并用原路面、穹顶、洞体、拱肋和护墙进行三角面相交检查。[海床分布](Frames/CoralBed.jpg) · [珊瑚白模](Frames/Reef.jpg)

## 812 与石林

812 曲面工具在原有拓扑边上插入中点，按局部法线调整平滑区域，限制硬边与 UV 接缝处的变化。原内饰 27,523 个三角面，细分后 110,092 个三角面。26,849 条几何边的调整量超过 0.01 毫米，最大移动 2.75 毫米。保留原 UV0 布局，重新计算切线。该处理范围限于 Fer_Interior_NoWheel，并未重做车身、方向盘或车门外壳。[风口近景](Frames/NewVent.jpg) · [仪表罩](Frames/NewHood.jpg) · [驾驶位](Frames/Cabin.jpg)

石林只新增自然细节层。沿现有岩窗和崖壁取样，放置 440 组包括苔岩、枯木、灌木及迎风松在内的增补物，均有双级 LOD。[岩窗](Frames/Arch.jpg) · [近景](Frames/Pines.jpg)

## 贴图准备与渲染

[22 组 2K 贴图](MaterialLibrary/README.md) 与白模包独立，包含 67 张原始贴图。终章 8 组，新车与原车共享 5 组，海底 4 组，城市、石林、大桥 5 组。下载后本地打开 [Browse.html](MaterialLibrary/Browse.html) 即可按场景和通道筛选。原始素材归各自作者，来源见[贴图清单](MaterialLibrary/index.csv)、[模型署名](CREDITS.txt) 和[模型来源记录](Reports/sources.json)。

团结引擎可直接渲染本项目。项目的 Packages/manifest.json 登记了 URP 14.2.0-t1 和 OpenXR 1.14.4-t2。现阶段推荐在现有管线先完成材质与灯光样段。皮纹、石纹与漆面磨损需要按实际尺度、UV 和粗糙度重新调节。普通雾用于建立空间层次，局部体积光和雾需单独实现或集成兼容方案，再测双眼开销。参考[团结引擎 SRP 手册](https://docs.unity.cn/cn/tuanjiemanual/Manual/scriptable-render-pipeline-introduction.html)、[URP Lit](https://docs.unity.cn/Packages/com.unity.render-pipelines.universal%4014.0/manual/lit-shader.html) 和[渲染管线功能表](https://docs.unity3d.com/2022.3/Documentation/Manual/render-pipelines-feature-comparison.html)。

## 验证覆盖与限制

- [引擎日志摘录](Reports/Tuanjie.txt)记录了 4 个预制体、1,511 个渲染器、748 个双级 LOD、五项安装操作、原车网格变更与利维坦 31 个动画姿态抽检。姿态检查确认了蒙皮顶点数、边界、有限值和有效运动，没有逐帧验证全部甲片贴合度。
- [终点净空](Reports/arrival.json)按原终点形状检查直道宽 20.56 米、停车区最大宽 54.64 米、路面以上 0.1 至 5.6 米。缆车一周期取 121 个位置，车厢最低点在原路面上方约 15.53 米。[飞艇航线](Reports/air_routes.json)沿用原 R06 路径复查。[石林](Reports/clearance.json)和[海床](Reports/reef.json)只检查新增层与指定几何体的关系。
- [实例及网格面数](Reports/inventory.csv)是所有实例在各级细节下的统计，不能作为实际每帧面数。请在头显优先核对密集街区和洞口附近的帧时间。[四份 Blender 文件](Reports/blender.json)是新增层，不包含项目的原车、怪物、路面或旧版场景网格。
- 两段视频均为独立验证工程的 1600 × 900 单目预览，30 fps。终章前 10 秒从原驾驶眼位按路线采样，后面是近景和外景。海底使用原游动片段和预览路径，未触发正式比赛事件。临时光照和海底雾只用于评审。本轮未批量贴材质、替换正式场景、实车穿门、测试头显帧率或导入 UE。

完整拉取后本地打开 [Compare.html](Compare.html)，可切换 7 组同机位对照和两段视频。GitHub 网页默认显示 HTML 源码。
