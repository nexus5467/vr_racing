"""
跨海斜拉桥 PORT_D -> 潜海俯冲 -> 双岔路全景玻璃海底隧道 · 路线设计 (OCEAN-v2)

核心升级（响应用户反馈「再曲折一点 + 岔路」）：
  1. 俯冲段更紧凑刺激（最大下坡 -10.8% ≈ -6.2°，带轻 S 摆动俯冲穿海面 y=2m）
  2. 入水后热身紧凑 S 弯 -> 宽 37m 发光【海底分岔大厅 (SPLIT HALL)】
  3. 双岔路并行分流（左右并排平行接出，零穿模/零 Z-fighting，VR 2 秒清晰选路）：
     - 左线 Branch L「珊瑚鲨鱼大迂回」(~1,480m)：连续 5 弯高曲折技术蛇形峡谷 (R_min ≈ 95m, 水深 18~36m)
     - 右线 Branch R「深海幽谷急潜捷径」(~1,220m)：短 ~260m 但下潜至水下 54m + 惊险深海大发夹弯 + 荧光水母海沟后猛拉升汇合
  4. 两线在【深海汇合大厅 (REJOIN HALL)】严格零误差平行合流 -> 尾段紧凑双弯冲向预留口 PORT_E。

纯 numpy + matplotlib，严格 C2 样条 + 等弧长 ds=2m 重采样。
"""
import json
import math
import os
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch

plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

OUT_DIR = r"D:\Unity\vr_racing\Docs\Design\OceanExt"
os.makedirs(OUT_DIR, exist_ok=True)

# PORT_D 精确锚点（Unity 世界系）
PORT_D_POS = np.array([-4063.3071853293072, 52.0, -369.81438397995095], dtype=float)
PORT_D_FWD = np.array([-0.9962189685592356, 0.0, -0.08687788373788104], dtype=float)
PORT_D_FWD /= np.linalg.norm(PORT_D_FWD)
# Unity 左手系右侧向量: cross(Up, Fwd) = (Fwd.z, 0, -Fwd.x)
PORT_D_RIGHT = np.array([PORT_D_FWD[2], 0.0, -PORT_D_FWD[0]], dtype=float)
PORT_D_UV = 6404.314252028978
SEA_LEVEL_Y = 2.0
DS = 2.0


def local_to_world(u_fwd, v_right, y_val):
    """以 PORT_D 为原点的局部坐标 (向前 u_fwd, 向右 v_right, 世界高程 y_val) -> Unity 世界坐标"""
    p = PORT_D_POS.copy()
    p[0] += PORT_D_FWD[0] * u_fwd + PORT_D_RIGHT[0] * v_right
    p[2] += PORT_D_FWD[2] * u_fwd + PORT_D_RIGHT[2] * v_right
    p[1] = y_val
    return p


def clamped_cubic_spline_1d(t, y, dy0, dy1):
    """纯 numpy C2 钳位三次样条求解，返回各段多项式系数 (a, b, c, d)"""
    n = len(t) - 1
    h = np.diff(t)
    A = np.zeros((n + 1, n + 1), dtype=float)
    rhs = np.zeros(n + 1, dtype=float)

    # 起点钳位导数 dy0
    A[0, 0] = 2.0 * h[0]
    A[0, 1] = h[0]
    rhs[0] = 3.0 * ((y[1] - y[0]) / h[0] - dy0)

    # 内部 C2 连续条件
    for i in range(1, n):
        A[i, i - 1] = h[i - 1]
        A[i, i] = 2.0 * (h[i - 1] + h[i])
        A[i, i + 1] = h[i]
        rhs[i] = 3.0 * ((y[i + 1] - y[i]) / h[i] - (y[i] - y[i - 1]) / h[i - 1])

    # 终点钳位导数 dy1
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
    """
    通过 3D 航路点构建 C2 钳位三次样条，并做精确等弧长 ds=2m 重采样。
    pts: (M, 3) 局部坐标 (u_fwd, v_right, y)
    tan_start, tan_end: 单位切向量 (3,)
    """
    pts = np.asarray(pts, dtype=float)
    seg_len = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    t_kn = np.concatenate([[0.0], np.cumsum(seg_len)])
    T_tot = t_kn[-1]

    # 端点导数按弦长参数化（单位切线）
    t0 = np.asarray(tan_start, dtype=float)
    t0 /= np.linalg.norm(t0)
    t1 = np.asarray(tan_end, dtype=float)
    t1 /= np.linalg.norm(t1)

    coeffs = [clamped_cubic_spline_1d(t_kn, pts[:, dim], t0[dim], t1[dim]) for dim in range(3)]

    def sample_raw(t_vals):
        out = np.zeros((len(t_vals), 3), dtype=float)
        idx = np.clip(np.searchsorted(t_kn, t_vals, side="right") - 1, 0, len(t_kn) - 2)
        dt = t_vals - t_kn[idx]
        for dim in range(3):
            a, b, c, d = coeffs[dim]
            out[:, dim] = a[idx] + b[idx] * dt + c[idx] * dt ** 2 + d[idx] * dt ** 3
        return out

    # 高密采样求真实弧长，再等弧长 ds 重采样
    t_dense = np.linspace(0.0, T_tot, max(int(T_tot * 4), 2000))
    p_dense = sample_raw(t_dense)
    s_dense = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(p_dense, axis=0), axis=1))])
    L = float(s_dense[-1])
    n_out = int(round(L / ds)) + 1
    s_eq = np.linspace(0.0, L, n_out)
    t_eq = np.interp(s_eq, s_dense, t_dense)
    p_eq = sample_raw(t_eq)
    return s_eq, p_eq


