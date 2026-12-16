"""
入场段 v4 · 550 m 螺旋 + 末段穿柱绕行
=====================================
末段 802 m 不再是直道：横向偏移由「航向参数化 + 弹性带优化」求解
（见 weave_band.py），约束为
  · 路中线到柱面 ≥ 11 m（半桥面 9 + 余量 2）
  · 曲率半径 ≥ 110 m（既有赛道最小 96.5）
  · 距既有赛道 ≥ 14 m
  · 终点 v=0、θ=0 → 与 PORT_A 位置与切线精确重合

结论（见报告）：不移柱子时最小半径被压到 38 m 且仍蹭柱 → 不可跑。
移走 2 根柱子（#211 / #361，都骑在进场走廊正中间）后
最小半径回到 ~105 m、最小净距 ~12.6 m。

输出 design_h550w_sheet.png / design_h550w_3d.png / design_h550w.json
"""

import json
import math
import os
import sys

import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import weave_band as WB

plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

G = 9.81
PORT_A = np.array([-302.939, 51.536, -34.571])
TAN_A = np.array([-0.500246, -0.075731, -0.862565])
_t = TAN_A[[0, 2]]
TAN2 = _t / np.linalg.norm(_t)
N2 = np.array([-TAN2[1], TAN2[0]])
TH_T = math.atan2(TAN2[1], TAN2[0])
GRADE_A = -TAN_A[1] / np.linalg.norm(_t)

CFG = dict(
    Y0=550.0, R0=480.0, R1=190.0, EASE_IN=180.0, EASE_OUT=220.0,
    TR=150.0, G1=0.0900, DS=1.0,
)
REMOVE = {10, 93, 119, 211}   # 骑在进场走廊中线、绕不开的柱子（实测只有这 4 根真的压线）


# ------------------------------------------------------------ 螺旋
def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def spiral(L, R0, R1, ease_in, ease_out, ds):
    n = int(round(L / ds)) + 1
    s = np.linspace(0.0, L, n)
    R = R0 + (R1 - R0) * s / L
    w = np.ones(n)
    m = s < ease_in
    w[m] = smoothstep(s[m] / ease_in)
    m = s > L - ease_out
    w[m] = smoothstep((L - s[m]) / ease_out)
    kappa = w / R
    phi = np.zeros(n); x = np.zeros(n); z = np.zeros(n)
    for i in range(n - 1):
        dphi = kappa[i] * ds
        phi[i + 1] = phi[i] + dphi
        x[i + 1] = x[i] + math.cos(phi[i] + 0.5 * dphi) * ds
        z[i + 1] = z[i] + math.sin(phi[i] + 0.5 * dphi) * ds
    return s, x, z, phi, R, kappa


# ------------------------------------------------------------ 绕行段
def weave(theta_nodes):
    u_nodes = np.arange(-40.0, WB.W + 40.1, WB.TH_NODE_DU)
    u_fine = np.arange(0, WB.W + 1e-6, WB.FINE_DU)
    th, v, X, Z, s, kap = WB.curve_from_theta(theta_nodes, u_nodes, u_fine)
    return dict(u=u_fine, v=v, th=th, x=X, z=Z, s=s, kappa=kap)


# ------------------------------------------------------------ 组装
def build(wv):
    Lw = float(wv["s"][-1])
    drop = CFG["Y0"] - PORT_A[1]
    TR = CFG["TR"]
    Ls = (drop - 0.5 * (CFG["G1"] + GRADE_A) * TR - GRADE_A * (Lw - TR)) / CFG["G1"]

    s, x, z, phi, R, kappa = spiral(Ls, CFG["R0"], CFG["R1"], CFG["EASE_IN"], CFG["EASE_OUT"], CFG["DS"])

    # wv["th"] 是相对 TAN2 轴的**局部偏角**，不是世界航向角！
    # 必须按世界坐标微分取绕行段起点的真实航向，否则拼接处会出现 70° 折角。
    want_th = math.atan2(wv["z"][1] - wv["z"][0], wv["x"][1] - wv["x"][0])
    delta = want_th - phi[-1]
    c, sn = math.cos(delta), math.sin(delta)
    xr = x * c - z * sn
    zr = x * sn + z * c
    shift = np.array([wv["x"][0], wv["z"][0]]) - np.array([xr[-1], zr[-1]])
    xr += shift[0]; zr += shift[1]

    XX = np.concatenate([xr, wv["x"][1:]])
    ZZ = np.concatenate([zr, wv["z"][1:]])
    SS = np.concatenate([s, Ls + wv["s"][1:]])
    KK = np.concatenate([kappa, wv["kappa"][1:]])

    g = np.full(len(SS), GRADE_A)
    g[SS < Ls] = CFG["G1"]
    m = (SS >= Ls) & (SS < Ls + TR)
    g[m] = CFG["G1"] + (GRADE_A - CFG["G1"]) * (SS[m] - Ls) / TR
    seg = (g[1:] + g[:-1]) * 0.5 * np.diff(SS)
    Y = np.empty_like(SS)
    Y[-1] = PORT_A[1]
    for i in range(len(SS) - 1, 0, -1):
        Y[i - 1] = Y[i] + seg[i - 1]

    return dict(s=SS, x=XX, z=ZZ, y=Y, kappa=KK, Ls=Ls, Lw=Lw, delta=delta)


