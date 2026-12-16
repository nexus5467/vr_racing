r"""B 口出口段 · 标架 / 断面 / 加密（纯 numpy，不依赖 Blender）—— 被 build_exit_mesh.py import

与入场段 v12（Docs/Design/TrackExt/build_entry_mesh_v12.py）同一套方法论与同一套常数，
只把「端口在尾」换成「端口在首」：

    · 端口侧（s=0）强制 P=P0、T=T_PORT、UPV=UP_PORT、width=20.0；
    · 横坡从端口的 +11.3479°（B 口实测 U 反解，左低右高）用 300 m 平滑收敛到
      本段几何横坡（右弯内倾，-5° 封顶）；
    · 断面尺寸原样复制灰模：deck ±11.0、箱梁 ±10.98、防撞墙 10.58→11.0 × +1.15→-1.30、
      路缘石 10.0→10.59 × +0.075→-0.35（全部由 width=20 推出，已与 B 口顶点实测逐项对账）。

注释里的「左/右」一律指**驾驶员**左右：RGT=(T.z,0,-T.x)。
本模块的 RIGHT = cross(T,UPV) 指向驾驶员**左**侧（与入场段一致，UV 的 u=0 在左侧）。
"""
import json
import math
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
JSON = os.path.join(HERE, "design_exit_final.json")

# ---------------------------------------------------------------- 常数（抄入场段 v12）
SAMPLE_M = 3.0
G = 9.81
V_DESIGN = 25.814
BANK_MAX = math.radians(5.0)
K_SIGMA = 50.0
A_SIGMA = 30.0
W_BLEND = 150.0
F_BLEND = 60.0
START_BLEND = 300.0

W_MIN, W_MAX = 16.0, 20.0
R_W_MIN, R_W_MAX = 90.0, 400.0
SHOULDER = 1.0
DECK_THICK = 1.2
BODY_INSET = 0.02
BODY_DEPTH = 5.0
WALL_T = 0.42
WALL_H = 1.15
WALL_FOOT = 0.10
KERB_H = 0.075
KERB_DEPTH = 0.35

TOL_FOLD = 0.0015
SUB_SCAN = 64
MAX_STEP_M = 0.70

# ---------------------------------------------------------------- 端口 B（实测）
PORT_POS = np.array([-202.345, 60.632, 62.039])
PORT_T = np.array([-0.863082, -0.053638, -0.502208])
PORT_U = np.array([0.053505, 0.979039, -0.196518])
PORT_T /= np.linalg.norm(PORT_T)
PORT_U /= np.linalg.norm(PORT_U)
PORT_WIDTH = 20.0            # 净宽（Port_Interface_v0.2 §1）
PORT_R = np.cross(PORT_T, PORT_U)      # = 本模块 RIGHT 轴，指驾驶员左

_UP_WORLD = np.array([0.0, 1.0, 0.0])
_u0p = _UP_WORLD - (PORT_T @ _UP_WORLD) * PORT_T
_u0p /= np.linalg.norm(_u0p)
_r0p = np.cross(PORT_T, _u0p)
PORT_ALPHA = math.asin(float(PORT_U @ _r0p))      # +11.3479°，左低右高

# 接缝贴图相位：主赛道 Road_Deck 顶面顶点实测 v = 2502.662（Tools/tmp/out_portB_uv.csv）
A0_UV = 2502.662


def gauss_smooth(x, sigma_m, ds):
    r = int(math.ceil(3.0 * sigma_m / ds))
    t = np.arange(-r, r + 1) * ds
    w = np.exp(-0.5 * (t / sigma_m) ** 2)
    w /= w.sum()
    xp = np.concatenate([x[:r][::-1], x, x[-r:][::-1]])
    return np.convolve(xp, w, mode="valid")


def smooth_w(m, ds):
    w = np.linspace(0.0, 1.0, int(math.ceil(m / ds)))
    return w * w * (3.0 - 2.0 * w)


def tangent(p):
    t = np.empty_like(p)
    t[1:-1] = p[2:] - p[:-2]
    t[0] = p[1] - p[0]
    t[-1] = p[-1] - p[-2]
    return t / np.linalg.norm(t, axis=1)[:, None]


