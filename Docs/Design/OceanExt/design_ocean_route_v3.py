"""
OCEAN-v3 三幕式深海生态球赛道设计：
  - Act 0 (TRUNK_IN): PORT_D (+52m) -> 封闭入水罩 (y=+2m) -> 深潜至 -50m 分岔大厅 (彻底远离海面、杜绝水上穿帮)
  - Act 1 (双中层深海岔路，无利维坦):
      * 左/黄线 (BRANCH_LEFT): -50m ~ -62m 珊瑚礁谷 + 巨型沉船遗迹 + 锤头鲨/海龟/热带鱼群
      * 右/粉线 (BRANCH_RIGHT): -50m ~ -72m 幽蓝荧光水母海沟 + 深海裂谷
  - Act 2 & 3 (TRUNK_OUT, ~1580m):
      * 汇合大厅 (-62m) -> 俯冲深渊 (-102m)
      * 穿越海底巨型山丘岩洞 (Seamount Rock Cave, 长 ~270m, 全天然暗黑海底岩洞)
      * 冲出山洞进入 -102m 深渊海盆 -> 精准触发【月蚀利维坦压轴登场】低空掠过玻璃穹顶！
      * 末段大弧线观赏深渊后平稳接至 PORT_E 预留接口。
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

    t_dense = np.linspace(0.0, T_tot, max(int(T_tot * 4), 2500))
    p_dense = sample_raw(t_dense)
    s_dense = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(p_dense, axis=0), axis=1))])
    L = float(s_dense[-1])
    n_out = int(round(L / ds)) + 1
    s_eq = np.linspace(0.0, L, n_out)
    t_eq = np.interp(s_eq, s_dense, t_dense)
    p_eq = sample_raw(t_eq)
    return s_eq, p_eq


def compute_kinematics(s_arr, p_local):
    ds = float(s_arr[1] - s_arr[0])
    dp = np.gradient(p_local, ds, axis=0)
    T = dp / np.maximum(np.linalg.norm(dp, axis=1, keepdims=True), 1e-9)
    grade_pct = T[:, 2] * 100.0
    alpha = np.unwrap(np.arctan2(T[:, 1], T[:, 0]))
    ds_h = np.maximum(np.sqrt(T[:, 0] ** 2 + T[:, 1] ** 2), 0.2) * ds
    kappa = np.gradient(alpha) / ds_h
    ker = np.array([0.1, 0.2, 0.4, 0.2, 0.1])
    kappa_s = np.convolve(np.pad(kappa, 2, mode="edge"), ker, mode="valid")

    def smoothstep(a, b, x):
        t = np.clip((x - a) / max(b - a, 1e-9), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    end_taper = smoothstep(0.0, 55.0, s_arr) * (1.0 - smoothstep(s_arr[-1] - 55.0, s_arr[-1], s_arr))
    bank_deg = np.clip(kappa_s * 950.0, -8.5, 8.5) * end_taper
    abs_k = np.abs(kappa_s)
    v_ms = np.where(abs_k > 1e-5, np.sqrt(10.0 / np.maximum(abs_k, 1e-5)), 62.0)
    v_kmh = np.minimum(v_ms * 3.6, 220.0)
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
# OCEAN-v3 航路点编排
# ==============================================================================
SPLIT_U, SPLIT_V, SPLIT_Y = 1320.0, 20.0, -50.0
REJOIN_U, REJOIN_V, REJOIN_Y = 2440.0, 35.0, -62.0
HALF_OFFSET = 9.5

# 1. TRUNK_IN: PORT_D (+52m) -> 穿海面 (u≈560, y=2m) -> 持续深潜至 -50m 分岔大厅
trunk_in_pts = [
    [0.0,     0.0,   52.0],
    [110.0,   0.0,   50.0],
    [280.0, -28.0,   32.0],
    [440.0, -14.0,   14.0],
    [565.0,  12.0,    2.0],   # ★ 海面入水口 y=2m
    [720.0,  40.0,  -14.5],   # 封闭深蓝入水罩出口，潜入中层深海
    [910.0, -18.0,  -31.5],   # 深潜 S 弯热身
    [1120.0, 12.0,  -45.5],   # 平缓收坡进分岔大厅
    [SPLIT_U, SPLIT_V, SPLIT_Y],
]
s_in, p_in = eval_clamped_spline_3d(trunk_in_pts, [1, 0, 0], [1, 0, 0], DS)
kin_in = compute_kinematics(s_in, p_in)

# 2. BRANCH_LEFT (黄色珊瑚礁谷 + 古沉船，-50m ~ -62m，无利维坦)
branch_l_pts = [
    [SPLIT_U,        SPLIT_V - HALF_OFFSET, SPLIT_Y],
    [SPLIT_U + 150,  SPLIT_V - 48.0,        -51.5],
    [SPLIT_U + 335,  SPLIT_V - 205.0,       -53.0],
    [SPLIT_U + 540,  SPLIT_V - 240.0,       -56.0],  # 沉船大外弧
    [SPLIT_U + 730,  SPLIT_V - 145.0,       -59.0],
    [SPLIT_U + 920,  SPLIT_V - 185.0,       -61.0],
    [REJOIN_U,       REJOIN_V - HALF_OFFSET, REJOIN_Y],
]
s_l, p_l = eval_clamped_spline_3d(branch_l_pts, [1, 0, 0], [1, 0, 0], DS)
kin_l = compute_kinematics(s_l, p_l)

# 3. BRANCH_RIGHT (粉色幽蓝荧光水母海沟，-50m ~ -72m，无利维坦)
branch_r_pts = [
    [SPLIT_U,        SPLIT_V + HALF_OFFSET, SPLIT_Y],
    [SPLIT_U + 145,  SPLIT_V + 46.0,        -54.5],
    [SPLIT_U + 330,  SPLIT_V + 185.0,       -64.5],
    [SPLIT_U + 540,  SPLIT_V + 228.0,       -72.0],  # 水母深谷最低点
    [SPLIT_U + 740,  SPLIT_V + 140.0,       -70.5],
    [SPLIT_U + 935,  SPLIT_V + 110.0,       -65.5],
    [REJOIN_U,       REJOIN_V + HALF_OFFSET, REJOIN_Y],
]
s_r, p_r = eval_clamped_spline_3d(branch_r_pts, [1, 0, 0], [1, 0, 0], DS)
kin_r = compute_kinematics(s_r, p_r)

# 4. TRUNK_OUT: 汇合(-62m) -> 深潜俯冲(-102m) -> 穿越海底山丘暗黑岩洞(~270m) -> 深渊海盆(利维坦触发压轴) -> PORT_E
trunk_out_pts = [
    [REJOIN_U,        REJOIN_V,        REJOIN_Y],  # s=0, y=-62
    [REJOIN_U + 125,  REJOIN_V,        -64.5],     # 合流收口
    [REJOIN_U + 300,  REJOIN_V - 42.0, -80.5],     # 深渊急潜
    [REJOIN_U + 460,  REJOIN_V - 75.0, -95.5],     # 冲向巨大海底山丘洞口
    [REJOIN_U + 585,  REJOIN_V - 72.0, -101.5],    # ★ 海底山丘暗黑岩洞入口 (s≈595m)
    [REJOIN_U + 725,  REJOIN_V - 34.0, -102.0],    # 岩洞内部弯道
    [REJOIN_U + 865,  REJOIN_V + 6.0,  -102.0],    # ★ 岩洞出口 -> 冲出进入深渊海盆 & 触发利维坦！(s≈885m)
    [REJOIN_U + 1065, REJOIN_V + 34.0, -101.5],    # 深渊海盆大右弧（利维坦正面低空掠顶）
    [REJOIN_U + 1290, REJOIN_V - 28.0, -100.0],    # 深渊环顾大左弧（主/副利维坦深海压迫感）
    [REJOIN_U + 1475, REJOIN_V - 22.0, -98.0],     # 平顺回正
    [REJOIN_U + 1595, REJOIN_V - 22.0, -98.0],     # ★ PORT_E 预留接口
]
s_out, p_out = eval_clamped_spline_3d(trunk_out_pts, [1, 0, 0], [1, 0, 0], DS)
kin_out = compute_kinematics(s_out, p_out)

# 计算关键节点弧长
idx_sea = int(np.argmin(np.abs(p_in[:, 2] - SEA_LEVEL_Y)))
s_sea = float(s_in[idx_sea])
idx_cave_in = int(np.argmin(np.abs(p_out[:, 0] - (REJOIN_U + 585.0))))
idx_cave_out = int(np.argmin(np.abs(p_out[:, 0] - (REJOIN_U + 865.0))))
s_cave_in = float(s_out[idx_cave_in])
s_cave_out = float(s_out[idx_cave_out])

dlr = np.linalg.norm(p_l[30:-30, None, :] - p_r[None, 30:-30, :], axis=2)
min_inter_branch = float(dlr.min())

summary = {
    "version": "OCEAN-v3-ABYSS-CAVE",
    "trunk_in_m": round(kin_in["length"], 1),
    "s_enter_sea_m": round(s_sea, 1),
    "split_y_m": SPLIT_Y,
    "branch_left_m": round(kin_l["length"], 1),
    "branch_right_m": round(kin_r["length"], 1),
    "rejoin_y_m": REJOIN_Y,
    "trunk_out_m": round(kin_out["length"], 1),
    "cave_s_start_m": round(s_cave_in, 1),
    "cave_s_end_m": round(s_cave_out, 1),
    "cave_len_m": round(s_cave_out - s_cave_in, 1),
    "abyss_min_y_m": round(float(p_out[:, 2].min()), 1),
    "total_via_left_m": round(kin_in["length"] + kin_l["length"] + kin_out["length"], 1),
    "total_via_right_m": round(kin_in["length"] + kin_r["length"] + kin_out["length"], 1),
    "est_time_left_s": round(kin_in["est_time"] + kin_l["est_time"] + kin_out["est_time"], 1),
    "est_time_right_s": round(kin_in["est_time"] + kin_r["est_time"] + kin_out["est_time"], 1),
    "in_min_grade_pct": round(kin_in["min_grade"], 2),
    "in_min_radius_m": round(kin_in["min_radius"], 1),
    "left_min_radius_m": round(kin_l["min_radius"], 1),
    "right_min_radius_m": round(kin_r["min_radius"], 1),
    "out_min_grade_pct": round(kin_out["min_grade"], 2),
    "out_min_radius_m": round(kin_out["min_radius"], 1),
    "min_inter_branch_3d_m": round(min_inter_branch, 1),
}

# 导出 CSV (与 C# 构建脚本格式完全一致: seg,L,s,grade,bank,x,y,z)
csv_path = os.path.join(OUT_DIR, "ocean_route_v3.csv")
with open(csv_path, "w", encoding="utf-8") as f:
    for seg_name, kin in [("trunk_in", kin_in), ("branch_left", kin_l), ("branch_right", kin_r), ("trunk_out", kin_out)]:
        L = kin["length"]
        for i in range(len(kin["s"])):
            w = kin["world"][i]
            f.write(f"{seg_name},{L:.3f},{kin['s'][i]:.3f},{kin['grade_pct'][i]:.4f},{kin['bank_deg'][i]:.4f},{w[0]:.4f},{w[1]:.4f},{w[2]:.4f}\n")

json_path = os.path.join(OUT_DIR, "design_ocean_route_v3.json")
with open(json_path, "w", encoding="utf-8") as f:
    json.dump({"summary": summary}, f, ensure_ascii=False, indent=2)

# 绘制简洁工程图
fig, (ax1, ax2) = plt.subplots(2, 1, figsize=(14, 9), gridspec_kw={"height_ratios": [1.3, 1.0]})
fig.patch.set_facecolor("#071321")
for ax in (ax1, ax2):
    ax.set_facecolor("#0a1c30")
    ax.tick_params(colors="#b8d8f0")
    for sp in ax.spines.values():
        sp.set_color("#2a4d6e")
    ax.grid(color="#183552", linestyle="--", alpha=0.5)

# 俯视图 (u_fwd vs v_right)
ax1.plot(p_in[:, 0], p_in[:, 1], color="#38d9ff", lw=2.8, label=f"Act0 入水深潜 ({kin_in['length']:.0f}m)")
ax1.plot(p_l[:, 0], p_l[:, 1], color="#ffd147", lw=2.8, label=f"Act1 黄线·珊瑚沉船 ({kin_l['length']:.0f}m, -50~-62m)")
ax1.plot(p_r[:, 0], p_r[:, 1], color="#ff5cc8", lw=2.8, label=f"Act1 粉线·水母深谷 ({kin_r['length']:.0f}m, -50~-72m)")
ax1.plot(p_out[:idx_cave_in+1, 0], p_out[:idx_cave_in+1, 1], color="#38d9ff", lw=2.8, label="Act2 汇合深潜 (-62→-102m)")
ax1.plot(p_out[idx_cave_in:idx_cave_out+1, 0], p_out[idx_cave_in:idx_cave_out+1, 1], color="#ff7f32", lw=5.0, label=f"Act2 海底山丘岩洞 ({s_cave_out-s_cave_in:.0f}m)")
ax1.plot(p_out[idx_cave_out:, 0], p_out[idx_cave_out:, 1], color="#00ffd5", lw=3.0, label="Act3 深渊海盆·利维坦压轴 (-102m)")
ax1.set_title("OCEAN-v3 三幕式深海生态球赛道 · 平面图", color="white", fontsize=13, fontweight="bold")
ax1.set_xlabel("前方距离 u (m)", color="#b8d8f0")
ax1.set_ylabel("横向偏移 v (m)", color="#b8d8f0")
ax1.legend(facecolor="#0c2238", edgecolor="#2a4d6e", labelcolor="white", loc="upper right", fontsize=9)
ax1.set_aspect("equal", adjustable="datalim")

# 纵断面图 (u_fwd vs y)
ax2.axhline(SEA_LEVEL_Y, color="#4fc3f7", ls="--", lw=1.5, label="海平面 y=+2m")
ax2.fill_between([0, 4050], -120, SEA_LEVEL_Y, color="#0d3559", alpha=0.35)
ax2.plot(p_in[:, 0], p_in[:, 2], color="#38d9ff", lw=2.8)
ax2.plot(p_l[:, 0], p_l[:, 2], color="#ffd147", lw=2.8)
ax2.plot(p_r[:, 0], p_r[:, 2], color="#ff5cc8", lw=2.8)
ax2.plot(p_out[:idx_cave_in+1, 0], p_out[:idx_cave_in+1, 2], color="#38d9ff", lw=2.8)
ax2.plot(p_out[idx_cave_in:idx_cave_out+1, 0], p_out[idx_cave_in:idx_cave_out+1, 2], color="#ff7f32", lw=5.5)
ax2.plot(p_out[idx_cave_out:, 0], p_out[idx_cave_out:, 2], color="#00ffd5", lw=3.0)
# 画出海底山丘轮廓示意
hill_u = np.linspace(p_out[idx_cave_in, 0] - 80, p_out[idx_cave_out, 0] + 80, 120)
hill_mid = 0.5 * (p_out[idx_cave_in, 0] + p_out[idx_cave_out, 0])
hill_y = -112.0 + 78.0 * np.exp(-((hill_u - hill_mid) / 145.0) ** 2)
ax2.fill_between(hill_u, -120, hill_y, color="#2d3c47", alpha=0.65, label="海底巨型山丘（穿山岩洞）")
ax2.annotate("利维坦压轴触发点!", xy=(p_out[idx_cave_out, 0], -102), xytext=(p_out[idx_cave_out, 0] + 70, -52),
             color="#00ffd5", fontsize=10, fontweight="bold",
             arrowprops=dict(arrowstyle="->", color="#00ffd5", lw=1.8))
ax2.set_title("OCEAN-v3 纵深剖面（彻底深潜至 -50m ~ -102m）", color="white", fontsize=13, fontweight="bold")
ax2.set_xlabel("前方距离 u (m)", color="#b8d8f0")
ax2.set_ylabel("高程 y (m)", color="#b8d8f0")
ax2.set_ylim(-118, 62)
ax2.legend(facecolor="#0c2238", edgecolor="#2a4d6e", labelcolor="white", loc="upper right", fontsize=9)

plt.tight_layout()
sheet_path = os.path.join(OUT_DIR, "design_ocean_route_v3_sheet.png")
plt.savefig(sheet_path, dpi=140)
print(json.dumps(summary, ensure_ascii=False, indent=2))
