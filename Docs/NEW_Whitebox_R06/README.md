# NEW · R06 ｜ 812 座舱、石林岩窗与浮空城

[团结引擎试装包](NEW_R06_Whitebox.unitypackage) · [驾驶位 24 秒](NEW_R06_Driver_24s.mp4) · [群岛外景 12 秒](NEW_R06_Sky_12s.mp4) · [交互对照页](Compare.html) · [Blender 文件](Blender)

R06 从 [R05 提交 1eb80a6](https://github.com/nexus5467/vr_racing/tree/1eb80a67a764350847f9cd1a50bccc7bf670d882/Docs/NEW_Whitebox_R05) 继续。所有新交付都在本目录，导入后位于 `Assets/NEW_R06/`。原 812、石林路面和原石柱仅用于装配和预览。R05 城市、大桥及 [R04 的其他车型](https://github.com/nexus5467/vr_racing/tree/53ef552c6e42dc19035d9fe94ab0d5cbdadacc8b/Docs/NEW_Whitebox_R04) 可继续使用。

| R05 | NEW R06 |
| --- | --- |
| ![R05 方向盘](Frames/R05_Wheel812.jpg) | ![R06 方向盘和拨片](Frames/Wheel812.jpg) |
| ![R05 岩拱](Frames/R05_Arch.jpg) | ![R06 岩拱](Frames/Arch.jpg) |

完整拉取本目录及 Git LFS 文件后，本地打开 [Compare.html](Compare.html)，可以拖动查看驾驶位、方向盘、石林两处和浮空城两处的同机位变化。R05 用于车辆与石林对照，R04 用于终章对照。GitHub 上直接点 HTML 会显示源码。

## 安装到原项目

1. 通过 Git LFS 获取本目录的大文件，或从 GitHub 文件页下载完整的 [NEW_R06_Whitebox.unitypackage](NEW_R06_Whitebox.unitypackage)。试装包为 42,401,280 字节，百余字节的文件是 LFS 指针。
2. 团结引擎中选择 Assets → Import Package → Custom Package。原项目版本为 2022.3.62t16，本次用 2022.3.62t20 和 URP 检查。请在编辑模式打开 `Assets/Scenes/RaceTest_NewTrack_2500.unity` 的副本，设为活动场景。
3. 在 **Tools → VR Racing → NEW R06** 中按需使用菜单。每项支持撤销，不自动保存。导入包时不会自动安装到场景。

| 菜单 | 作用 |
| --- | --- |
| 1 · Install Stone Forest | 将新版石林叠加层放在世界原点，停用默认名称的 R02、R05 石林根对象。保留原石林和比赛道路。 |
| 2 · Attach to selected 812 | 在 Hierarchy 选中玩家的 Ferrari812_Race 实例或它的子节点。固定件挂到 Fer_Visual，轮缘、缝边及开关挂到 Fer_SteerWheel。停用该车默认名称的 R05 固定和转动件，以及 R02 至 R04 旧方向盘附件。 |
| 3 · Upgrade R04 sky districts or place a new finale | 已有活动的 NEW_R04_Finale 时，只装 6 个新地标和 5 组外廊，停用 6 组旧建筑。原飞艇、传送门和落点保持在原对象上。没有活动的 R04 时，放置带雪山和浮空城的完整 R06 终章。 |
| 4 · Optional fresh finale only | 仅用于全新安装的完整 R06 终章。按原方案复制场景里的 HollowRift_VFX 到海底出口，绑定 R06_Arrival_96m。此项依赖项目已有的保速传送脚本。 |

**已有 R04 且已装传送门的场景使用菜单 3 即可。** 若只升级了 R04 建筑且还没有出口门，请沿用 R04 菜单中的挂门功能。不要把 SkyDistricts 和完整 R06 终章再手动叠放。使用旧版自定义命名时请单独核对是否有重复显示。仍有 R02 或 R03 终章的场景应先停用旧终章及其出口门，再试装完整 R06。

[安装脚本](Source/NEW_R06_Setup.cs) · [飞艇运动组件](Source/R06CloudRoute.cs)。包内已包含两份脚本，无需二次复制。

## 新增与沿用

### 812 驾驶舱

沿用 R05 的仪表刻度、键组及中控基础。新做了有拇指凹位的曲面轮缘、双线缝边、灯带座、方向盘辐条饰件和固定式换挡拨片。两侧座椅按原车位置制作分区软垫、通风孔、肩带孔和头枕嵌片。另有踏板、左脚休息位、带扣、车门扬声器、后视镜内框、中央风口和双闪键。保留原车眼位和转轴。

[同机位驾驶位](Frames/Driver812.jpg) · [双座](Frames/SeatPair.jpg) · [座椅近景](Frames/Seat812.jpg) · [门板](Frames/Door812.jpg) · [中控](Frames/Tunnel812.jpg) · [脚踏区](Frames/Footwell.jpg)

座舱增补层共 134,868 个三角面，含 R05 沿用部分。12 个固定网格和 3 个随方向盘转动的网格分别装配。建议先给玩家车安装，避免给每辆 AI 车重复增加近景开销。

### 石林

重塑约 331、1,246、1,412 和 1,950 米处的四个岩窗。将分层断面、崩落石块、松根和蕨类布置在岩拱及 16 组路旁崖壁周围。近景使用更密的岩面网格和有选择的硬边，远景降低重复岩块精度。石林叠加层在所有高细节实例同时显示的统计口径下从 4,890,202 降至 4,416,812 个三角面，约减少 9.7%。这里没有计入原工程道路及石柱。

[第一处岩窗](Frames/Sheer.jpg) · [岩拱入口](Frames/Karst.jpg) · [出弯](Frames/Rockcut.jpg) · [第四处岩窗](Frames/Along.jpg)

### 浮空城

在 R04 原有 11 座浮岛的基础上更新 6 个街区。保留天文台、主空港、远山、云海、原桥网和三条飞艇航线。5 组双层外廊沿岛缘布置。

| 浮岛编号 | R06 地标 |
| --- | --- |
| 02 | [玫瑰窗大殿与飞扶壁](Frames/Rose.jpg) |
| 05 | [尖顶城堡和角楼](Frames/Keep.jpg) |
| 06 | [露天剧场与双层拱廊](Frames/Theatre.jpg) |
| 07 | [七层山塔与翼殿](Frames/Pagoda.jpg) |
| 08 | [风琴塔](Frames/Wind.jpg) |
| 10 | [跃马纪念台，位于群岛中部的小岛](Frames/Panorama.jpg) |

![NEW R06 群岛全景](Frames/Panorama.jpg)

## 资产和验证

- 本轮优先筛选已有几何。石林新引入 [Coastal Cliff 01](https://polyhaven.com/a/coastal_cliff_01)、[Namaqualand Cliff 02](https://polyhaven.com/a/namaqualand_cliff_02)、[Rock Face 01](https://polyhaven.com/a/rock_face_01)、[Namaqualand Boulder 04](https://polyhaven.com/a/namaqualand_boulder_04)、[Pine Roots](https://polyhaven.com/a/pine_roots) 与 [Fern 02](https://polyhaven.com/a/fern_02)。剧场和纪念台复用了 [Horse Statue 01](https://polyhaven.com/a/horse_statue_01)。新建筑主体及适配原车的部件为本轮自建。包含沿用素材共 21 项，见 [Poly Haven 许可](https://polyhaven.com/license)、[署名](CREDITS.txt) 与[来源清单](Reports/sources.json)。
- [引擎检查摘要](Reports/Tuanjie.txt)覆盖 5 个预制体和材质引用、旧层停用、重复挂装保护、两种终章安装路径、原传送落点保持与新落点路面高度。新装传送门检查了绑定和保速标志，本轮未重新实车穿门。
- [网格清单](Reports/inventory.csv)中完整终章和浮空城升级层是两种替代用法。请勿把两者相加作为单场景负载。[Blender 检查](Reports/blender.json)对应 4 份近景可编辑文件。812 和石林文件只包含增补层。
- [净空检查](Reports/clearance.json)使用石林原路面倾角，在长约 2.5 公里的赛道上设置 2,502 个站位，检查中线两侧 8.65 米、路面以上 0.075 到 5 米。新增高低细节模型没有检出侵入。方向盘在 −180° 到 +180° 每 10° 检查一次，新增固定和转动网格没有检出相交。
- [视线检查](Reports/sightlines.json)组合 18 个眼位、161 个方向、37 个转向角，共 107,226 个组合。对命中新增部件的视线再与原车对比，样本中未发现原本能看向车外的方向被新增件遮挡。[飞艇检查](Reports/air_routes.json)以包围球对三条航线各采 720 点，最近静态余量约 44 米。上述均为离线几何抽样。
- 引擎视频采用原项目道路和车辆部件，在独立验证工程按原预制体重建驾驶位层级。驾驶位视频 0–8 秒为石林座舱扫视，8–16 秒为连续穿拱，16–24 秒为进入浮空城。三段按 23、36、41 m/s 采样，视线和转向为示意。另有 12 秒外景短片。两段视频均为 1600 × 900、30 fps 单目预览。

白模使用临时灯光和灰阶材质。按键、灯带、后视镜与仪表没有接入交互、实时反射或车辆遥测。尚未在 VR 头显中实测舒适度和帧时间，也没有进行正式 PBR 材质、最终打光或 UE 导入。
