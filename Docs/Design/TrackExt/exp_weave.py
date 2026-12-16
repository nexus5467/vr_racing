"""用「门」初值 + 指定移除柱子，测可控性"""
import json, math, os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import weave_band as M

HERE = M.HERE
g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
PIL = np.array(g["pillars"]); CL = np.array(g["centerline"])
A = np.array([-302.939, -34.571])
T = np.array([-0.500246, -0.862565]); T /= np.linalg.norm(T); N = np.array([-T[1], T[0]])
S0 = A - M.W * T

u = np.arange(0, M.W + 1, 1.0)
y_nom = M.PORT_A[1] + (M.W - u) * 0.07595
y_nom[u > M.W - 150] = M.PORT_A[1] + 150 * 0.07595 + (M.W - 150 - u[u > M.W - 150]) * 0.09

u_nodes = np.arange(-40.0, M.W + 40.1, M.TH_NODE_DU)
u_fine = np.arange(0, M.W + 1e-6, M.FINE_DU)

# 手工「门」：沿走廊中线的横向偏移
GATES = [(0, -6), (60, -8), (120, -6), (180, 0), (240, 11), (285, 16),
         (340, 16), (400, 14), (460, 16), (520, 20), (560, 26), (600, 30),
         (620, 34), (660, 30), (700, 24), (730, 14), (770, 6), (802, 0)]


def gates_to_theta():
    gu = np.array([p[0] for p in GATES], float)
    gv = np.array([p[1] for p in GATES], float)
    vf = M.catmull(gv, gu[0], 20.0, u_fine)          # 门不等距，先粗略
    # 用等距重采样后算 θ
    vv = np.interp(u_fine, gu, gv)
    # 平滑
    k = np.ones(41) / 41
    vv = np.convolve(np.pad(vv, 20, mode="edge"), k, mode="same")[20:-20]
    th = np.arctan2(np.gradient(vv, M.FINE_DU), 1.0)
    return M.catmull(th[::1], 0, 1, u_nodes * 0 + u_nodes) if False else \
        np.interp(u_nodes, u_fine, th)


def make_prob(ignore):
    p = M.Problem(PIL, CL, lambda q: np.interp(q, u, y_nom))
    keep = np.array([k for k in p.pidx if k not in ignore], dtype=int)
    p.pidx = keep
    return p


def run(ignore, R, iters=260):
    M.R_MIN = R
    prob = make_prob(ignore)
    th0 = gates_to_theta()
    th, E = M.optimize(prob, u_nodes, u_fine, th0, iters=iters, verbose=False)
    _, d = prob(th, u_nodes, u_fine, detail=True)
    return th, E, d, len(prob.pidx)


def near_pillars(v_target=35.0, u_range=(0, 802)):
    """列出 u_range 内 |v|<v_target 的挡路柱索引"""
    p = M.Problem(PIL, CL, lambda q: np.interp(q, u, y_nom))
    uv = (PIL[:, [0, 1]] - S0) @ np.stack([T, N], axis=1)
    out = []
    for k in p.pidx:
        if u_range[0] <= uv[k, 0] <= u_range[1] and abs(uv[k, 1]) < v_target:
            out.append((k, round(float(uv[k, 0]), 1), round(float(uv[k, 1]), 1), PIL[k, 2]))
    return sorted(out, key=lambda t: t[1])


if __name__ == "__main__":
    print("走廊内挡路柱（|v|<35）：")
    for t in near_pillars():
        print("  #%-4d u=%6.1f v=%+6.1f r=%4.1f" % t)

    cfg = [(set(), 90.0), ({361}, 90.0), ({211, 361}, 90.0), ({211, 361}, 75.0),
           ({211, 361, 124}, 90.0)]
    print("\n%-16s %4s %7s %8s %8s %8s" % ("移除", "柱数", "Rmin限", "E", "净距", "达R"))
    for ig, R in cfg:
        th, E, d, npil = run(ig, R, iters=300)
        tag = "".join(str(k) + "_" for k in sorted(ig)) or "none"
        print("%-16s %4d %7.0f %8.1f %8.2f %8.1f"
              % (tag, npil, R, E, d["gap_min"], 1 / max(d["kmax"], 1e-9)), flush=True)
        np.save(os.path.join(HERE, "thR_%s_%d.npy" % (tag.strip("_"), int(R))), th)
