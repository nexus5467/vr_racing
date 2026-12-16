"""
开放段中心线 + 接入口 v0.1
=========================
把上一版闭合三瓣曲线剪开一段，做成可接入主赛道的开放段：
  - 保持原有形体（三圈、自交叉、坡度）不变，只去掉一段弧；
  - 变宽：弯道净宽 16 m、大直道净宽 20 m，两侧各 1.0 m 缓冲；
  - 两端生成 PORT_A / PORT_B 接口规格（位置、切线、法向、坡度、banking、宽度、曲率）。

输出：
  centerline_open.json   给灰模脚本和后续 Unity 接入使用
  centerline_open.png    平面 / 高程 / 宽度 / 半径 四联图
"""

import json
import math
import os

import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
SRC = os.path.join(ROOT, "centerline.json")

G = 9.81
V_DESIGN = 35.0
BANK_MAX_DEG = 30.0
CUT_LEN = 260.0
TARGET_LEN = 2500.0        # 开放段目标长度（2–3 km 方案，取 2500 m）
W_MIN, W_MAX = 16.0, 20.0
R_W_MIN, R_W_MAX = 240.0, 500.0
SHOULDER = 1.0
BARRIER_H = 1.05

with open(SRC, "r", encoding="utf-8") as f:
    CJ = json.load(f)

SCALE = CJ["plan_scale_m"]
Z_AMP = CJ["z_amplitude_m"]
A1, P1, A2, P2, A3, P3 = CJ["height_harmonics"]
CROSSINGS = [c["s_low_m"] for c in CJ["crossings"]] + [c["s_high_m"] for c in CJ["crossings"]]


def resample_closed(pts, n):
    seg = np.linalg.norm(np.diff(np.vstack([pts, pts[:1]]), axis=0), axis=1)
    s = np.concatenate([[0.0], np.cumsum(seg)])
    total = s[-1]
    closed = np.vstack([pts, pts[:1]])
    st = np.linspace(0.0, total, n, endpoint=False)
    return np.column_stack([np.interp(st, s, closed[:, k]) for k in range(3)]), total


def build_closed(n=4000):
    t = np.linspace(0.0, 2.0 * math.pi, 60000, endpoint=False)
    x = np.sin(t) + 2.0 * np.sin(2.0 * t)
    y = np.cos(t) - 2.0 * np.cos(2.0 * t)
    w = 1.0 + 0.16 * np.sin(t + 0.6)
    z = A1 * np.sin(t + P1) + A2 * np.sin(2.0 * t + P2) + A3 * np.sin(3.0 * t + P3)
    pts = np.column_stack([x * w * SCALE, y * w * SCALE, z * Z_AMP])
    pts, total = resample_closed(pts, n)
    ds = total / n
    t1 = (np.roll(pts, -1, axis=0) - np.roll(pts, 1, axis=0)) / (2.0 * ds)
    t1 /= np.linalg.norm(t1, axis=1)[:, None]
    dt = (np.roll(t1, -1, axis=0) - np.roll(t1, 1, axis=0)) / (2.0 * ds)
    up = np.array([0.0, 0.0, 1.0])
    u0 = up[None, :] - (t1 @ up)[:, None] * t1
    u0 /= np.linalg.norm(u0, axis=1)[:, None]
    r0 = np.cross(t1, u0)
    th, th2 = t1[:, :2], dt[:, :2]
    k = (th[:, 0] * th2[:, 1] - th[:, 1] * th2[:, 0]) / (np.linalg.norm(th, axis=1) ** 3 + 1e-9)
    return {"pts": pts, "t": t1, "u0": u0, "r0": r0, "k": k,
            "s": np.arange(n) * ds, "n": n, "total": total, "ds": ds}


