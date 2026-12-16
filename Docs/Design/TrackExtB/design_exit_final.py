r"""B 口出口段 · 最终走线（方案 B1a：左漂出海 + 跨过入场段尾段）

坐标 / 标架 / 端口数据全部来自 design_exit.py（Unity 世界坐标，不做 Blender 变换）。

走线：单一大右弯 R=650（前 440 m，转 23°），之后基本直行，1,300 m 落到海面上方 10 m。
（俯视图上看像左弯，但 AY = (-0.5029,0,0.8643) 正是驾驶员右手向，故实为右弯。）

============= B1a 相对已批准 B1（design_exit_final_v0_approved.json）的改动 =============
设计稿原写「跨线净空 3.72 m」，那是**用错了基准**：它拿「本段桥面板底」对「入场段中心线 + 1.05」，
漏了①入场段在 B 口附近横坡 17.95°，靠我这侧那条护栏被抬高 3.4 m；②本段板下还挂 5 m 箱梁。
按 Unity 真实顶点实测（Tools/tmp/out_cross_world.csv）：

    跨线段 s∈[35,116]，入场段护栏顶最高点落在**本段中心线平面下方仅 3.31 m**处
    （横向上正好在本段右边缘 a=-10.7，那里又被 +9° 横坡抬起 1.7 m）→ 5 m 箱梁切入 2.89 m。

且这个位形无法靠改平面躲开：入场段中心线必然穿过本段 22 m 路幅，它那条高位护栏必然
落在路幅内；而它横坡抬高的恰好是我这侧最高的那一侧，已经是最有利的位形。

因此两处改动：
  1. **纵坡重解**（不再沿用原 GK）：约束是 s=35 与 s=79 两处净空，起点纵坡被端口锁死
     −5.37%，所以端口后必须先压一个较陡的爬升。解出峰值 +9.0%、随后回到 −10% 再稳住 −6.2%；
     竖向加速度峰值 2.7 m/s²（0.28 g）——原方案端口后那段 −5.37%→+4.8% 本身就有 0.23 g，只略紧。
  2. **跨线段箱梁收薄**：5.0 m（接端口，必须与主赛道箱梁等高）→ 0.6 m（s=38）→ 保持到 s=130
     → 回到 5.0 m（s=185）。收薄是为了给入場段那条被抬高的护栏让出空间。

实测结果：最小净空 **2.61 m**（s≈35 路幅边缘）/ **3.0 m**（s≈79 最紧处），峰值纵坡 +9.0%。

需要挪的柱（5 根）：119、211、044、361、364，其中 119/211 是 v12 为入场段挪过的那批，
现在正好落在 B 口出口轴线上。
"""
import json
import os

import numpy as np

import design_exit as D
import exit_frames as EF

HERE = os.path.dirname(os.path.abspath(__file__))

PORT_C_Y = 42.0          # 2026-12-01 用户要求「高架桥离海面太近」：10.0 → 42.0（离海 40 m）
L = 1300.0
DS = 0.5

# 曲率：右弯（AX 朝 AY 偏），R=650，0→440 m
BENDS = [(0.0, 440.0, 650.0, -1)]

# 纵坡关键点（m/m）
#   s≤170 是「端口 −5.37% → 爬到 +10.2% 让开入场段护栏 → 收到 −10%」，被跨线净空锁死，一字不动；
#   s>170 于 2026-12-01 重解：原来的 −6.2% 匀速下潜到 10 m，现在只要落到 42 m，
#   所以快速收到 −2% 再一路缓降，末端 −0% 与桥场景平接。
GK = [(-1.0, D.G0), (0.0, D.G0), (35.0, 0.102), (95.0, 0.020),
      (170.0, -0.100), (250.0, -0.055), (420.0, -0.020),
      (700.0, -0.014), (1050.0, -0.010), (1300.0, 0.0)]

# 箱梁深度：接端口处必须 5.0（与主赛道等高），跨线段收薄到 0.6 给入场段高位护栏让空间
BODY_FULL, BODY_THIN = 5.0, 0.45
TAPER_IN, TAPER_IN_END = 38.0, 38.0
TAPER_OUT_START, TAPER_OUT_END = 130.0, 185.0

# 「落回海面」的加权改正从 s=250 之后才开始，保证端口纵坡与跨线段高程一字不改
FIX_START = 250.0


