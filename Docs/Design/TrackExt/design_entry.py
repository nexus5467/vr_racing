"""
入场段设计（entry approach）· v2 骨架式
=======================================
接在 PORT_A（入口侧），从雾层之上的高处单调下坡，盘旋下降后沿 PORT_A 的到达切线进石林。

为什么放弃 v1 的控制点插值
--------------------------
v1 用 Catmull-Rom 穿一批手调控制点，末端靠平滑强行掰向 PORT_A 切线，
结果在 s≈1671 m 处挤出一个 R=31 m 的假急弯，且走线擦过 PORT_B 只剩 8 m 净距。
v2 改为**按路段拼骨**：直线 / 定半径圆弧 / clothoid（曲率线性变化）逐段积分，
半径与切线由构造保证，末端用纯平移对齐 PORT_A —— 末端位置与切线都是精确的，没有插值误差。

骨架（由高到低）
----------------
  直道 lead_in  →  clothoid(R0→R1, 长 Lc)  →  圆弧(R_LAST)  →  直道(STRAIGHT) → PORT_A
clothoid 一段就把「盘旋」走完：Δθ = Lc·(1/R0 + 1/R1)/2，曲率连续无折点。

输出：design_entry_sheet.png / design_entry.json
"""

import json
import math
import os

import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

HERE = os.path.dirname(os.path.abspath(__file__))
G = 9.81

# ---------------------------------------------------------------- 端口（世界坐标）
PORT_A = np.array([-302.939, 51.536, -34.571])   # 51.536 = Port_Interface_v0.2 的 10.736 + 40.8，对齐用这个
TAN_A = np.array([-0.500246, -0.075731, -0.862565])   # 行车方向（进石林）
_t = np.array([TAN_A[0], TAN_A[2]])
TAN2 = _t / np.linalg.norm(_t)
TH_T = math.atan2(TAN2[1], TAN2[0])                   # 目标末端方位角

# ---------------------------------------------------------------- 骨架参数
CFG = dict(
    LEAD_IN=170.0,        # 起点直道（高处端口那一段）
    CL_L=932.6,           # clothoid 长度（= 300° 扫角）
    CL_R0=280.0,          # 起始曲率半径（大 → 直）
    CL_R1=132.0,          # 终止曲率半径（小 → 盘旋最紧）
    CL_SIGN=-1,           # -1 = 顺时针（往东北卷，避开既有赛道）；+1 = 逆时针
    ARC_R=210.0,          # 末端定半径弯（与盘旋同向收口）
    ARC_SWEEP_DEG=50.0,   # 末端圆弧扫角
    STRAIGHT=500.0,       # 进 PORT_A 的末直道（最后的加速直道）
    GRADE0=0.036,         # 起点纵坡
    GRADE1=0.07595,       # 终点纵坡 = PORT_A 的 7.59%
)
DECK_HALF = 11.0          # 桥面半宽（16~22 m 折中）
SHOULDER = 1.0
PILLAR_MARGIN = 9.0
CLEAR_EXIST = 34.0        # 与既有中心线的最小净距
MAX_GRADE = 9.0
V_DESIGN = 44.0           # 入场段设计车速 158 km/h
LAT_G = 1.15              # 允许横向 g

DS = 1.5                  # 骨架积分步长


# ---------------------------------------------------------------- 平面骨架
def rot2(v, a):
    c, s = math.cos(a), math.sin(a)
    return np.array([v[0] * c - v[1] * s, v[0] * s + v[1] * c])


def wrap(a):
    while a > math.pi:
        a -= 2 * math.pi
    while a < -math.pi:
        a += 2 * math.pi
    return a


