r"""为 B 口出口段搜索 5 根柱的新位置。

约束（全部按「表面净距」算，已扣各自半径）：
  - 离出口段中心线  >= 11(半宽) + r + 4.0
  - 离其它石柱表面  >= 6.0 m（不含自己）
  - 离既有赛道/入场段中心线 >= 11 + r + 8.0
  - 位移尽量小（同一片石林的构景不要大改），搜索半径 90 m

输出：Tools/tmp/move_pillars_exit.csv（name,dx,dz,新净距）
"""
import csv
import json
import os

import numpy as np

ROOT = r"D:\Unity\vr_racing"
HERE = os.path.dirname(os.path.abspath(__file__))

MOVE = ["Pillar_119", "Pillar_211", "Pillar_044", "Pillar_361", "Pillar_364"]

rows = list(csv.DictReader(open(os.path.join(ROOT, "Tools/tmp/out_pillars_world.csv"), encoding="utf-8")))
P = {k: np.array([float(r[k]) for r in rows]) for k in ["cx", "cy", "cz", "miny", "maxy", "r"]}
P["name"] = np.array([r["name"] for r in rows])

d = json.load(open(os.path.join(HERE, "design_exit_final.json"), encoding="utf-8"))
PATH = np.array(d["path"], float)

sg = json.load(open(os.path.join(ROOT, "Docs/Design/TrackExt/scene_geo.json"), encoding="utf-8"))
MAIN = np.array(sg["centerline"], float)
ENTRY = np.array(json.load(open(os.path.join(ROOT, "Docs/Design/TrackExt/design_h550w_v12.json"),
                                encoding="utf-8"))["path"], float)

HALF = 11.0
CLEAR_ROAD = 7.0
CLEAR_PIL = 6.0
CLEAR_TRACK = 8.0
R_SEARCH = 90.0
STEP = 2.0


def dist_to_route(x, z):
    return float(np.hypot(PATH[:, 0] - x, PATH[:, 2] - z).min())


def dist_to_track(x, z, y):
    best = 1e9
    for pts in (MAIN, ENTRY):
        dh = np.hypot(pts[:, 0] - x, pts[:, 2] - z)
        dh = np.where(np.abs(pts[:, 1] - y) < 20, dh, 1e9)
        best = min(best, float(dh.min()))
    return best


out = []
for nm in MOVE:
    i = int(np.where(P["name"] == nm)[0][0])
    cx, cz, cy, r = P["cx"][i], P["cz"][i], P["cy"][i], P["r"][i]
    # 其它柱（排除自己），只考虑竖向有重叠的
    others = [(P["cx"][j], P["cz"][j], P["r"][j]) for j in range(len(rows))
              if j != i and not (P["maxy"][j] < P["miny"][i] or P["miny"][j] > P["maxy"][i])]
    best = None
    for dx in np.arange(-R_SEARCH, R_SEARCH + 1e-9, STEP):
        for dz in np.arange(-R_SEARCH, R_SEARCH + 1e-9, STEP):
            x, z = cx + dx, cz + dz
            # 快速剪枝：位移越小越优先，先试近的
            dr = dist_to_route(x, z) - HALF - r
            if dr < CLEAR_ROAD:
                continue
            dmin = 1e9
            for (ox, oz, orr) in others:
                dd = np.hypot(ox - x, oz - z) - orr - r
                if dd < dmin:
                    dmin = dd
            if dmin < CLEAR_PIL:
                continue
            dt = dist_to_track(x, z, cy)
            if dt - r < CLEAR_TRACK:
                continue
            cost = abs(dx) + abs(dz) * 1.0
            if best is None or cost < best[0]:
                best = (cost, dx, dz, dr, dmin, dt - r)
    if best is None:
        print(f"{nm}: 90 m 内找不到位置！")
        continue
    cost, dx, dz, dr, dp, dt = best
    out.append((nm, dx, dz, dr, dp, dt))
    print(f"{nm}: 位移 ({dx:+.0f}, {dz:+.0f}) = {np.hypot(dx,dz):.0f} m | "
          f"离路 {dr:+.1f} m, 离邻柱 {dp:+.1f} m, 离赛道 {dt:+.1f} m")

with open(os.path.join(ROOT, "Tools/tmp/move_pillars_exit.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f)
    w.writerow(["name", "dx", "dz", "route_gap", "pillar_gap", "track_gap"])
    for row in out:
        w.writerow([row[0], f"{row[1]:.1f}", f"{row[2]:.1f}",
                    f"{row[3]:.2f}", f"{row[4]:.2f}", f"{row[5]:.2f}"])
print("\n-> Tools/tmp/move_pillars_exit.csv")