# ------------------------------------------------------------ 评估
def analyse(path):
    S, X, Y, Z, K = path["s"], path["x"], path["y"], path["z"], path["kappa"]
    P = np.column_stack([X, Y, Z])
    rep = {}
    rep["length_new_m"] = round(float(S[-1]), 1)
    rep["spiral_len_m"] = round(float(path["Ls"]), 1)
    rep["weave_len_m"] = round(float(path["Lw"]), 1)
    rep["y_start_m"] = round(float(Y[0]), 1)
    rep["descent_m"] = round(float(Y[0] - Y[-1]), 1)
    rep["total_turn_deg"] = round(float(np.degrees(np.abs(K).sum() * 0.5)), 1)

    grade = -np.gradient(Y, S)
    rep["max_grade_pct"] = round(float(grade.max() * 100), 2)
    rep["min_grade_pct"] = round(float(grade.min() * 100), 2)
    rep["monotonic_descent"] = bool(np.all(np.diff(Y) < 0))

    sl = slice(6, -6)
    # 设计输入的 kappa（螺旋 + 绕行各自内部曲率，可能漏掉段间拼接的折角）
    with np.errstate(divide="ignore"):
        rad_in = np.where(np.abs(K) > 1e-9, 1.0 / np.abs(K), 1e9)
    rep["min_radius_input_m"] = round(float(rad_in[sl].min()), 1)
    # 从实际坐标微分出的曲率 —— 这才是车真正感受到的半径
    hdg = np.unwrap(np.arctan2(np.gradient(Z, S), np.gradient(X, S)))
    k_geo = np.gradient(hdg, S)
    rad_geo = np.where(np.abs(k_geo) > 1e-9, 1.0 / np.abs(k_geo), 1e9)
    rep["min_radius_m"] = round(float(rad_geo[sl].min()), 1)
    rep["min_radius_at_s"] = round(float(S[sl][int(np.argmin(rad_geo[sl]))]), 0)
    rep["kappa_consistent"] = bool(rep["min_radius_m"] > 0.7 * rep["min_radius_input_m"])

    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    PIL = np.array(g["pillars"])

    best = np.full(len(P), 1e9); who = np.zeros(len(P), int)
    for i in range(len(P)):
        d = np.hypot(PIL[:, 0] - P[i, 0], PIL[:, 1] - P[i, 2])
        gap = d - PIL[:, 2]
        gap[PIL[:, 3] < P[i, 1] + 1.5] = 1e9
        gap[list(REMOVE)] = 1e9
        k = int(np.argmin(gap)); best[i] = gap[k]; who[i] = k
    rep["min_pillar_gap_m"] = round(float(best.min()), 1)
    rep["min_pillar_gap_at_s"] = round(float(S[int(np.argmin(best))]), 0)

    # 绕行段（s > Ls）的净距统计
    mm = S > path["Ls"]
    rep["weave_min_gap_m"] = round(float(best[mm].min()), 1)
    rep["weave_pillars_lt_5m"] = len(set(int(who[i]) for i in range(len(P)) if mm[i] and best[i] < 5.0))
    rep["pillars_hit"] = len(set(int(who[i]) for i in range(len(P)) if best[i] < 0))

    # 必须挪的柱子：给出世界坐标与所需位移
    req = []
    for k in sorted(REMOVE):
        d = np.hypot(P[:, 0] - PIL[k, 0], P[:, 2] - PIL[k, 1])
        i = int(np.argmin(d))
        req.append(dict(idx=int(k), x=round(float(PIL[k, 0]), 1), z=round(float(PIL[k, 1]), 1),
                        r=round(float(PIL[k, 2]), 1), top=round(float(PIL[k, 3]), 1),
                        road_y=round(float(P[i, 1]), 1),
                        closest_gap=round(float(d[i] - PIL[k, 2]), 1),
                        need_shift=round(float(max(0, 11.0 - (d[i] - PIL[k, 2]))), 1)))
    rep["pillars_to_move"] = req

    CL = np.array(g["centerline"])
    body = P[:-150]
    min_dh = 1e9; at = 0; danger = None
    for i in range(0, len(body), 2):
        d3 = np.linalg.norm(CL - body[i], axis=1)
        j = int(np.argmin(d3))
        dh = math.hypot(body[i, 0] - CL[j, 0], body[i, 2] - CL[j, 2])
        dv = abs(body[i, 1] - CL[j, 1])
        if dh < min_dh:
            min_dh, at = dh, S[i]
        if dh < 36.0 and dv < 20.0:
            if danger is None or dh < danger[1]:
                danger = (round(float(S[i])), round(float(dh), 1), round(float(dv), 1))
    rep["min_horizontal_m"] = round(float(min_dh), 1)
    rep["min_horizontal_at_s"] = round(float(at), 0)
    rep["real_conflict"] = danger

    rg = json.load(open(os.path.join(HERE, "rings_real.json"), encoding="utf-8"))
    ring_hit = []
    for r in rg.get("SkyRings", []):
        c = np.array(r["c"]); sz = np.array(r["size"])
        nax = int(np.argmin(sz)); r_tube = sz[nax] / 2.0
        other = [a for a in range(3) if a != nax]
        r_mid = max(sz[other]) / 2.0 - r_tube
        d = P - c
        hh = d[:, nax]
        rho = np.sqrt(d[:, other[0]] ** 2 + d[:, other[1]] ** 2)
        dist = np.sqrt((rho - r_mid) ** 2 + hh ** 2) - r_tube
        k = int(np.argmin(dist))
        if dist[k] < 12.0:
            ring_hit.append(dict(name=r["name"], min_gap=round(float(dist[k]), 1),
                                 s=round(float(S[k]), 0), y=round(float(P[k, 1]), 1)))
    rep["rings_near_list"] = sorted(ring_hit, key=lambda d: d["min_gap"])[:8]
    rep["rings_conflict"] = sum(1 for r in ring_hit if r["min_gap"] < 0)

    rep["total_with_existing_m"] = round(rep["length_new_m"] + 2440.1, 0)
    rep["start_port"] = [round(float(X[0]), 1), round(float(Y[0]), 1), round(float(Z[0]), 1)]
    return rep, P, rad_geo, grade, best


