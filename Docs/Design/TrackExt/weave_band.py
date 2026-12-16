"""
穿柱绕行段求解器 v2（航向参数化）
================================
变量 = 航向角 θ(u)，而不是横向偏移 v(u)。

好处
----
· 曲率 κ = dθ/ds 直接由 θ 的导数给出 → 曲率上限就是 θ 相邻节点差的上限，构造上不会违规
· 横向偏移 v(u) = −∫_u^802 tanθ du ⇒ 终点 v(802) 恒等于 0，与 PORT_A 位置精确重合
· 终点 θ(802)=0（幽灵节点固定）⇒ 切线精确等于 PORT_A 切线
· 不可能生出尖角/抖动，形状天然是赛道那种连续弯

优化：有限差分 + Adam（节点数 ~20，一次梯度 ~40 次能量评估，很快）
"""

import json
import math
import os
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))

PORT_A = np.array([-302.939, 51.536, -34.571])
TAN_A = np.array([-0.500246, -0.075731, -0.862565])
_t = TAN_A[[0, 2]]
TAN2 = _t / np.linalg.norm(_t)
N2 = np.array([-TAN2[1], TAN2[0]])

W = 802.0
R_MIN = 115.0
CLEAR_MIN = 12.6
CLEAR_COMF = 20.0
TRACK_CLEAR = 14.0
W_OBS = 40.0
W_K = 6.0e4
W_V = 0.0          # 向心：|v| > V_MAX 之后加罚，别跑出柱林
V_MAX = 46.0
GAP_TGT = 0.0       # 希望贴柱子跑到这个余量
W_COMF = 0.03

TH_NODE_DU = 40.0
FINE_DU = 2.0
TH_LIM = math.radians(42.0)


def catmull(vals, x0, dx, xq):
    n = len(vals)
    x = (xq - x0) / dx
    i = np.clip(np.floor(x).astype(int), 0, n - 2)
    t = x - i
    p0 = vals[np.clip(i - 1, 0, n - 1)]
    p1 = vals[i]
    p2 = vals[i + 1]
    p3 = vals[np.clip(i + 2, 0, n - 1)]
    return 0.5 * ((2 * p1) + (-p0 + p2) * t
                  + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2
                  + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)


def curve_from_theta(th_nodes, u_nodes, u_fine):
    th = catmull(th_nodes, u_nodes[0], u_nodes[1] - u_nodes[0], u_fine)
    tan = np.tan(th)
    dv = tan * FINE_DU
    cum = np.concatenate([[0.0], np.cumsum(0.5 * (dv[1:] + dv[:-1]))])
    v = -(cum[-1] - cum)
    S0 = PORT_A[[0, 2]] - W * TAN2
    X = S0[0] + u_fine * TAN2[0] + v * N2[0]
    Z = S0[1] + u_fine * TAN2[1] + v * N2[1]
    ds = np.hypot(np.diff(X), np.diff(Z))
    s = np.concatenate([[0.0], np.cumsum(ds)])
    kap = np.gradient(th, s)
    return th, v, X, Z, s, kap


class Problem:
    def __init__(self, pillar, cl, road_y):
        self.pillar_all = pillar
        u = np.arange(0, W + 1, 1.0)
        y = road_y(u)
        S0 = PORT_A[[0, 2]] - W * TAN2
        uv = (pillar[:, [0, 1]] - S0) @ np.stack([TAN2, N2], axis=1)
        keep = []
        for k in range(len(pillar)):
            if -60 < uv[k, 0] < W + 60 and abs(uv[k, 1]) < 140:
                yk = np.interp(np.clip(uv[k, 0], 0, W), u, y)
                if pillar[k, 3] > yk + 1.5:
                    keep.append(k)
        self.pidx = np.array(keep, dtype=int)
        self.CL = cl[::3]

    def __call__(self, th_nodes, u_nodes, u_fine, detail=False):
        th, v, X, Z, s, kap = curve_from_theta(th_nodes, u_nodes, u_fine)
        P = np.column_stack([X, Z])

        pil = self.pillar_all[self.pidx]
        d = np.sqrt((P[:, 0][:, None] - pil[:, 0][None, :]) ** 2
                    + (P[:, 1][:, None] - pil[:, 1][None, :]) ** 2)
        gap = d - pil[:, 2][None, :]
        pen = np.clip(CLEAR_MIN - gap, 0, None)
        e_obs = W_OBS * np.sum(pen ** 2)
        e_comf = W_COMF * np.sum(np.clip(GAP_TGT - gap, 0, None) ** 2)

        dcl = np.sqrt((P[:, 0][:, None] - self.CL[:, 0][None, :]) ** 2
                      + (P[:, 1][:, None] - self.CL[:, 2][None, :]) ** 2)
        gcl = dcl - 10.5
        e_cl = 60.0 * np.sum(np.clip(TRACK_CLEAR - gcl, 0, None) ** 2)

        over = np.clip(np.abs(kap) - 1.0 / R_MIN, 0, None)
        e_k = W_K * np.sum(over ** 2) * FINE_DU
        e_k2 = 5.0 * np.sum(kap ** 2) * FINE_DU

        e_v = W_V * np.sum(np.clip(np.abs(v) - V_MAX, 0, None) ** 2)
        E = e_obs + e_comf + e_cl + e_k + e_k2 + e_v
        if detail:
            return E, dict(gap_min=float(gap.min()), gap=gap, cl_min=float(gcl.min()),
                           kmax=float(np.abs(kap).max()), kap=kap, v=v, th=th,
                           X=X, Z=Z, s=s, vmin=float(v.min()), vmax=float(v.max()))
        return E


