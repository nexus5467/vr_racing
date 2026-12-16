"""在「总扫角 / 半径 / 直道」参数空间里扫一遍入场段骨架，挑净距与长度都合格的解。"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import design_entry as D

geo = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
CL2 = np.array(geo["centerline"])[:, [0, 2]]
PIL = np.array(geo["pillars"])
PIL2 = PIL[:, [0, 1]]
BOX = (CL2[:, 0].min(), CL2[:, 0].max(), CL2[:, 1].min(), CL2[:, 1].max())


def trial(cl_sweep_deg, arc_sweep_deg, r0, r1, sign, straight, lead_in, cl_r_arc=210.0):
    D.CFG.update(CL_R0=r0, CL_R1=r1, CL_SIGN=sign, ARC_R=cl_r_arc,
                 ARC_SWEEP_DEG=arc_sweep_deg, STRAIGHT=straight, LEAD_IN=lead_in)
    D.CFG["CL_L"] = math.radians(cl_sweep_deg) * 2.0 / (1.0 / r0 + 1.0 / r1)
    P2, a, c, tot, h0 = D.build()
    s = D.arclen(P2)
    tot_len = float(s[-1])
    # 净距（跳过末端 70 m 接入段）
    m = s < tot_len - 70
    d = np.array([np.linalg.norm(CL2 - p, axis=1).min() for p in P2[m]])
    dc = float(d.min())
    # 石柱冲突
    rad_l = []
    for i in range(0, len(P2), 2):
        dd = np.hypot(PIL2[:, 0] - P2[i, 0], PIL2[:, 1] - P2[i, 1]) - PIL[:, 2] - 11.0
        rad_l.append(dd.min())
    pil_hit = int(np.sum(np.array(rad_l) < 9.0))
    # 起点是否落在赛道盒子里
    in_box = BOX[0] - 40 < P2[0, 0] < BOX[1] + 40 and BOX[2] - 40 < P2[0, 1] < BOX[3] + 40
    return dict(cl=cl_sweep_deg, arc=arc_sweep_deg, r0=r0, r1=r1, sign=sign,
                straight=straight, lead=lead_in, L=round(tot_len, 0), tot=round(tot, 1),
                h0=round(h0, 1), clear=round(dc, 1), pil=pil_hit,
                start=(round(P2[0, 0], 0), round(P2[0, 1], 0)), in_box=bool(in_box))


rows = []
for sign in (-1, 1):
    for cl in (180, 210, 240, 270, 300, 330, 360):
        for r1 in (120, 132, 150):
            for straight in (300, 400, 500):
                try:
                    rows.append(trial(cl, 50, 280.0, r1, sign, straight, 170.0))
                except Exception as e:
                    print("fail", sign, cl, r1, straight, e)

rows.sort(key=lambda r: (-r["clear"], r["L"]))
print("%-4s %-4s %-4s %-4s %-5s %-5s %-4s %-6s %-5s %-5s %-5s %s" %
      ("sign", "cl", "arc", "r1", "str", "L", "tot", "h0", "clear", "pil", "box", "start"))
for r in rows:
    if r["clear"] < 30:
        continue
    print("%-4d %-4d %-4d %-4d %-5d %-5d %-4.0f %-6.1f %-5.1f %-5d %-5s %s" %
          (r["sign"], r["cl"], r["arc"], r["r1"], r["straight"], r["L"], r["tot"],
           r["h0"], r["clear"], r["pil"], r["in_box"], r["start"]))
