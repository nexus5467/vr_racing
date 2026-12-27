# NEW R14.30 · 玻璃与雨刮

驾驶位使用各车型已有的前挡曲面。雨滴按玻璃上的位置计算，擦拭后会留下逐渐积水的轨迹。雨刮臂和胶条沿同一曲面绘制。电机在下止点换速，关闭雨刮时完成当前行程，避免横在视野中央。速度和雨量共同决定自动档的工作频率。双眼使用相同的进度、雨量与水膜时间。

12 款车都能从驾驶位观察前挡。11 款车使用既有的侧窗轮廓，雨滴随重力和相对风速偏移。812 保留原敞篷侧面。雨刮没有独立的机械碰撞体。程序化水膜未求解实际流体，玻璃效果以驾驶位为准。

## 独立检查

- 从此目录运行 `python -B check_panes.py <Assets/NEW_R10>` 验证各车驾驶区的覆盖范围。Panes.txt 为结果。
- 用 PowerShell 7 运行 `./TestWiper.ps1 <Assets/NEW_R10>` 验证五种时间步下的往返次数、换档与归位。Motor.txt 为结果。
- 在 Windows 上使用 `python -B compile_glass.py <Assets> Resources/R13Screen.shader` 并把最后一个参数换成 `../NEW_R08_Race/Materials/R08Windscreen.shader`，检查普通与双眼实例化变体。Shader.txt 为结果。
- 游戏内各车的五档切换记录在 QA/Pane170HeavyNN.csv.gz，NN 是两位车型编号。停止指令在第 200 个采样点发出，核对 220 至 254 步的相位都已归零。键盘动作由探针直接写入档位。真实手柄和实体头显未测试。