def optimize(prob, u_nodes, u_fine, th0=None, iters=320, verbose=True, tag=""):
    n = len(u_nodes)
    x = np.array(th0 if th0 is not None else np.zeros(n), float)
    x[-2] = 0.0
    x[-1] = 0.0
    fx = np.arange(0, n - 2)
    fixed_mask = np.ones(n, bool)
    fixed_mask[fx] = False

    m = np.zeros(n); s2 = np.zeros(n)
    b1, b2, eps = 0.9, 0.999, 1e-8
    lr = 0.05
    best, bestE = x.copy(), prob(x, u_nodes, u_fine)
    h = 1e-4
    stall = 0
    for it in range(1, iters + 1):
        g = np.zeros(n)
        for i in fx:
            xp = x.copy(); xp[i] += h
            xm = x.copy(); xm[i] -= h
            g[i] = (prob(xp, u_nodes, u_fine) - prob(xm, u_nodes, u_fine)) / (2 * h)
        gn = np.linalg.norm(g)
        if gn > 1e3:
            g = g / gn * 1e3
        m = b1 * m + (1 - b1) * g
        s2 = b2 * s2 + (1 - b2) * g * g
        mh = m / (1 - b1 ** it)
        sh = s2 / (1 - b2 ** it)
        d = mh / (np.sqrt(sh) + eps)
        d[fixed_mask] = 0.0
        step = lr
        En = bestE
        for _ in range(10):
            xn = x - step * d
            xn[fixed_mask] = 0.0
            xn = np.clip(xn, -TH_LIM, TH_LIM)
            xn[-2:] = 0.0
            En = prob(xn, u_nodes, u_fine)
            if En < bestE - 1e-9:
                break
            step *= 0.5
        x = xn
        if En < bestE - 1e-12:
            best, bestE = x.copy(), En
            lr = min(lr * 1.05, 0.08)
            stall = 0
        else:
            stall += 1
            lr *= 0.97
        if verbose and it % 50 == 0:
            print("   %s it %3d  E=%.2e  lr=%.4f" % (tag, it, bestE, lr), end="\r")
        if stall > 80:
            break
    if verbose:
        print()
    return best, bestE


def main():
    import sys
    global R_MIN, CLEAR_MIN, W_OBS, W_K
    if len(sys.argv) > 1:
        R_MIN = float(sys.argv[1])
    if len(sys.argv) > 2:
        CLEAR_MIN = float(sys.argv[2])
    g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
    PIL = np.array(g["pillars"])
    CL = np.array(g["centerline"])

    u = np.arange(0, W + 1, 1.0)
    y_nom = PORT_A[1] + (W - u) * 0.07595
    y_nom[u > W - 150] = PORT_A[1] + 150 * 0.07595 + (W - 150 - u[u > W - 150]) * 0.09

    prob = Problem(PIL, CL, lambda q: np.interp(q, u, y_nom))
    print("可能挡路的柱子: %d" % len(prob.pidx))

    u_nodes = np.arange(-40.0, W + 40.1, TH_NODE_DU)
    u_fine = np.arange(0, W + 1e-6, FINE_DU)
    print("节点 %d, 自由 %d, 精细点 %d" % (len(u_nodes), len(u_nodes) - 2, len(u_fine)))

    rng = np.random.default_rng(7)
    starts = [("直", np.zeros(len(u_nodes)))]
    for k in range(6):
        s0 = np.radians(rng.uniform(-12, 12))
        ph = rng.uniform(0, 2 * np.pi)
        starts.append(("r%d" % k, s0 + np.radians(rng.uniform(6, 16)) *
                       np.sin(2.2 * np.pi * (u_nodes + 40) / (W + 80) + ph)))

    best = None
    for name, th0 in starts:
        t0 = time.time()
        th, E = optimize(prob, u_nodes, u_fine, th0, iters=320, verbose=False, tag=name)
        _, d = prob(th, u_nodes, u_fine, detail=True)
        print("  %-4s E=%9.1f  净距 %6.1f  最小半径 %6.1f  v %+.0f~%+.0f  (%.0fs)"
              % (name, E, d["gap_min"], 1 / max(d["kmax"], 1e-9), d["vmin"], d["vmax"],
                 time.time() - t0), flush=True)
        if best is None or E < best[1]:
            best = (th, E)
    th, E = best
    _, d = prob(th, u_nodes, u_fine, detail=True)
    print("\n最优 E=%.1f  净距 %.1f m  最小半径 %.1f m" % (E, d["gap_min"], 1 / d["kmax"]))
    print("θ 节点(deg):", np.round(np.degrees(th), 1).tolist())
    json.dump(dict(u_nodes=u_nodes.tolist(), th=th.tolist()),
              open(os.path.join(HERE, "weave_theta.json"), "w"), indent=1)


if __name__ == "__main__":
    main()
