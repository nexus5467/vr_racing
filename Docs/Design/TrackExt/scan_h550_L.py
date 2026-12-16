import json, math, os, numpy as np

HERE = r"D:/Unity/vr_racing/Docs/Design/TrackExt"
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
    PT = PORT_A[[0, 2]] - Ld * TAN2
    delta = TH_T - phi[-1]
    c, sn = math.cos(delta), math.sin(delta)
    xr = x * c - z * sn; zr = x * sn + z * c
    xr += PT[0] - (x[-1] * c - z[-1] * sn)
    zr += PT[1] - (x[-1] * sn + z[-1] * c)
    tt = np.arange(DS, Ld, DS)
    X = np.concatenate([xr, PT[0] + tt * TAN2[0]])
    Z = np.concatenate([zr, PT[1] + tt * TAN2[1]])
    SS = np.concatenate([s, L + tt])
    Y = np.empty_like(SS)
    for i, sv in enumerate(SS):
        if sv <= L:
            Y[i] = Y0 - G1 * sv
        elif sv <= L + TR:
            Y[i] = Y0 - G1 * L - 0.5 * (G1 + (G1 + (GRADE_A - G1) * (sv - L) / TR)) * (sv - L)
        else:
            Y[i] = Y0 - G1 * L - 0.5 * (G1 + GRADE_A) * TR - GRADE_A * (sv - L - TR)
    return np.column_stack([X, Y, Z]), SS, Ld


def conflicts(P):
    rr = 0; rd = 1e9; names = []
    for c, nax, other, r_tube, r_mid, nm in SKY:
        d = P - c
        h = d[:, nax]
        rho = np.sqrt(d[:, other[0]] ** 2 + d[:, other[1]] ** 2)
        dist = np.sqrt((rho - r_mid) ** 2 + h ** 2) - r_tube
        if dist.min() < 8.0:
            rr += 1; rd = min(rd, dist.min()); names.append(nm)
    d2 = np.sqrt((PIL[None, :, 0] - P[:, 0, None]) ** 2 + (PIL[None, :, 1] - P[:, 2, None]) ** 2)
    m = (d2 < PIL[None, :, 2] + 12.0) & (P[:, 1, None] < PIL[None, :, 3] + 2.0) & (P[:, 1, None] > PIL[None, :, 4])
    hit = int(np.unique(np.where(m)[1]).size)
    return rr, rd, names, hit


print("%6s %6s | %4s %8s %5s | %-46s | 起点(x,z)" % ("L", "R1", "环撞", "gap", "柱撞", "撞到的环"))
rows = []
for L in range(4600, 5100, 50):
    for R1 in (190, 210, 235):
        out = run(480, R1, L)
        if out is None:
            continue
        P, S, Ld = out
        rr, rd, nm, hit = conflicts(P)
        rows.append((rr, hit, L, R1, rd, nm, P[0]))
        print("%6d %6d | %4d %8.1f %5d | %-46s | (%.0f,%.0f)" %
              (L, R1, rr, rd, hit, ",".join(nm)[:46], P[0, 0], P[0, 2]))
