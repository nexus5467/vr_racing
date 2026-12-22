# R04 · B 站教程筛选记录

先看第 1、5、8 条，分别对应浮岛、座舱和性能复测。筛选依据是 B 站公开题名、简介与分集目录。第 5 条另核对了播放器，访客预览后出现登录提示。未逐条完整观看，表里的观察重点是本项目复查建议。部分视频说明含外站或课程推广，画面之外的广告和插件承诺没有作为选材依据。

| 主题 | 入选内容 | 建议观察的细节 |
| --- | --- | --- |
| 1 · 环境 | [在 Blender 中制作古村落](https://www.bilibili.com/video/BV1B1nxzgEjL/) | 近景扫描构件和手工山体如何衔接，建筑如何顺着地形布置。 |
| 2 · 岩石 | [用 Cell Fracture 快速制作岩石](https://www.bilibili.com/video/BV1u44y1a75p/) | 比较断口、偏移和大小变化。R04 的贯通孔用体积场生成，未照搬教程插件流程。 |
| 3 · 飞艇 | [游戏飞艇建模过程录屏 Part 2](https://www.bilibili.com/video/BV1Ek4y1p7fD/) | 观察船体、尾翼与客舱的比例。该条属于录屏，仅供造型流程参考。 |
| 4 · 硬表面 | [硬表面科幻飞船建模全过程](https://www.bilibili.com/video/BV1f9uqzVEwD/) | 先看主轮廓、连接件和部件分区，比较远景能否读出机械结构。 |
| 5 · 缝线 | [六子 Lzi 的 Sewing Line Workflow](https://www.bilibili.com/video/BV1RR4y1P7tY/) | 关注沿曲线排布的针脚。R04 按座椅原网格采样，并让菱格边与三角面走向吻合。 |
| 6 · 汽车座椅 | [汽车座椅建模，中英文字幕](https://www.bilibili.com/video/BV1CDeMe6EFc/) | 观察靠背、坐垫与侧翼的交界，从驾驶员转头角度检查穿插。 |
| 7 · 渲染 | [Unity URP 渲染流程与优势分析](https://www.bilibili.com/video/BV1hutReYEiK/) | 理解渲染阶段与额外开销。具体以工程安装的团结引擎版本为准。 |
| 8 · 性能 | [Unity 性能优化分集课程](https://www.bilibili.com/video/BV1Tb411w7J3?p=4) | 目录第 3、4、9 集涵盖 Profiler、统计面板和 LOD。旧版界面和当前版本可能不同。 |
| 9 · 抓帧 | [LiteRP 第一次性能分析](https://www.bilibili.com/video/BV14F4m1F7hr/) | 借鉴逐帧找冗余资源的思路。视频涉及其他平台和渲染管线。 |
| 10 · AI 辅助 | [Blender MCP 上手与测试](https://www.bilibili.com/video/BV1pHQNYREAX/) | 了解模型与软件交互。R04 实际采用 Python、Blender 和引擎批处理，保留可复核的几何与渲染结果。 |

## 这轮的取舍

- 按原始路面位置搭建同机位对照。驾驶位能辨认的轮廓优先，重复的扫描岩片按距离裁掉。
- 用独立几何体表现近景缝线，远处车辆关闭这组新增细节。仪表未接遥测。
- 编排飞行路线时先放宽船体占用范围，再用完整一圈的净空抽样复核。
- 参考视频未打包、转存或拆取模型。实际使用的资源和授权见 [CREDITS.txt](CREDITS.txt)。
