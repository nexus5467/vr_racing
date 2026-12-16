"""
延长段设计工具 v3（单支延伸 + 自动避让）
=========================================
现有 2440 m 开放段保持不动，只从 PORT_B 向外延伸一条新的可玩赛段。

v3 相比 v2 增加：
  1. 平面曲线生成后做低通平滑，消掉 Hermite 控制点处的曲率尖峰；
  2. 纵断面用 PCHIP（单调保形），杜绝过冲导致的 13% 假纵坡；
  3. 控制点做坐标下降优化：避开石柱、与既有赛道保净距、把弯半径拉回 ≥ 目标值。

输出：design_plan.png / design_profiles.png / design_report.json / design_path.json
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
V_DESIGN = 45.0
CLEAR_EXIST = 24.0
PILLAR_MARGIN = 8.0
DECK_HALF = 11.0
SEA_Y = 2.0
R_TARGET = 135.0

PORT_B = np.array([-202.345, 60.632, 62.039])
TAN_B = np.array([-0.863082, -0.053638, -0.502208])
GRADE_B = -0.0537

CTRL0 = np.array([
    (-202.3,   62.0),   # = PORT_B
    (-305.0,    8.0),
    (-405.0,  -60.0),
    (-480.0, -150.0),
    (-520.0, -255.0),
    (-590.0, -330.0),
    (-680.0, -390.0),
    (-735.0, -470.0),   # 发夹入弯
    (-700.0, -555.0),   # 发夹顶点（右弯）
    (-610.0, -575.0),   # 出弯朝东
    (-500.0, -570.0),
    (-390.0, -600.0),
    (-300.0, -660.0),
    (-250.0, -740.0),   # 末端朝东南，留给下一阶段
], float)

ELEV = [
    (0.00, 60.63), (0.12, 53.0), (0.24, 44.0), (0.36, 33.5), (0.48, 24.0),
    (0.60, 16.5), (0.70, 14.5), (0.80, 16.0), (0.90, 19.5), (1.00, 22.0),
]


def hermite(pts, t0, ds=2.0):
    """非均匀 Catmull-Rom：切线按相邻弦长加权，避免控制点处出现假急弯。"""
    P = np.asarray(pts, float)
    n = len(P)
    L = np.linalg.norm(np.diff(P, axis=0), axis=1)      # L[i] = |P[i+1]-P[i]|
    m = np.zeros_like(P)
    for i in range(1, n - 1):
        w = L[i] / max(L[i - 1] + L[i], 1e-9)
        m[i] = (P[i + 1] - P[i - 1]) * w
    m[0] = t0[:2] / max(np.linalg.norm(t0[:2]), 1e-9) * L[0]
    m[-1] = (P[-1] - P[-2])
    out = []
    for i in range(n - 1):
        seg = max(4, int(math.ceil(L[i] / ds)))
        u = np.linspace(0, 1, seg, endpoint=False)[:, None]
        out.append((2 * u ** 3 - 3 * u ** 2 + 1) * P[i] + (u ** 3 - 2 * u ** 2 + u) * m[i]
                   + (-2 * u ** 3 + 3 * u ** 2) * P[i + 1] + (u ** 3 - u ** 2) * m[i + 1])
    out.append(P[-1:])
    return np.vstack(out)


def smooth_poly(P, sigma_pts=6.0):
    k = int(sigma_pts * 3)
    x = np.arange(-k, k + 1)
    ker = np.exp(-0.5 * (x / sigma_pts) ** 2); ker /= ker.sum()
    out = P.copy()
    for c in range(P.shape[1]):
        out[:, c] = np.convolve(np.r_[P[:k, c][::-1], P[:, c], P[-k:, c][::-1]], ker, mode="same")[k:-k]
    out[0], out[-1] = P[0], P[-1]
    return out


def arclen(P):
    return np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])


def curv_radius(P2):
    d1 = np.gradient(P2, axis=0)
    d2 = np.gradient(d1, axis=0)
    cr = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
    sp = np.linalg.norm(d1, axis=1)
    return 1.0 / np.maximum(np.abs(cr / np.maximum(sp ** 3, 1e-12)), 1e-9), cr / np.maximum(sp ** 3, 1e-12)


def pchip_slopes(x, y):
    h = np.diff(x); dl = np.diff(y) / h
    m = np.zeros_like(y)
    m[0], m[-1] = dl[0], dl[-1]
    for i in range(1, len(y) - 1):
        if dl[i - 1] * dl[i] <= 0:
            m[i] = 0.0
        else:
            w1 = 2 * h[i] + h[i - 1]; w2 = h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / dl[i - 1] + w2 / dl[i])
    return m


def elevation(s, total):
    fr = np.array([e[0] for e in ELEV])
    sy0 = np.array([e[1] for e in ELEV])
    # 起点插一个"顺着端口纵坡"的点，保证 m[0] 与首段斜率自洽，否则 PCHIP 会过冲
    sx = np.r_[0.0, 0.05 * total, fr[1:] * total]
    sy = np.r_[sy0[0], sy0[0] + GRADE_B * 0.05 * total, sy0[1:]]
    m = pchip_slopes(sx, sy)
    m[0] = GRADE_B
    y = np.zeros_like(s)
    for i in range(len(sx) - 1):
        lo, hi = sx[i], sx[i + 1]
        mask = (s >= lo) & (s <= hi)
        if not mask.any():
            continue
        u = (s[mask] - lo) / max(hi - lo, 1e-9)
        y[mask] = ((2 * u ** 3 - 3 * u ** 2 + 1) * sy[i] + (u ** 3 - 2 * u ** 2 + u) * m[i] * (hi - lo)
                   + (-2 * u ** 3 + 3 * u ** 2) * sy[i + 1] + (u ** 3 - u ** 2) * m[i + 1] * (hi - lo))
    y[s > sx[-1]] = sy[-1]
    return y


def build(ctrl, ds=3.0):
    H = hermite(ctrl, TAN_B, ds=1.5)
    # 端点外推后再平滑：否则平滑会被端点"拉回来"，在端口附近造出一个假急弯
    t0 = H[1] - H[0]; t0 /= max(np.linalg.norm(t0), 1e-9)
    t1 = H[-1] - H[-2]; t1 /= max(np.linalg.norm(t1), 1e-9)
    npre = 40
    pre = H[0] + np.outer(np.arange(-npre, 0), t0 * 1.5)
    post = H[-1] + np.outer(np.arange(1, npre + 1), t1 * 1.5)
    S = smooth_poly(np.vstack([pre, H, post]), sigma_pts=9)[npre:npre + len(H)]
    S = S + (H[0] - S[0])                      # 端口位置精确对齐
    s0 = arclen(S)
    st = np.arange(0, s0[-1], ds)
    return np.column_stack([np.interp(st, s0, S[:, 0]), np.interp(st, s0, S[:, 1])])


def cost(ctrl, CL, PIL, detail=False):
    P = build(ctrl)
    s = arclen(P); total = s[-1]
    y = elevation(s, total)
    path = np.column_stack([P[:, 0], y, P[:, 1]])
    rad, k = curv_radius(P)

    # 石柱侵入
    pen = 0.0; nconf = 0
    step = 2
    for i in range(0, len(path), step):
        p = path[i]
        d = np.hypot(PIL[:, 0] - p[0], PIL[:, 1] - p[2]) - PIL[:, 2] - DECK_HALF
        j = int(np.argmin(d))
        if p[1] < PIL[j, 3] + 4.0:
            over = PILLAR_MARGIN - d[j]
            if over > 0:
                pen += over * over * 0.05      # 轻罚：允许少量柱子后移，不把路扭变形
                nconf += 1
    # 与既有赛道净距
    ex = 0.0
    for i in range(0, len(path), 3):
        if s[i] < 70:
            continue
        dd = np.linalg.norm(CL - path[i], axis=1).min()
        if dd < CLEAR_EXIST:
            ex += (CLEAR_EXIST - dd) ** 2
    # 弯半径：两档惩罚。R<70 视为非法（重罚），70~135 只轻度嫌弃（发夹弯是有意为之）
    r = rad[10:-10]
    illegal = np.clip(70.0 - r, 0, None)
    tight = np.clip(R_TARGET - np.maximum(r, 70.0), 0, None)
    cur = float(np.sum(illegal ** 2) * 6.0 + np.sum(tight ** 2) * 0.02)
    # 长度激励（别缩成一小团）
    lenc = max(0.0, 1150.0 - total) ** 2 * 0.02
    # 靠回初始设计（防止跑形）
    reg = float(np.sum(np.linalg.norm(ctrl[1:-1] - CTRL0[1:-1], axis=1) ** 2)) * 0.02
    tot = pen + ex + cur + lenc + reg
    if detail:
        return tot, dict(pen=pen, ex=ex, cur=cur, lenc=lenc, reg=reg, nconf=nconf,
                         total=total, rmin=float(r.min()))
    return tot


def optimize(ctrl, CL, PIL, rounds=(60, 40, 20, 10)):
    best = ctrl.copy(); bc = cost(best, CL, PIL)
    print("init cost %.1f" % bc)
    for step in rounds:
        improved = True
        while improved:
            improved = False
            for i in range(1, len(best) - 1):
                for dvec in ((step, 0), (-step, 0), (0, step), (0, -step)):
                    cand = best.copy()
                    cand[i] = cand[i] + np.array(dvec, float)
                    c = cost(cand, CL, PIL)
                    if c < bc - 1e-6:
                        best, bc, improved = cand, c, True
        print("  step %3d -> cost %.1f" % (step, bc))
    return best, bc


def main():
    geo = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(geo["centerline"]); PIL = np.array(geo["pillars"])

    ctrl, c = optimize(CTRL0, CL, PIL)
    P = build(ctrl)
    s = arclen(P); total = float(s[-1])
    y = elevation(s, total)
    path = np.column_stack([P[:, 0], y, P[:, 1]])
    rad, k = curv_radius(P)
    ker = np.ones(15) / 15.0                   # 曲率平滑：3 m 重采样的数值微分噪声不该当成"急弯"
    k = np.convolve(np.r_[k[:14][::-1], k, k[-14:][::-1]], ker, mode="same")[14:-14]
    rad = 1.0 / np.maximum(np.abs(k), 1e-9)
    grade = np.gradient(y, s)

    details = cost(ctrl, CL, PIL, detail=True)[1]

    # 走廊内的柱子：需要后移或删除（按柱号去重）
    hit = {}
    for i in range(0, len(path), 2):
        p = path[i]
        d = np.hypot(PIL[:, 0] - p[0], PIL[:, 1] - p[2]) - PIL[:, 2] - DECK_HALF
        j = int(np.argmin(d))
        if d[j] < PILLAR_MARGIN and p[1] < PIL[j, 3] + 4.0:
            hit[j] = min(hit.get(j, 1e9), float(d[j]))
    relocate = [{"pillar": int(j), "clearance_m": round(v, 1)} for j, v in sorted(hit.items(), key=lambda kv: kv[1])]
    dex = []
    for i in range(0, len(path), 3):
        if s[i] < 70: continue
        dex.append(float(np.linalg.norm(CL - path[i], axis=1).min()))
    r = rad[10:-10]
    v_full = np.minimum(V_DESIGN, np.sqrt(np.tan(np.radians(30.0)) * G * np.maximum(rad, 1.0)))
    v_prof = v_full[10:-10]
    i_slow = int(np.argmin(v_prof))
    end_tan = path[-1] - path[-8]; end_tan /= np.linalg.norm(end_tan)

    report = {
        "length_m": round(total, 1),
        "min_radius_m": round(float(r.min()), 1),
        "min_radius_at_s": round(float(s[10 + int(np.argmin(r))]), 0),
        "max_grade_pct": round(float(np.abs(grade[10:-10]).max() * 100), 2),
        "elev_range_m": [round(float(y.min()), 1), round(float(y.max()), 1)],
        "lowest_above_sea_m": round(float(y.min()) - SEA_Y, 1),
        "clearance_to_existing_min_m": round(min(dex), 1),
        "pillar_conflicts": details["nconf"],
        "pillars_to_relocate": len(relocate),
        "pillars_relocate_list": relocate[:12],
        "design_speed_top_kmh": round(float(V_DESIGN * 3.6), 0),
        "slowest_corner_kmh": round(float(v_prof.min() * 3.6), 0),
        "slowest_corner_at_s": round(float(s[10 + i_slow]), 0),
        "end_port": {"pos": [round(float(v), 1) for v in path[-1]],
                     "tangent": [round(float(v), 4) for v in end_tan],
                     "grade_pct": round(float(grade[-1] * 100), 2)},
        "total_with_existing_m": round(2440.1 + total, 1),
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))
    print("ctrl:", np.round(ctrl, 0).tolist())

    # ---------------- 设计图纸：左 = 俯视走线，右 = 高程/纵坡/弯半径
    fig = plt.figure(figsize=(17, 9.6), dpi=130)
    gs = fig.add_gridspec(3, 2, width_ratios=[1.5, 1.0], wspace=0.14, hspace=0.10)
    ax = fig.add_subplot(gs[:, 0])
    axE = fig.add_subplot(gs[0, 1])
    axG = fig.add_subplot(gs[1, 1], sharex=axE)
    axR = fig.add_subplot(gs[2, 1], sharex=axE)

    ax.set_facecolor("#cfe3ed")
    ax.scatter(PIL[:, 0], PIL[:, 1], s=np.clip(PIL[:, 2], 3, 40), c="#7a7f80", alpha=0.40, zorder=1, label="pillars")
    ax.plot(CL[:, 0], CL[:, 2], lw=2.6, color="#2b2b2b", zorder=3, label="existing 2440 m (untouched)")
    sc = ax.scatter(P[::3, 0], P[::3, 1], c=y[::3], s=13, cmap="plasma", zorder=5, label="new section (colour = elevation)")
    plt.colorbar(sc, ax=ax, shrink=0.55, pad=0.015, label="Y (m)")
    ax.plot(ctrl[:, 0], ctrl[:, 1], ls=":", lw=1.0, color="#ffffff", alpha=0.8, zorder=4)

    ax.scatter([PORT_B[0]], [PORT_B[2]], s=130, c="#1f77b4", edgecolor="k", zorder=7)
    ax.annotate("PORT_B\n(current track exit)", PORT_B[[0, 2]], textcoords="offset points",
                xytext=(26, 40), fontsize=9,
                arrowprops=dict(arrowstyle="->", lw=1, color="#1f77b4"))
    ax.scatter([P[-1, 0]], [P[-1, 1]], s=130, c="#d62728", marker="s", edgecolor="k", zorder=7)
    ax.annotate("NEW PORT  (next stage)", P[-1], textcoords="offset points",
                xytext=(10, -16), fontsize=9, color="#d62728")

    i_hp = 10 + int(np.argmin(r))
    ax.annotate("hairpin  R%.0f m" % r.min(), P[i_hp], textcoords="offset points",
                xytext=(-40, -46), fontsize=9, color="#111111",
                arrowprops=dict(arrowstyle="->", lw=1, color="#111111"))
    i_low = int(np.argmin(y))
    ax.annotate("lowest  y=%.1f  (%.0f m above sea)" % (y.min(), y.min() - SEA_Y),
                P[i_low], textcoords="offset points", xytext=(30, 54), fontsize=9, color="#1a5276",
                arrowprops=dict(arrowstyle="->", lw=1, color="#1a5276"))

    ax.set_aspect("equal"); ax.set_xlim(-900, 700); ax.set_ylim(-800, 620)
    ax.grid(alpha=0.25); ax.set_xlabel("Unity X (m)"); ax.set_ylabel("Unity Z (m)")
    ax.set_title("New stage from PORT_B   ·   +%.0f m   →   total drivable %.0f m" % (total, 2440.1 + total),
                 fontsize=12, pad=10)
    ax.legend(loc="upper right", fontsize=8.5)

    axE.plot(s, y, lw=1.5, color="#1f77b4")
    axE.axhline(SEA_Y, color="#2f6f8f", ls="--", lw=1)
    axE.annotate("sea y=2", (10, SEA_Y + 1.8), fontsize=8, color="#2f6f8f")
    axE.set_ylabel("Y (m)"); axE.set_title("elevation profile", fontsize=10); axE.grid(alpha=0.25)
    axE.set_ylim(0, 70)

    axG.plot(s, grade * 100, lw=1.2, color="#d62728")
    axG.axhline(9, ls="--", c="k", lw=.8); axG.axhline(-9, ls="--", c="k", lw=.8)
    axG.set_ylabel("grade (%)"); axG.set_ylim(-12, 12); axG.grid(alpha=0.25)

    axR.plot(s, v_full * 3.6, lw=1.3, color="#9467bd")
    axR.axhline(V_DESIGN * 3.6, ls="--", c="k", lw=.8)
    axR.annotate("top speed %.0f km/h" % (V_DESIGN * 3.6), (10, V_DESIGN * 3.6 + 6), fontsize=8)
    axR.set_ylabel("design speed (km/h)"); axR.set_xlabel("s along new section (m)")
    axR.set_ylim(0, 190); axR.grid(alpha=0.25)

    fig.suptitle("Track extension · design sheet", fontsize=13, y=0.985)
    fig.savefig(os.path.join(HERE, "design_sheet.png"), bbox_inches="tight")
    plt.close(fig)

    json.dump({"report": report, "ctrl": ctrl.tolist(), "elev": ELEV,
               "path": [[round(float(v), 2) for v in p] for p in path[::2]]},
              open(os.path.join(HERE, "design_path.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("saved design_sheet.png / design_path.json")


if __name__ == "__main__":
    main()
