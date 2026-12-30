# 新做 · R14.54 主线程分段计时复核与物理线程周期读数

## 读表

计时范围是两次 RealLap187 的 Mark 之间经过的时间，除固定步次数与线程周期外，单位为毫秒。Mark 在探针 LateUpdate 内、紧邻原有帧时钟的采样点。上一轮 LateUpdate 的余段、随后渲染和呈现、下一轮物理与逻辑、当前 LateUpdate 的前段共同构成这一行。首个 Mark 从安装探针开始累计，必须排除。比较帧时请沿用原始驾驶测试的暖机与有效里程条件。

每帧按 Stopwatch.GetTimestamp 切换正在计时的阶段。任一时刻只有一项累计，loop_ms 是所有分段相加，排除 fixed_steps 和 physics_mcycles。CSV 使用六位小数，分段之和与总和允许约 0.00001 ms 的舍入差。与原有 wall 计时比较时还要考虑两处采样点的微小间隔。若一处发生线程抢占，时间可能落入相邻行。

| 列 | 实测边界及使用限制 |
| --- | --- |
| wait_present_ms | TimeUpdate.WaitForLastPresentationAndUpdateTime，包含上次呈现等待和更新引擎时间，不能直接当作纯限帧休眠 |
| present_ms | EarlyUpdate.PresentBeforeUpdate 与 PostLateUpdate.PresentAfterDraw 的合计，可能含呈现阻塞 |
| fixed_steps | FixedUpdate.PhysicsFixedUpdate 的执行次数。允许一帧零步或多步，计数不参与毫秒合计 |
| physics_ms | 上述 3D 物理节点全部步骤的墙钟时间，包含它内部发起的回调。未覆盖独立的 2D 模拟或脚本自行发起的物理调用 |
| fixed_script_ms | ScriptRunBehaviourFixedUpdate |
| update_script_ms | ScriptRunBehaviourUpdate |
| late_script_ms | ScriptRunBehaviourLateUpdate，已扣除在其中计时的手动相机提交 |
| animation_ms | DirectorFixedUpdate、DirectorFixedUpdatePostPhysics、LegacyFixedAnimationUpdate、DirectorUpdateAnimationBegin、LegacyAnimationUpdate、DirectorUpdateAnimationEnd 和 DirectorDeferredEvaluate |
| skin_ms | UpdateAllSkinnedMeshes |
| render_sync_ms | EndGraphicsJobsAfterScriptUpdate 与 EndGraphicsJobsAfterScriptLateUpdate，包含收尾和同步 |
| render_finish_ms | UpdateAllRenderers、DirectorRenderImage、PreFinishFrameRendering 与 FinishFrameRendering |
| stream_ms | AsyncUploadTimeSlicedUpdate、UpdateStreamingManager、UpdateTextureStreamingManager、UpdatePreloading 与 UpdateContentLoading |
| manual_render_ms | CameraBegin 与 CameraEnd 之间的 DrawFrame，含嵌套相机。与原有相机计时可能重合 |
| other_ms | 尚未单列的全部间隔。独立插在 TimeUpdate 等待节点之前的自定义限帧器也在此列内 |
| loop_ms | 以上所有毫秒列合计 |
| physics_mcycles | 修订版新增。Windows 主线程在每次 PhysicsFixedUpdate 前后读取 QueryThreadCycleTime，单行累加本帧所有物理步的周期差，再除以一百万。零步为 0，任何一次查询失败或读数倒退时记为 -1。原版没有此列，不能按零补齐 |

脚本、动画、蒙皮、加载和渲染列包括节点内部的等待、被抢占时间以及同步调用。跨线程工作仅计主线程在该节点实际经过的时间。GPU、相机、帧时间与独立限帧列均不得叠加进 loop_ms。分解独立限帧器时，仅在新版确实启用且时序对应的行从 other_ms 中扣除它单独报告的等待。原生限帧的纯等待时长无法由上述节点唯一确定。

## 判断物理尖峰

同一机器、同一版本和相同步数下，先看 physics_ms 与 physics_mcycles 的常见范围，再检查长帧。如果物理墙钟陡升，主线程周期仍接近常态，应重点排查工作线程同步、线程抢占和其他等待。若周期也明显增长，主线程在此区间确实消耗了更多 CPU 周期，可能来自计算、忙等或同步回调。单靠这两项还不能锁定具体函数或等待来源。

周期统计只覆盖当前线程，不含并行物理作业、渲染线程或 GPU。不同核心与动态频率会影响读数，不能将百万周期按一个固定频率换算成毫秒。对照测试两版均应采用同一版探针。读取周期的调用成本也会进入 physics_ms。

## 集成与验证

- 取当前 PlayerLoop，在匹配节点前后分别插入同级 R194Steps 回调。保留已有系统和相对次序。其他自定义限帧节点应先安装，避免落入受测区间。
- 核对启动日志 R194 LOOP。没有列出的节点缺少观察数据，不能用相应列的零值证明无开销。不可在安装后整体覆盖 PlayerLoop。
- 仅在性能测试版本启用。分段数组一次预分配 110000 行，约 13.43 MiB。执行期间仅切换时钟、累计计数并写入数组。完赛后统一格式化输出，行号为 0 至 109999。
- 已用上一版发行包的 UnityEngine.CoreModule.dll 在内存编译，并以该程序集的实际类型构造模拟循环。每轮依次运行 0、1、2、3 次固定步，校验步数、分段原始计时合计与总计相等、表头和行宽一致，均通过。该测试只验证切分与计数逻辑，实际节点和帧耗时以运行日志与驾驶 CSV 为准。
- 修订版在内存模拟循环中另行调用 Windows 原生计数器，验证同一帧多次物理步累加、下一行归零、零步计数、总时长不含周期列。用一次休眠与一次忙等比较，分别记录约 35.10 ms 与 0.083 百万周期、24.01 ms 与 63.745 百万周期。这只验证读数可区分等待和活跃执行，不代表游戏性能。
