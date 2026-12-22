# NEW R12 ｜全车座舱近景

在 NEW R11 提交 9fd7915 上继续制作。团结引擎 1.11.3，编辑器 2022.3.62t20，Windows x64 / D3D11。下载工程后需拉取 Git LFS 文件。分支为 art/new-desktop-r12。

## 怎么看

- 打开本地 [座舱图鉴](Review.html)，选择车辆和机位。中控、车门一侧、方向盘及正前方可点击「对比 R11」并拖动分界线。另有低头及行驶画面。点击「看这辆车的环视」能跳到相应车辆的片段。
- 在游戏里按 C 顺序换车，V 切到驾驶位。停车后按住鼠标右键拖动，松开回正。视角限制为左右各 88°，向上 25°，向下 61°。镜头沿用座位与跟随平滑参数。VR 的头部追踪和原有座位调节保持原样。
- [座舱环视](NEW_R12_Tour_70s.mp4) 为停车时的游戏相机转动，20 款各 3.5 秒，1280 × 720，24 帧／秒，后配项目原曲 Headland。[动态试车](NEW_R12_Drive_40s.mp4) 为每款 2 秒的起步和转向片段，30 帧／秒，无声。
- Windows 试玩包单独交付。见 [操作说明](快速上手.txt)、[压缩包校验值](Reports/Windows_SHA256.txt) 和 [来源说明](CREDITS.txt)。

## 本轮修改

| 车辆 | 重点部件 |
| --- | --- |
| 812 | 四组出风口外圈、刻度与拨片，转速表和挡位窗边框，副驾装饰板，门饰条，换挡桥护边与按键 |
| Classic V8、Targa、V12 Grand Coupe | 木纹饰面、金属仪表罩、带孔辐条、机械导槽或旋钮式选择器 |
| Drag Coupe、Rally Hatchback、Widebody Drift | 带护栏的拨杆、加长挡杆、门拉带，拉力及漂移版本另有手刹 |
| Hypercar、Mid-engine Sports Coupe、Track Day | 赛用旋钮、下中控、风口叶片、温度调节、不同的选择键和挡杆 |
| Electric Sports Saloon、Pocket Rocket、Super Saloon | 长条或双圆风口、扶手与车窗开关、选择器、踏板指示周边装饰 |
| PG86 Drift / Stock、S34 Race / Stock | 两种车系分别区分竞赛织带与原厂开门曲柄，另有开关组、手套箱、原杆包覆和防尘套 |
| GMS 4×4、Truck | 更粗的车门扶手、横向抓手、独立风口及实体按键，卡车增加两只拉钮 |
| Motorbike | 跟随车把的胶套、左右开关盒、手柄与软管、金属联板压盖，固定于车身的油箱盖 |

新增可编辑模型保存在 [NEW_R12.blend](Source/NEW_R12.blend)。饰面纹理按皮纹、拉丝、木纹与纤维四个通道烘焙，采用线性纹理与多级渐远贴图。风口、拨杆、旋钮、细框及部分缝线使用几何体。在安装专属中控时，驾驶位隐藏对应区域内的旧挡杆与旧按钮，车外视角恢复原表面。

造型参考来自 [Ferrari 812 Superfast 设计资料](https://www.ferrari.com/content/dam/ferrari-fcom/old/pdf/cs_ferrari_812_superfast_gbr.pdf#page=3)、[Porsche 赛车方向盘与控制器](https://newsroom.porsche.com/en/innovation/engineering/multifunctional-control-centre-10727.html) 和 [911 GT3 RS 旋钮布局](https://pnr-prd2-pub2.newsroom.porsche.com/en_US/2022/products/porsche-911-gt3-rs-world-premiere-29439.html)。各车在项目模型的实际安装尺寸上进行原创适配，未将参考照片导入游戏。

## 成本与验证

- 每辆车新增一块固定网格，12 款新车及摩托车各多一块随动网格。20 款共 33 块，单车新增最多 24,426 个三角形。运行时保存共用的打包数据，只展开当前车辆的新增网格。车外相机隐藏这批新增部件。
- [拓扑检查](Reports/Topology.csv) 覆盖三角索引、有限坐标、法线、材质索引和按顶点编号计算的边配对。装配件间允许搭接。两份成品资源在临时目录中重新烘焙后逐字节相同。
- [20 款短程试车](Reports/garage.csv) 验证独立装配、驾驶位与追尾切换、转向、接地、起步位移和循环切车。动态车型还核对了随动件的父节点。[镜头与装配记录](Reports/Install.txt) 中的鼠标测试使用编辑器虚拟设备。
- [812 左线全程](Reports/left.csv) 使用自动驾驶测试输入，通过城市、山路、石林、桥、海底和终章。末段里程 4,432 米，模拟用时 647.6 秒，终点提示一次。查看 [海底](Reports/Route07.jpg)、[雪山](Reports/Route10.jpg)、[云港](Reports/Route13.jpg) 的驾驶视角。
- [耗时记录](Reports/left_timing.csv) 为 1600 × 900、4× MSAA 的编辑器相机渲染及单像素回读，14 个点位共 252 个样本，中位数 6.66 ms，第 95 百分位 15.65 ms。该测量不能换算成独立版或 VR 的稳定帧率。
- 详细复测及导出步骤见 [QA](QA/README.md)。独立版做了启动和进场检查。暂未实测头显、所有调座极限和全部车辆的全程驾驶。部分车辆仍共用车门基础轮廓和仪表台骨架。原有实时仪表与转向继续工作，新加的换挡机构和车窗、空调、音响等按键用于造型，未接入点击操作或换挡动作。