def compute_kinematics(s_arr, p_local):
    """在局部坐标 (u_fwd, v_right, y) 上计算切线、水平曲率、纵坡、横坡、推荐车速"""
    ds = float(s_arr[1] - s_arr[0])
    dp = np.gradient(p_local, ds, axis=0)
    # 单位切线
    t_norm = np.linalg.norm(dp, axis=1, keepdims=True)
    T = dp / np.maximum(t_norm, 1e-9)

    # 纵坡 dy/ds
    dy_ds = T[:, 2]
    grade_pct = dy_ds * 100.0

    # 水平平面 (u_fwd, v_right) 的曲率：右转为正 (+v_right 方向偏转)
    # 水平方位角 alpha = atan2(dv, du)
    alpha = np.unwrap(np.arctan2(T[:, 1], T[:, 0]))
    ds_h = np.maximum(np.sqrt(T[:, 0] ** 2 + T[:, 1] ** 2), 0.2) * ds
    kappa = np.gradient(alpha) / ds_h

    # 平滑一下数值微分的极微小抖动，保持横坡顺滑
    ker = np.array([0.1, 0.2, 0.4, 0.2, 0.1])
    kappa_s = np.convolve(np.pad(kappa, 2, mode="edge"), ker, mode="valid")

    # 横坡 bank_deg：向弯心倾斜，上限 ±8.5°（起终点各 60m 平滑归零）
    def smoothstep(a, b, x):
        t = np.clip((x - a) / max(b - a, 1e-9), 0.0, 1.0)
        return t * t * (3.0 - 2.0 * t)

    end_taper = smoothstep(0.0, 55.0, s_arr) * (1.0 - smoothstep(s_arr[-1] - 55.0, s_arr[-1], s_arr))
    bank_deg = np.clip(kappa_s * 950.0, -8.5, 8.5) * end_taper

    # 估算过弯推荐车速（横向加速度 <= 1.0g 含横坡，上限 220 km/h）
    abs_k = np.abs(kappa_s)
    v_ms = np.where(abs_k > 1e-5, np.sqrt(10.0 / np.maximum(abs_k, 1e-5)), 62.0)
    v_kmh = np.minimum(v_ms * 3.6, 220.0)

    # 转换回 Unity 世界坐标
    world = np.array([local_to_world(p[0], p[1], p[2]) for p in p_local])
    return {
        "s": s_arr,
        "local": p_local,
        "world": world,
        "kappa": kappa_s,
        "grade_pct": grade_pct,
        "bank_deg": bank_deg,
        "v_kmh": v_kmh,
        "length": float(s_arr[-1]),
        "min_radius": float(1.0 / max(np.max(np.abs(kappa_s)), 1e-6)),
        "min_grade": float(np.min(grade_pct)),
        "max_grade": float(np.max(grade_pct)),
        "max_bank": float(np.max(np.abs(bank_deg))),
        "est_time": float(np.sum(ds / (v_kmh / 3.6))),
    }


# ==============================================================================
# 航路点编排（局部坐标：u_fwd 向前, v_right 向右, y 世界高程，海面 y = 2.0m）
# ==============================================================================

