"""扫 R0/R1/L 组合，看环冲突与柱冲突能否降到 0。"""
import json, math, os, itertools
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PORT_A = np.array([-302.939, 51.536, -34.571])
TAN_A = np.array([-0.500246, -0.075731, -0.862565])
_t = TAN_A[[0, 2]]; TAN2 = _t / np.linalg.norm(_t)
TH_T = math.atan2(TAN2[1], TAN2[0])
GRADE_A = -TAN_A[1] / np.linalg.norm(_t)
Y0 = 550.0; G1 = 0.0900; TR = 150.0
DS = 2.5

g = json.load(open(os.path.join(HERE, "scene_geo.json"), encoding="utf-8"))
PIL = np.array(g["pillars"])
rg = json.load(open(os.path.join(HERE, "rings_real.json"), encoding="utf-8"))
SKY = []
for r in rg["SkyRings"]:
    c = np.array(r["c"]); sz = np.array(r["size"])
    nax = int(np.argmin(sz)); other = [a for a in range(3) if a != nax]
    SKY.append((c, nax, other, sz[nax] / 2.0, max(sz[other]) / 2.0 - sz[nax] / 2.0, r["name"]))


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0); return t * t * (3.0 - 2.0 * t)


def run(R0, R1, L, ease_in=180.0, ease_out=220.0):
    n = int(round(L / DS)) + 1
    s = np.linspace(0.0, L, n)
    R = R0 + (R1 - R0) * s / L
    w = np.ones(n)
    m = s < ease_in; w[m] = smoothstep(s[m] / ease_in)
    m = s > L - ease_out; w[m] = smoothstep((L - s[m]) / ease_out)
    kappa = w / R
    phi = np.zeros(n); x = np.zeros(n); z = np.zeros(n)
    for i in range(n - 1):
        dphi = kappa[i] * DS
        phi[i + 1] = phi[i] + dphi
        x[i + 1] = x[i] + math.cos(phi[i] + 0.5 * dphi) * DS
        z[i + 1] = z[i] + math.sin(phi[i] + 0.5 * dphi) * DS

    drop = Y0 - PORT_A[1]
    rest = drop - G1 * L - 0.5 * (G1 + GRADE_A) * TR
    if rest <= 0:
        return None
    Ld = rest / GRADE_A + TR
    P_TARGET = PORT_A[[0, 2]] - Ld * TAN2
    delta = TH_T - phi[-1]
    c, sn = math.cos(delta), math.sin(delta)
    xr = x * c - z * sn + 0
    zr = x * sn + z * c + 0
    xr += P_TARGET[0] - (x[-1] * c - z[-1] * sn)
    zr += P_TARGET[1] - (x[-1] * sn + z[-1] * c)

    tt = np.arange(DS, Ld, DS)
    X = np.concatenate([xr, P_TARGET[0] + tt * TAN2[0]])
    Z = np.concatenate([zr, P_TARGET[1] + tt * TAN2[1]])
    SS = np.concatenate([s, L + tt])
    Y = Y0 - np.minimum(G1 * SS, G1 * L) - np.clip(SS - L, 0, TR) * (G1 + GRADE_A) * 0.5 \
        - np.clip(SS - L - TR, 0, None) * GRADE_A
    Y[0] = Y0
    return np.column_stack([X, Y, Z]), SS, Ld


def conflicts(P, S):
    rr = 0; rd = 1e9; rr_name = []
    for c, nax, other, r_tube, r_mid, nm in SKY:
        d = P - c
        h = d[:, nax]
        rho = np.sqrt(d[:, other[0]] ** 2 + d[:, other[1]] ** 2)
        dist = np.sqrt((rho - r_mid) ** 2 + h ** 2) - r_tube
        if dist.min() < 8.0:
            rr += 1; rd = min(rd, dist.min()); rr_name.append(nm)
    # 柱子：只看路面高度落在柱顶以下的
    hit = 0
    d2 = np.sqrt((PIL[None, :, 0] - P[:, 0, None]) ** 2 + (PIL[None, :, 1] - P[:, 2, None]) ** 2)
    lim = PIL[None, :, 2] + 12.0
    m = (d2 < lim) & (P[:, 1, None] < PIL[None, :, 3] + 2.0) & (P[:, 1, None] > PIL[None, :, 4])
    hit = int(np.unique(np.where(m)[1]).size)
    return rr, rd, rr_name, hit


print("%6s %6s %6s | %5s %8s %6s | %s" % ("R0", "R1", "L", "环撞", "最近gap", "柱撞", "环"))
best = []
for R0, R1, L in itertools.product([420, 480, 540, 600], [120, 150, 180, 210, 250], [4600, 5000, 5400]):
    out = run(R0, R1, L)
    if out is None:
        continue
    P, S, Ld = out
    rr, rd, nm, hit = conflicts(P, S)
    best.append((rr, rd, hit, R0, R1, L, nm))
    print("%6.0f %6.0f %6.0f | %5d %8.1f %6d | %s" % (R0, R1, L, rr, rd, hit, ",".join(nm)))

best.sort(key=lambda t: (t[0], -t[1], t[2]))
print("\n最优 5 组:")
for b in best[:5]:
    print("  环撞=%d gap=%.1f 柱撞=%d  R0=%.0f R1=%.0f L=%.0f  %s" % (b[0], b[1], b[2], b[3], b[4], b[5], ",".join(b[6])))