def trace(p0, h0, segs, ds=DS):
    """沿途积分。曲率正 = 左转（行进方向的左手）。返回 (pts, h_end)。"""
    p = np.array(p0, float)
    h = np.array(h0, float)
    h /= np.linalg.norm(h)
    pts = [p.copy()]
    for sg in segs:
        L = float(sg["L"])
        n = max(2, int(math.ceil(L / ds)))
        dl = L / n
        for i in range(n):
            u = (i + 0.5) / n
            if sg["kind"] == "line":
                k = 0.0
            elif sg["kind"] == "arc":
                k = 1.0 / float(sg["R"])
            else:                                     # clothoid：曲率线性
                k0, k1 = 1.0 / float(sg["R0"]), 1.0 / float(sg["R1"])
                k = k0 + (k1 - k0) * u
            if sg.get("sign", 1) < 0:
                k = -k
            h = rot2(h, k * dl)
            p = p + h * dl
            pts.append(p.copy())
    return np.array(pts), h


def build():
    """
    返回 (2D 骨架点, 末端圆弧扫角°, clothoid 扫角°, 总扫角°, 起点朝向°)

    闭合逻辑反过来了：**总扫角先定**（clothoid + 末端圆弧，同向），
    起点朝向 H0 由 `TH_T − Δ` 反解 —— 于是末端切线天然就是 TAN_A，不靠残差补角。
    位置只剩平移一个自由度：骨架是刚体，平移起点 = 平移终点，2~3 次即精确收敛。
    """
    sgn = CFG["CL_SIGN"]
    cl_sweep = CFG["CL_L"] * (1.0 / CFG["CL_R0"] + 1.0 / CFG["CL_R1"]) / 2.0
    arc_sweep = math.radians(CFG["ARC_SWEEP_DEG"])
    total_sweep = sgn * (cl_sweep + arc_sweep)
    H0 = rot2(np.array([1.0, 0.0]), TH_T - total_sweep)

    full = [
        {"kind": "line", "L": CFG["LEAD_IN"]},
        {"kind": "clothoid", "L": CFG["CL_L"], "R0": CFG["CL_R0"], "R1": CFG["CL_R1"], "sign": sgn},
        {"kind": "arc", "R": CFG["ARC_R"], "L": arc_sweep * CFG["ARC_R"], "sign": sgn},
        {"kind": "line", "L": CFG["STRAIGHT"]},
    ]
    S0 = np.zeros(2)
    P = None
    for _ in range(5):
        P, _ = trace(S0, H0, full)
        err = PORT_A[[0, 2]] - P[-1]
        S0 = S0 + err
        if np.linalg.norm(err) < 1e-9:
            break
    return (P, CFG["ARC_SWEEP_DEG"], math.degrees(cl_sweep),
            math.degrees(total_sweep), math.degrees(math.atan2(H0[1], H0[0])))


# ---------------------------------------------------------------- 几何工具
def arclen(P):
    return np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])


def curv_radius(P2, win=13):
    d1 = np.gradient(P2, axis=0)
    d2 = np.gradient(d1, axis=0)
    cr = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
    sp = np.linalg.norm(d1, axis=1)
    k = cr / np.maximum(sp ** 3, 1e-12)
    k = np.convolve(np.r_[k[:win][::-1], k, k[-win:][::-1]], np.ones(2 * win + 1) / (2 * win + 1), "same")[win:-win]
    return 1.0 / np.maximum(np.abs(k), 1e-9), k


def elevation(s, total):
    """纵坡从 GRADE0 平滑升到 PORT_A 的 7.59%，y 单调下降；两端各留 120 m 定坡缓冲。"""
    g = CFG["GRADE0"] + (CFG["GRADE1"] - CFG["GRADE0"]) * (s / total) ** 1.6
    n_ramp = int(120.0 / max(s[1] - s[0], 1e-6))
    if n_ramp > 2:
        g[:n_ramp] = CFG["GRADE0"]
        g[-n_ramp:] = CFG["GRADE1"]
    drop = np.trapezoid(g, s)
    cum = np.concatenate([[0.0], np.cumsum((g[1:] + g[:-1]) * 0.5 * np.diff(s))])
    y = PORT_A[1] + (drop - cum)
    return y, g