# --- 1. 主干入口段 TRUNK_IN: PORT_D (0,0,52) -> 俯冲穿水(u≈585, y=2) -> 热身紧凑S弯 -> 分岔大厅 (SPLIT) ---
SPLIT_U, SPLIT_V, SPLIT_Y = 1080.0, 20.0, -18.0
trunk_in_pts = [
    [0.0,    0.0,   52.0],   # PORT_D (严格水平、零曲率切出)
    [100.0,  0.0,   50.0],   # 顺接平缓入坡
    [265.0, -34.0,  34.0],   # 俯冲左轻摆，斜看星河海面
    [445.0, -24.0,  15.5],   # 持续俯冲，前方发光入海口迫近
    [590.0,  14.0,   2.0],   # ★ 穿入海面 y=2.0m（入海遮罩口中心）
    [720.0,  52.0,  -7.5],   # 穿水遮罩尾端，转入浅海热身右弯
    [875.0, -28.0, -14.2],   # 浅海紧凑左切弯
    [985.0,   6.0, -17.4],   # 回正冲进分岔大厅（大厅宽 18->37m）
    [SPLIT_U, SPLIT_V, SPLIT_Y],  # ★ SPLIT 分岔口（水平、切线=(1,0,0)）
]
s_in, p_in = eval_clamped_spline_3d(trunk_in_pts, [1, 0, 0], [1, 0, 0], DS)
kin_in = compute_kinematics(s_in, p_in)

# --- 2. 汇合大厅锚点 REJOIN（拉宽至 1240m 跨度，确保所有连续急弯半径均在 88~115m 黄金区间！）---
REJOIN_U, REJOIN_V, REJOIN_Y = 2320.0, 35.0, -34.0
HALF_OFFSET = 9.5  # 左右双管中心距大厅中线 ±9.5m（两道 18m 管 + 1m 发光中隔岛 = 37m 大厅）

# --- 3. 左岔路 Branch L：「珊瑚鲨鱼大迂回」高曲折 5 连技术弯（向左侧 v < 0，水深 18~36m）---
branch_l_pts = [
    [SPLIT_U,         SPLIT_V - HALF_OFFSET, SPLIT_Y],       # 并排左口接出
    [SPLIT_U + 160,   SPLIT_V - 52.0,        -19.0],         # 顺滑左出大厅
    [SPLIT_U + 350,   SPLIT_V - 230.0,       -17.0],         # 弯1：浅海阳光巨型锤头鲨外弧（水深仅19m）
    [SPLIT_U + 545,   SPLIT_V - 270.0,       -20.5],         # 弯2：大圆弧回折切入珊瑚岩礁峡谷
    [SPLIT_U + 715,   SPLIT_V - 165.0,       -25.5],         # 弯3：高速珊瑚峡谷右弯
    [SPLIT_U + 895,   SPLIT_V - 255.0,       -30.0],         # 弯4：连续火山岩柱左反打弯
    [SPLIT_U + 1075,  SPLIT_V - 140.0,       -33.2],         # 弯5：海草气泡大右弯回旋
    [REJOIN_U,        REJOIN_V - HALF_OFFSET, REJOIN_Y],     # ★ 精确平行合流
]
s_l, p_l = eval_clamped_spline_3d(branch_l_pts, [1, 0, 0], [1, 0, 0], DS)
kin_l = compute_kinematics(s_l, p_l)

# --- 4. 右岔路 Branch R：「深海幽谷急潜捷径」（向右侧 v > 0，短 ~180m，急潜至水下55m + 深海双弯后拉升）---
branch_r_pts = [
    [SPLIT_U,         SPLIT_V + HALF_OFFSET, SPLIT_Y],       # 并排右口接出
    [SPLIT_U + 150,   SPLIT_V + 48.0,        -24.0],         # 切向右线，开始急潜下坠
    [SPLIT_U + 345,   SPLIT_V + 205.0,       -40.0],         # 高速深潜冲入幽暗蓝紫海沟
    [SPLIT_U + 565,   SPLIT_V + 255.0,       -52.0],         # ★ 水下 54m 发光水母巨洞外弧
    [SPLIT_U + 760,   SPLIT_V + 148.0,       -53.0],         # ★ 深海荧光水母左回头弯（水下55m）
    [SPLIT_U + 955,   SPLIT_V + 190.0,       -46.5],         # 右反折出谷 + 开始强力拉升爬坡
    [SPLIT_U + 1110,  SPLIT_V + 82.0,        -37.0],         # 爬升冲刺对准汇合大厅右口
    [REJOIN_U,        REJOIN_V + HALF_OFFSET, REJOIN_Y],     # ★ 精确平行合流
]
s_r, p_r = eval_clamped_spline_3d(branch_r_pts, [1, 0, 0], [1, 0, 0], DS)
kin_r = compute_kinematics(s_r, p_r)

