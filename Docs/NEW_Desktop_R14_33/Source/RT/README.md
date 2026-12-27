# NEW R14.33 · 812 展台局部反射

Windows x64 在 D3D11 主播放器中通过单独的 Vulkan 1.2 计算设备生成第一展台的石面反射权重。驱动需支持 [VK_KHR_ray_query](https://docs.vulkan.org/refpages/latest/refpages/source/VK_KHR_ray_query.html) 与加速结构。玩家无需安装开发 SDK。独显能力、显存或加载器检查失败时保留原石面效果。R 切换本次展厅会话，工坊内仍用于还原。XR 活动、上车和离开展厅会停用该路径。

## 做法与范围

展厅加载真实套件 R10Kit，包括新修形的外壳、金属件及四组轮毂、刹车、轮胎。后台按实车展示的局部变换组装 212,613 个顶点和 251,848 个三角形，使用 [Vulkan 加速结构构建命令](https://docs.vulkan.org/refpages/latest/refpages/source/vkCmdBuildAccelerationStructuresKHR.html) 创建一个静态底层结构和一个顶层实例。此处处理的是射线能否看到车身，包括车身材料分类和法线估计。门打开时淡出，不追踪活动车门、乘员、真实灯光多次反射或独立改装附件。

每次更新覆盖 7.6 × 6.4 米，320 × 256 个采样点，每点发射两条带扰动的反射射线。四通道分别保存色漆、亮斑、环境项和覆盖率。第二个计算阶段做 5 × 5 保边空间滤波，静止时在局部范围约束后混合历史。移动超过约 9 毫米重置历史。视点移动太快或数据过期会淡回原石面。RGB 使用现有工坊颜色和灯光合成。诊断图按通道对 RGB 乘 1.45、2.3、2.6 以观察变化，覆盖率保存在原始四通道文件中。横向一阶差分只衡量空间波动，不能代表时域画质或物理误差。

近景移动时请求间隔约 58 毫秒，稳定后 160 毫秒。工作线程等待 Vulkan 完成后回读，每次上传约 320 KiB。游戏主线程无需等待射线栅栏。距离超过约 9.8 米暂停，持续约 15 秒后释放，8 米内重新准备。初次准备会加载资源并分配内存。日志中 traceMs 包含工作线程提交、等待、两次计算与读回，不可直接作为单帧 GPU 耗时。

[同机位打开](../../Frames/HallOn.png)　[同机位关闭](../../Frames/HallOff.png)　[侧视角](../../Frames/HallSide.png)　[原始权重](../../Frames/Raw.png)　[降噪后](../../Frames/Filtered.png)　[读回统计](../../Reports/Stone173.json)

## 编译与复查

运行时脚本和二进制位于仓库 Assets/NEW_R10/Runtime/R173Gallery.cs 与 Assets/Plugins/x86_64/GalleryRT173.dll。原生源码随本目录提供。Windows x64 上用 Python 3.13 和编辑器内置 DXC，将 Stone173.hlsl 编成 SPIR-V 头文件，再使用 Zig 0.13.0 的 C 编译器构建。环境变量 DXC_DLL 指向 dxcompiler.dll，VULKAN_INCLUDE 指向含 vk_platform.h 和 vulkan_core.h 的 [Khronos 头文件目录](https://github.com/KhronosGroup/Vulkan-Headers/tree/v1.3.204/include/vulkan)。不需要链接静态 Vulkan 加载库。

~~~powershell
python -B compile173.py $env:DXC_DLL
zig cc GalleryRT173.c -I $env:VULKAN_INCLUDE -O2 -shared -s -o GalleryRT173.dll
~~~

Clock173.c 仅用于独立基准播放器，未打入游戏。按 [D3D11 查询类型](https://learn.microsoft.com/en-us/windows/win32/api/d3d11/ne-d3d11-d3d11_query) 记录时钟与有效性，通过 [GL.IssuePluginEvent](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/GL.IssuePluginEvent.html) 在渲染线程执行。32 个槽循环复用，异步非冲刷读数。基准程序验证时使用外部时钟 DLL，正式程序无该依赖。实验用的原始掩膜读回和测试程序见 QA 目录的文本快照。
