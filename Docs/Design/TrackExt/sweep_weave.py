"""曲率下限 vs 可达净距 的权衡扫描"""
import json, math, os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import weave_band as M

HERE = M.HERE
g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
PIL = np.array(g["pillars"]); CL = np.array(g["centerline"])

u = np.arange(0, M.W + 1, 1.0)
y_nom = M.PORT_A[1] + (M.W - u) * 0.07595
y_nom[u > M.W - 150] = M.PORT_A[1] + 150 * 0.07595 + (M.W - 150 - u[u > M.W - 150]) * 0.09
prob = M.Problem(PIL, CL, lambda q: np.interp(q, u, y_nom))
u_nodes = np.arange(-40.0, M.W + 40.1, M.TH_NODE_DU)
u_fine = np.arange(0, M.W + 1e-6, M.FINE_DU)

M.CLEAR_MIN = 11.0
print("挡路柱 %d，CLEAR_MIN=%.1f" % (len(prob.pidx), M.CLEAR_MIN))
print("%7s %8s %8s %8s %7s %7s" % ("R_MIN", "E", "净距", "达R", "vmin", "vmax"))

warm = None
for R in (55, 70, 85, 100, 115):
    M.R_MIN = R
    best = None
    seeds = [("直", np.zeros(len(u_nodes)))]
    if warm is not None:
        seeds.append(("warm", warm))
    for name, th0 in seeds:
        th, E = M.optimize(prob, u_nodes, u_fine, th0, iters=260, verbose=False)
        _, d = prob(th, u_nodes, u_fine, detail=True)
        if best is None or E < best[1]:
            best = (th, E, d)
    th, E, d = best
    warm = th
    print("%7.0f %8.1f %8.2f %8.1f %7.0f %7.0f"
          % (R, E, d["gap_min"], 1 / max(d["kmax"], 1e-9), d["vmin"], d["vmax"]))
    np.save(os.path.join(HERE, "weave_th_R%d.npy" % R), th)
