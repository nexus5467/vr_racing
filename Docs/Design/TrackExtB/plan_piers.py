# -*- coding: utf-8 -*-
"""出口段桥墩布点：避让石林 / 主赛道 / 入场段，输出 pier_plan.json"""
import json, sys, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import exit_frames as EF

ROOT = r"D:\Unity\vr_racing"
SEA = 2.0           # 海面 y
PIER_BOT = -14.0    # 墩底（海面以下 16 m，做出半淹柱基）
HL = 2.9            # 顺桥向半长（5.8 m）
HW_TOP = 4.6        # 横桥向半宽（9.2 m）
HW_BOT = 5.4        # 底部半宽（10.8 m）
HL_BOT = 3.4
MARGIN = 1.2        # 避让余量

# ---------- 1) 读出口段标架 ----------
D = json.load(open(os.path.join(HERE, "design_exit_final.json"), encoding="utf-8"))
PATH = np.asarray(D["path"], float)
f = EF.build({"path": PATH.tolist(), "girder_depth": D["girder_depth"]})
s = np.asarray(f["s_sub"], float)
P = np.asarray(f["P"], float)
T = np.asarray(f["T"], float)
U = np.asarray(f["UPV"], float)
R = np.asarray(f["RIGHT"], float)
GD = np.asarray(f["girder_depth"], float)
print("frames", P.shape, "s", s[0], s[-1], "gd", GD.min(), GD.max())

# ---------- 2) 读路面顶点 ----------
rows = {}
with open(os.path.join(ROOT, "Tools/tmp/roads_world.csv"), encoding="utf-8") as fh:
    next(fh)
    for line in fh:
        nm, x, y, z = line.strip().split(",")
        rows.setdefault(nm, []).append((float(x), float(y), float(z)))
V = {k: np.asarray(v) for k, v in rows.items()}
for k, v in V.items():
    print(f"  {k:12s} {v.shape}")

# 只关心「别的路」：主赛道 + 入场段（出口段自身不算）
OTHER = np.vstack([V["Road_Deck"], V["Entry_Deck"]])
# 粗筛：只要 y > PIER_BOT 的
OTHER = OTHER[OTHER[:, 1] > PIER_BOT]
print("other-road verts in range:", OTHER.shape)

# ---------- 3) 石柱 ----------
pil = []
with open(os.path.join(ROOT, "Tools/tmp/pillars_now.csv"), encoding="utf-8") as fh:
    next(fh)
    for line in fh:
        line = line.strip()
        if not line:
            continue
        a = line.split(",")
        pil.append((a[0], float(a[1]), float(a[2]), float(a[3]), float(a[10])))
PIL = np.array([[p[1], p[3], p[4]] for p in pil])   # cx, cz, r
print("pillars", PIL.shape)

# ---------- 4) 逐站位判冲突 ----------
def frames_at(sq):
    return (np.array([np.interp(sq, s, P[:, i]) for i in range(3)]),
            np.array([np.interp(sq, s, T[:, i]) for i in range(3)]),
            np.array([np.interp(sq, s, U[:, i]) for i in range(3)]),
            np.array([np.interp(sq, s, R[:, i]) for i in range(3)]),
            float(np.interp(sq, s, GD)))

def check(sq):
    """返回 (ok, 原因, 最近石柱净距, 顶面最低 y)"""
    p, t, u, r, gd = frames_at(sq)
    th = np.array([t[0], 0.0, t[2]]); th /= np.linalg.norm(th)
    rh = np.array([r[0], 0.0, r[2]]); rh /= np.linalg.norm(rh)
    # 顶面四点（贴在箱梁底面）的最大 y
    top_ys = []
    for df in (-HL, HL):
        for da in (-HW_TOP, HW_TOP):
            q = p - (EF.DECK_THICK + gd) * u + df * t + da * r
            top_ys.append(q[1])
    top_max = max(top_ys); top_min = min(top_ys)
    # 冲突判定：别的路面顶点落在墩体水平投影内且低于墩顶
    d = OTHER - p
    fw = d @ th; lt = d @ rh
    inside = (np.abs(fw) < HL_BOT + MARGIN) & (np.abs(lt) < HW_BOT + MARGIN) & (OTHER[:, 1] < top_min - 0.4)
    nconf = int(inside.sum())
    # 石柱净距（水平）
    dx = PIL[:, 0] - p[0]; dz = PIL[:, 1] - p[2]
    dist = np.sqrt(dx * dx + dz * dz) - PIL[:, 2]
    gap = float(dist.min()); who = int(np.argmin(dist))
    return (nconf == 0 and gap > HW_BOT + 6.0), nconf, gap, who, top_min, top_max, p

# 扫描全段，输出可布墩区间
print("\n--- scan every 1 m ---")
grid = np.arange(0.0, 1300.01, 1.0)
okv, gaps, tops = [], [], []
for sq in grid:
    ok, nconf, gap, who, tmin, tmax, p = check(sq)
    okv.append(ok); gaps.append(gap); tops.append(tmin)
okv = np.array(okv); gaps = np.array(gaps); tops = np.array(tops)
print("free stations:", int(okv.sum()), "/", len(grid))

# 打印不可布区间
i = 0
print("blocked ranges:", end=" ")
while i < len(grid):
    if okv[i]:
        i += 1; continue
    j = i
    while j < len(grid) and not okv[j]:
        j += 1
    print(f"[{grid[i]:.0f},{grid[j-1]:.0f}]", end=" ")
    i = j
print()

# ---------- 5) 布点：均匀推进 75 m，局部 +-18 m 找空位 ----------
STEP, SEARCH = 75.0, 18.0
chosen = []
cur = 140.0
while cur <= 1292.0:
    best, bestd = None, 1e9
    for cand in np.arange(cur - SEARCH, cur + SEARCH + 0.01, 1.0):
        if cand < 132 or cand > 1292:
            continue
        k = int(round(cand))
        if k >= len(grid) or not okv[k]:
            continue
        if abs(cand - cur) < bestd:
            bestd = abs(cand - cur); best = cand
    if best is None:
        print(f"  !! no free station near s={cur:.0f}, skip")
        cur += STEP
        continue
    chosen.append(best)
    cur = best + STEP

print("\n--- chosen piers ---")
print(f"{'s':>7} {'x':>10} {'y_deck':>8} {'z':>10} {'top_min':>8} {'top_max':>8} {'gap':>7} {'above_sea':>9}")
out = []
prev = None
for sq in chosen:
    ok, nconf, gap, who, tmin, tmax, p = check(sq)
    _, t, u, r, gd = frames_at(sq)
    d = f"{sq-prev:5.0f}" if prev is not None else "   --"
    print(f"{sq:7.1f} {p[0]:10.1f} {p[1]:8.2f} {p[2]:10.1f} {tmin:8.2f} {tmax:8.2f} {gap:7.1f} {tmin-SEA:9.1f}   d={d}")
    out.append(dict(s=float(sq), P=p.tolist(), T=t.tolist(), U=u.tolist(), R=r.tolist(),
                    gd=float(gd), top_min=float(tmin), top_max=float(tmax), pillar_gap=float(gap)))
    prev = sq

json.dump(dict(stations=out, HL=HL, HW_TOP=HW_TOP, HW_BOT=HW_BOT, HL_BOT=HL_BOT,
               PIER_BOT=PIER_BOT, SEA=SEA, deck_thick=EF.DECK_THICK),
          open(os.path.join(HERE, "pier_plan.json"), "w", encoding="utf-8"), indent=1)
print("\nwrote pier_plan.json  n=", len(out))