# 长度收敛：闭合曲线整体等比缩放，形体（自绕环、三处自交叉、坡度分布）完全保留。
# 缩放因子由开放段目标长度反算：f = 目标长 /（闭合长 − 开口弧长）；
# 开口弧长同步缩小，保证缩放后是上一版（4596 m 已验收）的精确等比复制，
# 因此端口在环上的相对位置、变宽分布、纵坡与 banking 全部与验收版逐点一致（仅整体缩小）。
# 高度同比缩放使纵坡不变；设计车速按 sqrt(f) 缩放，使 banking 角 tan(φ)=κv²/g 逐点不变。
_f0 = TARGET_LEN / (build_closed()["total"] - CUT_LEN)
SCALE *= _f0
Z_AMP *= _f0
V_DESIGN *= math.sqrt(_f0)
CUT_LEN *= _f0
R_W_MIN *= _f0
R_W_MAX *= _f0
CROSSINGS = [v * _f0 for v in CROSSINGS]
PORT_R_MIN = 380.0 * _f0          # 端口处最小弯半径（原 380 m 的等价缩略值）
CUT_CROSS_MARGIN = 120.0 * _f0    # 裁剪段与自交叉的弧长余量
K_WINDOW = 900.0 * _f0            # 窗口评分里的弯道惩罚
CLEAR_MIN = 24.0                  # 与其余路带的三维净距：路宽不缩放，取绝对值


def smooth_periodic(a, k=15):
    ker = np.ones(k) / k
    return np.convolve(np.r_[a[-k:], a, a[:k]], ker, mode="same")[k:-k]


