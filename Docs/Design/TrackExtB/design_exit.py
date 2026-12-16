r"""B 口出口走线：参数化 + 批量扫描，目标「最少挪柱、最大半径、单调下坡」。

走线骨架（和入口段同一个方法论，见 HANDOFF §12.6m）：
    曲率剖面 kappa(s) 由若干「clothoid 窗口」叠加而成，逐段积分得到位置。
    s=0 处切线 = 端口切线，位置 = 端口位置 → 没有自由度，不需要迭代收敛。

纵断面：三次 Hermite，固定两端斜率（起点 = 端口纵坡 -5.37%，终点 = 0），
保证单调下坡且首尾衔接精确。

用法：
    python design_exit.py            # 只算默认方案并出图
    python scan_routes.py            # 批量扫描
"""
import csv
import json
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = r"D:\Unity\vr_racing"

# ---------------------------------------------------------------- 端口与标架
P0 = np.array([-202.345, 60.632, 62.039])
T_PORT = np.array([-0.863082, -0.053638, -0.502208])
U_PORT = np.array([0.053505, 0.979039, -0.196518])
T_PORT /= np.linalg.norm(T_PORT)
U_PORT /= np.linalg.norm(U_PORT)

AX = np.array([T_PORT[0], 0.0, T_PORT[2]])
AX /= np.linalg.norm(AX)
R_PORT = np.cross(U_PORT, AX)
R_PORT /= np.linalg.norm(R_PORT)
AY = np.array([R_PORT[0], 0.0, R_PORT[2]])
AY -= float(AY @ AX) * AX
AY /= np.linalg.norm(AY)
assert abs(float(AX @ AY)) < 1e-12

G0 = -5.37 / 100.0
BANK0 = 11.35
HALF_W = 11.0
SEA_Y = 2.0
Y_END = 10.0


def wrap(a):
    return (a + np.pi) % (2 * np.pi) - np.pi


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def win(s, s0, s1):
    return smoothstep((np.asarray(s) - s0) / max(s1 - s0, 1e-9))


# ---------------------------------------------------------------- 走线
def make_route(bends, L, ds=0.5):
    """bends: [(s_in, s_out, R, sign)]，sign=+1 左转 / -1 右转。
    每个 bend 用一个「爬升-保持-回落」的曲率窗（R 两端 clothoid 过渡）。"""
    s = np.arange(0.0, L + 1e-9, ds)

    def kappa(sv):
        k = np.zeros_like(np.asarray(sv, float))
        for (a, b, R, sg) in bends:
            ramp_len = 0.35 * (b - a)
            up = win(sv, a, a + ramp_len)
            dn = win(sv, b - ramp_len, b)
            k = k + sg / R * (up - dn)
        return k

    kap = kappa(s)
    th = np.zeros_like(s)
    for i in range(1, len(s)):
        th[i] = th[i - 1] + 0.5 * (kap[i - 1] + kap[i]) * ds

    hx = AX[0] * np.cos(th) - AY[0] * np.sin(th)
    hz = AX[2] * np.cos(th) - AY[2] * np.sin(th)
    x = P0[0] + np.concatenate([[0.0], np.cumsum(0.5 * (hx[1:] + hx[:-1]) * ds)])
    z = P0[2] + np.concatenate([[0.0], np.cumsum(0.5 * (hz[1:] + hz[:-1]) * ds)])

    # 纵断面：三次 Hermite
    t = s / L
    y = ((2 * t**3 - 3 * t**2 + 1) * P0[1]
         + (t**3 - 2 * t**2 + t) * L * G0
         + (-2 * t**3 + 3 * t**2) * Y_END
         + (t**3 - t**2) * L * 0.0)
    return s, np.column_stack([x, y, z]), th, kap


def grade_of(s, L):
    t = np.asarray(s) / L
    h = L
    # dy/ds of the Hermite
    return ((6 * t**2 - 6 * t) * P0[1] + (3 * t**2 - 4 * t + 1) * h * G0
            + (-6 * t**2 + 6 * t) * Y_END) / h