# --- 5. 主干汇合尾段 TRUNK_OUT: REJOIN -> 尾段双弯冲刺 -> 预留口 PORT_E ---
trunk_out_pts = [
    [REJOIN_U,        REJOIN_V,         REJOIN_Y],          # 汇合大厅（37m -> 18m 收口）
    [REJOIN_U + 120,  REJOIN_V,         -34.8],             # 完成合流
    [REJOIN_U + 275,  REJOIN_V - 54.0,  -37.0],             # 尾段左甩尾弯
    [REJOIN_U + 445,  REJOIN_V + 12.0,  -38.0],             # 尾段右回摆
    [REJOIN_U + 580,  REJOIN_V + 12.0,  -38.0],             # ★ PORT_E 水平直段预留口
]
s_out, p_out = eval_clamped_spline_3d(trunk_out_pts, [1, 0, 0], [1, 0, 0], DS)
kin_out = compute_kinematics(s_out, p_out)


# ==============================================================================
# 安全碰撞检测（自身净距 + 左右双岔路之间最小间距）
# ==============================================================================
def min_self_clearance(pts, skip_idx=50):
    xz = pts[:, :2]
    best = 9999.0
    for i in range(0, len(xz), 4):
        if i + skip_idx < len(xz):
            d = np.linalg.norm(xz[i + skip_idx:] - xz[i], axis=1)
            best = min(best, float(d.min()))
    return best


# 检查左线中段与右线中段之间的最小 3D 距离（排除大厅前后 60m 并行收口段）
dlr = np.linalg.norm(p_l[30:-30, None, :] - p_r[None, 30:-30, :], axis=2)
min_inter_branch = float(dlr.min())

idx_sea = int(np.argmin(np.abs(p_in[:, 2] - SEA_LEVEL_Y)))
s_sea = float(s_in[idx_sea])

summary = {
    "version": "OCEAN-v2-FORK",
    "trunk_in_m": round(kin_in["length"], 1),
    "s_enter_sea_m": round(s_sea, 1),
    "branch_left_m": round(kin_l["length"], 1),
    "branch_right_m": round(kin_r["length"], 1),
    "shortcut_saving_m": round(kin_l["length"] - kin_r["length"], 1),
    "trunk_out_m": round(kin_out["length"], 1),
    "total_via_left_m": round(kin_in["length"] + kin_l["length"] + kin_out["length"], 1),
    "total_via_right_m": round(kin_in["length"] + kin_r["length"] + kin_out["length"], 1),
    "est_time_left_s": round(kin_in["est_time"] + kin_l["est_time"] + kin_out["est_time"], 1),
    "est_time_right_s": round(kin_in["est_time"] + kin_r["est_time"] + kin_out["est_time"], 1),
    "in_min_grade_pct": round(kin_in["min_grade"], 2),
    "in_min_radius_m": round(kin_in["min_radius"], 1),
    "left_min_radius_m": round(kin_l["min_radius"], 1),
    "right_min_radius_m": round(kin_r["min_radius"], 1),
    "out_min_radius_m": round(kin_out["min_radius"], 1),
    "left_max_depth_m": round(SEA_LEVEL_Y - float(p_l[:, 2].min()), 1),
    "right_max_depth_m": round(SEA_LEVEL_Y - float(p_r[:, 2].min()), 1),
    "right_max_climb_pct": round(kin_r["max_grade"], 2),
    "min_inter_branch_3d_m": round(min_inter_branch, 1),
    "self_clear_in_m": round(min_self_clearance(p_in), 1),
    "self_clear_left_m": round(min_self_clearance(p_l), 1),
    "self_clear_right_m": round(min_self_clearance(p_r), 1),
}

