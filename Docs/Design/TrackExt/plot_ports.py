"""
端口对照图：把 PORT_A（入口）/ PORT_B（出口）在场地里标清楚，杜绝混淆。
左：全场 + 现有赛道行车方向 + 新入口段
右：两口 139.5 m 缺口 1:1 放大（含各自行车方向箭头）
"""
import json, os
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyArrowPatch

plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

HERE = os.path.dirname(os.path.abspath(__file__))
geo = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
CL = np.array(geo["centerline"])
PIL = np.array(geo["pillars"])
try:
    ENTRY = np.array(json.load(open(os.path.join(HERE, "design_entry.json"), encoding="utf-8"))["path"])
except Exception:
    ENTRY = None

A = np.array([-302.939, -34.571])
B = np.array([-202.345, 62.039])
TA = np.array([-0.502, -0.865])
TB = np.array([-0.864, -0.503])
GAP = float(np.linalg.norm(B - A))
BOX = dict(boxstyle="round,pad=0.32", fc="white", ec="#888", lw=0.8, alpha=0.93)

fig = plt.figure(figsize=(17.4, 8.8), dpi=130)
gs = fig.add_gridspec(1, 2, width_ratios=[1.36, 1.0], wspace=0.15)

# ============================================================ 左：全场
ax = fig.add_subplot(gs[0, 0])
ax.set_facecolor("#cfe3ed")
ax.scatter(PIL[:, 0], PIL[:, 1], s=np.clip(PIL[:, 2] * 0.8, 3, 34),
           c="#8d9294", alpha=0.30, lw=0, zorder=1, label="石柱 380")
ax.plot(CL[:, 0], CL[:, 2], lw=2.6, color="#2b2b2b", zorder=3,
        label="现有赛道 2,440 m")

for frac in (0.06, 0.22, 0.40, 0.58, 0.76, 0.93):
    i = int(len(CL) * frac)
    ax.annotate("", xy=(CL[i + 1, 0], CL[i + 1, 2]), xytext=(CL[i - 1, 0], CL[i - 1, 2]),
                arrowprops=dict(arrowstyle="-|>", color="#111", lw=1.6, shrinkA=0, shrinkB=0), zorder=6)

if ENTRY is not None:
    sc = ax.scatter(ENTRY[::3, 0], ENTRY[::3, 2], c=ENTRY[::3, 1], s=13,
                    cmap="plasma", zorder=4, label="新入口段 1,786 m（本轮设计）")
    plt.colorbar(sc, ax=ax, shrink=0.48, pad=0.012, label="高程 Y (m)")

ax.plot([A[0], B[0]], [A[1], B[1]], ls=(0, (5, 4)), lw=1.8, color="#c2185b", zorder=5,
        label="两口缺口 %.0f m（不封）" % GAP)

ax.scatter(*A, s=250, c="#2e7d32", marker="^", ec="k", lw=1.3, zorder=8)
ax.annotate("PORT_A  入口\ny=51.4 m", A, textcoords="offset points", xytext=(-22, -34),
            fontsize=10.5, color="#1b5e20", weight="bold", ha="right", va="top", bbox=BOX,
            arrowprops=dict(arrowstyle="->", lw=1.4, color="#2e7d32"))
ax.scatter(*B, s=210, c="#1565c0", marker="o", ec="k", lw=1.3, zorder=8)
ax.annotate("PORT_B  出口\ny=60.6 m", B, textcoords="offset points", xytext=(20, 30),
            fontsize=10.5, color="#0d47a1", weight="bold", ha="left", va="bottom", bbox=BOX,
            arrowprops=dict(arrowstyle="->", lw=1.4, color="#1565c0"))

ax.set_aspect("equal"); ax.set_xlim(-800, 420); ax.set_ylim(-750, 780)
ax.grid(alpha=0.20); ax.set_xlabel("Unity X (m)"); ax.set_ylabel("Unity Z (m)")
ax.set_title("全场  ·  现有 2,440 m + 新入口段 1,786 m = 4,226 m", fontsize=12, pad=9)
ax.legend(loc="lower left", fontsize=8.8, framealpha=0.94)
ax.text(0.985, 0.02, "黑色箭头 = 现有赛道 A→B 行车方向", transform=ax.transAxes,
        fontsize=8.5, ha="right", va="bottom", color="#333", bbox=BOX)