# ---------------------------------------------------------------- 约束数据
def load_data():
    rows = list(csv.DictReader(open(os.path.join(ROOT, "Tools/tmp/out_pillars_world.csv"),
                                   encoding="utf-8")))
    cols = ["cx", "cy", "cz", "miny", "maxy", "r"]
    pil = {k: np.array([float(r[k]) for r in rows]) for k in cols}
    pil["name"] = np.array([r["name"] for r in rows])

    sg = json.load(open(os.path.join(ROOT, "Docs/Design/TrackExt/scene_geo.json"), encoding="utf-8"))
    main = np.array(sg["centerline"], float)
    entry = np.array(json.load(open(os.path.join(ROOT, "Docs/Design/TrackExt/design_h550w_v12.json"),
                                   encoding="utf-8"))["path"], float)
    return pil, main, entry


PIL, MAIN, ENTRY = load_data()


def evaluate(path, th, s):
    """返回 (冲突柱 dict, 赛道最小间距, 最小半径, lat 范围, 柱最小净距)

    赛道判定是 **3D**：水平距离要近，且垂直差 < 15 m 才算冲突
    （入场段在出口段正上方有 550→50 m 的螺旋，纯水平判会误报）。
    另外 s < 40 m 的端口段不算（那是主赛道自己的末端）。
    """
    x, y, z = path[:, 0], path[:, 1], path[:, 2]
    bad = {}
    minc = 1e9
    for i in range(len(PIL["name"])):
        d = np.hypot(PIL["cx"][i] - x, PIL["cz"][i] - z) - PIL["r"][i] - HALF_W
        d = np.where(PIL["maxy"][i] > y - 1.0, d, 1e9)      # 柱顶低于路面 → 不挡
        j = int(np.argmin(d))
        if d[j] < 1e9:
            minc = min(minc, float(d[j]))
        if d[j] < 4.0:
            bad[PIL["name"][i]] = (float(d[j]), float(s[j]))

    dt = 1e9
    for pts in (MAIN, ENTRY):
        # 端口自身附近（<60 m）的赛道点不算障碍：那是这段路的起点
        near = np.hypot(pts[:, 0] - P0[0], pts[:, 2] - P0[2]) < 60.0
        pts = pts[~near]
        for i2 in range(0, len(s), 3):
            dh = np.hypot(pts[:, 0] - x[i2], pts[:, 2] - z[i2])
            dh = np.where(np.abs(pts[:, 1] - y[i2]) < 15.0, dh, 1e9)
            dt = min(dt, float(dh.min()) - HALF_W)

    k = np.gradient(th, s)
    Rmin = float(1.0 / np.max(np.abs(k))) if np.max(np.abs(k)) > 0 else np.inf
    rel = path - P0
    lat = rel @ AY
    return bad, dt, Rmin, (float(lat.min()), float(lat.max())), minc


def summary(bad, dt, Rmin, latrange, minc, L, path, s):
    lines = []
    lines.append("长度 %.0f m   最小半径 %.0f m   lat %.1f..%.1f m"
                 % (L, Rmin, latrange[0], latrange[1]))
    lines.append("柱净距最小 %+.1f m；赛道间距最小 %+.1f m" % (minc, dt))
    lines.append("需要处理的柱 %d 根：" % len(bad))
    for nm, (d, ss) in sorted(bad.items(), key=lambda kv: kv[1][0]):
        i = int(np.where(PIL["name"] == nm)[0][0])
        lines.append("   %-12s s=%5.0f  净距 %+6.1f m  (r=%.1f, top=%.0f)"
                     % (nm, ss, d, PIL["r"][i], PIL["maxy"][i]))
    return "\n".join(lines)


if __name__ == "__main__":
    L = 1250.0
    bends = [(-1, 60, 260, -1), (   # 右弯：60→260 内爬升到 R260
              )]
    s, path, th, kap = make_route([(40, 300, 260, -1), (760, 1020, 700, +1)], L)
    bad, dt, Rmin, lr, minc = evaluate(path, th, s)
    print(summary(bad, dt, Rmin, lr, minc, L, path, s))
