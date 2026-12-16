r"""扫描 B 口出口走线参数，排序「需要挪的柱数 → 最小半径 → 赛道间距」。

指标优先级（用户的偏好顺序）：
  1) 挪柱最少（每挪一根都要改石林构景，代价最高）
  2) 最小半径尽量大（不要 S、不要急弯）
  3) 与既有赛道/入场段间距 ≥ 30 m
"""
import itertools
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from design_exit import (HALF_W, PIL, MAIN, ENTRY, make_route, evaluate, summary, P0, AY)

L = 1250.0
rows = []
best = None

SIGNS = (-1, +1)
A0 = [0, 30, 60, 90, 120, 160]
SPAN = [160, 220, 280, 340]
RR = [180, 220, 260, 300, 340, 400]
C2 = [None, 620, 720, 820]
R2 = [450, 700]

n = 0
for sg, a0, sp, r, c2, r2 in itertools.product(SIGNS, A0, SPAN, RR, C2, R2):
    bends = [(a0, a0 + sp, r, sg)]
    if c2 is not None:
        bends.append((c2, c2 + 240, r2, -sg))
    try:
        s, path, th, kap = make_route(bends, L, ds=1.0)
    except Exception:
        continue
    bad, dt, Rmin, lr, minc = evaluate(path, th, s)
    n += 1
    rows.append((len(bad), dt, Rmin, sg, a0, sp, r, c2, r2, minc, lr, sorted(bad.keys()), bad))
print("扫描 %d 条" % n)

rows.sort(key=lambda t: (t[0], -min(t[2], 400), -t[1]))
print("\n%-3s %-3s %-4s %-4s %-4s %-5s %-5s %-7s %-8s %s"
      % ("#", "撞", "Rmin", "sg", "a0", "span", "R", "c2", "R2", "柱名"))
for t in rows[:12]:
    print("%-3d %-3d %-5.0f %-4d %-4d %-5d %-5d %-7s %-8s %s"
          % (len(rows) - rows.index(t), t[0], t[2], t[3], t[4], t[5], t[6],
             str(t[7]), str(t[8]), ",".join(t[11])))

t = rows[0]
bends = [(t[4], t[4] + t[5], t[6], t[3])]
if t[7] is not None:
    bends.append((t[7], t[7] + 240, t[8], -t[3]))
s, path, th, kap = make_route(bends, L, ds=0.5)
bad, dt, Rmin, lr, minc = evaluate(path, th, s)
print("\n===== 最优参数 =====")
print("bends =", bends)
print(summary(bad, dt, Rmin, lr, minc, L, path, s))
