r"""B 口出口走廊搜索（动态规划）。

状态 (lat, phi)；phi = 航向角（rad，0 = 出口切线）。
转移受曲率限制；代价 = 柱/赛道净距惩罚。
目的不是直接产出可用走线，而是回答一个问题：
    **穿过这片柱阵，最少需要动几根柱？动哪几根？**
"""
import csv
import json
import os

import numpy as np

ROOT = r"D:\Unity\vr_racing"
HERE = os.path.dirname(os.path.abspath(__file__))

P0 = np.array([-202.345, 60.632, 62.039])
T = np.array([-0.863082, -0.053638, -0.502208]); T /= np.linalg.norm(T)
U = np.array([0.053505, 0.979039, -0.196518]); U /= np.linalg.norm(U)
AX = np.array([T[0], 0, T[2]]); AX /= np.linalg.norm(AX)
Rr = np.cross(U, AX); Rr /= np.linalg.norm(Rr)
AY = np.array([Rr[0], 0, Rr[2]]); AY -= (AY @ AX) * AX; AY /= np.linalg.norm(AY)

rows = list(csv.DictReader(open(os.path.join(ROOT, "Tools/tmp/out_pillars_world.csv"), encoding="utf-8")))
cols = ["cx", "cy", "cz", "miny", "maxy", "r"]
PIL = {k: np.array([float(r[k]) for r in rows]) for k in cols}
PIL["name"] = np.array([r["name"] for r in rows])
pf = np.column_stack([PIL["cx"] - P0[0], np.zeros(len(rows)), PIL["cz"] - P0[2]])
PF = pf @ AX
PL = pf @ AY

sg = json.load(open(os.path.join(ROOT, "Docs/Design/TrackExt/scene_geo.json"), encoding="utf-8"))
MAIN = np.array(sg["centerline"], float)
ENTRY = np.array(json.load(open(os.path.join(ROOT, "Docs/Design/TrackExt/design_h550w_v12.json"),
                                encoding="utf-8"))["path"], float)

HALF = 11.0
DF = 4.0
DL = 2.0
F_MAX = 660.0
R_MIN = 200.0
LATS = np.arange(-180.0, 180.0 + 1e-9, DL)
PHIS = np.arange(-0.50, 0.50 + 1e-9, 0.01)
NS = int(F_MAX / DF) + 1
NLAT, NPHI = len(LATS), len(PHIS)


def y_at(f):
    return 60.632 - 0.045 * f


def build_penalty():
    F = np.arange(NS) * DF
    FF, LL = np.meshgrid(F, LATS, indexing="ij")
    xw = P0[0] + AX[0] * FF + AY[0] * LL
    zw = P0[2] + AX[2] * FF + AY[2] * LL
    c = np.full(FF.shape, 1e4)
    for i in range(len(rows)):
        d = np.hypot(PIL["cx"][i] - xw, PIL["cz"][i] - zw) - PIL["r"][i] - HALF
        c = np.minimum(c, np.where(PIL["maxy"][i] > y_at(FF) - 1.0, d, 1e4))
    for pts in (MAIN, ENTRY):
        # 端口自身 70 m 内的点跳过：那是这段路的起点，不是障碍
        near = np.hypot(pts[:, 0] - P0[0], pts[:, 2] - P0[2]) < 70.0
        for p in pts[::3][~near[::3]]:
            d = np.hypot(p[0] - xw, p[2] - zw) - HALF - 10.0
            c = np.minimum(c, d)
    pen = np.where(c >= 8.0, 0.0, (8.0 - np.clip(c, -30, 8)) ** 2)
    pen = np.where(c < 1.5, pen + 2e4, pen)
    return c, pen


C, PEN = build_penalty()
print("起点附近惩罚：PEN[0, lat=0] = %.1f（应为 0）" % PEN[0, int(np.argmin(np.abs(LATS)))])

BIG = 1e12          # 不可达哨兵（必须是有限值，真 inf 会和 0*inf 打架）
cost = np.full((NLAT, NPHI), BIG)
i0 = int(np.argmin(np.abs(LATS)))
p0 = int(np.argmin(np.abs(PHIS)))
cost[i0, p0] = 0.0
PEN[:2, :] = 0.0          # 起点的柱贴着端口（f<8），那是要挪的，不该罚在这里
hist = np.full((NS, NLAT, NPHI), -1, dtype=np.int32)
STEP_PHI = max(1, int(round(DF / R_MIN / (PHIS[1] - PHIS[0]))))

