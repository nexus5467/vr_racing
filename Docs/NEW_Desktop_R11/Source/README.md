# R11 资源重烘焙

运行游戏直接使用 Assets 下的成品。在临时工作目录中复制此处脚本与 Contact.npz、blocks.csv，另复制 QA 中的 right.csv 与 routeL.csv。使用带 bpy 5.1.2、NumPy、SciPy 的 Python，在该目录逐项运行。

- **812**　先通过 QA 的 R10Size.Export 得到原车网格文件，保留 shape 子目录。运行 trim.py 生成可编辑 R11_Fit.blend 与 parts，再执行 assemble.py 生成 R10Kit.bytes。
- **城市与山路**　把工程 Assets/NEW_R10/Resources/R10Places.bytes 复制到工作目录，用作港口缆车和轨道输入。执行 places11.py 会重建同名文件。Contact.npz 保存了烘焙用路缘、立面、山体与伴游动画的凸包顶点。不要对正在运行的工程原件直接执行覆盖。
- **声音与伴游**　运行 audio11.py 生成降雨和收油瞬态。复制 Assets/NEW_R08_Highland/Audio/Abyss_Call.wav 到当前目录，执行 ocean_inputs.py 生成路线数据和低鸣。将 Reports 下的两个 *_water.csv 文件放入此处，执行 python survey.py after left 重建海底可见度摘要。
- **视频**　PyAV 编码脚本按原工作目录 VRwork/R11 执行，输入为 QA 测试生成的原始帧与双声道混音。输出到 VR_Art/R11_NEW，需先建立 Reports 子目录。运行 python garagefilm.py、python orbit.py、python cut.py left after。

工作副本实测重新生成的车身、街景、路线、三段音频和两条水下摘要均与交付文件逐字节相同。