# ------------------------------------------------------------ 出图
def plot(path, rep, P, rad, grade, best):
    S = path["s"]
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(g["centerline"]); PIL = np.array(g["pillars"])

    fig = plt.figure(figsize=(19.5, 11.4), dpi=120)
    gs = fig.add_gridspec(2, 3, width_ratios=[1.45, 1, 1], wspace=0.25, hspace=0.30)

    ax = fig.add_subplot(gs[:, 0])
    ax.scatter(PIL[:, 0], PIL[:, 1], s=2.6, c="#b9bdbd", alpha=.55, lw=0, zorder=1)
    ax.scatter(PIL[list(REMOVE), 0], PIL[list(REMOVE), 1], s=180, facecolors="none",
               edgecolors="#d62728", lw=2.0, zorder=8, label="需后移的柱子 (%d)" % len(REMOVE))
    ax.plot(CL[:, 0], CL[:, 2], "-", c="#111", lw=3.4, zorder=4, label="既有赛道 2,440 m")
    ax.plot(CL[0, 0], CL[0, 2], "^", ms=13, mfc="#2e7d32", mec="k", mew=.8, zorder=7, label="PORT_A 入口")
    ax.plot(CL[-1, 0], CL[-1, 2], "o", ms=9, mfc="#1f6fd0", mec="k", mew=.8, zorder=7, label="PORT_B 出口")
    sm = plt.cm.plasma(np.linspace(0.95, 0.05, len(S)))
    for i in range(0, len(S) - 1, 4):
        ax.plot(P[i:i + 5, 0], P[i:i + 5, 2], "-", c=sm[i], lw=2.4, zorder=5)
    ax.plot(P[0, 0], P[0, 2], "s", ms=13, mfc="#ffd400", mec="k", mew=.9, zorder=9, label="起点 550 m")
    for frac in (0.10, 0.30, 0.50, 0.70, 0.90):
        i = int(len(S) * frac)
        ax.annotate("", xy=(P[i + 8, 0], P[i + 8, 2]), xytext=(P[i - 8, 0], P[i - 8, 2]),
                    arrowprops=dict(arrowstyle="-|>", color="#111", lw=1.4, shrinkA=0, shrinkB=0), zorder=9)
    ax.set_aspect("equal"); ax.grid(alpha=.18)
    ax.set_xlabel("x (m)"); ax.set_ylabel("z (m)")
    ax.set_title("平面 · %.0f m / 落差 %.0f m" % (rep["length_new_m"], rep["descent_m"]), fontsize=11)
    ax.legend(loc="lower left", fontsize=7.5, framealpha=.92)

    # 末段放大
    ax2 = fig.add_subplot(gs[0, 1])
    m = S >= path["Ls"] - 40
    ax2.scatter(PIL[:, 0], PIL[:, 1], s=9, c="#ccd0d0", lw=0, zorder=1)
    ax2.scatter(PIL[list(REMOVE), 0], PIL[list(REMOVE), 1], s=170, facecolors="none",
                edgecolors="#d62728", lw=1.8, zorder=7)
    ax2.plot(CL[:, 0], CL[:, 2], "-", c="#111", lw=2.4, zorder=3)
    sc = ax2.scatter(P[m, 0], P[m, 2], s=8, c=best[m], cmap="RdYlGn", vmin=0, vmax=20, zorder=6)
    fig.colorbar(sc, ax=ax2, pad=.02, fraction=.045).set_label("柱面净距 (m)", fontsize=7)
    ax2.plot(P[-1, 0], P[-1, 2], "^", ms=11, mfc="#2e7d32", mec="k", mew=.8, zorder=8)
    ax2.set_aspect("equal"); ax2.grid(alpha=.2)
    ax2.set_title("末段 %.0f m 穿柱绕行" % rep["weave_len_m"], fontsize=9.5)
    ax2.set_xlabel("x (m)"); ax2.set_ylabel("z (m)")

    # 净距
    axC = fig.add_subplot(gs[0, 2])
    bb = np.minimum(best, 40)
    i0 = int(np.searchsorted(S, path["Ls"] - 20))
    axC.plot(S[i0:], bb[i0:], lw=1.0, c="#ce93d8")
    edges = np.arange(S[i0], S[-1] + 20, 20.0)
    idx = np.digitize(S, edges) - 1
    bx, bmin = [], []
    for b in range(len(edges) - 1):
        sel = idx == b
        if sel.any():
            bx.append(0.5 * (edges[b] + edges[b + 1]))
            bmin.append(bb[sel].min())
    axC.step(bx, bmin, where="mid", lw=1.8, c="#6a1b9a")
    axC.axhline(11.0, ls="--", c="#d62728", lw=.9)
    axC.set_ylim(0, 40); axC.set_xlim(S[i0], S[-1])
    axC.set_xlabel("s (m)"); axC.set_ylabel("柱面净距 (m)")
    axC.grid(alpha=.22)
    axC.set_title("柱间净距 · 最小 %.1f m" % rep["min_pillar_gap_m"], fontsize=10)

    axY = fig.add_subplot(gs[1, 1])
    axY.plot(S, P[:, 1], lw=1.9, c="#d62728")
    axY.fill_between(S, 0, P[:, 1], color="#d62728", alpha=.07)
    axY.axhline(72.3, ls="--", c="#111", lw=.9)
    axY.text(40, 76, "既有赛道最高 72.3 m", fontsize=7)
    axY.axvline(path["Ls"], ls=":", c="#555", lw=1.0)
    axY.text(path["Ls"] + 50, 500, "螺旋结束 → 绕行段", fontsize=7, color="#555")
    axY.set_xlabel("s (m)"); axY.set_ylabel("y (m)")
    axY.grid(alpha=.22)
    axY.set_title("纵断面 · 单调下降 %s" % ("是" if rep["monotonic_descent"] else "否"), fontsize=10)

    axG = fig.add_subplot(gs[1, 2])
    axG.plot(S, grade * 100, lw=1.6, c="#e07b00")
    axG.axhline(9, ls="--", c="k", lw=.9)
    axG.set_ylim(0, max(10.5, grade.max() * 100 * 1.1))
    axG.set_xlabel("s (m)"); axG.set_ylabel("纵坡 (%)")
    axG.grid(alpha=.22)
    axG.set_title("纵坡 · 最大 %.2f%%" % rep["max_grade_pct"], fontsize=10)

    fig.suptitle("入场段 v4 · 550 m → 51.5 m · 末段 %.0f m 穿柱绕行（最小半径 %.0f m）"
                 % (rep["weave_len_m"], rep["min_radius_m"]), fontsize=13, y=.975)
    fig.savefig(os.path.join(HERE, "design_h550w_sheet.png"), bbox_inches="tight")
    plt.close(fig)
    print("saved design_h550w_sheet.png")


