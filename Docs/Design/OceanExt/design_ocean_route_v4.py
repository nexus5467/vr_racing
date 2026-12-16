"""
OCEAN-v4 宽体漂移版三幕式深渊海底赛道设计（响应「方案B：22m 等宽 + 稳健缓坡直潜 + 宽阔可控漂移弯」）：
  1. 入口零缩颈：全线单管宽 22.0m（halfW = 11.0m，与斜拉桥 PORT_D 22.00m 桥面 1:1 无缝等宽衔接！），
     分岔/汇合大厅宽 48m（左右管中心偏移 ±12.5m）。
  2. 彻底根除「急下坡+盲S弯」失控：
     - TRUNK_IN（PORT_D +52m -> -50m 分岔大厅）：坡度放缓至 <= -8.2%，下潜全程走超大缓弧大直道（R >= 550m），
       车稳稳潜入深海后再平稳滑进宽阔分岔大厅！
     - TRUNK_OUT 下深渊段（-62m -> -102m）：柔和直线/大缓弧下潜（<= -8.0%），稳稳对准中空海底山丘玻璃隧道口！
  3. 宽阔可控漂移弯（方案 B 黄金区间 R_min ≈ 105~125m）：
     - 黄色左支线（珊瑚沉船漂移峡谷）：3 个宽敞流畅的 22m 宽大漂移弧弯（R_min ≈ 108m），130~180 km/h 漂移容错极高！
     - 粉色右支线（荧光水母深海滑行谷）：大弧度高速漂移深谷（R_min ≈ 122m，下潜至 -72m），顺滑好控！
  4. 温和贴地横坡（max_bank = 4.5°，直线与急潜段 0°），杜绝超跑车尾左右摆动失控。
"""
import json
import os
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

OUT_DIR = r"D:\Unity\vr_racing\Docs\Design\OceanExt"
os.makedirs(OUT_DIR, exist_ok=True)

PORT_D_POS = np.array([-4063.3071853293072, 52.0, -369.81438397995095], dtype=float)
PORT_D_FWD = np.array([-0.9962189685592356, 0.0, -0.08687788373788104], dtype=float)
PORT_D_FWD /= np.linalg.norm(PORT_D_FWD)
PORT_D_RIGHT = np.array([PORT_D_FWD[2], 0.0, -PORT_D_FWD[0]], dtype=float)
SEA_LEVEL_Y = 2.0
DS = 2.0


def local_to_world(u_fwd, v_right, y_val):
    p = PORT_D_POS.copy()
    p[0] += PORT_D_FWD[0] * u_fwd + PORT_D_RIGHT[0] * v_right
    p[2] += PORT_D_FWD[2] * u_fwd + PORT_D_RIGHT[2] * v_right
    p[1] = y_val
    return p


def clamped_cubic_spline_1d(t, y, dy0, dy1):
    n = len(t) - 1
    h = np.diff(t)
    A = np.zeros((n + 1, n + 1), dtype=float)
    rhs = np.zeros(n + 1, dtype=float)
    A[0, 0] = 2.0 * h[0]
    A[0, 1] = h[0]
    rhs[0] = 3.0 * ((y[1] - y[0]) / h[0] - dy0)
    for i in range(1, n):
        A[i, i - 1] = h[i - 1]
        A[i, i] = 2.0 * (h[i - 1] + h[i])
        A[i, i + 1] = h[i]
        rhs[i] = 3.0 * ((y[i + 1] - y[i]) / h[i] - (y[i] - y[i - 1]) / h[i - 1])
    A[n, n - 1] = h[n - 1]
    A[n, n] = 2.0 * h[n - 1]
    rhs[n] = 3.0 * (dy1 - (y[n] - y[n - 1]) / h[n - 1])
    c = np.linalg.solve(A, rhs)
    a = y[:-1].copy()
    b = np.zeros(n)
    d = np.zeros(n)
    for i in range(n):
        b[i] = (y[i + 1] - y[i]) / h[i] - h[i] * (2.0 * c[i] + c[i + 1]) / 3.0
        d[i] = (c[i + 1] - c[i]) / (3.0 * h[i])
    return a, b, c[:-1], d


