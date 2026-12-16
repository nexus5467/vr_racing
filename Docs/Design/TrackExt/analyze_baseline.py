"""俯视基线图：现有赛道中心线 + 石柱 + 天空环 + 水面，作为延长段的场地底图。"""
import json, os
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle

HERE = os.path.dirname(os.path.abspath(__file__))
d = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))

CL = np.array(d["centerline"])
PIL = np.array(d["pillars"])          # x, z, radius, top_y, bot_y
RING = np.array(d["rings"])           # x, y, z, size
WATER = d["water"]
print("track root:", d["track_root"])
print("centerline len:", d["road_total_len"], "pts", len(CL))
print("CL bbox x:[%.0f, %.0f] z:[%.0f, %.0f] y:[%.1f, %.1f]" % (
    CL[:, 0].min(), CL[:, 0].max(), CL[:, 2].min(), CL[:, 2].max(), CL[:, 1].min(), CL[:, 1].max()))
print("ports(end) p0=", CL[0].round(1), " pN=", CL[-1].round(1),
      " gap=%.0f m" % np.linalg.norm(CL[0] - CL[-1]))
print("pillars:", PIL.shape[0], "x:[%.0f,%.0f] z:[%.0f,%.0f]" % (PIL[:,0].min(), PIL[:,0].max(), PIL[:,1].min(), PIL[:,1].max()))
print("ring count:", len(RING))
for w in WATER:
    print("water:", w["name"], "center", w["center"], "size", w["size"])

fig, ax = plt.subplots(figsize=(13, 12), dpi=130)
ax.set_facecolor("#cfe2ec")   # 海面（y=2.0 的无限平面）
ax.add_patch(plt.Rectangle((-830, -830), 1660, 1660, facecolor="none"))

ax.scatter(PIL[:, 0], PIL[:, 1], s=np.clip(PIL[:, 2] * 1.6, 3, 60), c="#6b6f70", alpha=0.55, zorder=2, label="pillars")
ax.scatter(RING[:, 0], RING[:, 2], s=18, c="#c0392b", marker="x", alpha=0.8, zorder=3, label="sky rings (plan)")

ax.plot(CL[:, 0], CL[:, 2], lw=2.6, color="#111111", zorder=4, label="current track (2440 m)")
sc = ax.scatter(CL[::4, 0], CL[::4, 2], c=CL[::4, 1], s=8, cmap="viridis", zorder=5)
plt.colorbar(sc, ax=ax, shrink=0.6, label="elevation Y (m)")

ax.scatter([CL[0, 0]], [CL[0, 2]], s=160, marker="o", c="#1f77b4", edgecolor="k", zorder=6)
ax.annotate("START (=car)", (CL[0, 0], CL[0, 2]), textcoords="offset points", xytext=(10, 8), fontsize=9, color="#1f77b4")
ax.scatter([CL[-1, 0]], [CL[-1, 2]], s=160, marker="s", c="#d62728", edgecolor="k", zorder=6)
ax.annotate("END", (CL[-1, 0], CL[-1, 2]), textcoords="offset points", xytext=(10, 8), fontsize=9, color="#d62728")
ax.plot([CL[0, 0], CL[-1, 0]], [CL[0, 2], CL[-1, 2]], ls="--", lw=1.2, color="#d62728", alpha=0.7, zorder=4)
ax.annotate("gap %.0f m" % np.linalg.norm(CL[0] - CL[-1]),
            ((CL[0, 0] + CL[-1, 0]) / 2, (CL[0, 2] + CL[-1, 2]) / 2),
            textcoords="offset points", xytext=(0, -16), fontsize=9, color="#d62728")

ax.set_aspect("equal"); ax.grid(alpha=0.25)
ax.set_xlim(-830, 830); ax.set_ylim(-830, 830)
ax.set_xlabel("Unity X (m)"); ax.set_ylabel("Unity Z (m)")
ax.set_title("Scene baseline (top view) · existing 2440 m open segment")
ax.legend(loc="upper right", fontsize=9)
fig.tight_layout()
fig.savefig(os.path.join(HERE, "map_baseline.png"))
print("saved map_baseline.png")