# ---------------------------------------------------------------- 主流程
def main():
    geo = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(geo["centerline"])          # 世界坐标
    PIL = np.array(geo["pillars"])            # x, z, radius, top, bottom
    RNG = np.array(geo["rings"])              # x, y, z, radius
    CL2 = CL[:, [0, 2]]
    PIL2 = PIL[:, [0, 1]]

    P2, arc_sweep, cl_sweep, tot_sweep, h0_deg = build()
    s = arclen(P2)
    total = float(s[-1])
    y, g = elevation(s, total)
    path = np.column_stack([P2[:, 0], y, P2[:, 1]])
    rad, k = curv_radius(P2)
    grade = g

    # ---- 与既有赛道净距（xz；末端 60 m 就是接入点，跳过）
    dex = []
    for i in range(0, len(path), 2):
        if s[i] > total - 60:
            continue
        dex.append(float(np.linalg.norm(CL2 - P2[i], axis=1).min()))
    dex = np.array(dex)
    i_clear = int(np.argmin(dex)) * 2

    # ---- 与天空环净距（环是竖直圆盘：中心 c、半径 r；判断路径点到环平面的距离）
    ring_d = []
    for i in range(0, len(path), 3):
        for j, rg in enumerate(RNG):
            d3 = math.sqrt((path[i, 0] - rg[0]) ** 2 + (path[i, 1] - rg[1]) ** 2 + (path[i, 2] - rg[2]) ** 2)
            ring_d.append((abs(d3 - rg[3]), j, round(d3, 1), round(rg[3], 1), rg[1]))
    ring_d.sort()
    ring_hit = [(int(j), d3, r, cy) for d, j, d3, r, cy in ring_d if d < 15][:6]

    # ---- 石柱冲突（xz 距离减半径，且路径高度低于柱顶才冲突）
    hit = {}
    for i in range(0, len(path), 2):
        d = np.hypot(PIL2[:, 0] - path[i, 0], PIL2[:, 1] - path[i, 2]) - PIL[:, 2] - DECK_HALF
        j = int(np.argmin(d))
        if d[j] < PILLAR_MARGIN and path[i, 1] < PIL[j, 3] + 3.0:
            hit[j] = min(hit.get(j, 1e9), float(d[j]))
    relocate = [{"pillar": int(j), "clearance_m": round(v, 1)}
                for j, v in sorted(hit.items(), key=lambda kv: kv[1])]

    # ---- 石林渐进出现：沿途 100 m 内柱数（只算挡得住的：柱顶高于路面）
    prof, prof_vis = [], []
    for i in range(0, len(path), 10):
        d = np.hypot(PIL2[:, 0] - path[i, 0], PIL2[:, 1] - path[i, 2])
        near = d < 100
        prof.append(int(near.sum()))
        prof_vis.append(int((near & (PIL[:, 3] > path[i, 1] - 5)).sum()))

    r = rad[8:-8]
    v_cap = np.minimum(V_DESIGN, np.sqrt(math.tan(math.radians(30)) * G * np.maximum(rad, 1.0)))
    v_lat = np.sqrt(LAT_G * G * np.maximum(rad, 1.0))

    report = {
        "length_m": round(total, 1),
        "arc_sweep_deg": round(arc_sweep, 1),
        "clothoid_sweep_deg": round(cl_sweep, 1),
        "total_heading_change_deg": round(tot_sweep, 1),
        "start_heading_deg": round(h0_deg, 1),
        "min_radius_m": round(float(r.min()), 1),
        "min_radius_at_s": round(float(s[8 + int(np.argmin(r))]), 0),
        "max_grade_pct": round(float(grade[4:-4].max() * 100), 2),
        "min_grade_pct": round(float(grade[4:-4].min() * 100), 2),
        "monotonic_descent": bool(np.all(np.diff(y[4:-4]) <= 1e-9)),
        "elev_start_m": round(float(y[0]), 1),
        "elev_end_m": round(float(y[-1]), 1),
        "descent_m": round(float(y[0] - y[-1]), 1),
        "clearance_to_existing_min_m": round(float(dex.min()), 1),
        "clearance_at_s": round(float(s[i_clear]), 0),
        "rings_near_path": len(ring_hit),
        "rings_near_list": ring_hit[:6],
        "pillars_to_relocate": len(relocate),
        "pillars_relocate_list": relocate[:12],
        "design_speed_cap_kmh": round(float(v_cap[8:-8].max() * 3.6), 0),
        "slowest_corner_kmh": round(float(v_cap[8:-8].min() * 3.6), 0),
        "corner_limited_kmh": round(float(v_lat[8:-8].min() * 3.6), 0),
        "total_with_existing_m": round(2440.1 + total, 1),
        "start_port": {"pos": [round(float(v), 1) for v in path[0]],
                       "grade_pct": round(float(grade[0] * 100), 2)},
        "entry_port": {"name": "PORT_A", "pos": [round(float(v), 1) for v in PORT_A],
                       "grade_pct": -7.59},
        "pillars_within_100m": [int(x) for x in prof],
        "pillars_visible_within_100m": [int(x) for x in prof_vis],
    }
    for kk, vv in report.items():
        if kk in ("pillars_within_100m", "pillars_visible_within_100m"):
            continue
        print("%-30s %s" % (kk, vv))
    print("pillars/100m   :", prof)
    print("visible/100m   :", prof_vis)

    # ================================================================ 图纸
    fig = plt.figure(figsize=(18.5, 10.2), dpi=130)
    gs = fig.add_gridspec(3, 3, width_ratios=[1.55, 1.0, 0.86], wspace=0.20, hspace=0.13)
    ax = fig.add_subplot(gs[:, 0])
    axE = fig.add_subplot(gs[0, 1]); axG = fig.add_subplot(gs[1, 1], sharex=axE)
    axR = fig.add_subplot(gs[2, 1], sharex=axE)
    axP = fig.add_subplot(gs[0, 2], sharex=axE)
    axRg = fig.add_subplot(gs[1:, 2])

    ax.set_facecolor("#cfe3ed")
    ax.scatter(PIL2[:, 0], PIL2[:, 1], s=np.clip(PIL[:, 2] * 0.9, 3, 42),
               c="#8d9294", alpha=0.35, lw=0, zorder=1, label="pillars (380)")
    for rg in RNG:
        ax.add_patch(plt.Circle((rg[0], rg[2]), rg[3], fill=False, ec="#9b7bd4", lw=0.8, alpha=0.5, zorder=2))
    ax.plot(CL2[:, 0], CL2[:, 1], lw=2.4, color="#2b2b2b", zorder=3, label="existing 2440 m (untouched)")
    sc = ax.scatter(P2[::3, 0], P2[::3, 1], c=y[::3], s=15, cmap="plasma", zorder=5,
                    label="entry approach (colour = Y)")
    plt.colorbar(sc, ax=ax, shrink=0.5, pad=0.012, label="Y (m)")
    ax.plot(P2[::3, 0], P2[::3, 1], lw=0.7, color="#3b0f4a", alpha=0.5, zorder=4)

    ax.scatter([PORT_A[0]], [PORT_A[2]], s=150, c="#2e7d32", marker="^", ec="k", zorder=8)
    ax.annotate("PORT_A  y=51.4 m\n→ into stone forest", PORT_A[[0, 2]], textcoords="offset points",
                xytext=(16, -34), fontsize=9, color="#2e7d32",
                arrowprops=dict(arrowstyle="->", lw=1, color="#2e7d32"))
    ax.scatter([P2[0, 0]], [P2[0, 1]], s=150, c="#d62728", marker="s", ec="k", zorder=8)
    ax.annotate("START  y=%.0f m\n(above the fog · next stage)" % y[0], P2[0],
                textcoords="offset points", xytext=(4, 42), fontsize=9, color="#d62728",
                ha="left", va="bottom",
                arrowprops=dict(arrowstyle="->", lw=1, color="#d62728"))
    for frac in (0.12, 0.30, 0.50, 0.68, 0.86):
        i = int(len(P2) * frac)
        ax.annotate("", xy=(P2[i + 6, 0], P2[i + 6, 1]), xytext=(P2[i - 6, 0], P2[i - 6, 1]),
                    arrowprops=dict(arrowstyle="-|>", color="#1a1a1a", lw=1.5,
                                    shrinkA=0, shrinkB=0), zorder=9)
    ax.set_aspect("equal")
    ax.set_xlim(P2[:, 0].min() - 120, P2[:, 0].max() + 140)
    ax.set_ylim(P2[:, 1].min() - 110, P2[:, 1].max() + 130)
    ax.grid(alpha=0.22); ax.set_xlabel("Unity X (m)"); ax.set_ylabel("Unity Z (m)")
    ax.set_title("Entry approach into PORT_A   ·   +%.0f m  →  total drivable %.0f m"
                 % (total, 2440.1 + total), fontsize=12, pad=9)
    ax.legend(loc="upper left", fontsize=8)

    axE.plot(s, y, lw=1.6, color="#1f77b4")
    axE.axhline(2.0, color="#2f6f8f", ls="--", lw=1)
    axE.invert_yaxis(); axE.set_ylabel("Y (m)"); axE.grid(alpha=0.22)
    axE.set_title("monotonic descent %.0f → %.0f m" % (y[0], y[-1]), fontsize=10)

    axG.plot(s, grade * 100, lw=1.3, color="#d62728")
    axG.axhline(MAX_GRADE, ls="--", c="k", lw=.8); axG.axhline(-MAX_GRADE, ls="--", c="k", lw=.8)
    axG.set_ylabel("grade (%)"); axG.set_ylim(-2, 11); axG.grid(alpha=0.22)

    axR.plot(s, v_cap * 3.6, lw=1.4, color="#9467bd", label="banking cap 30°")
    axR.plot(s, v_lat * 3.6, lw=1.0, color="#ff7f0e", ls="--", label="1.15 g lateral")
    axR.set_ylabel("km/h"); axR.set_xlabel("s (m)"); axR.set_ylim(0, 200)
    axR.grid(alpha=0.22); axR.legend(fontsize=7.5)

    axP.plot(s[::10], np.minimum(rad[::10], 520), lw=1.4, color="#17a2b8")
    axP.axhline(100, ls="--", c="k", lw=.8)
    axP.axhline(96.5, ls=":", c="#888", lw=.8)
    axP.set_ylabel("radius (m)"); axP.set_ylim(0, 560); axP.grid(alpha=0.22)
    axP.set_title("curvature radius · min %.0f m (existing section min 96.5)" % rad[8:-8].min(), fontsize=9.5)

    axRg.plot(np.arange(len(prof)) * 30, prof, lw=1.4, color="#666", label="within 100 m")
    axRg.plot(np.arange(len(prof)) * 30, prof_vis, lw=1.6, color="#2e7d32", label="taller than road")
    axRg.set_xlabel("s (m)"); axRg.set_ylabel("pillars"); axRg.grid(alpha=0.22)
    axRg.set_title("stone forest emerging", fontsize=10); axRg.legend(fontsize=7.5)

    fig.suptitle("Entry approach · spine-based design sheet  (turn %.0f° = clothoid %.0f° + arc %.0f°,  start heading %.0f°)"
                 % (tot_sweep, cl_sweep, arc_sweep, h0_deg), fontsize=12.5, y=0.985)
    fig.savefig(os.path.join(HERE, "design_entry_sheet.png"), bbox_inches="tight")
    plt.close(fig)

    json.dump({"report": report, "cfg": CFG,
               "path": [[round(float(v), 3) for v in p] for p in path]},
              open(os.path.join(HERE, "design_entry.json"), "w", encoding="utf-8"),
              ensure_ascii=False, indent=1)
    print("saved design_entry_sheet.png / design_entry.json")


if __name__ == "__main__":
    main()