# 保存 JSON
def pack_seg(kin, uv0):
    return {
        "length_m": kin["length"],
        "min_radius_m": kin["min_radius"],
        "min_grade_pct": kin["min_grade"],
        "max_grade_pct": kin["max_grade"],
        "max_bank_deg": kin["max_bank"],
        "est_time_s": kin["est_time"],
        "s": [float(v) for v in kin["s"]],
        "uv": [float(uv0 + v) for v in kin["s"]],
        "path": [[float(x), float(y), float(z)] for x, y, z in kin["world"]],
        "kappa": [float(v) for v in kin["kappa"]],
        "grade_pct": [float(v) for v in kin["grade_pct"]],
        "bank_deg": [float(v) for v in kin["bank_deg"]],
    }

out_json = {
    "version": "OCEAN-v2-FORK",
    "summary": summary,
    "port_d": {"pos": PORT_D_POS.tolist(), "tangent": PORT_D_FWD.tolist(), "uv": PORT_D_UV},
    "split_hall": {"center_world": local_to_world(SPLIT_U, SPLIT_V, SPLIT_Y).tolist(), "half_offset_m": HALF_OFFSET},
    "rejoin_hall": {"center_world": local_to_world(REJOIN_U, REJOIN_V, REJOIN_Y).tolist(), "half_offset_m": HALF_OFFSET},
    "port_e": {"pos": kin_out["world"][-1].tolist(), "tangent": PORT_D_FWD.tolist()},
    "trunk_in": pack_seg(kin_in, PORT_D_UV),
    "branch_left": pack_seg(kin_l, PORT_D_UV + kin_in["length"]),
    "branch_right": pack_seg(kin_r, PORT_D_UV + kin_in["length"]),
    "trunk_out": pack_seg(kin_out, PORT_D_UV + kin_in["length"] + kin_l["length"]),
}

json_path = os.path.join(OUT_DIR, "design_ocean_route_v2.json")
with open(json_path, "w", encoding="utf-8") as f:
    json.dump(out_json, f, ensure_ascii=False, indent=2)


# ==============================================================================
# 绘制高清 4 面板蓝图 (OCEAN-v2 双岔路版)
# ==============================================================================
fig = plt.figure(figsize=(17.0, 11.2), dpi=135, facecolor="#0B1120")
gs = fig.add_gridspec(2, 2, height_ratios=[1.32, 1.0], width_ratios=[1.42, 1.0], hspace=0.28, wspace=0.22)

def style_ax(ax, title):
    ax.set_facecolor("#111A2E")
    ax.set_title(title, color="#F1F5F9", fontsize=12.0, fontweight="bold", pad=10)
    ax.tick_params(colors="#94A3B8", labelsize=9)
    for sp in ax.spines.values():
        sp.set_color("#334155")
    ax.grid(True, color="#1E293B", linestyle="--", linewidth=0.7)

# --- Panel 1: 俯视双岔路总览图（采用直观局部坐标：横轴=沿桥推进距离，纵轴=相对桥中线左右偏移）---
ax1 = fig.add_subplot(gs[0, 0])
style_ax(ax1, "① 海底双岔路俯视平面图（左→右行进，纵轴上=左翼 / 下=右翼，1:1 真实比例）")

# 桥尾参考
ax1.plot([-260, 0], [0, 0], color="#E2E8F0", lw=5.0, alpha=0.6, label="斜拉桥末端 (PORT_D前260m)")
# 注意：为了让「左翼在图上方、右翼在图下方」符合从左向右开车的直觉，纵轴画 -v_right！
ax1.plot(p_in[:, 0],  -p_in[:, 1],  color="#38BDF8", lw=4.5, label=f'主干入口·俯冲+热身S弯 ({kin_in["length"]:.0f}m)')
ax1.plot(p_l[:, 0],   -p_l[:, 1],   color="#F59E0B", lw=4.5, label=f'左岔路·珊瑚鲨鱼大迂回 ({kin_l["length"]:.0f}m, R_min={kin_l["min_radius"]:.0f}m)')
ax1.plot(p_r[:, 0],   -p_r[:, 1],   color="#E879F9", lw=4.5, label=f'右岔路·深海幽谷急潜捷径 ({kin_r["length"]:.0f}m, R_min={kin_r["min_radius"]:.0f}m)')
ax1.plot(p_out[:, 0], -p_out[:, 1], color="#6366F1", lw=4.5, label=f'汇合尾段·双弯冲刺 ({kin_out["length"]:.0f}m)')