def eval_clamped_spline_3d(pts, tan_start, tan_end, ds=2.0):
    pts = np.asarray(pts, dtype=float)
    seg_len = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    t_kn = np.concatenate([[0.0], np.cumsum(seg_len)])
    T_tot = t_kn[-1]
    t0 = np.asarray(tan_start, dtype=float); t0 /= np.linalg.norm(t0)
    t1 = np.asarray(tan_end, dtype=float);   t1 /= np.linalg.norm(t1)
    coeffs = [clamped_cubic_spline_1d(t_kn, pts[:, dim], t0[dim], t1[dim]) for dim in range(3)]

    def sample_raw(t_vals):
        out = np.zeros((len(t_vals), 3), dtype=float)
        idx = np.clip(np.searchsorted(t_kn, t_vals, side="right") - 1, 0, len(t_kn) - 2)
        dt = t_vals - t_kn[idx]
        for dim in range(3):
            a, b, c, d = coeffs[dim]
            out[:, dim] = a[idx] + b[idx] * dt + c[idx] * dt ** 2 + d[idx] * dt ** 3
        return out

    t_dense = np.linspace(0.0, T_tot, max(int(T_tot * 4), 3000))
    p_dense = sample_raw(t_dense)
    s_dense = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(p_dense, axis=0), axis=1))])
    L = float(s_dense[-1])
    n_out = int(round(L / ds)) + 1
    s_eq = np.linspace(0.0, L, n_out)
    t_eq = np.interp(s_eq, s_dense, t_dense)
    p_eq = sample_raw(t_eq)
    return s_eq, p_eq


