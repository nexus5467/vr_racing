# -*- coding: utf-8 -*-
"""找出穿过路面的石柱。

判据：以柱轴为中心、柱半径 r 为半径的水平圆内，若存在某条路的顶点，
且柱顶 maxy 高于该处路面 y（柱身从下方穿过桥面往上戳），即为穿路。

输出：穿路的柱名 / 穿的是哪条路 / 柱顶高出路面多少 / 柱底 / 尺寸。
"""
import os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
CSV_ROADS = os.path.join(ROOT, "Tools", "tmp", "roads_world.csv")
CSV_PIL = os.path.join(ROOT, "Tools", "tmp", "pillars_now.csv")

DECKS = ("Road_Deck", "Entry_Deck", "Exit_Deck")


def load_roads():
    d = {}
    with open(CSV_ROADS, encoding="utf-8") as f:
        next(f)
        for line in f:
            p = line.strip().split(",")
            if len(p) != 4:
                continue
            d.setdefault(p[0], []).append((float(p[1]), float(p[2]), float(p[3])))
    return {k: np.asarray(v, float) for k, v in d.items()}


def load_pillars():
    out = []
    with open(CSV_PIL, encoding="utf-8") as f:
        for line in f:
            p = line.strip().split(",")
            if len(p) != 11:
                continue
            if not p[0].startswith("Pillar_"):
                continue          # 跳过重复表头
            out.append(dict(
                name=p[0], cx=float(p[1]), cy=float(p[2]), cz=float(p[3]),
                minx=float(p[4]), maxx=float(p[5]),
                miny=float(p[6]), maxy=float(p[7]),
                minz=float(p[8]), maxz=float(p[9]),
                r=float(p[10]),
            ))
    return out


def main():
    roads = load_roads()
    pillars = load_pillars()
    print(f"pillars = {len(pillars)}")

    hits = []
    for pl in pillars:
        for nm in DECKS:
            A = roads.get(nm)
            if A is None or not len(A):
                continue
            dx = A[:, 0] - pl["cx"]
            dz = A[:, 2] - pl["cz"]
            rr = max(pl["r"] * 0.75, 1.5)
            m = (dx * dx + dz * dz) < rr * rr
            if not m.any():
                continue
            ys = A[m, 1]
            surf = float(np.median(ys))         # 该处路面高度（中位数抗边缘）
            above = pl["maxy"] - surf
            if above > 0.5 and pl["miny"] < surf:
                hits.append((above, pl, nm, surf, int(m.sum())))

    hits.sort(key=lambda t: -t[0])
    print(f"\n{'pillar':14s} {'road':11s} {'surf':>8s} {'top':>8s} {'above':>7s} {'bot':>8s} "
          f"{'x':>9s} {'z':>9s} {'r':>5s} {'nv':>4s}")
    for above, pl, nm, surf, nv in hits:
        print(f"{pl['name']:14s} {nm:11s} {surf:8.2f} {pl['maxy']:8.2f} {above:+7.2f} "
              f"{pl['miny']:8.2f} {pl['cx']:9.1f} {pl['cz']:9.1f} {pl['r']:5.2f} {nv:4d}")

    print(f"\n总计穿路 {len(hits)} 处")


if __name__ == "__main__":
    main()