def plot3d(path, rep):
    P = np.column_stack([path["x"], path["y"], path["z"]])
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(g["centerline"]); PIL = np.array(g["pillars"])
    fig = plt.figure(figsize=(16.5, 9.4), dpi=125)
    ax = fig.add_subplot(111, projection="3d")
    ax.plot(CL[:, 0], CL[:, 2], CL[:, 1], "-", c="#111", lw=3.0)
    near = np.array([np.hypot(P[:, 0] - q[0], P[:, 2] - q[1]).min() < 280 for q in PIL])
    for j in np.where(near)[0]:
        x, z, r, top, bot = PIL[j]
        col = "#d62728" if j in REMOVE else "#8a9092"
        ax.plot([x, x], [z, z], [max(bot, 1), min(top, 300)], color=col,
                lw=1.9 if j in REMOVE else 1.0, alpha=.9 if j in REMOVE else .40)
    ax.plot(P[:, 0], P[:, 2], P[:, 1], "-", c="#d81b60", lw=2.6)
    ax.plot([P[0, 0]], [P[0, 2]], [P[0, 1]], "s", ms=10, c="#ffd400", mec="k")
    ax.plot([P[-1, 0]], [P[-1, 2]], [P[-1, 1]], "^", ms=12, c="#2e7d32", mec="k")
    ax.set_zlim(0, 580)
    ax.set_xlim(-520, 480); ax.set_ylim(-380, 780)
    ax.set_xlabel("x (m)"); ax.set_ylabel("z (m)"); ax.set_zlabel("y (m)")
    ax.view_init(elev=22, azim=-58)
    ax.set_title("3D · 550 m 盘旋而下，末段在石柱之间穿行", fontsize=12)
    fig.savefig(os.path.join(HERE, "design_h550w_3d.png"), bbox_inches="tight")
    plt.close(fig)
    print("saved design_h550w_3d.png")