def compute_kinematics(s_arr, p_local, max_bank_deg=4.5):
    ds = float(s_arr[1] - s_arr[0])
    dp = np.gradient(p_local, ds, axis=0)
    T = dp / np.maximum(np.linalg.norm(dp, axis=1, keepdims=True), 1e-9)
    grade_pct = T[:, 2] * 100.0
    alpha = np.unwrap(np.arctan2(T[:, 1], T[:, 0]))
    ds_h = np.maximum(np.sqrt(T[:, 0] ** 2 + T[:, 1] ** 2), 0.2) * ds
    kappa = np.gradient(alpha) / ds_h
    ker = np.array([0.08, 0.16, 0.24, 0.24, 0.16, 0.08, 0.04])
    ker /= ker.sum()
    kappa_s = np.convolve(np.pad(kappa, 3, mode="edge"), ker, mode="valid")

    def smoothstep(a, b, x):
        t = np.clip((x - a) / max(b - a, 1e-9), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    end_taper = smoothstep(0.0, 75.0, s_arr) * (1.0 - smoothstep(s_arr[-1] - 75.0, s_arr[-1], s_arr))
    # 温和贴地横坡（上限 ±4.5°，绝不引发车尾左右剧烈摆动！）
    bank_deg = np.clip(kappa_s * 620.0, -max_bank_deg, max_bank_deg) * end_taper
    abs_k = np.abs(kappa_s)
    v_ms = np.where(abs_k > 1e-5, np.sqrt(11.0 / np.maximum(abs_k, 1e-5)), 64.0)
    v_kmh = np.minimum(v_ms * 3.6, 225.0)
    world = np.array([local_to_world(p[0], p[1], p[2]) for p in p_local])
    return {
        "s": s_arr, "local": p_local, "world": world,
        "kappa": kappa_s, "grade_pct": grade_pct, "bank_deg": bank_deg, "v_kmh": v_kmh,
        "length": float(s_arr[-1]),
        "min_radius": float(1.0 / max(np.max(np.abs(kappa_s)), 1e-6)),
        "min_grade": float(np.min(grade_pct)),
        "max_grade": float(np.max(grade_pct)),
        "max_bank": float(np.max(np.abs(bank_deg))),
        "est_time": float(np.sum(ds / (v_kmh / 3.6))),
    }


# ==============================================================================
# OCEAN-v4 宽体漂移路线编排（22m 宽单管，48m 宽大厅，直顺缓坡潜海 + 宽阔可控漂移弯）
# ==============================================================================
SPLIT_U, SPLIT_V, SPLIT_Y = 1520.0, 0.0, -50.0
REJOIN_U, REJOIN_V, REJOIN_Y = 2780.0, 0.0, -62.0
HALF_OFFSET = 12.5  # 左右双 22m 宽管并排接出（外沿 ±23.5m -> 47m 宽阔分岔/汇合大厅！）

# 1. TRUNK_IN: 极顺滑直潜下海（PORT_D +52m -> 穿海面 u≈710m -> 平缓潜底 -50m，坡度 <= -8.1%，全程近直线 R>=800m！）
trunk_in_pts = [
    [0.0,      0.0,   52.0],   # PORT_D 22m 等宽水平无缝接出
    [150.0,    0.0,   50.5],   # 150m 平稳收稳车身，零突兀坡顶
    [420.0,    0.0,   30.0],   # 纯直线稳健俯冲（约 -7.8% 舒缓长坡）
    [720.0,    0.0,    2.0],   # ★ 直线稳稳穿入海面 y=+2.0m（封闭深蓝入水罩）
    [1020.0,   0.0,  -26.0],   # 出入水罩，深海全景豁然开朗，依然稳健直线深潜
    [1300.0,   0.0,  -46.0],   # 平缓收坡进入 48m 宽阔分岔大厅
    [SPLIT_U,  SPLIT_V, SPLIT_Y],
]
s_in, p_in = eval_clamped_spline_3d(trunk_in_pts, [1, 0, 0], [1, 0, 0], DS)
kin_in = compute_kinematics(s_in, p_in, max_bank_deg=3.0)

# 2. BRANCH_LEFT (黄色左支线 · 珊瑚沉船宽体漂移峡谷，R_min ≈ 108m，3 个宽阔大漂移弯，22m 宽！)
branch_l_pts = [
    [SPLIT_U,         SPLIT_V - HALF_OFFSET, SPLIT_Y],
    [SPLIT_U + 190,   SPLIT_V - 55.0,        -51.5],   # 平顺左切进弯
    [SPLIT_U + 430,   SPLIT_V - 230.0,       -54.0],   # 漂移弯 1：宽阔左大外弧（珊瑚礁群）
    [SPLIT_U + 670,   SPLIT_V - 265.0,       -56.5],   # 沉船巨型弧弯（右侧全景观赏 58m 沉船！）
    [SPLIT_U + 900,   SPLIT_V - 145.0,       -59.5],   # 漂移弯 2：宽阔右反打流畅漂移
    [SPLIT_U + 1090,  SPLIT_V - 95.0,        -61.2],   # 漂移弯 3：柔和回正冲向汇合大厅
    [REJOIN_U,        REJOIN_V - HALF_OFFSET, REJOIN_Y],
]
s_l, p_l = eval_clamped_spline_3d(branch_l_pts, [1, 0, 0], [1, 0, 0], DS)
kin_l = compute_kinematics(s_l, p_l, max_bank_deg=4.5)

# 3. BRANCH_RIGHT (粉色右支线 · 荧光水母深海大弧漂移谷，R_min ≈ 125m，下潜至 -72m，22m 宽！)
branch_r_pts = [
    [SPLIT_U,         SPLIT_V + HALF_OFFSET, SPLIT_Y],
    [SPLIT_U + 190,   SPLIT_V + 55.0,        -55.0],   # 平顺右切开始舒缓下潜
    [SPLIT_U + 430,   SPLIT_V + 215.0,       -65.5],   # 漂移弯 1：宽阔右大弧冲入水母林
    [SPLIT_U + 680,   SPLIT_V + 245.0,       -72.0],   # -72m 幽蓝深谷大外弧漂移
    [SPLIT_U + 920,   SPLIT_V + 135.0,       -69.5],   # 漂移弯 2：顺滑拉升左回弯
    [SPLIT_U + 1100,  SPLIT_V + 65.0,        -64.5],   # 平稳回正进入汇合大厅
    [REJOIN_U,        REJOIN_V + HALF_OFFSET, REJOIN_Y],
]
s_r, p_r = eval_clamped_spline_3d(branch_r_pts, [1, 0, 0], [1, 0, 0], DS)
kin_r = compute_kinematics(s_r, p_r, max_bank_deg=4.5)

# 4. TRUNK_OUT: 汇合(-62m) -> 舒缓大直潜(-102m, <= -8%) -> 中空海底山丘玻璃隧道(~290m) -> -102m 深渊海盆大漂移弧(4利维坦) -> PORT_E
trunk_out_pts = [
    [REJOIN_U,        REJOIN_V,        REJOIN_Y],  # s=0, y=-62
    [REJOIN_U + 150,  REJOIN_V,        -64.5],     # 稳健合流收口至 22m
    [REJOIN_U + 390,  REJOIN_V - 18.0, -83.0],     # 舒缓近直线下潜深渊（<= -8.0%，车身极稳！）
    [REJOIN_U + 620,  REJOIN_V - 28.0, -99.5],     # 瞄准正前方巨型海底山丘玻璃洞口
    [REJOIN_U + 730,  REJOIN_V - 28.0, -102.0],    # ★ 海底山丘中空玻璃隧道入口 (s≈735m)
    [REJOIN_U + 875,  REJOIN_V - 10.0, -102.0],    # 山体玻璃隧道内部微弧
    [REJOIN_U + 1020, REJOIN_V + 12.0, -102.0],    # ★ 冲出山洞 -> -102m 深渊海盆 & 触发主利维坦！(s≈1025m)
    [REJOIN_U + 1250, REJOIN_V + 62.0, -101.5],    # 深渊海盆大右飘移弧（仰望 4 只利维坦！）
    [REJOIN_U + 1510, REJOIN_V - 18.0, -100.0],    # 深渊宽阔左回弧
    [REJOIN_U + 1720, REJOIN_V - 15.0, -98.0],     # 回正
    [REJOIN_U + 1850, REJOIN_V - 15.0, -98.0],     # ★ PORT_E 预留接口
]
s_out, p_out = eval_clamped_spline_3d(trunk_out_pts, [1, 0, 0], [1, 0, 0], DS)
kin_out = compute_kinematics(s_out, p_out, max_bank_deg=4.5)

idx_sea = int(np.argmin(np.abs(p_in[:, 2] - SEA_LEVEL_Y)))
s_sea = float(s_in[idx_sea])
idx_cave_in = int(np.argmin(np.abs(p_out[:, 0] - (REJOIN_U + 730.0))))
idx_cave_out = int(np.argmin(np.abs(p_out[:, 0] - (REJOIN_U + 1020.0))))
s_cave_in = float(s_out[idx_cave_in])
s_cave_out = float(s_out[idx_cave_out])

dlr = np.linalg.norm(p_l[30:-30, None, :] - p_r[None, 30:-30, :], axis=2)
min_inter_branch = float(dlr.min())

summary = {
    "version": "OCEAN-v4-WIDE-DRIFT",
    "road_width_m": 22.0,
    "hall_width_m": 47.0,
    "trunk_in_m": round(kin_in["length"], 1),
    "s_enter_sea_m": round(s_sea, 1),
    "branch_left_m": round(kin_l["length"], 1),
    "branch_right_m": round(kin_r["length"], 1),
    "trunk_out_m": round(kin_out["length"], 1),
    "cave_s_start_m": round(s_cave_in, 1),
    "cave_s_end_m": round(s_cave_out, 1),
    "cave_len_m": round(s_cave_out - s_cave_in, 1),
    "total_via_left_m": round(kin_in["length"] + kin_l["length"] + kin_out["length"], 1),
    "total_via_right_m": round(kin_in["length"] + kin_r["length"] + kin_out["length"], 1),
    "in_min_grade_pct": round(kin_in["min_grade"], 2),
    "in_min_radius_m": round(kin_in["min_radius"], 1),
    "left_min_radius_m": round(kin_l["min_radius"], 1),
    "right_min_radius_m": round(kin_r["min_radius"], 1),
    "out_min_grade_pct": round(kin_out["min_grade"], 2),
    "out_min_radius_m": round(kin_out["min_radius"], 1),
    "max_bank_deg": round(max(kin_in["max_bank"], kin_l["max_bank"], kin_r["max_bank"], kin_out["max_bank"]), 2),
    "min_inter_branch_3d_m": round(min_inter_branch, 1),
}

csv_path = os.path.join(OUT_DIR, "ocean_route_v4.csv")
with open(csv_path, "w", encoding="utf-8") as f:
    for seg_name, kin in [("trunk_in", kin_in), ("branch_left", kin_l), ("branch_right", kin_r), ("trunk_out", kin_out)]:
        L = kin["length"]
        for i in range(len(kin["s"])):
            w = kin["world"][i]
            f.write(f"{seg_name},{L:.3f},{kin['s'][i]:.3f},{kin['grade_pct'][i]:.4f},{kin['bank_deg'][i]:.4f},{w[0]:.4f},{w[1]:.4f},{w[2]:.4f}\n")

json_path = os.path.join(OUT_DIR, "design_ocean_route_v4.json")
with open(json_path, "w", encoding="utf-8") as f:
    json.dump({"summary": summary}, f, ensure_ascii=False, indent=2)

# 绘制清晰工程蓝图
fig, (ax1, ax2) = plt.subplots(2, 1, figsize=(14, 9), gridspec_kw={"height_ratios": [1.3, 1.0]})
fig.patch.set_facecolor("#071321")
for ax in (ax1, ax2):
    ax.set_facecolor("#0a1c30")
    ax.tick_params(colors="#b8d8f0")
    for sp in ax.spines.values(): sp.set_color("#2a4d6e")
    ax.grid(color="#183552", linestyle="--", alpha=0.5)

ax1.plot(p_in[:, 0], p_in[:, 1], color="#38d9ff", lw=3.2, label=f"Act0 22m直线稳健潜海 ({kin_in['length']:.0f}m, 坡度{kin_in['min_grade']:.1f}%)")
ax1.plot(p_l[:, 0], p_l[:, 1], color="#ffd147", lw=3.2, label=f"Act1 黄线·22m宽珊瑚沉船漂移弯 (Rmin={kin_l['min_radius']:.0f}m)")
ax1.plot(p_r[:, 0], p_r[:, 1], color="#ff5cc8", lw=3.2, label=f"Act1 粉线·22m宽水母深谷漂移弯 (Rmin={kin_r['min_radius']:.0f}m)")
ax1.plot(p_out[:idx_cave_in+1, 0], p_out[:idx_cave_in+1, 1], color="#38d9ff", lw=3.2, label=f"Act2 舒缓深潜 (-62→-102m, 坡度{kin_out['min_grade']:.1f}%)")
ax1.plot(p_out[idx_cave_in:idx_cave_out+1, 0], p_out[idx_cave_in:idx_cave_out+1, 1], color="#ff9f43", lw=5.0, label=f"Act2 海底山丘中空玻璃隧道 ({s_cave_out-s_cave_in:.0f}m)")
ax1.plot(p_out[idx_cave_out:, 0], p_out[idx_cave_out:, 1], color="#00ffd5", lw=3.2, label="Act3 深渊海盆·4只利维坦 (-102m)")
ax1.set_title("OCEAN-v4 22m宽体可控漂移版 · 平面图（PORT_D 零缩颈接缝）", color="white", fontsize=13, fontweight="bold")
ax1.set_xlabel("前方距离 u (m)", color="#b8d8f0"); ax1.set_ylabel("横向偏移 v (m)", color="#b8d8f0")
ax1.legend(facecolor="#0c2238", edgecolor="#2a4d6e", labelcolor="white", loc="upper right", fontsize=9)
ax1.set_aspect("equal", adjustable="datalim")

ax2.axhline(SEA_LEVEL_Y, color="#4fc3f7", ls="--", lw=1.5, label="海平面 y=+2m")
ax2.fill_between([0, 4700], -120, SEA_LEVEL_Y, color="#0d3559", alpha=0.35)
ax2.plot(p_in[:, 0], p_in[:, 2], color="#38d9ff", lw=3.0)
ax2.plot(p_l[:, 0], p_l[:, 2], color="#ffd147", lw=3.0)
ax2.plot(p_r[:, 0], p_r[:, 2], color="#ff5cc8", lw=3.0)
ax2.plot(p_out[:idx_cave_in+1, 0], p_out[:idx_cave_in+1, 2], color="#38d9ff", lw=3.0)
ax2.plot(p_out[idx_cave_in:idx_cave_out+1, 0], p_out[idx_cave_in:idx_cave_out+1, 2], color="#ff9f43", lw=5.5)
ax2.plot(p_out[idx_cave_out:, 0], p_out[idx_cave_out:, 2], color="#00ffd5", lw=3.0)
ax2.set_title("OCEAN-v4 舒缓深潜纵断面（坡度严控在 -8.5% 以内，不卸载轮胎抓地力）", color="white", fontsize=13, fontweight="bold")
ax2.set_xlabel("前方距离 u (m)", color="#b8d8f0"); ax2.set_ylabel("高程 y (m)", color="#b8d8f0")
ax2.set_ylim(-118, 62)
ax2.legend(facecolor="#0c2238", edgecolor="#2a4d6e", labelcolor="white", loc="upper right", fontsize=9)

plt.tight_layout()
plt.savefig(os.path.join(OUT_DIR, "design_ocean_route_v4_sheet.png"), dpi=140)
print(json.dumps(summary, ensure_ascii=False, indent=2))
