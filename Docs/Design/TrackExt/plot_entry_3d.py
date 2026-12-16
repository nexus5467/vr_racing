"""入场段 3D 视角图：把「从高处盘旋下降 → 石林渐进出现」画出来。"""
import json, os
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from mpl_toolkits.mplot3d import Axes3D  # noqa

HERE = os.path.dirname(os.path.abspath(__file__))
geo = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
d = json.load(open(os.path.join(HERE, "design_entry.json"), encoding="utf-8"))
CL = np.array(geo["centerline"])
PIL = np.array(geo["pillars"])
P = np.array(d["path"])

fig = plt.figure(figsize=(16.5, 9.2), dpi=130)
for k, (elev, azim) in enumerate([(22, -62), (8, -100)]):
    ax = fig.add_subplot(1, 2, k + 1, projection="3d")
    ax.set_facecolor("#eef4f7")
    # 石柱：只画走廊 200 m 以内的，远处的不画（否则满屏栅栏感）
    near = np.array([np.hypot(P[:, 0] - q[0], P[:, 2] - q[1]).min() < 200 for q in PIL])
    for j in np.where(near)[0]:
        x, z, r, top, bot = PIL[j]
        top = min(top, 200)
        ax.plot([x, x], [z, z], [max(bot, 0), top], color="#7e8486", lw=1.1, alpha=0.55)
    print("pillars drawn:", int(near.sum()))
    ax.plot(CL[:, 0], CL[:, 2], CL[:, 1], color="#2b2b2b", lw=2.0, label="existing 2440 m")
    p = ax.scatter(P[:, 0], P[:, 2], P[:, 1], c=P[:, 1], cmap="plasma", s=8, label="entry approach")
    ax.plot(P[:, 0], P[:, 2], P[:, 1], color="#3b0f4a", lw=0.8, alpha=0.6)
    ax.plot_surface(np.array([[-800, 700]]), np.array([[-700, 700]]),
                    np.array([[2.0, 2.0], [2.0, 2.0]]), color="#9ec8d8", alpha=0.35, lw=0)
    ax.set_zlim(0, 200)
    ax.set_xlim(-450, 420); ax.set_ylim(-300, 750)
    ax.plot([-450, 420], [-300, ...], lw=0) if False else None
    ax.view_init(elev=elev, azim=azim)
    ax.set_xlabel("X"); ax.set_ylabel("Z"); ax.set_zlabel("Y (height)")
    ax.set_title("elev %d°, azim %d°" % (elev, azim), fontsize=10)
    if k == 0:
        ax.legend(loc="upper left", fontsize=8)
fig.suptitle("Entry approach · 3D  ·  descend 143 m → 51 m through the fog into the stone forest",
             fontsize=13, y=0.885)
fig.savefig(os.path.join(HERE, "design_entry_3d.png"), bbox_inches="tight")
print("saved design_entry_3d.png")
