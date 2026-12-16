"""读取既有赛道中心线，算 PORT_A 处曲率与横坡符号（Blender -b --python）"""
import json, math, os
import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
CL = np.asarray(g["centerline"], float)
print("centerline shape", CL.shape, "first", CL[0], "last", CL[-1])
PA = np.array([-302.939, 51.536, -34.571])
d = np.linalg.norm(CL[:, [0, 2]] - PA[[0, 2]], axis=1)
i = int(np.argmin(d))
print("nearest idx", i, "dist", round(float(d[i]), 2), "point", CL[i])
# 取窗口拟合航向变化
for win in (5, 10, 20, 40):
    a = CL[max(0, i - win):min(len(CL), i + win + 1)]
    h = np.unwrap(np.arctan2(np.diff(a[:, 2]), np.diff(a[:, 0])))
    ds = np.linalg.norm(np.diff(a[:, [0, 2]], axis=0), axis=1)
    kap = np.gradient(h, ds)
    # 中点
    mid = len(kap) // 2
    print("  win=%2d  k_mid=%+.6f  R=%.1f  bank@25.8=%.2f deg  bank@44=%.2f deg"
          % (win, kap[mid], 1/abs(kap[mid]),
             math.degrees(math.atan(abs(kap[mid])*25.8**2/9.81)),
             math.degrees(math.atan(abs(kap[mid])*44**2/9.81))))