def clear_width(rad):
    x = 1.0 / np.maximum(rad, 1e-6)
    t = np.clip((1.0 / R_W_MIN - x) / (1.0 / R_W_MIN - 1.0 / R_W_MAX), 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return W_MIN + (W_MAX - W_MIN) * t


def slerp_unit(a, b, t):
    v = a * (1.0 - t) + b * t
    nv = np.linalg.norm(v)
    return a if nv < 1e-9 else v / nv


def build(data=None):
    """返回 dict：P/T/UPV/RIGHT/width/alpha/ALONG/s/hw/ho/... 以及诊断字符串列表。

    data 可用外部传入的 {"path": [...], "girder_depth": [...]} 覆盖 JSON 读数
    （design_exit_final.py 在写盘前自检用，避免读到自己还没写的新 JSON）。
    """
    if data is None:
        data = json.load(open(JSON, "r", encoding="utf-8"))
    d = data
    P0 = np.asarray(d["path"], dtype=float)
    s0 = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))])
    nsec = int(math.ceil(s0[-1] / SAMPLE_M)) + 1
    st = np.linspace(0.0, s0[-1], nsec)
    P = np.column_stack([np.interp(st, s0, P0[:, k]) for k in range(3)])
    P[0] = PORT_POS
    n = len(P)
    DS = st[1] - st[0]

    T = tangent(P)
    hdg = np.unwrap(np.arctan2(T[:, 2], T[:, 0]))
    k_raw = np.gradient(hdg, DS)
    k_s = gauss_smooth(k_raw, K_SIGMA, DS)

    radius = 1.0 / np.maximum(np.abs(k_raw), 1e-9)
    bank = np.minimum(np.arctan(np.abs(k_s) * V_DESIGN ** 2 / G), BANK_MAX)
    alpha = gauss_smooth(np.sign(k_s) * bank, A_SIGMA, DS)

    # 端口侧横坡强制对齐（入场段在尾段做同样的事）
    wa = smooth_w(START_BLEND, DS)
    alpha[:len(wa)] = alpha[:len(wa)] * (1 - wa[::-1]) + PORT_ALPHA * wa[::-1]

    u0 = _UP_WORLD[None, :] - (T @ _UP_WORLD)[:, None] * T
    u0 /= np.linalg.norm(u0, axis=1)[:, None]
    r0 = np.cross(T, u0)
    UPV = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]

    dot_t0 = float(T[0] @ PORT_T)
    dot_u0 = float(UPV[0] @ PORT_U)
    # 容差 0.9995（≈1.8°）：端口后纵坡变化很快，3 m 差分弦与端口切线天然差 0.6~0.9°；
    # 下面 F_BLEND 段会把 s=0 的标架逐位压成端口值，所以断言只用来抓"端口切线填错了"。
    if dot_t0 < 0.9995 or dot_u0 < 0.9995:
        raise SystemExit("PORT FRAME MISMATCH T=%.6f U=%.6f" % (dot_t0, dot_u0))
    # 首端（入场段是尾端）收敛到端口精确标架；权重在 s=0 处为 1，s=F_BLEND 处为 0
    wf = smooth_w(F_BLEND, DS)[::-1]
    T[:len(wf)] = T[:len(wf)] * (1 - wf)[:, None] + PORT_T[None, :] * wf[:, None]
    T /= np.linalg.norm(T, axis=1)[:, None]
    Ub = UPV[:len(wf)] * (1 - wf)[:, None] + PORT_U[None, :] * wf[:, None]
    Ub -= (Ub @ T[:len(wf)].T).diagonal()[:, None] * T[:len(wf)]
    UPV[:len(wf)] = Ub / np.linalg.norm(Ub, axis=1)[:, None]
    RIGHT = np.cross(T, UPV)

    width = clear_width(radius)
    ww = smooth_w(W_BLEND, DS)
    width[:len(ww)] = width[:len(ww)] * (1 - ww[::-1]) + PORT_WIDTH * ww[::-1]
    hw = width / 2.0
    ho = hw + SHOULDER

    ALONG = st + A0_UV

    # ---------------- 诊断
    diag = []
    dot = np.clip(np.sum(RIGHT[:-1] * RIGHT[1:], axis=1), -1, 1)
    turn = np.degrees(np.arccos(dot))
    diag.append("sections=%d length=%.2f ds=%.4f" % (n, st[-1], DS))
    diag.append("radius.min=%.1f width=[%.2f..%.2f] width_start=%.3f"
                % (radius.min(), width.min(), width.max(), width[0]))
    diag.append("max RIGHT turn=%.2f deg at s=%.1f" % (turn.max(), st[int(np.argmax(turn))]))
    diag.append("start frame: T.PortT=%.6f  UPV.PortU=%.6f  RIGHT.PortR=%.6f"
                % (T[0] @ PORT_T, UPV[0] @ PORT_U, RIGHT[0] @ PORT_R))
    diag.append("start bank=%.3f deg  alpha0=%.3f deg  pos err=%.4f m"
                % (math.degrees(math.asin(float(RIGHT[0] @ _UP_WORLD))),
                   math.degrees(alpha[0]), float(np.linalg.norm(P[0] - PORT_POS))))
    ab = np.abs(np.degrees(alpha))
    diag.append("bank(deg): mean=%.2f max=%.2f  len>5deg=%.1f m"
                % (ab.mean(), ab.max(), float(np.sum(DS * (ab > 5.0)))))

    # 手性自检（跳过端口 300 m 混合段：那段的横坡是端口给定的，与本段曲率方向相反）
    Rtrue = np.cross(_UP_WORLD[None, :], T)
    Rtrue /= np.linalg.norm(Rtrue, axis=1)[:, None]
    lean = np.degrees(np.arcsin(np.clip(np.sum(UPV * Rtrue, axis=1), -1.0, 1.0)))
    outer_low = lean * np.sign(k_s)
    m = st > (START_BLEND + 20.0)
    frac_out = 100.0 * float(np.mean(outer_low[m] > 0.3))
    frac_in = 100.0 * float(np.mean(outer_low[m] < -0.3))
    diag.append("HANDEDNESS(s>%.0f m): inward=%.1f%% outward=%.1f%%" %
                (START_BLEND + 20.0, frac_in, frac_out))
    if frac_out > 5.0:
        raise SystemExit("BANK SIGN BUG: %.1f%% sections banked outward" % frac_out)

    # ---------------- 截面自适应加密（v8 逻辑原样）
    def frame_at(i, t):
        Pv = P[i] * (1.0 - t) + P[i + 1] * t
        Tv = slerp_unit(T[i], T[i + 1], t)
        Uv = slerp_unit(UPV[i], UPV[i + 1], t)
        Uv = Uv - Tv * float(Uv @ Tv)
        Uv = Uv / np.linalg.norm(Uv)
        Rv = np.cross(Tv, Uv)
        hv = 0.5 * (width[i] * (1.0 - t) + width[i + 1] * t) + SHOULDER
        return Pv, Tv, Uv, Rv, hv

    def quad_dip(i, t0, t1):
        _, _, _, R0, h0 = frame_at(i, t0)
        _, _, _, R1, h1 = frame_at(i, t1)
        return abs((-h0 * float(R0[1])) - (-h1 * float(R1[1]))) / 2.0

    _P, _T, _U, _W, _A, _L = [], [], [], [], [], []
    sub_hist = []
    for i in range(n - 1):
        ts = [0.0]
        cur = 0.0
        k = 1
        while k <= SUB_SCAN:
            t = k / float(SUB_SCAN)
            if (quad_dip(i, cur, t) > TOL_FOLD or (t - cur) * DS > MAX_STEP_M) \
                    and (k - 1) / float(SUB_SCAN) > cur + 1e-9:
                cur = (k - 1) / float(SUB_SCAN)
                ts.append(cur)
                continue
            k += 1
        sub_hist.append(len(ts))
        for t in ts:
            Pv, Tv, Uv, _, _ = frame_at(i, t)
            _P.append(Pv)
            _T.append(Tv)
            _U.append(Uv)
            _W.append(width[i] * (1.0 - t) + width[i + 1] * t)
            _A.append(alpha[i] * (1.0 - t) + alpha[i + 1] * t)
            _L.append(ALONG[i] * (1.0 - t) + ALONG[i + 1] * t)
    _P.append(P[-1]); _T.append(T[-1]); _U.append(UPV[-1])
    _W.append(width[-1]); _A.append(alpha[-1]); _L.append(ALONG[-1])

    n_design = n
    P = np.asarray(_P); T = np.asarray(_T); UPV = np.asarray(_U)
    width = np.asarray(_W); alpha = np.asarray(_A); ALONG = np.asarray(_L)
    RIGHT = np.cross(T, UPV)
    hw = width / 2.0
    ho = hw + SHOULDER

    a_edge = -ho * RIGHT[:, 1]
    fold = np.abs(a_edge[1:] - a_edge[:-1]) / 2.0
    max_step = float(np.max(np.linalg.norm(np.diff(P, axis=0), axis=1)))
    s_sub = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])

    # 箱梁深度：JSON 若给 "girder_depth"（按 path 采样）就用它，否则整段 BODY_DEPTH
    gd = data.get("girder_depth")
    if gd is not None:
        girder_depth = np.interp(s_sub, s0, np.asarray(gd, dtype=float))
    else:
        girder_depth = np.full(len(P), BODY_DEPTH)
    diag.append("subdiv: sections %d -> %d (max sub per node = %d, max step %.3f m)"
                % (n_design, len(P), max(sub_hist), max_step))
    diag.append("fold: max=%.2f mm p95=%.2f mm (target <= %.2f mm)"
                % (fold.max() * 1000, np.percentile(fold, 95) * 1000, TOL_FOLD * 1000))

    return dict(P=P, T=T, UPV=UPV, RIGHT=RIGHT, width=width, alpha=alpha, ALONG=ALONG,
                hw=hw, ho=ho, s=st, s_sub=s_sub, n_design=n_design, fold=fold,
                max_step=max_step, max_sub=int(max(sub_hist)), diag=diag,
                girder_depth=girder_depth,
                w_wall_in=ho - WALL_T, w_kerb_out=ho - WALL_T + 0.01)


if __name__ == "__main__":
    f = build()
    print("\n".join(f["diag"]))
    print("ho[0]=%.4f hw[0]=%.4f  ALONG[0]=%.4f ALONG[-1]=%.4f"
          % (f["ho"][0], f["hw"][0], f["ALONG"][0], f["ALONG"][-1]))