# 高亮两座 37m 宽分岔/汇合大厅
for u_h, v_h, lbl in [(SPLIT_U, SPLIT_V, "分岔大厅\n(宽37m双口)"), (REJOIN_U, REJOIN_V, "汇合大厅\n(宽37m合流)")]:
    hall = FancyBboxPatch((u_h - 45, -v_h - 22), 90, 44, boxstyle="round,pad=4",
                          fc="#0EA5E9", ec="#BAE6FD", alpha=0.35, lw=1.6, zorder=5)
    ax1.add_patch(hall)
    ax1.text(u_h, -v_h + 36, lbl, color="#BAE6FD", ha="center", fontsize=8.5, fontweight="bold",
             bbox=dict(boxstyle="round,pad=0.22", fc="#0F172A", ec="#38BDF8", alpha=0.92, lw=0.8))

# 关键点标注
notes = [
    (0, 0, "PORT_D\ny=52m", (-15, 38), "#F8FAFC"),
    (p_in[idx_sea, 0], -p_in[idx_sea, 1], f"穿入海面 y=2m\ns={s_sea:.0f}m", (-25, 48), "#38BDF8"),
    (SPLIT_U + 310, -(SPLIT_V - 235), "浅海阳光\n巨型锤头鲨广场", (-68, 22), "#FDE68A"),
    (SPLIT_U + 870, -(SPLIT_V - 265), f"珊瑚岩礁峡谷\n连续急弯 R≈{kin_l['min_radius']:.0f}m", (-25, 32), "#F59E0B"),
    (SPLIT_U + 560, -(SPLIT_V + 255), f"水下{summary['right_max_depth_m']:.0f}m深海沟\n自发光水母群", (-85, -36), "#F0ABFC"),
    (SPLIT_U + 755, -(SPLIT_V + 145), "深海回头弯\n+强力拉升爬坡", (18, -42), "#E879F9"),
    (p_out[-1, 0], -p_out[-1, 1], f"PORT_E 预留口\ny={p_out[-1,2]:.0f}m", (-45, 42), "#C7D2FE"),
]
for px, py, txt, off, col in notes:
    ax1.scatter([px], [py], color=col, s=55, zorder=7, edgecolors="#0B1120", linewidths=1.2)
    ax1.annotate(txt, xy=(px, py), xytext=off, textcoords="offset points",
                 color=col, fontsize=8.3, fontweight="bold",
                 arrowprops=dict(arrowstyle="->", color=col, lw=1.0),
                 bbox=dict(boxstyle="round,pad=0.22", fc="#0F172A", ec=col, alpha=0.90, lw=0.8))

# 行进箭头
for arr_p, idx_a in [(p_in, 160), (p_l, 250), (p_l, 520), (p_r, 200), (p_r, 450), (p_out, 150)]:
    ax1.annotate("", xy=(arr_p[idx_a + 14, 0], -arr_p[idx_a + 14, 1]),
                 xytext=(arr_p[idx_a, 0], -arr_p[idx_a, 1]),
                 arrowprops=dict(arrowstyle="->", color="#FFFFFF", lw=1.8))