def corridor_bands(pillars, cl, u_grid, dv=0.5):
    """每个 u 的可行横向区间（含既有赛道、含待移柱子）"""
    S0 = PORT_A[[0, 2]] - WB.W * TAN2
    puv = (pillars[:, [0, 1]] - S0) @ np.stack([TAN2, N2], axis=1)
    cuv = (cl[:, [0, 2]] - S0) @ np.stack([TAN2, N2], axis=1)
    uu = np.arange(0, WB.W + 1, 1.0)
    yy = PORT_A[1] + (WB.W - uu) * GRADE_A
    yy[uu > WB.W - 150] = (PORT_A[1] + 150 * GRADE_A
                           + (WB.W - 150 - uu[uu > WB.W - 150]) * CFG["G1"])
    rows = []
    for k in range(len(pillars)):
        if -30 < puv[k, 0] < WB.W + 30 and abs(puv[k, 1]) < 80:
            if pillars[k, 3] > np.interp(np.clip(puv[k, 0], 0, WB.W), uu, yy) + 1.5:
                rows.append((puv[k, 0], puv[k, 1], pillars[k, 2], 11.0))
    for i in range(len(cl)):
        if -30 < cuv[i, 0] < WB.W + 30 and abs(cuv[i, 1]) < 80:
            if abs(cl[i, 1] - np.interp(np.clip(cuv[i, 0], 0, WB.W), uu, yy)) < 12:
                rows.append((cuv[i, 0], cuv[i, 1], 10.5, 13.0))
    vs = np.arange(-80, 81, dv)
    bands = []
    for u0 in u_grid:
        ok = np.ones(len(vs), bool)
        for (pu0, pv0, r, extra) in rows:
            need = r + extra
            du = pu0 - u0
            if abs(du) >= need:
                continue
            half = math.sqrt(max(0.0, need * need - du * du))
            ok &= ~((vs >= pv0 - half) & (vs <= pv0 + half))
        segs = []
        i = 0
        while i < len(vs):
            if ok[i]:
                j = i
                while j + 1 < len(vs) and ok[j + 1]:
                    j += 1
                segs.append((vs[i], vs[j]))
                i = j + 1
            else:
                i += 1
        bands.append(segs)
    return bands