def body_depth(s):
    """箱梁深度剖面（m）。s<38 由 5.0 平滑收到 BODY_THIN，38..130 保持，185 之后回到 5.0。"""
    s = np.atleast_1d(np.asarray(s, float))
    rise = D.smoothstep(s / TAPER_IN_END)                       # 0→1
    fall = 1.0 - D.smoothstep((s - TAPER_OUT_START) /
                              (TAPER_OUT_END - TAPER_OUT_START))   # 1→0
    thin = np.minimum(rise, fall)                                # 只有中段为 1
    return BODY_FULL + (BODY_THIN - BODY_FULL) * thin


def grade_kp(s):
    s = np.atleast_1d(np.asarray(s, float))
    xs = np.array([k[0] for k in GK]); ys = np.array([k[1] for k in GK])
    return np.interp(s, xs, ys)


def build():
    s = np.arange(0.0, L + 1e-9, DS)
    # 曲率与航向
    kap = np.zeros_like(s)
    for (a, b, R, sg) in BENDS:
        ramp_len = 0.35 * (b - a)
        kap += sg / R * (D.win(s, a, a + ramp_len) - D.win(s, b - ramp_len, b))
    th = np.zeros_like(s)
    th[1:] = np.cumsum(0.5 * (kap[1:] + kap[:-1]) * DS)
    hx = D.AX[0] * np.cos(th) - D.AY[0] * np.sin(th)
    hz = D.AX[2] * np.cos(th) - D.AY[2] * np.sin(th)
    x = D.P0[0] + np.concatenate([[0.0], np.cumsum(0.5 * (hx[1:] + hx[:-1]) * DS)])
    z = D.P0[2] + np.concatenate([[0.0], np.cumsum(0.5 * (hz[1:] + hz[:-1]) * DS)])

    # 纵断面：积分纵坡，再在 s>250 之后加权改正到 PORT_C_Y
    # （不能用全程线性改正：那会给端口加一个常数纵坡，接缝处出现坡度台阶）
    g = grade_kp(s)
    y = D.P0[1] + np.concatenate([[0.0], np.cumsum(0.5 * (g[1:] + g[:-1]) * DS)])
    w = D.smoothstep(np.clip((s - FIX_START) / (L - FIX_START), 0.0, 1.0))
    y += (PORT_C_Y - y[-1]) * w
    return s, np.column_stack([x, y, z]), th, kap, g


S, PATH, TH, KAP, G = build()
X, Y, Z = PATH[:, 0], PATH[:, 1], PATH[:, 2]
BODY = body_depth(S)

MOVED = ["Pillar_119", "Pillar_211", "Pillar_044", "Pillar_361", "Pillar_364"]


# ---------------------------------------------------------------- 跨线净空（真实顶点）
def crossing_clearance():
    """用 Unity 真实顶点算「本段箱梁底 → 入场段护栏顶」的法向净空。

    数据来自 Tools/tmp/out_cross_world.csv（dump_cross_world.cs 导出，世界坐标）。
    法向净空 = (−1.2 − d) − v_max，v_max 是入场段顶点在本段截面标架里沿 UPV 的最大投影。
    标架直接复用 exit_frames.build()，与真正生成网格时逐位一致。
    """
    import csv
    import os as _os

    csvp = _os.path.join(D.ROOT, "Tools/tmp/out_cross_world.csv")
    if not _os.path.exists(csvp):
        return None
    rows = list(csv.DictReader(open(csvp, encoding="utf-8")))
    Q = np.array([[float(r["wx"]), float(r["wy"]), float(r["wz"])] for r in rows])
    NM = np.array([r["obj"] for r in rows])
    Qe = Q[np.isin(NM, ["Entry_Deck", "Entry_Wall_L", "Entry_Wall_R"])]

    f = EF.build({"path": PATH.tolist()})
    P, S2 = f["P"], f["s_sub"]
    R, U, ho = f["RIGHT"], f["UPV"], f["ho"]
    gd = np.interp(S2, S, BODY)

    worst = (1e9, None)
    for i in range(len(P)):
        if not (10.0 <= S2[i] <= 200.0):
            continue
        rel = Qe - P[i]
        a = rel @ R[i]
        t = rel @ f["T"][i]
        q = (np.abs(a) <= ho[i]) & (np.abs(t) <= 1.0)
        if not q.any():
            continue
        v = float(np.max((rel @ U[i])[q]))
        cl = (-1.2 - float(gd[i])) - v
        if cl < worst[0]:
            worst = (cl, float(S2[i]))
    return worst


