"""
入场段设计 · v3（高起点 550 m 大半径螺旋）
==========================================
用户决策：起点抬到 550 m（环顶以上），纵坡取正统 9%，**圈数要少**、宁可长一点。
9% + 498 m 落差 → 水平长度被锁死 ≈ 5.6 km，唯一能减圈数的手段是**放大盘旋半径**。

关键场地事实（probe 实测）
--------------------------
现有 2440 m 赛道的中心线只占 x[-329,274] z[-246,285]，12 个方位扇区全满，
到质心距离 79.6~358.1 m（中位 203）。也就是说平面上只有两条缝：
  · 内圈 半径 < 80 m 的空洞
  · 外圈 半径 > 358 m 的空地   <-- 上层螺旋必须落在这里
所以 R0 = 480 m，整个上层在赛道之外；随着高度下降半径收缩，进入赛道平面时
高度已经远高于路面（逐点核 3D 净距）。

几何
----
  渐缩螺旋（R0→R1，曲率连续 ease-in/out） → 直道 → PORT_A
螺旋用一阶数值积分：κ(s)=w(s)/R(s)，φ=∫κds，位置=∫(cosφ,sinφ)ds。
形状是刚体，只需 1 次旋转 + 1 次平移即可让末端位置与切线同时精确落到 PORT_A。

输出 design_h550_sheet.png / design_h550_3d.png / design_h550.json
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

# ------------------------------------------------------------------ 端口
PORT_A = np.array([-302.939, 51.536, -34.571])
TAN_A = np.array([-0.500246, -0.075731, -0.862565])
_t = TAN_A[[0, 2]]
TAN2 = _t / np.linalg.norm(_t)
TH_T = math.atan2(TAN2[1], TAN2[0])
GRADE_A = -TAN_A[1] / np.linalg.norm(_t)     # 0.07595

# ------------------------------------------------------------------ 参数
CFG = dict(
    Y0=550.0,            # 起点高度（环顶 543 之上）
    R0=480.0,            # 螺旋起始半径（> 358 的赛道外圈）
    R1=190.0,            # 螺旋末端半径
    L_SPIRAL=4850.0,     # 螺旋长度（扫参临界：4850 环冲突=0，4900 立刻撞 4 个环）
    EASE_IN=180.0,       # 起点曲率过渡
    EASE_OUT=220.0,      # 末端曲率过渡
    TR=150.0,            # 纵坡过渡段（9% → PORT_A 的 7.595%）
    G1=0.0900,           # 螺旋纵坡
    DS=1.0,
)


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
    phi = np.zeros(n)
    x = np.zeros(n)
    z = np.zeros(n)
    for i in range(n - 1):
        dphi = kappa[i] * ds
        phi[i + 1] = phi[i] + dphi
        x[i + 1] = x[i] + math.cos(phi[i] + 0.5 * dphi) * ds
        z[i + 1] = z[i] + math.sin(phi[i] + 0.5 * dphi) * ds
    return s, x, z, phi, R, kappa


def straight_len_for_y0(L_spiral, TR):
    """解直道长度，使起点高度正好等于 Y0（落差守恒）。"""
    drop = CFG["Y0"] - PORT_A[1]
    rest = drop - CFG["G1"] * L_spiral - 0.5 * (CFG["G1"] + GRADE_A) * TR
    return (rest - GRADE_A * 150.0 * 0) / GRADE_A - 0.0 + 0.0, rest / GRADE_A


def build():
    Ls = CFG["L_SPIRAL"]
    TR = CFG["TR"]
    # 落差 = G1*Ls + 0.5*(G1+GA)*TR + GA*(Ld-TR)
    drop = CFG["Y0"] - PORT_A[1]
    rest = drop - CFG["G1"] * Ls - 0.5 * (CFG["G1"] + GRADE_A) * TR
    Ld = rest / GRADE_A + TR

    s, x, z, phi, R, kappa = spiral(Ls, CFG["R0"], CFG["R1"], CFG["EASE_IN"], CFG["EASE_OUT"], CFG["DS"])

    # --- 刚体对齐：旋转使末端方位 = 目标，平移使末端落在 P_TARGET
    P_TARGET = PORT_A[[0, 2]] - Ld * TAN2
    delta = TH_T - phi[-1]
    c, sn = math.cos(delta), math.sin(delta)
    xr = x * c - z * sn
    zr = x * sn + z * c
    shift = P_TARGET - np.array([xr[-1], zr[-1]])
    xr += shift[0]
    zr += shift[1]

    # --- 直道
    tt = np.linspace(0.0, Ld, int(round(Ld / CFG["DS"])) + 1)[1:]
    xs = P_TARGET[0] + tt * TAN2[0]
    zs = P_TARGET[1] + tt * TAN2[1]

    X = np.concatenate([xr, xs])
    Z = np.concatenate([zr, zs])
    SS = np.concatenate([s, s[-1] + tt])
    KAP = np.concatenate([kappa, np.zeros(len(tt))])

    # --- 纵断面：螺旋 G1 → 过渡 → PORT_A 纵坡
    s_tr0 = Ls
    s_tr1 = Ls + TR
    g = np.where(SS < s_tr0, CFG["G1"], GRADE_A)
    m = (SS >= s_tr0) & (SS < s_tr1)
    g[m] = CFG["G1"] + (GRADE_A - CFG["G1"]) * (SS[m] - s_tr0) / TR
    # 从末端往回积分
    y_end = PORT_A[1]
    seg = (g[1:] + g[:-1]) * 0.5 * np.diff(SS)
    Y = np.empty_like(SS)
    Y[-1] = y_end
    for i in range(len(SS) - 1, 0, -1):
        Y[i - 1] = Y[i] + seg[i - 1]

    return dict(s=SS, x=X, z=Z, y=Y, kappa=KAP, Ls=Ls, Ld=Ld, phi=phi, delta=delta)


def analyse(path):
    S, X, Y, Z, K = path["s"], path["x"], path["y"], path["z"], path["kappa"]
    P = np.column_stack([X, Y, Z])
    rep = {}
    rep["length_new_m"] = round(float(S[-1]), 1)
    rep["y_start_m"] = round(float(Y[0]), 2)
    rep["y_end_m"] = round(float(Y[-1]), 2)
    rep["descent_m"] = round(float(Y[0] - Y[-1]), 1)
    rep["total_turn_deg"] = round(float(np.degrees(np.abs(K).sum() * CFG["DS"])), 1)
    rep["laps"] = round(rep["total_turn_deg"] / 360.0, 2)

    grade = -np.gradient(Y, S)
    rep["max_grade_pct"] = round(float(grade.max() * 100), 2)
    rep["min_grade_pct"] = round(float(grade.min() * 100), 2)
    rep["monotonic_descent"] = bool(np.all(np.diff(Y) < 0))

    with np.errstate(divide="ignore"):
        rad = np.where(np.abs(K) > 1e-9, 1.0 / np.abs(K), 1e9)
    rep["min_radius_m"] = round(float(rad.min()), 1)
    rep["min_radius_at_s"] = round(float(S[int(np.argmin(rad))]), 1)

    vmax = np.sqrt(1.2 * G * np.minimum(rad, 2000))
    rep["corner_limited_kmh"] = round(float(vmax.min() * 3.6), 0)

    # --- 与既有赛道：3D 净距（排除末端 80 m，那里必须与 PORT_A 重合）
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(g["centerline"])
    body = P[:-80]
    worst = 1e9
    worst_s = 0
    min_dh = 1e9
    min_dh_at = 0
    danger = None            # 水平近 + 高差小 = 真冲突
    for i in range(0, len(body), 2):
        d3 = np.linalg.norm(CL - body[i], axis=1)
        j = int(np.argmin(d3))
        dh = math.hypot(body[i, 0] - CL[j, 0], body[i, 2] - CL[j, 2])
        dv = abs(body[i, 1] - CL[j, 1])
        if dh < min_dh:
            min_dh, min_dh_at = dh, S[i]
        if dh < 36.0 and dv < 20.0:
            if danger is None or dh < danger[1]:
                danger = (round(float(S[i])), round(float(dh), 1), round(float(dv), 1))
    rep["min_horizontal_m"] = round(float(min_dh), 1)
    rep["min_horizontal_at_s"] = round(float(min_dh_at), 1)
    rep["real_conflict"] = danger          # None = 没有「既近又低」的点

    # --- 石柱
    PIL = np.array(g["pillars"])
    hit = []
    for i in range(0, len(P), 2):
        d = np.hypot(PIL[:, 0] - P[i, 0], PIL[:, 1] - P[i, 2])
        m = (d < PIL[:, 2] + 12.0) & (P[i, 1] < PIL[:, 3] + 2.0) & (P[i, 1] > PIL[:, 4])
        for k in np.where(m)[0]:
            hit.append((int(k), round(float(S[i])), round(float(d[k]), 1),
                        round(float(PIL[k, 3]), 1), round(float(P[i, 1]), 1)))
    uniq = {}
    for k, s_, d_, top, y_ in hit:
        uniq.setdefault(k, (s_, d_, top, y_))
    rep["pillars_hit"] = len(uniq)
    rep["_pillar_idx"] = sorted(uniq.keys())
    rep["pillars_hit_list"] = [dict(idx=k, s=v[0], dist=v[1], top=v[2], road_y=v[3]) for k, v in
                               sorted(uniq.items(), key=lambda t: -t[1][2])[:20]]

    # --- 天空环（真实 AABB）
    rg = json.load(open(os.path.join(HERE, "rings_real.json"), encoding="utf-8"))
    sky = rg.get("SkyRings", [])
    ring_hit = []
    for r in sky:
        c = np.array(r["c"])
        sz = np.array(r["size"])
        nax = int(np.argmin(sz))                     # 法线轴 = 最薄方向
        r_tube = sz[nax] / 2.0
        other = [a for a in range(3) if a != nax]
        r_out = max(sz[other]) / 2.0
        r_mid = r_out - r_tube
        d = P - c
        h = d[:, nax]
        rho = np.sqrt(d[:, other[0]] ** 2 + d[:, other[1]] ** 2)
        dist = np.sqrt((rho - r_mid) ** 2 + h ** 2) - r_tube
        k = int(np.argmin(dist))
        if dist[k] < 12.0:
            ring_hit.append(dict(name=r["name"], min_gap=round(float(dist[k]), 1),
                                 s=round(float(S[k]), 0), y=round(float(P[k, 1]), 1),
                                 r_mid=round(float(r_mid), 1), r_tube=round(float(r_tube), 1)))
    rep["rings_near_list"] = sorted(ring_hit, key=lambda d: d["min_gap"])[:8]
    rep["rings_conflict"] = sum(1 for r in ring_hit if r["min_gap"] < 0)

    rep["total_with_existing_m"] = round(rep["length_new_m"] + 2440.1, 0)
    rep["start_port"] = [round(float(X[0]), 1), round(float(Y[0]), 1), round(float(Z[0]), 1)]
    rep["start_heading_deg"] = round(float(np.degrees(math.atan2(Z[-1] - Z[-6], X[-1] - X[-6]))), 1)
    return rep, P, rad, grade


def plot(path, rep, P, rad, grade):
    S = path["s"]
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(g["centerline"])
    PIL = np.array(g["pillars"])
    rg = json.load(open(os.path.join(HERE, "rings_real.json"), encoding="utf-8"))

    fig = plt.figure(figsize=(19.5, 11.0), dpi=120)
    gs = fig.add_gridspec(2, 3, width_ratios=[1.42, 1, 1], wspace=0.22, hspace=0.28)

    ax = fig.add_subplot(gs[:, 0])
    ax.scatter(PIL[:, 0], PIL[:, 1], s=2.2, c="#b9bdbd", alpha=.55, lw=0, zorder=1)
    pid = rep.get("_pillar_idx", [])
    if pid:
        ax.scatter(PIL[pid, 0], PIL[pid, 1], s=46, facecolors="none", edgecolors="#d62728",
                   lw=1.4, zorder=6, label="pillars to clear (%d)" % len(pid))
    for r in rg.get("SkyRings", []):
        ax.plot(r["c"][0], r["c"][2], "o", ms=3, mfc="none", mec="#9aa0a2", mew=.7, zorder=2)
    ax.plot(CL[:, 0], CL[:, 2], "-", c="#111", lw=3.4, zorder=4, label="existing 2,440 m")
    ax.plot(CL[0, 0], CL[0, 2], "^", ms=13, mfc="#2e7d32", mec="k", mew=.8, zorder=7, label="PORT_A (entrance)")
    ax.plot(CL[-1, 0], CL[-1, 2], "o", ms=10, mfc="#1f6fd0", mec="k", mew=.8, zorder=7, label="PORT_B (exit)")

    sm = plt.cm.plasma(np.linspace(0.95, 0.05, len(S)))
    for i in range(0, len(S) - 1, 4):
        ax.plot(P[i:i + 5, 0], P[i:i + 5, 2], "-", c=sm[i], lw=2.4, zorder=5)
    ax.plot(P[0, 0], P[0, 2], "s", ms=13, mfc="#ffd400", mec="k", mew=.9, zorder=8, label="START 550 m")
    for frac in (0.10, 0.26, 0.42, 0.58, 0.74, 0.90):
        i = int(len(S) * frac)
        ax.annotate("", xy=(P[i + 8, 0], P[i + 8, 2]), xytext=(P[i - 8, 0], P[i - 8, 2]),
                    arrowprops=dict(arrowstyle="-|>", color="#111", lw=1.4, shrinkA=0, shrinkB=0), zorder=9)
    ax.set_aspect("equal")
    ax.grid(alpha=.18)
    ax.set_xlabel("x (m)")
    ax.set_ylabel("z (m)")
    ax.set_title("Plan · %.0f m / %.0f m drop · %.2f laps"
                 % (rep["length_new_m"], rep["descent_m"], rep["laps"]), fontsize=11)
    ax.legend(loc="lower left", fontsize=7.5, framealpha=.9)

    # 纵断面
    axY = fig.add_subplot(gs[0, 1])
    axY.plot(S, P[:, 1], lw=1.9, c="#d62728")
    axY.fill_between(S, 0, P[:, 1], color="#d62728", alpha=.07)
    axY.axhline(72.3, ls="--", c="#111", lw=.9)
    axY.text(40, 76, "existing track top 72.3 m", fontsize=7)
    axY.set_ylabel("y (m)")
    axY.grid(alpha=.22)
    axY.set_title("Profile · monotonic descent %d" % rep["monotonic_descent"], fontsize=10)

    # 纵坡
    axG = fig.add_subplot(gs[0, 2])
    axG.plot(S, grade * 100, lw=1.6, c="#e07b00")
    axG.axhline(9, ls="--", c="k", lw=.9)
    axG.set_ylim(0, max(10.5, grade.max() * 100 * 1.1))
    axG.set_ylabel("grade (%)")
    axG.grid(alpha=.22)
    axG.set_title("Grade · max %.2f%%" % rep["max_grade_pct"], fontsize=10)

    # 曲率半径
    axR = fig.add_subplot(gs[1, 1])
    axR.plot(S[::5], np.minimum(rad[::5], 620), lw=1.5, c="#17a2b8")
    axR.axhline(100, ls="--", c="k", lw=.9)
    axR.set_ylim(0, 660)
    axR.set_ylabel("radius (m)")
    axR.grid(alpha=.22)
    axR.set_title("Radius · min %.0f m @ s=%.0f" % (rep["min_radius_m"], rep["min_radius_at_s"]), fontsize=10)

    # 平面半径（看螺旋收得多快）
    c0 = np.array([P[:, 0].mean(), P[:, 2].mean()])
    axH = fig.add_subplot(gs[1, 2])
    axH.plot(S, P[:, 1], lw=1.7, c="#5c6bc0")
    axH.set_xlabel("s (m)")
    axH.set_ylabel("y (m)")
    axH.grid(alpha=.22)
    axH.set_title("Height vs distance · %d laps over %.1f km" % (round(rep["laps"]), rep["length_new_m"] / 1000), fontsize=10)

    fig.suptitle("ENTRY APPROACH  ·  start 550 m (above the 543 m ring tops)  →  PORT_A 51.5 m", fontsize=13, y=.975)
    fig.savefig(os.path.join(HERE, "design_h550_sheet.png"), bbox_inches="tight")
    plt.close(fig)
    print("saved design_h550_sheet.png")


def plot3d(path, rep):
    P = np.column_stack([path["x"], path["y"], path["z"]])
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    CL = np.array(g["centerline"])
    PIL = np.array(g["pillars"])
    rg = json.load(open(os.path.join(HERE, "rings_real.json"), encoding="utf-8"))

    fig = plt.figure(figsize=(17, 9.6), dpi=125)
    ax = fig.add_subplot(111, projection="3d")
    ax.plot(CL[:, 0], CL[:, 2], CL[:, 1], "-", c="#111", lw=3.0, zorder=4)
    pid = set(rep.get("_pillar_idx", []))
    near = np.array([np.hypot(P[:, 0] - q[0], P[:, 2] - q[1]).min() < 300 for q in PIL])
    for j in np.where(near)[0]:
        x, z, r, top, bot = PIL[j]
        col = "#d62728" if j in pid else "#8a9092"
        ax.plot([x, x], [z, z], [max(bot, 0), min(top, 260)], color=col,
                lw=1.8 if j in pid else 1.0, alpha=.85 if j in pid else .45)

    sm = plt.cm.plasma(np.linspace(0.95, 0.05, len(P)))
    for i in range(0, len(P) - 1, 6):
        ax.plot(P[i:i + 7, 0], P[i:i + 7, 2], P[i:i + 7, 1], "-", c=sm[i], lw=2.6)

    for r in rg.get("SkyRings", []):
        c = np.array(r["c"]); sz = np.array(r["size"])
        nax = int(np.argmin(sz)); other = [a for a in range(3) if a != nax]
        R = max(sz[other]) / 2 - sz[nax] / 2
        th = np.linspace(0, 2 * np.pi, 40)
        ax.plot(c[other[0]] + R * np.cos(th), c[other[1]] + R * np.sin(th),
                np.full_like(th, c[nax]), color="#7f8b8f", lw=.8, alpha=.45)

    ax.set_xlim(-680, 620)
    ax.set_ylim(-560, 900)
    ax.set_zlim(0, 580)
    ax.set_xlabel("x"); ax.set_ylabel("z"); ax.set_zlabel("height (m)")
    ax.view_init(elev=16, azim=-64)
    fig.suptitle("ENTRY APPROACH · 550 m → 51.5 m through %.1f laps of descending spiral" % rep["laps"],
                 fontsize=13, y=.93)
    fig.savefig(os.path.join(HERE, "design_h550_3d.png"), bbox_inches="tight")
    plt.close(fig)
    print("saved design_h550_3d.png")


if __name__ == "__main__":
    path = build()
    rep, P, rad, grade = analyse(path)
    print("=" * 58)
    for k, v in rep.items():
        if k.endswith("_list"):
            continue
        print("%-32s %s" % (k, v))
    print("-" * 58)
    print("rings:", rep["rings_near_list"])
    print("pillars:", rep["pillars_hit_list"][:6])
    print("=" * 58)

    json.dump({"report": rep,
               "path": [[round(float(a), 3) for a in q] for q in P]},
              open(os.path.join(HERE, "design_h550.json"), "w", encoding="utf-8"))
    plot(path, rep, P, rad, grade)
    plot3d(path, rep)