def pick_cut(cl):
    n, total, ds = cl["n"], cl["total"], cl["ds"]
    cut_n = int(round(CUT_LEN / ds))
    radius = 1.0 / np.maximum(np.abs(cl["k"]), 1e-9)
    best = None
    candidates = []
    for start in range(0, n, 10):
        end = (start + cut_n) % n
        # 端点要足够缓，便于对接
        if min(radius[start], radius[end]) < PORT_R_MIN:
            continue
        # 裁剪段里不能含自交叉（含两端各留余量）
        idx = np.arange(start, start + cut_n)
        idx_mod = idx % n
        ss = cl["s"][idx_mod]
        if any(np.min(np.abs(((CROSSINGS - s + total / 2) % total) - total / 2)) < CUT_CROSS_MARGIN for s in ss[::20]):
            continue
        # 裁剪段与其余路带的最近距离：越大越干净（排除裁剪段两侧相邻的路，避免误判）
        probe = idx_mod[::10]
        mask = np.ones(n, dtype=bool)
        near = (np.arange(start - 60, start + cut_n + 60)) % n
        mask[near] = False
        other = cl["pts"][mask]
        d = np.linalg.norm(cl["pts"][probe][:, None, :] - other[None, :, :], axis=2).min()
        if d < CLEAR_MIN:                  # 22 m 桥面 + 余量，再窄就是两条路贴在一起
            continue
        mean_k = float(np.mean(np.abs(cl["k"][idx_mod])))
        # 端口尽量靠外圈：离布局中心越远，将来主赛道越好接
        mid_pt = cl["pts"][(start + cut_n // 2) % n]
        radial = float(np.linalg.norm(mid_pt[:2] - cl["pts"][:, :2].mean(axis=0)))
        score = radial + 0.5 * d - K_WINDOW * mean_k
        candidates.append((score, start, end, d, mean_k, radial))
        if best is None or score > best[0]:
            best = (score, start, end, d, mean_k)
    return best, cut_n, sorted(candidates, reverse=True)[:6]


def clear_width(radius):
    x = 1.0 / np.maximum(radius, 1e-6)
    t = np.clip((1.0 / R_W_MIN - x) / (1.0 / R_W_MIN - 1.0 / R_W_MAX), 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return W_MIN + (W_MAX - W_MIN) * t


def port_spec(cl, i, name, role):
    pts, t1, u0, r0 = cl["pts"], cl["t"], cl["u0"], cl["r0"]
    k = float(cl["k"][i])
    bank_deg = min(math.degrees(math.atan(abs(k) * V_DESIGN ** 2 / G)), BANK_MAX_DEG)
    alpha = -math.copysign(math.radians(bank_deg), k)
    r = r0[i] * math.cos(alpha) - u0[i] * math.sin(alpha)
    u = u0[i] * math.cos(alpha) + r0[i] * math.sin(alpha)
    radius = 1.0 / max(abs(k), 1e-9)
    cw = float(clear_width(np.array([radius]))[0])
    grade = float(t1[i, 2] / max(math.hypot(t1[i, 0], t1[i, 1]), 1e-6) * 100.0)
    return {
        "name": name,
        "role": role,
        "position_m": [round(float(v), 3) for v in pts[i]],
        "tangent": [round(float(v), 6) for v in t1[i]],
        "up": [round(float(v), 6) for v in u],
        "right": [round(float(v), 6) for v in r],
        "grade_pct": round(grade, 2),
        "bank_deg": round(bank_deg, 2),
        "elevation_m": round(float(pts[i, 2]), 3),
        "curvature_radius_m": round(radius, 1),
        "curvature_sign": "left" if k > 0 else "right",
        "clear_width_m": round(cw, 2),
        "shoulder_m": SHOULDER,
        "deck_width_m": round(cw + 2 * SHOULDER, 2),
        "barrier_height_m": BARRIER_H,
    }


def main():
    cl = build_closed()
    n, total, ds = cl["n"], cl["total"], cl["ds"]
    (score, start, end, clearance, mean_k), cut_n, top = pick_cut(cl)
    print(f"[cut] s={start * ds:.0f}..{end * ds:.0f} (arc {cut_n * ds:.0f} m) "
          f"clearance_to_rest={clearance:.1f} m meanR={1 / max(mean_k, 1e-9):.0f} m")
    for sc, st, en, d, mk, rad in top:
        print(f"       cand s={st * ds:.0f} clearance={d:.1f} meanR={1 / max(mk, 1e-9):.0f} radial={rad:.0f}")

    order = (np.arange(start, start + n)) % n          # 从裁剪起点绕一圈
    open_idx = order[cut_n:]                            # 去掉裁剪段，剩下的为开口段
    P = cl["pts"][open_idx]
    T = cl["t"][open_idx]
    s_open = np.arange(len(P)) * ds
    length = len(P) * ds

    # 平面曲率（开放段，非周期差分）
    d1 = np.gradient(P, ds, axis=0)
    d2 = np.gradient(d1, ds, axis=0)
    kappa = np.linalg.norm(np.cross(d1, d2), axis=1) / np.maximum(np.linalg.norm(d1, axis=1) ** 3, 1e-12)
    radius = 1.0 / np.maximum(kappa, 1e-9)
    grade = d1[:, 2] / np.maximum(np.hypot(d1[:, 0], d1[:, 1]), 1e-9)

    # 端口：入口 = 裁剪末端（open_idx[0]），出口 = 裁剪起点（open_idx[-1] 之后）
    iA = open_idx[0]
    iB = (open_idx[-1] + 1) % n
    port_a = port_spec(cl, iA, "PORT_A", "entry")
    port_b = port_spec(cl, iB, "PORT_B", "exit")
    # 接口方向：tangent = 行车方向；outward = 指向开口外侧（对接段离开端口的方向）
    for p in (port_a, port_b):
        t = np.array(p["tangent"])
        p["outward"] = [round(float(v), 6) for v in (t if p["role"] == "exit" else -t)]

    crossings = []
    for c in CJ["crossings"]:
        a = (c["s_low_m"] * _f0 - iA * ds) % total
        b = (c["s_high_m"] * _f0 - iA * ds) % total
        if a < length and b < length:
            crossings.append({"s_a_m": round(a, 0), "s_b_m": round(b, 0),
                              "clearance_m": round(c["clearance_m"] * _f0, 1)})

    out = {
        "format": "track-centerline-open/1",
        "design": {
            "plan_scale_m": round(SCALE, 3),
            "z_amplitude_m": round(Z_AMP, 3),
            "height_harmonics": [A1, P1, A2, P2, A3, P3],
            "target_length_m": TARGET_LEN,
            "length_scale_factor": round(_f0, 5),
            "v_design_m_s": V_DESIGN,
            "bank_max_deg": BANK_MAX_DEG,
            "clear_width_typical_m": W_MIN,
            "clear_width_straight_m": W_MAX,
            "width_radius_range_m": [R_W_MIN, R_W_MAX],
            "shoulder_m": SHOULDER,
            "barrier_height_m": BARRIER_H,
            "rail_width_m": 0.28,
            "deck_thickness_m": 1.2,
            "body_width_rule": "deck_width - 4.0 m",
            "body_depth_m": 5.0,
        },
        "segment": {
            "length_m": round(length, 1),
            "removed_arc_m": round(cut_n * ds, 1),
            "start_s_m": round(float(iA * ds), 1),
            "sample_count": len(P),
            "ds_m": round(ds, 3),
        },
        "metrics": {
            "min_radius_m": round(float(radius.min()), 1),
            "max_grade_pct": round(float(np.abs(grade).max() * 100), 2),
            "height_range_m": [round(float(P[:, 2].min()), 1), round(float(P[:, 2].max()), 1)],
            "bbox_m": [round(float(P[:, k].max() - P[:, k].min()), 1) for k in range(3)],
            "width_range_m": [round(float(clear_width(radius).min()), 2),
                              round(float(clear_width(radius).max()), 2)],
            "crossings": crossings,
        },
        "ports": [port_a, port_b],
    }

    with open(os.path.join(HERE, "centerline_open.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=2)

    # 四联图
    fig = plt.figure(figsize=(15, 9.5))
    ax1 = fig.add_subplot(2, 2, 1)
    ax2 = fig.add_subplot(2, 2, 2)
    ax3 = fig.add_subplot(2, 2, 3)
    ax4 = fig.add_subplot(2, 2, 4)

    sc = ax1.scatter(P[:, 0], P[:, 1], c=P[:, 2], s=3, cmap="viridis")
    for p, col in ((port_a, "#d62728"), (port_b, "#1f77b4")):
        ax1.scatter([p["position_m"][0]], [p["position_m"][1]], s=90, c=col, marker="s", zorder=5)
        ax1.annotate(p["name"], (p["position_m"][0], p["position_m"][1]),
                     textcoords="offset points", xytext=(8, 6), color=col, fontsize=9)
    ax1.set_aspect("equal")
    ax1.set_title("平面 · 开口段（方块=接入口）")
    ax1.set_xlabel("X (m)")
    ax1.set_ylabel("Y (m)")
    plt.colorbar(sc, ax=ax1, shrink=0.75, label="Z (m)")

    ax2.plot(s_open, P[:, 2], lw=1.1, color="#1f77b4")
    ax2.set_xlabel("弧长 s (m)")
    ax2.set_ylabel("高度 Z (m)")
    ax2.set_title("高程剖面")
    ax2b = ax2.twinx()
    ax2b.plot(s_open, grade * 100.0, lw=0.8, color="#d62728", alpha=0.6)
    ax2b.set_ylabel("纵坡 (%)", color="#d62728")
    ax2b.tick_params(axis="y", colors="#d62728")
    ax2.grid(alpha=0.25)

    ax3.plot(s_open, clear_width(radius), lw=1.0, color="#2ca02c")
    ax3.axhline(W_MIN, color="k", ls="--", lw=1)
    ax3.axhline(W_MAX, color="k", ls=":", lw=1)
    ax3.set_ylim(14, 22)
    ax3.set_xlabel("弧长 s (m)")
    ax3.set_ylabel("净宽 (m)")
    ax3.set_title("变宽：弯道 16 m / 大直道 20 m")
    ax3.grid(alpha=0.25)

    ax4.semilogy(s_open, radius, lw=0.9, color="#9467bd")
    ax4.set_xlabel("弧长 s (m)")
    ax4.set_ylabel("弯半径 (m, 对数)")
    ax4.set_title("弯半径")
    ax4.grid(alpha=0.25, which="both")

    fig.suptitle(
        f"开放段中心线 v0.2 · 长 {length:.0f} m · 最小半径 {radius.min():.0f} m · "
        f"最大纵坡 {np.abs(grade).max() * 100:.1f}% · 开口 {cut_n * ds:.0f} m · 缩放 {_f0:.3f}",
        fontsize=11,
    )
    fig.tight_layout(rect=[0, 0, 1, 0.94])
    fig.savefig(os.path.join(HERE, "centerline_open.png"), dpi=150)
    plt.close(fig)

    print(json.dumps({"ports": out["ports"], "metrics": out["metrics"],
                      "segment": out["segment"]}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