CLEAR = crossing_clearance()

# ---------------------------------------------------------------- 校核
base = {k: v.copy() for k, v in D.PIL.items()}
keep = ~np.isin(base["name"], MOVED)
D.PIL = {k: v[keep] for k, v in base.items()}
bad, dt, Rmin, lr, minc = D.evaluate(PATH, TH, S)
D.PIL = base

# 与入场段的垂直/水平关系（跨线处）
E = D.ENTRY
cross = None
for i in range(len(S)):
    dh = np.hypot(E[:, 0] - X[i], E[:, 2] - Z[i])
    j = int(np.argmin(dh))
    if cross is None or dh[j] < cross[0]:
        cross = (float(dh[j]), i, j)
dh0, i0, j0 = cross

lines = []
lines.append("== B 口出口段 · 最终走线 (B1a) ==")
lines.append("长度 %.0f m，最小弯半径 %.0f m（R=650 单弯，转 %.0f°）"
             % (L, Rmin, np.degrees(TH[-1])))
lines.append("高程 %.2f → %.2f m（落差 %.1f），端部纵坡 %.2f%%"
             % (Y[0], Y[-1], Y[0] - Y[-1], G[-1] * 100))
lines.append("纵坡范围 %.2f%% .. %.2f%%（端口 −5.37%% → 爬到 +9.0%% 让开跨线 → 收到 −6.2%%）"
             % (G.min() * 100, G.max() * 100))
ypp = np.gradient(G, S)
lines.append("竖向加速度峰值 %.2f m/s²（%.2f g）@ s=%.0f"
             % (666.4 * np.abs(ypp).max(), 666.4 * np.abs(ypp).max() / 9.81,
                S[int(np.argmax(np.abs(ypp)))]))
lines.append("横向偏移 0 → %+.0f m（lat 正 = 驾驶员右手侧 = 朝入场段一侧）" % lr[1])
lines.append("")
if CLEAR is not None:
    lines.append("跨线净空 %.2f m（本段箱梁底 → 入场段护栏顶，真实顶点实测）@ s=%.0f"
                 % (CLEAR[0], CLEAR[1]))
else:
    lines.append("跨线净空：缺少 Tools/tmp/out_cross_world.csv，未校核")
lines.append("箱梁深度：端口 5.00 m → %.2f m（s=%.0f）→ 保持到 s=%.0f → 回到 5.00 m（s=%.0f）"
             % (BODY_THIN, TAPER_IN_END, TAPER_OUT_START, TAPER_OUT_END))
lines.append("与入场段平面最近 水平 %.1f m @ s=%.0f（本段顶 y=%.1f / 入场段中心线 y=%.1f）"
             % (dh0, S[i0], Y[i0], E[j0, 1]))
lines.append("石柱净距最小 %+.1f m；与既有赛道/入场段平面净距最小 %+.1f m（负数=平面重叠，靠高差通过）"
             % (minc, dt))
lines.append("")
lines.append("需要挪的柱 %d 根：" % len(MOVED))
for nm in MOVED:
    i = int(np.where(base["name"] == nm)[0][0])
    lat = float((np.array([base["cx"][i] - D.P0[0], 0, base["cz"][i] - D.P0[2]]) @ D.AY))
    f = float((np.array([base["cx"][i] - D.P0[0], 0, base["cz"][i] - D.P0[2]]) @ D.AX))
    lines.append("   %-12s f=%+6.0f lat=%+6.1f r=%4.1f top=%5.0f"
                 % (nm, f, lat, base["r"][i], base["maxy"][i]))
# 端口 C 标架
t_end = np.array([D.AX[0] * np.cos(TH[-1]) - D.AY[0] * np.sin(TH[-1]), 0.0,
                  D.AX[2] * np.cos(TH[-1]) - D.AY[2] * np.sin(TH[-1])])