# ============================================================ 右：缺口放大
az = fig.add_subplot(gs[0, 1])
az.set_facecolor("#dcebf1")
az.plot(CL[:, 0], CL[:, 2], lw=3.6, color="#2b2b2b", zorder=3)
if ENTRY is not None:
    sel = (ENTRY[:, 0] > -430) & (ENTRY[:, 0] < -100) & (ENTRY[:, 2] > -160) & (ENTRY[:, 2] < 210)
    az.plot(ENTRY[sel, 0], ENTRY[sel, 2], lw=2.8, color="#6a1b9a", zorder=4)

az.plot([A[0], B[0]], [A[1], B[1]], ls=(0, (5, 4)), lw=1.9, color="#c2185b", zorder=5)

# 垂直于缺口方向偏移，把 139.5 m 标注放到线的一侧
gap_dir = (B - A) / GAP
perp = np.array([-gap_dir[1], gap_dir[0]])
mid = (A + B) / 2 + perp * 26
az.annotate("缺口 %.1f m（不封）" % GAP, mid, fontsize=10, color="#c2185b", weight="bold",
            ha="center", va="center", bbox=BOX, zorder=12)

for p, d, col in ((A, TA, "#2e7d32"), (B, TB, "#1565c0")):
    az.add_patch(FancyArrowPatch(p, p + d * 66, arrowstyle="-|>", mutation_scale=24,
                                 color=col, lw=2.8, zorder=9))
    az.add_patch(FancyArrowPatch(p, p - d * 34, arrowstyle="-|>", mutation_scale=14,
                                 color=col, lw=1.2, ls=":", alpha=0.6, zorder=9))

az.scatter(*A, s=320, c="#2e7d32", marker="^", ec="k", lw=1.5, zorder=10)
az.annotate("PORT_A  入口", A + np.array([-6, -14]), fontsize=11.5, color="#1b5e20",
            weight="bold", ha="right", va="top", zorder=12, bbox=BOX)
az.scatter(*B, s=280, c="#1565c0", marker="o", ec="k", lw=1.5, zorder=10)
az.annotate("PORT_B  出口", B + np.array([10, 10]), fontsize=11.5, color="#0d47a1",
            weight="bold", ha="left", va="bottom", zorder=12, bbox=BOX)

# 新段到达方向
if ENTRY is not None:
    seg = ENTRY[sel][:, [0, 2]]
    i0 = int(np.argmin(np.linalg.norm(seg - A, axis=1)))
    p0 = seg[max(0, i0 - 30)]
    az.annotate("", xy=A, xytext=p0, arrowprops=dict(arrowstyle="-|>", color="#6a1b9a",
                                                     lw=2.6, shrinkA=0, shrinkB=6), zorder=11)
    az.text(*(p0 + np.array([-4, 20])), "新入口段来向\n（R=134 m 平顺并入）", fontsize=9,
            color="#4a148c", ha="right", va="bottom", bbox=BOX, zorder=12)

info = ("实线箭头 = 行车方向\n\n"
        "PORT_A · 入口 · y=51.4 · 纵坡 −7.59%\n"
        "  → 现有赛道的起点，新段在这里并入\n\n"
        "PORT_B · 出口 · y=60.6 · 纵坡 −5.37%\n"
        "  → 现有赛道的终点，断头待下一阶段接\n\n"
        "两口相距 139.5 m，航向差 29.7°\n"
        "按你的要求：不封，两头各自接新赛道")
az.text(0.02, 0.98, info, transform=az.transAxes, fontsize=8.8, va="top", ha="left",
        bbox=dict(boxstyle="round,pad=0.45", fc="#fffdf5", ec="#b0a070", lw=1, alpha=0.96),
        zorder=13)

az.set_aspect("equal"); az.set_xlim(-450, -60); az.set_ylim(-175, 235)
az.grid(alpha=0.22); az.set_xlabel("Unity X (m)"); az.set_ylabel("Unity Z (m)")
az.set_title("两口 %.1f m 缺口 1:1 放大" % GAP, fontsize=12, pad=9)

fig.suptitle("PORT_A = 入口（新段并入处，本轮做的）      PORT_B = 出口（现有赛道断头处，本轮不动）",
             fontsize=13.5, y=0.975)
fig.savefig(os.path.join(HERE, "design_ports_map.png"), bbox_inches="tight")
print("saved design_ports_map.png  gap=%.1f m" % GAP)