for k in range(1, NS):
    new = np.full((NLAT, NPHI), BIG)
    best_h = np.full((NLAT, NPHI), -1, dtype=np.int32)
    for jp in range(NPHI):
        lo = max(0, jp - STEP_PHI)
        hi = min(NPHI - 1, jp + STEP_PHI)
        for jp2 in range(lo, hi + 1):
            sh = -np.tan(PHIS[jp2]) * DF / DL
            a = np.arange(NLAT)
            tf = a + sh
            f0 = np.floor(tf).astype(int)
            w = np.clip(tf - f0, 0.0, 1.0)
            m1 = (f0 >= 0) & (f0 < NLAT)
            m2 = (f0 + 1 >= 0) & (f0 + 1 < NLAT)
            term = np.zeros(NLAT)
            term[m1] += (1.0 - w[m1]) * cost[f0[m1], jp2]
            term[m2] += w[m2] * cost[f0[m2] + 1, jp2]
            src = np.where(m1 | m2, term, BIG)      # 越界 = 不可达
            tot = np.minimum(src, BIG) + PEN[k]
            tot = np.minimum(tot, BIG)
            mb = tot < new[:, jp]
            new[mb, jp] = tot[mb]
            best_h[mb, jp] = np.clip(np.where(m1, f0, f0 + 1), 0, NLAT - 1)[mb] * NPHI + jp2
    cost = new
    hist[k] = best_h

il, ip = np.unravel_index(np.argmin(cost), cost.shape)
lat_i = np.zeros(NS, dtype=int); phi_i = np.zeros(NS, dtype=int)
lat_i[-1], phi_i[-1] = il, ip
ok = True
for k in range(NS - 1, 0, -1):
    h = int(hist[k, lat_i[k], phi_i[k]])
    if h < 0:
        ok = False
        lat_i[:k] = lat_i[k]
        phi_i[:k] = phi_i[k]
        break
    lat_i[k - 1] = h // NPHI
    phi_i[k - 1] = h % NPHI
print("回溯完整 =", ok)

F_DP = np.arange(NS) * DF
LAT_DP = LATS[lat_i]
PHI_DP = PHIS[phi_i]
print("f 0→%.0f  lat %.1f→%.1f  航向 0→%.1f°  横向摆幅 %.1f m"
      % (F_MAX, LAT_DP[0], LAT_DP[-1], np.degrees(PHI_DP[-1]), LAT_DP.max() - LAT_DP.min()))

bad = {}
for k in range(NS):
    f, lat = F_DP[k], LAT_DP[k]
    x = P0[0] + AX[0] * f + AY[0] * lat
    z = P0[2] + AX[2] * f + AY[2] * lat
    d = np.hypot(PIL["cx"] - x, PIL["cz"] - z) - PIL["r"] - HALF
    d[PIL["maxy"] <= y_at(f) - 1.0] = 1e9
    j = int(np.argmin(d))
    if d[j] < 8.0:
        nm = PIL["name"][j]
        if nm not in bad or d[j] < bad[nm][0]:
            bad[nm] = (float(d[j]), float(f), float(lat))

print("\n净距 < 8 m 的柱：")
for nm, (d, f, lat) in sorted(bad.items(), key=lambda kv: kv[1][0]):
    i = int(np.where(PIL["name"] == nm)[0][0])
    print("  %-12s 走线 f=%6.1f lat=%+7.1f → 净距 %+6.1f | 柱 f=%+.0f lat=%+.1f r=%.1f top=%.0f"
          % (nm, f, lat, d, PF[i], PL[i], PIL["r"][i], PIL["maxy"][i]))

np.savetxt(os.path.join(HERE, "_dp_path.csv"),
           np.column_stack([F_DP, LAT_DP, np.degrees(PHI_DP)]), delimiter=",",
           header="f,lat,phi_deg", comments="", fmt="%.3f")