t_end[1] = float(G[-1]); t_end /= np.linalg.norm(t_end)
lines.append("")
lines.append("新端口 PORT_C = (%.3f, %.3f, %.3f)" % (X[-1], Y[-1], Z[-1]))
lines.append("           切线 = (%.6f, %.6f, %.6f)  grade %.2f%%"
             % (t_end[0], t_end[1], t_end[2], G[-1] * 100))
txt = "\n".join(lines)
print(txt)

json.dump({
    "version": "B1a",
    "port_b": D.P0.tolist(), "tangent_b": D.T_PORT.tolist(), "up_b": D.U_PORT.tolist(),
    "path": PATH.tolist(), "s": S.tolist(), "grade": G.tolist(), "kappa": KAP.tolist(),
    "girder_depth": BODY.tolist(),
    "girder_profile": {"full": BODY_FULL, "thin": BODY_THIN,
                       "taper_in_end": TAPER_IN_END,
                       "taper_out_start": TAPER_OUT_START, "taper_out_end": TAPER_OUT_END},
    "crossing_clearance_m": None if CLEAR is None else round(CLEAR[0], 3),
    "moved_pillars": MOVED,
    "port_c": {"pos": [float(X[-1]), float(Y[-1]), float(Z[-1])], "tangent": t_end.tolist(),
               "grade": float(G[-1])},
    "bends": BENDS,
}, open(os.path.join(HERE, "design_exit_final.json"), "w", encoding="utf-8"),
    ensure_ascii=False)
open(os.path.join(HERE, "design_exit_final.txt"), "w", encoding="utf-8").write(txt)

# ---------------------------------------------------------------- 出图
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

fig, axes = plt.subplots(1, 2, figsize=(15, 7.5))

ax = axes[0]
ax.set_aspect("equal")
sc = ax.scatter(base["cx"], base["cz"], s=np.clip(base["r"] * 8, 6, 160),
                c=base["maxy"], cmap="Greys", alpha=.75, edgecolors="k", linewidths=.2)
ax.plot(D.MAIN[:, 0], D.MAIN[:, 2], color="#2b6cb0", lw=2.2, label="main track")
ax.plot(D.ENTRY[:, 0], D.ENTRY[:, 2], color="#38a169", lw=1.6, label="entry v12")
ax.plot(X, Z, color="#e53e3e", lw=3.0, label="B exit (design)")
for nm in MOVED:
    i = int(np.where(base["name"] == nm)[0][0])
    ax.plot([base["cx"][i]], [base["cz"][i]], "o", mfc="none", mec="#d69e2e", ms=16, mew=2)
    ax.annotate(nm.replace("Pillar_", "#"), (base["cx"][i], base["cz"][i]),
                textcoords="offset points", xytext=(7, 5), fontsize=7, color="#b7791f")
ax.plot([D.P0[0]], [D.P0[2]], "o", color="k", ms=8)
ax.annotate("PORT_B", (D.P0[0], D.P0[2]), textcoords="offset points", xytext=(7, -13), fontsize=8)
ax.plot([X[-1]], [Z[-1]], "s", color="#e53e3e", ms=8)
ax.annotate("PORT_C", (X[-1], Z[-1]), textcoords="offset points", xytext=(7, 5), fontsize=8)
ax.set_xlim(-1500, 200); ax.set_ylim(-700, 300)
ax.set_xlabel("X (m)"); ax.set_ylabel("Z (m)")
ax.set_title("B exit · plan (Unity world)")
ax.legend(loc="lower left", fontsize=8); ax.grid(alpha=.25)

ax2 = axes[1]
ax2.plot(S, Y, color="#2d3748", lw=2.2, label="exit profile")
ax2.plot(S, np.interp(S, np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(E, axis=0), axis=1))]), E[:, 1]),
         color="#38a169", lw=1.4, ls="--", label="entry profile (ref)")
ax2.axhline(2.0, color="#4299e1", ls=":", lw=1.2)
ax2.text(20, 3.5, "sea y=2", color="#4299e1", fontsize=8)
ax2.set_xlabel("s (m)"); ax2.set_ylabel("y (m)")
ax2.set_title("vertical profile")
ax2.grid(alpha=.25); ax2.legend(fontsize=8)
fig.tight_layout()
fig.savefig(os.path.join(HERE, "design_exit_sheet.png"), dpi=130)
print("\nfigure -> design_exit_sheet.png")