def plot_focus(path, rep, P, rad, best, wv):
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(g["centerline"]); PIL = np.array(g["pillars"])
    S = path["s"]
    m = S >= path["Ls"] - 10
    S0 = PORT_A[[0, 2]] - WB.W * TAN2

    fig = plt.figure(figsize=(17, 10.5), dpi=125)
    gs = fig.add_gridspec(2, 3, width_ratios=[1.25, 1, 1], hspace=0.28, wspace=0.24)

    # --- 平面
    ax = fig.add_subplot(gs[:, 0])
    ax.scatter(PIL[:, 0], PIL[:, 1], s=16, c="#c2c7c7", lw=0, zorder=1)
    ax.scatter(PIL[list(REMOVE), 0], PIL[list(REMOVE), 1], s=210, facecolors="none",
               edgecolors="#d62728", lw=2.2, zorder=8)
    for k in REMOVE:
        ax.annotate("#%d" % k, (PIL[k, 0], PIL[k, 1]), textcoords="offset points",
                    xytext=(11, 8), fontsize=8, color="#d62728")
    ax.plot(CL[:, 0], CL[:, 2], "-", c="#111", lw=3.2, zorder=4)
    ax.plot(P[m, 0], P[m, 2], "-", c="#d81b60", lw=3.0, zorder=6)
    ax.plot(P[-1, 0], P[-1, 2], "^", ms=14, mfc="#2e7d32", mec="k", mew=.9, zorder=9)
    ax.annotate("PORT_A\n并入既有赛道", (P[-1, 0], P[-1, 2]), textcoords="offset points",
                xytext=(14, -22), fontsize=9, color="#2e7d32", ha="left")
    ax.plot(P[m][0, 0], P[m][0, 2], "s", ms=12, mfc="#ffd400", mec="k", mew=.9, zorder=9)
    ax.annotate("螺旋终点\ny=117 m", (P[m][0, 0], P[m][0, 2]), textcoords="offset points",
                xytext=(10, 12), fontsize=9, color="#7b1fa2")
    ax.set_aspect("equal"); ax.grid(alpha=.2)
    ax.set_xlim(-420, 130); ax.set_ylim(-120, 780)
    ax.set_xlabel("x (m)"); ax.set_ylabel("z (m)")
    ax.set_title("末段 %.0f m 走向 · 红圈 = 必须后移的 4 根柱子" % rep["weave_len_m"], fontsize=11)

    # --- 可行区间带状图
    axB = fig.add_subplot(gs[0, 1])
    ug = np.arange(0, WB.W + 1, 8.0)
    bands = corridor_bands(PIL, CL, ug)
    for u0, segs in zip(ug, bands):
        for a, b in segs:
            axB.plot([u0, u0], [a, b], "-", c="#cfe3d4", lw=6, solid_capstyle="butt", zorder=1)
    axB.plot(wv["u"], wv["v"], "-", c="#d81b60", lw=2.2, zorder=5)
    axB.axhline(0, c="k", lw=.6, ls=":", zorder=2)
    axB.set_xlim(0, WB.W); axB.set_ylim(-70, 70)
    axB.set_xlabel("沿端口轴线的里程 u (m)"); axB.set_ylabel("横向偏移 v (m)")
    axB.grid(alpha=.2)
    axB.set_title("绿带 = 所有柱子和既有赛道留出的可行区间", fontsize=10)
    axB.legend(["走线", "可行区间"], fontsize=7, loc="upper left")

    # --- 净距
    axC = fig.add_subplot(gs[0, 2])
    bb = np.minimum(best, 40)
    i0 = int(np.searchsorted(S, path["Ls"] - 20))
    axC.plot(S[i0:], bb[i0:], lw=1.0, c="#ce93d8", zorder=2)
    edges = np.arange(S[i0], S[-1] + 20, 20.0)
    idx = np.digitize(S, edges) - 1
    bx, bmin = [], []
    for b in range(len(edges) - 1):
        sel = idx == b
        if sel.any():
            bx.append(0.5 * (edges[b] + edges[b + 1]))
            bmin.append(bb[sel].min())
    axC.step(bx, bmin, where="mid", lw=1.8, c="#6a1b9a", zorder=4)
    axC.axhline(11, ls="--", c="#d62728", lw=1.0)
    axC.set_ylim(0, 40); axC.set_xlim(S[i0], S[-1])
    axC.set_xlabel("s (m)"); axC.set_ylabel("到最近柱面 (m)")
    axC.grid(alpha=.22)
    axC.set_title("绕行段柱间净距（20 m 一格取最小）· 最小 %.1f m" % rep["min_pillar_gap_m"], fontsize=9.5)

    # --- 曲率
    axR = fig.add_subplot(gs[1, 1])
    axR.plot(S, np.minimum(rad, 500), lw=1.4, c="#00838f")
    axR.axhline(100, ls="--", c="k", lw=.9)
    axR.axhline(96.5, ls=":", c="#888", lw=.8)
    axR.set_ylim(0, 520); axR.set_xlim(0, S[-1])
    axR.set_xlabel("s (m)"); axR.set_ylabel("曲率半径 (m)")
    axR.grid(alpha=.22)
    axR.set_title("曲率半径 · 最小 %.0f m（既有段 96.5）" % rep["min_radius_m"], fontsize=10)

    # --- 标高
    axY = fig.add_subplot(gs[1, 2])
    axY.plot(S, P[:, 1], lw=1.9, c="#d62728")
    axY.fill_between(S, 0, P[:, 1], color="#d62728", alpha=.08)
    axY.axhline(72.3, ls="--", c="#111", lw=.9)
    axY.annotate("既有赛道最高 72.3 m", (60, 72.3), textcoords="offset points",
                 xytext=(0, 6), fontsize=7.5)
    axY.axvline(path["Ls"], ls=":", c="#555", lw=1.0)
    axY.annotate("绕行段起点", (path["Ls"], 400), textcoords="offset points",
                 xytext=(6, 0), fontsize=7.5, color="#555")
    axY.set_xlim(0, S[-1]); axY.set_ylim(0, 580)
    axY.set_xlabel("s (m)"); axY.set_ylabel("y (m)")
    axY.grid(alpha=.22)
    axY.set_title("纵断面 · 单调下坡", fontsize=10)

    fig.suptitle("末段穿柱绕行 · %.0f m · 最小半径 %.0f m · 最小净距 %.1f m"
                 % (rep["weave_len_m"], rep["min_radius_m"], rep["min_pillar_gap_m"]),
                 fontsize=13, y=.965)
    fig.savefig(os.path.join(HERE, "design_h550w_weave.png"), bbox_inches="tight")
    plt.close(fig)
    print("saved design_h550w_weave.png")


def main():
    th = np.load(os.path.join(HERE, "th_final.npy"))
    wv = weave(th)
    path = build(wv)
    rep, P, rad, grade, best = analyse(path)

    for k, v in rep.items():
        if k in ("pillars_to_move", "rings_near_list"):
            continue
        print("%-26s %s" % (k, v))
    print("需后移柱子:")
    for r in rep["pillars_to_move"]:
        print("   #%d  (%.1f, %.1f)  半径 %.1f 顶 %.1f  最近净距 %.1f → 需再让 %.1f m"
              % (r["idx"], r["x"], r["z"], r["r"], r["top"], r["closest_gap"], r["need_shift"]))
    print("近环:", rep["rings_near_list"])

    json.dump(dict(report=rep, path=[[round(float(a), 3) for a in p] for p in P]),
              open(os.path.join(HERE, "design_h550w.json"), "w", encoding="utf-8"),
              ensure_ascii=False, indent=1)
    plot(path, rep, P, rad, grade, best)
    plot_focus(path, rep, P, rad, best, wv)
    plot3d(path, rep)


if __name__ == "__main__":
    main()
