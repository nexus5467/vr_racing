# VR Racing 优化案例与后续研发策划案（AI 优先交接文档）

- **文档日期**：2026-12-29
- **工程基准**：Tuanjie Engine `2022.3.62t16`（`1.10.4`） / URP `14.2.0-t1` / OpenXR `1.14.4-t2`（Single-Pass Instanced） / UVCP 车辆物理
- **基于分支/基线**：`NEW R14.37`（`b5826b6d`）之上叠加本轮 PCVR 性能优化、三模式系统、影子对抗、分赛段小地图、车载音乐及双栏 VR+桌面主菜单
- **适用对象**：后续接手本仓库的 AI 编程助手与开发者（**请优先通读本文再动手开发**）

---

## 一、本轮 PCVR 性能优化与玩法 UI 改造案例（已落地）

### 1.1 实测硬件与物理环境基准
| 项目 | 规格 / 现状 |
| :--- | :--- |
| **主机** | AMD Ryzen 7 7840H / 16 GB RAM / **NVIDIA GeForce RTX 4060 Laptop (8 GB, 128-bit)** |
| **VR 头显** | **Meta Quest 2**（有线 USB Link，Meta Horizon Link 客户端安装于 `D:\Meta Horizon\`） |
| **最终外设标准** | **罗技 Logitech G923（PS/PC 版，带 TRUEFORCE 力反馈）** + **罗技 Driving Force 6 速 H 排挡杆** + 折叠赛车座椅 |
| **物理布置约束** | 笔记本位于左侧书桌，G923 与专用显示器位于右侧赛车座椅架；玩家坐进座椅戴头显后**无法触碰电脑键盘与鼠标** |

### 1.2 PCVR GPU 瓶颈诊断与实测对比（可复用调优案例）

#### 发现的核心瓶颈
1. **隐蔽管线过载**：`QualitySettings.asset` 将 Standalone 锁在 `Ultra (5)` 指向 `Quality URP Config.asset`，在 VR 双眼下同时开启 **`FP16 HDR` + `4× MSAA` + `3 级联 160m 高质量软阴影` + `透明物体接受阴影`**，导致 128-bit 显存位宽的 RTX 4060 Laptop 即使在发车位静止 + `ECO (0.82x)` 分辨率下，`gpu_ms` 也高达 `11.46 ~ 12.12 ms`（逼近 72Hz 的 `13.89 ms` 红线）。
2. **缺少 ASW 2.0 深度提交**：`Open XR Package Settings.asset` 的 Standalone 配置中 `m_depthSubmissionMode = 0`，无法启用 Meta ASW 2.0。
3. **VR 转弯/漂移眩晕**：尽管 `RacingSettings.asset` 已开 `TiltTransfer = Soft (0)`（地平线锁定），但高速转弯/漂移时边缘余光横向扫动叠加 72Hz 低刷与后视镜 15ms 周期尖峰，仍会迅速诱发视觉-前庭冲突。
4. **编辑器 OpenXR 断连刷屏**：Quest 2 摘下休眠但 Meta Horizon Link 挂在后台时，OpenXR Loader 每帧狂刷 `XR: Error setting active audio output driver`（实测 `Editor.log` 涨至 99.8 万行），直接把编辑器拖成幻灯片。

#### 落地改造与实测收益
| 指标 | 优化前（`ECO 0.82x`） | 优化后（`BALANCED 1.00x`） | 结论 |
| :--- | :--- | :--- | :--- |
| 渲染像素总量 | 67%（`0.82²`） | **100%（`1.00²`）** | **像素数提升 +49%** |
| `gpu_ms` 中位数 (P50) | `11.46 ms` | **`9.54 ms`** | **反而下降 1.92 ms** |
| `gpu_ms` 均值 | `12.12 ms` | **`10.03 ms`** | **折算同分辨率 GPU 效率 +75%** |

*(配合 Oculus Debug Tool：`Link Sharpening = Quality`、`Encode Bitrate = 500 Mbps`、`FOV-Tangent Multiplier = 0.85; 0.85` 裁去 Quest 2 菲涅尔边缘余光区)*

### 1.3 本轮全部已落地代码与资产清单
| 模块 | 文件路径 | 核心功能说明 |
| :--- | :--- | :--- |
| **OpenXR 深度提交** | `Assets/XR/Settings/Open XR Package Settings.asset` | Standalone 启用 `m_depthSubmissionMode = 1`（16-bit Depth），解锁 Meta ASW 2.0 |
| **透明层阴影减负** | `Assets/Settings/Project Configuration/Standalone Preset.asset` | 关闭 `m_ShadowTransparentReceive = 0`，避免车窗/雨丝/水体采样阴影贴图 |
| **VR URP 自动减负** | `Assets/NEW_R10/Runtime/R160Quality.cs` | VR 激活时自动切换 **LDR + 2× MSAA + 2 级联阴影（70/95/120m）**，退出自动还原；重标 VR 清晰度档位为 `0.90x / 1.00x(默认) / 1.15x` |
| **VR 后视镜稳帧** | `Assets/NEW_R10/Runtime/R10Fleet.cs` | VR 下实时后视镜降为 `10/15/20 Hz`、`288/384/512px`、视距 `90/140/200m`，抹平 15ms 尖峰（桌面端不变） |
| **VR 转弯/漂移防晕暗角** | `Assets/NEW_R10/Runtime/VrTurnComfort.cs` | 复用 `R149Comfort` 立体安全全屏三角（0 后处理开销），按偏航角速度/横滑速度/急刹动态收窄外围余光；3 档可调（关/标准/强效） |
| **AI 全程紧跟修复** | `Assets/NEW_R10/Runtime/R164Convoy.cs` | 修复第一个空洞（1218m）AI 罚站 1.1s + 零速重启断层（改为 `0.25s` 保留出洞速度）；加入弯道安全约束下的柔和落后追赶；可视距离扩至 `240/480m` |
| **分赛段小地图 + 音乐条** | `Assets/NEW_R10/Runtime/RaceMinimapHud.cs` | 7 赛段独立预烘焙真实轮廓（海底含左右分叉），AI 红点 / 玩家金点 / 影子青点实时标注；下方常驻车载音乐条对接 `R09Soundscape` |
| **按车型全息影子系统** | `Assets/NEW_R10/Runtime/RaceGhostController.cs`<br>`Assets/NEW_R10/Resources/GhostCar.shader` | 竞技/影子有效完赛自动 10Hz 录制并按车型缓存最快纪录至 `persistentDataPath/Ghosts/ghost_slot_<id>.bin`；影子模式克隆车身套立体安全全息 Shader，实时计算毫秒级领先/落后时间差 |
| **三模式 + 正式终点结算** | `Assets/NEW_R10/Runtime/RaceModeManager.cs`<br>`R164Race.cs` / `R162Rivals.cs` / `R164Finish.cs` / `R164RaceHud.cs` | 完整实现 **竞技（3难度）/ 影子对抗 / 休闲漫游（无 AI 无倒计时 + 7 赛段安全等路面碰撞传送）**；竞技与影子冲线弹出正式居中结算页（名次/分段/榜单/再来一局/直接回展厅/继续游览） |
| **双栏 VR+桌面主菜单 & 新手教程** | `Assets/NEW_R10/Runtime/VrGameMainMenu.cs`<br>`R147Showroom.cs` / `R149Visitor.cs` / `R09Soundscape.cs` | 展厅与赛道统一按 `Tab`（VR 左手 `Y`/菜单键）唤出双栏实体按钮菜单（左栏：音量与切歌 / 清晰度天气防晕 / 新手教程与赛道传送回展厅；右栏：竞技+正下方3独立难度按钮 / 影子对抗 / 休闲）；含展厅首次新手欢迎页与 VR 右手激光射线（无手柄自动降级视线注视点） |

---

## 二、最终输出标准：罗技 G923（PS/PC 版 + H 排挡杆）按键与交互策划案

> **核心设计原则**：最终游玩形态是**玩家坐在右侧赛车座椅中佩戴 VR 头显、双手握持罗技 G923 方向盘**。必须实现 **100% 脱离电脑键盘鼠标与 VR 手柄的完整游玩闭环**（键盘/鼠标/VR 手柄仅作为兼容与调试辅助）。

### 2.1 硬件识别与安全红线（下阶段 P0 必做）
1. **暂停/菜单瞬间卸力（安全最高优先级）**：
   - 改造 `Assets/_Game/Scripts/Vehicle/LogitechForceFeedback.cs` 与 `TrueForceHaptics.cs`：
   - 当 `Time.timeScale <= 0f`、`VrGameMainMenu.IsOpen`、`RaceModeManager.Current.FinishOverlayOpen` 或处于展厅场景时，**立即调用 `StopEffects()` 归零恒力与高频震动**，仅保留极轻阻尼（`<= 10%`），杜绝暂停时方向盘猛扯打手。
2. **G HUB 与 360° 转向锁健康检测**：
   - 启动时检查 `LogiSetOperatingRange(0, 360)` 返回值；若检测到 G923 已插但 `G923DriverInput.IsActive == false`（未收到首次 HID 踏板包），在 HUD / 展厅正中提示：**「检测到罗技 G923，请轻踩一下油门/刹车激活方向盘」**；若 SDK 初始化失败提示启动 **Logitech G HUB**。
3. **转向与踏板标准**：
   - 物理转向角：**360°**（单边 180°，匹配当前 1:1 车内方向盘视觉与高速街机漂移节奏）；
   - 踏板轴（PS/PC 版默认）：油门 `z`（静止 `+1` → 踩满 `-1`）、刹车 `rz`、离合器 `slider` / `ry`（保留给未来手动挡）；死区 `0.02`。

### 2.2 罗技 G923（PS/PC 版）标准化全场景按键映射表

> 注：Unity Input System 下 Logitech G923 (PS/PC HID) 典型按钮编号需在真机接 `-wheeldebug` 时二次校准，以下为标准映射基准：

| 盘面物理按键 | 典型 HID 控制名 | 赛道驾驶态 | 展厅漫游态 | 主菜单 / 结算页态 |
| :--- | :--- | :--- | :--- | :--- |
| **方向盘转角** | `stick/x` | 转向（360°） | 左右切换聚焦展车（拨动 >35° 步进） | — |
| **油门踏板** | `z` | 加速 / 发车位轻踩倒计时 | — | — |
| **刹车踏板** | `rz` | 刹车 / 倒车 | — | — |
| **`○` 圆形键**（主推荐） | `button2` | **手刹 / 起漂**（接入 `G923DriverInput.handbrakeButton`） | 返回 / 取消改装 | **关闭菜单 / 返回上一级** |
| **`×` 叉号键** | `button0` | 辅助入库（终点后） | **登车出发（进入赛道）** | **确认点击当前注视/高亮按钮** |
| **`△` 三角键** | `button3` | **氮气加速（Boost）**（接入 `boostButton`） | 切换展车灯光/展示视角 | — |
| **`□` 方形键** | `button1` | 视角切换（车内 / 车外，仅桌面） / 换车灯 | 进入当前展车改装换色 | — |
| **`Options` 键** | `button9` | **呼出 / 关闭主菜单（同 Tab）** | **呼出 / 关闭主菜单（同 Tab）** | **关闭主菜单** |
| **`Share` 键** | `button8` | 切换小地图显示/隐藏 | 切换新手引导页 | — |
| **`R3`（右下摇杆按压）** | `button11` | **一键重置 VR 坐姿中心**（已实现） | 一键重置 VR 视角 | 一键重置菜单悬浮位置 |
| **`L3`（左下按压）** | `button10` | 切换雨刮挡位（雨天） | — | — |
| **`+` / `-` 按键（或旋钮）** | `button19/20` 或 `button21/22` | **音乐音量 + / -**（实时调 `R09Soundscape`） | 音乐音量 + / - | 选中滑条增减 |
| **左 / 右十字键（D-Pad）** | `hat/left`, `hat/right` | **车载音乐 上一曲 / 下一曲** | **向左 / 向右轮换展车** | 焦点按钮左/右切换 |
| **上 / 下十字键（D-Pad）** | `hat/up`, `hat/down` | 切换 VR 防晕暗角档位（关/标/强） | 切换视角远近 | 焦点按钮上/下切换 |
| **左 / 右金属拨片（L1 / R1）** | `button5` / `button4` | 默认自动挡下可作**备用上一曲/下一曲**；手动挡模式下为**降挡 / 升挡** | 切换展车 | 切换左栏 / 右栏焦点 |
| **L2 / R2 键** | `button7` / `button6` | 备用手刹（R2）/ 回头看后方（L2） | — | — |

### 2.3 方向盘零手柄菜单交互方案（面向 VR + 赛车座椅）
为保证玩家戴头显坐进座椅后**既不用碰键盘、也不用摸 VR 手柄**：
1. **双模式指针**：
   - 拿起 Quest 手柄 → 自动使用**右手激光射线 + 扳机确认**（已在 `VrGameMainMenu.cs` 实现）；
   - 双手在方向盘上（未拿手柄）→ 自动启用**头显中心视线注视点（Head-Gaze Reticle）+ 盘面 `×` 确认 / `○` 返回**，同时支持**盘面十字键直接移动高亮焦点**（对脖子更友好，无需大幅转头）。
2. **展厅“方向盘专属选车模式”**：
   - 检测到 G923 激活且未握持 VR 手柄时，展厅自动启用**“旋转展台/步进镜头模式”**：按方向盘左右十字键或轻打方向盘，镜头在 12 台展车之间平滑切焦（配舒适淡入淡出防 VR 晕），按 `×` 直接登车出发，按 `Options` 打开双栏主菜单选模式/难度/音乐！

### 2.4 罗技 Driving Force 6 速 H 排挡杆后续扩展规划（P2）
- 默认保持 **自动挡（AT）**，降低展厅体验与 VR 试驾门槛；
- 在主菜单左栏增加「变速箱：`自动挡` | `拨片手动` | `H 排挡`」选项；
- H 排挡映射 Logitech Driving Force Shifter 标准 HID 按钮（通常 `button12`~`button17` 为 1–6 挡，`button18` 为下压倒挡 R，全松开回空挡 N），配合离合器踏板半联动判定接入 UVCP `CarController` 的手动换挡接口。

---

## 三、新赛段设计策划案：「荒漠秘境 / 绯红沙海（Crimson Dunes）」

### 3.1 设计目标与视觉定位
现有赛道主基调偏**冷色调与夜景**（雨夜城市、暗蓝星夜跨海大桥、幽蓝深海隧道、月下云港）。新增沙漠地图的核心价值是**极致的冷暖视觉反差与开阔高能见度爽感**，同时给 VR 玩家提供一个**视野通透、远景参照物稳定、极不易晕 3D** 的高速爽图。

- **视觉主调**：**落日鎏金沙海 → 丹霞赤岩红峡 → 暮色盐湖镜面 → 星夜风蚀古遗迹**
- **参考气质**：《极限竞速：地平线 5》墨西哥巴哈沙丘 + 《风之旅人》夕阳沙浪 + 纳斯卡盐湖极速感
- **时间与光影**：低角度黄金夕阳（仰角 14°~18°），暖琥珀高光 + 紫红冷调阴影，远景采用柔和暖沙色雾效（Atmospheric Sand Haze）自然裁切远处几何体以保证 VR 帧率。

### 3.2 赛道结构与分段节奏（建议总长 `4.8 ~ 5.5 km`，单趟约 `2.5 ~ 3.2 分钟`）

| 子区段 | 里程占比 | 地貌与核心视觉地标 | 玩法与驾驶手感特点 |
| :--- | :--- | :--- | :--- |
| **A. 落日沙丘门户（Golden Dunes）** | `0.0 ~ 1.4 km` | 宏大连续 S 形金色沙浪、半埋公路路牌、远景风力发电机阵列与太阳轮廓 | **宽幅（18~22m）高速起伏直道与缓弯**，起手建立极速节奏与开阔防晕视野；轻微坡顶抛跳感（限制垂直加速度防止 VR 胃翻腾） |
| **B. 丹霞赤岩峡谷（Red Rock Canyon）** | `1.4 ~ 2.9 km` | 垂直红岩峭壁、天然石拱门、峡谷阴影与丁达尔夕阳斜射光束、路旁仙人掌与碎岩 | **中高速连续发夹弯 & 飘移天堂**！利用 G923 `○` 键手刹连续起漂，峡谷两侧天然岩壁充当柔和导流护栏（防飞出赛道） |
| **C. 沙暴风口与遗迹拱廊（Dust Storm Ruins）** | `2.9 ~ 3.8 km` | 跨越干涸古河床石桥、半毁风蚀巨型石柱、流动的贴地扬沙薄雾（沙暴强度可随天气变化） | 视野轻度收窄带来紧张压迫感，路肩覆盖松软浮沙（压上浮沙触发 TrueForce 细碎颗粒震动 + 轻微降速，鼓励精准走线） |
| **D. 暮光盐湖极速直道（Twilight Salt Flats）** | `3.8 ~ 5.2 km` | 一望无际的白色镜面盐碱湖，倒映紫红晚霞与初升银河，两侧发光导引柱一路指向终点沙洲观景台 | **全油门冲刺极速段（280+ km/h）**！八车尾流追逐（Slipstream）与影子最终决胜冲线，极具仪式感 |

### 3.3 接入方式建议（两种可选，推荐方案 A）
- **方案 A（推荐：独立分支流送场景 `Desert_Crimson_Track.unity` + 主菜单/休闲传送直达）**
  - 作为独立 Additive Streamed 场景（沿用 `Bridge_Standalone.unity` / `Ocean_Tunnel_Track.unity` 的成熟流送规范）；
  - 可在**主菜单右栏**增加「赛道选择：`全景穿越（默认22km）` | `绯红沙海（5.2km专项）`」，也可作为**第 8 赛段**挂在山岭或云港之后通过传送门衔接；
  - **优点**：完全不破坏现有 `R164Course`（11,298 采样点、7 赛段纪录体系），开发、烘焙和 VR 性能测试完全独立零回归风险！
- **方案 B（串联进全景大环线）**
  - 在 `City → Mountain` 之间或 `Ocean → Harbor` 之间插入沙漠传送门，需要重新烘焙 `R164Line` 与更新 `R164Course` 的 7→8 赛段表，改动面更大。

### 3.4 驾驶物理与 G923 力反馈差异化设计
1. **三层路面材质物理标签**：
   - **沙漠柏油/压实红土主道**：抓地力 `1.00`（标准漂移手感，保留现有调校）；
   - **浅沙路肩（Road Shoulder）**：抓地力 `0.84`，阻力略增 + 触发车尾橙金色扬沙特效；
   - **盐湖结晶面（Salt Crust）**：抓地力 `0.94`，极低滚阻，极速比普通柏油略高 +3%。
2. **G923 TRUEFORCE 专属触感**：
   - 压过沙丘搓板路/红岩碎石区 → 注入 `25–55 Hz` 低频颗粒路感震动；
   - 侧滑起漂拉烟 → 线性自回正力反馈增强，配合视觉沙尘尾迹，手部能清晰感知后轮抓地临界点。
3. **防翻车与防卡死设计**：
   - 峡谷壁与沙丘外缘采用**平滑斜坡导流碰撞体（无 90° 尖刺三角面）**，杜绝撞空气墙掀飞；
   - 偏离主线超过 `28m` 自动触发柔和的重置回正或温和减速沙阻。

### 3.5 PCVR（RTX 4060 Laptop / Quest 2 90Hz）美术与性能硬红线
为确保沙漠地图在 Quest 2 90Hz（`11.11ms` 预算）下稳跑 **`gpu_ms <= 8.5 ms`**：
1. **Shader 与立体规范**：
   - 沙海地形 Shader（含微弱沙粒高光闪烁 Sand Sparkle + 车辙压痕）和盐湖倒影 Shader **必须全部内置 SPSI 三宏**；
   - 禁用昂贵的实时 Planar Reflection，盐湖倒影使用**烘焙晚霞 Cubemap + 简化近似倒影**（类似 `R172` 低开销反射方案）。
2. **零昂贵后处理**：
   - 不开 Bloom / Volumetric Fog / SSAO；用**自定义轻量暖色指数雾 + 距离渐变天空盒（烘焙 HDR EXR，遵循 `BridgeSky` 零值红线范式）**营造强烈夕阳氛围；
   - 贴地流动沙尘使用少量大尺寸低 Overdraw 的软粒子（**禁用阴影投射与阴影接收**，控制在同屏 `<= 40` 个大面片）。
3. **几何与 DrawCall 预算**：
   - 丹霞岩壁、石柱、仙人掌强制 **GPU Instancing + 2 级 LOD + 合并材质球**；
   - 场景总 DrawCall 控制在 `<= 260`，单眼三角形 `<= 900k`，显存新增纹理压缩（BC7/DXT5）控制在 `<= 250 MB`（严守 RTX 4060 8GB VRAM 红线）。
4. **音频氛围（接入 `R09Soundscape`）**：
   - 新增 `Desert` 区域环境底噪（干燥峡谷风声 + 车底细沙击打声），并可追加 1 首西域/合成器夕阳公路风 BGM 加入车载播放器歌单。

---

## 四、下一位 AI 接手执行优先级（Roadmap）

1. **P0（立刻可做，1 个迭代完成）**：
   - 实现本文 **2.1–2.3 节**：G923 暂停/主菜单瞬间卸力 + 盘面全按键绑定（手刹/氮气/`Options`主菜单/十字键切歌/VR 视线+`×`确认）+ 展厅方向盘切车模式 + G923 未激活提示；
   - 打包测试独立 `VRRacing.exe`（`VR Racing → Build Windows Player`），在脱离编辑器状态下实测 Quest 2 `90Hz` 帧时间。
2. **P1（核心内容拓展）**：
   - 按本文 **第三节** 搭建独立流送场景 `Assets/Scenes/Desert_Crimson_Track.unity`（白盒路线 → 丹霞与沙丘美术资产 → SPSI 地形/盐湖 Shader → 接入主菜单赛道选择 & 小地图 & 影子录制）。
3. **P2（进阶打磨）**：
   - 接入 Logitech Driving Force 6 速 H 排挡杆手动挡模式；
   - 支持本地自定义音乐目录（如 `persistentDataPath/Music/*.ogg|*.wav`）自动加载进车载音乐播放器；
   - 评估 DX12 + NVIDIA VRS 固定注视点渲染，在 RTX 4060 上进一步解锁 90Hz/120Hz 超采余量。

---

## 五、接手必查验证清单（不可跳过）
- [ ] **Roslyn 三目标编译 0 错误**：Runtime (Editor) / Runtime (Release) / Editor。
- [ ] **磁盘材质零值红线**：`M_BridgeSky._Blend = 0`（`_UseBakedSky = 1`）、`M_BridgeSea._Alpha = 0`、`M_OceanUnderwaterSky._Depth = 0`。
- [ ] **SPSI 立体宏全覆盖**：任何新增或修改的 `.shader` 必须包含 `UNITY_VERTEX_INPUT_INSTANCE_ID`、`UNITY_VERTEX_OUTPUT_STEREO`、`UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX`。
- [ ] **不触碰旧禁区**：禁止运行 `RacingTestSceneBuilder.cs`、`FerrariInteriorSurgery.cs` 及 `Assets/CyberpunkTrack/`。
- [ ] **桌面测试防刷屏提示**：非 VR 调试时记得退出 Meta Horizon Link 或取消勾选 `Initialize XR on Startup`，避免 `Editor.log` 暴涨卡顿。