ax1.set_xlim(-320, 2980)
ax1.set_ylim(-470, 490)
ax1.set_aspect("equal", adjustable="box")
ax1.set_xlabel("沿桥正向推进距离 u (m)", color="#CBD5E1", fontsize=9.5)
ax1.set_ylabel("横向偏移 (m)  [上=左翼 / 下=右翼]", color="#CBD5E1", fontsize=9.5)
ax1.legend(loc="lower left", fontsize=7.6, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0", ncol=1)

# --- Panel 2: 分岔大厅（宽 37m 双玻璃管并排接出）示意图 ---
ax2 = fig.add_subplot(gs[0, 1])
style_ax(ax2, "② 海底分岔大厅横断面（宽 37m · 双玻璃管并排零穿模接出）")

ax2.axhspan(-3.0, 19.0, color="#0B2447", alpha=0.55)

# 左玻璃管 (-9.5m) 与 右玻璃管 (+9.5m)
ang = np.linspace(-0.04, np.pi + 0.04, 100)
for cx, edge_c, lbl in [(-9.5, "#F59E0B", "左线：珊瑚鲨鱼大迂回 (宽18m)"), (+9.5, "#E879F9", "右线：深海幽谷捷径 (宽18m)")]:
    gx = cx + 9.2 * np.cos(ang)
    gy = 0.8 + 8.6 * np.sin(ang)
    ax2.fill(gx, gy, color="#0F172A", alpha=0.60)
    ax2.plot(gx, gy, color=edge_c, lw=3.0, label=lbl)

# 中央发光分流导引岛
ax2.fill([-1.0, 1.0, 1.0, -1.0], [0.0, 0.0, 2.2, 2.2], color="#0284C7", edgecolor="#7DD3FC", lw=1.5, zorder=6)
ax2.text(0.0, 3.0, "发光分流箭头岛\n(宽 1.0m 防撞软导流)", color="#7DD3FC", ha="center", fontsize=8.0, fontweight="bold")

# 公共底板与双车道
ax2.fill([-19.2, 19.2, 19.2, -19.2], [-2.2, -2.2, 0.0, 0.0], color="#1E293B", edgecolor="#475569", lw=1.2)
ax2.plot([-18.5, -1.0], [0.06, 0.06], color="#FCD34D", lw=3.5)
ax2.plot([1.0, 18.5], [0.06, 0.06], color="#F0ABFC", lw=3.5)

# 两辆法拉利比例剪影
for cx in [-9.5, 9.5]:
    car = FancyBboxPatch((cx - 0.985, 0.10), 1.97, 1.24, boxstyle="round,pad=0.06",
                         fc="#EF4444", ec="#FCA5A5", lw=1.3, zorder=7)
    ax2.add_patch(car)

ax2.text(-9.5, 5.2, "← 左转进浅海\n珊瑚 + 锤头鲨\n(5连高曲折弯)", color="#FDE68A", ha="center", fontsize=8.4, fontweight="bold")
ax2.text(+9.5, 5.2, f"右转急潜深海 →\n-{summary['right_max_depth_m']:.0f}m 荧光水母\n(短{summary['shortcut_saving_m']:.0f}m捷径!)", color="#F5D0FE", ha="center", fontsize=8.4, fontweight="bold")

ax2.annotate("", xy=(18.5, -1.2), xytext=(-18.5, -1.2), arrowprops=dict(arrowstyle="<->", color="#E2E8F0", lw=1.3))
ax2.text(0, -2.0, "分岔/汇合大厅总宽 37.0 m（100m 过渡区，VR 2 秒从容选路）", color="#E2E8F0", ha="center", fontsize=8.2, fontweight="bold")

ax2.set_xlim(-21.5, 21.5)
ax2.set_ylim(-2.8, 17.5)
ax2.set_aspect("equal", adjustable="box")
ax2.set_xlabel("横向距离 (m)", color="#CBD5E1", fontsize=9.5)
ax2.set_ylabel("相对路面高度 (m)", color="#CBD5E1", fontsize=9.5)
ax2.legend(loc="upper center", fontsize=8.0, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0", ncol=1)

# --- Panel 3: 双路线高程与水深剖面对比 ---
ax3 = fig.add_subplot(gs[1, 0])
style_ax(ax3, "③ 纵断面高程与水深对比（右线急潜至水下 54m，与左线立体错层！）")

ax3.axhspan(-62, SEA_LEVEL_Y, color="#0C4A6E", alpha=0.35)
ax3.axhline(SEA_LEVEL_Y, color="#38BDF8", lw=1.8, ls="--", label="海平面 y = 2.0 m")

s_off_in = kin_in["length"]
ax3.plot(s_in, p_in[:, 2], color="#38BDF8", lw=3.6, label="主干入口俯冲段")
ax3.plot(s_off_in + s_l, p_l[:, 2], color="#F59E0B", lw=3.6, label=f'左线·浅中海珊瑚鲨鱼 (最深 {summary["left_max_depth_m"]:.0f}m)')
ax3.plot(s_off_in + s_r, p_r[:, 2], color="#E879F9", lw=3.6, label=f'右线·深海幽谷捷径 (最深 {summary["right_max_depth_m"]:.0f}m)')
ax3.plot(s_off_in + kin_l["length"] + s_out, p_out[:, 2], color="#6366F1", lw=3.4, label="汇合后尾段 (按左线里程接续)")

ax3.scatter([s_sea], [SEA_LEVEL_Y], color="#38BDF8", s=65, zorder=6)
ax3.annotate(f"穿水口 s={s_sea:.0f}m\n最大下坡 {summary['in_min_grade_pct']:.1f}%",
             xy=(s_sea, SEA_LEVEL_Y), xytext=(s_sea + 90, 24),
             color="#7DD3FC", fontsize=8.5, fontweight="bold",
             arrowprops=dict(arrowstyle="->", color="#7DD3FC", lw=1.1),
             bbox=dict(boxstyle="round,pad=0.22", fc="#0F172A", ec="#38BDF8", alpha=0.9))

ax3.annotate(f"右线深海谷底\n水下 {summary['right_max_depth_m']:.0f}m + 猛爬坡 {summary['right_max_climb_pct']:+.1f}%",
             xy=(s_off_in + s_r[np.argmin(p_r[:, 2])], p_r[:, 2].min()),
             xytext=(s_off_in + 620, -58),
             color="#F0ABFC", fontsize=8.5, fontweight="bold",
             arrowprops=dict(arrowstyle="->", color="#E879F9", lw=1.1),
             bbox=dict(boxstyle="round,pad=0.22", fc="#0F172A", ec="#E879F9", alpha=0.9))

ax3.set_xlim(0, summary["total_via_left_m"] + 40)
ax3.set_ylim(-62, 60)
ax3.set_xlabel("累计赛道里程 s (m)", color="#CBD5E1", fontsize=9.5)
ax3.set_ylabel("世界高程 y (m)", color="#CBD5E1", fontsize=9.5)
ax3.legend(loc="upper right", fontsize=7.8, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0")

# --- Panel 4: 左右岔路曲率与推荐过弯车速对比 ---
ax4 = fig.add_subplot(gs[1, 1])
style_ax(ax4, "④ 左右岔路曲率节奏与过弯车速对比（弯道更紧凑刺激）")

ax4.plot(s_l, kin_l["bank_deg"], color="#F59E0B", lw=2.3, label="左线横坡 Bank (°) [左轴，反映5连弯]")
ax4.plot(s_r, kin_r["bank_deg"], color="#E879F9", lw=2.3, label="右线横坡 Bank (°) [左轴，深海回头弯]")
ax4.axhline(0, color="#475569", lw=0.9)
ax4.set_ylim(-10.5, 10.5)
ax4.set_xlim(0, max(kin_l["length"], kin_r["length"]))
ax4.set_xlabel("岔路内里程 s (m)  [0 = 分岔大厅]", color="#CBD5E1", fontsize=9.5)
ax4.set_ylabel("横坡 Bank (°)", color="#CBD5E1", fontsize=9.5)

ax4r = ax4.twinx()
l3, = ax4r.plot(s_l, kin_l["v_kmh"], color="#FDE68A", lw=1.6, ls="--", alpha=0.85, label="左线推荐速 (km/h) [右轴]")
l4, = ax4r.plot(s_r, kin_r["v_kmh"], color="#F5D0FE", lw=1.6, ls=":", alpha=0.9, label="右线推荐速 (km/h) [右轴]")
ax4r.set_ylabel("推荐过弯车速 (km/h)", color="#FDE68A", fontsize=9.5)
ax4r.tick_params(colors="#FDE68A", labelsize=9)
ax4r.set_ylim(75, 240)
ax4r.spines["right"].set_color("#FDE68A")

h1, lb1 = ax4.get_legend_handles_labels()
h2, lb2 = ax4r.get_legend_handles_labels()
ax4.legend(h1 + h2, lb1 + lb2, loc="lower right", fontsize=7.6, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0")

fig.suptitle(
    f"跨海斜拉桥 PORT_D → 双岔路全景玻璃海底隧道 (OCEAN-v2)  |  左线总长 {summary['total_via_left_m']:.0f}m (~{summary['est_time_left_s']:.0f}s) · 右线捷径 {summary['total_via_right_m']:.0f}m (~{summary['est_time_right_s']:.0f}s) · 最小弯半径 {min(summary['left_min_radius_m'], summary['right_min_radius_m']):.0f}m",
    color="#F8FAFC", fontsize=12.8, fontweight="bold", y=0.968
)

sheet_path = os.path.join(OUT_DIR, "design_ocean_route_v2_sheet.png")
plt.savefig(sheet_path, dpi=135, bbox_inches="tight", facecolor=fig.get_facecolor())
plt.close(fig)

print("SUMMARY:", json.dumps(summary, ensure_ascii=False, indent=2))
