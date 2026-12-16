"""
赛道中心线可行性计算 v0.1
=========================
只读分析：车辆参数全部来自
  Assets/UniversalVehicleController/ART/Prefabs/Vehicles/S34/S34_Race.prefab
不改任何 Unity 资产、不改场景、不改车辆控制系统。

输出：
  1) 可驾驶硬边界表（坡度 / banking / 最小弯半径 / 竖曲线 / 爬升高度）
  2) 一条候选闭合空间中心线（三瓣自绕，环间有上下交叉）及其校验指标
  3) limits.json / centerline.json / centerline_design.png
"""

import json
import math
import os

import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from mpl_toolkits.mplot3d import Axes3D  # noqa: F401

plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
plt.rcParams["axes.unicode_minus"] = False

HERE = os.path.dirname(os.path.abspath(__file__))
G = 9.81

# ----------------------------------------------------------------------------
# 1. 车辆参数（prefab 实读值，单位：m / kg / N / Nm）
# ----------------------------------------------------------------------------
MASS = 1400.0
WHEELBASE = 2.664          # 前轴 z=+1.353, 后轴 z=-1.311
TRACK = 1.640              # 轮距 x=±0.82
WHEEL_R = 0.34
Z_FRONT, Z_REAR, Z_COM = 1.353, -1.311, 0.25

FRONT_FRAC = (Z_COM - Z_REAR) / WHEELBASE      # 0.586
REAR_FRAC = 1.0 - FRONT_FRAC                   # 0.414

# 沥青默认地面 WheelStiffness = 1，Unity 摩擦系数 = stiffness * extremumValue
MU_LON_F, MU_LON_R = 1.2, 2.0
MU_LAT_F, MU_LAT_R = 2.1, 3.0
MU_DESIGN = 1.2            # 设计用侧向附着（打七折：复合滑移 / 网格起伏 / 驾驶误差）

MAX_STEER_DEG = 40.0
STEER_LIMIT_KEYS = [(0.0, 1.0, -0.029020587), (100.0, 0.1, -0.00019742864)]
GEARS = [2.3, 1.6, 1.2, 1.0, 0.85, 0.73, 0.68]
FINAL_DRIVE = 3.8
MAX_TORQUE = 500.0
LAUNCH_TORQUE_FRAC = 0.81
DRIVE_WHEELS = 2
SUSPENSION_TRAVEL = 0.20
BRAKE_TORQUE_PER_WHEEL = 3000.0


def steer_limit_multiplier(v):
    """SteerLimitCurve：Hermite 段 (0,1,m=-0.02902) -> (100,0.1,m=-0.000197)，两端钳制。"""
    v = float(np.clip(v, 0.0, 100.0))
    t0, p0, m0 = STEER_LIMIT_KEYS[0]
    t1, p1, m1 = STEER_LIMIT_KEYS[1]
    h = t1 - t0
    u = (v - t0) / h
    h00 = 2 * u**3 - 3 * u**2 + 1
    h10 = u**3 - 2 * u**2 + u
    h01 = -2 * u**3 + 3 * u**2
    h11 = u**3 - u**2
    return h00 * p0 + h10 * h * m0 + h01 * p1 + h11 * h * m1


def geometric_radius(v):
    """当前车速下允许的最大前轮转角对应的后轴中心转弯半径。"""
    delta = math.radians(MAX_STEER_DEG * steer_limit_multiplier(v))
    return WHEELBASE / math.tan(delta)


def grip_radius(v, mu=MU_DESIGN):
    return v * v / (mu * G)


def build_limits():
    weight = MASS * G
    front_load = weight * FRONT_FRAC
    rear_load = weight * REAR_FRAC

    torque_total = MAX_TORQUE * LAUNCH_TORQUE_FRAC
    torque_per_wheel = torque_total / DRIVE_WHEELS
    first_gear_total = GEARS[0] * FINAL_DRIVE
    drive_force = DRIVE_WHEELS * torque_per_wheel * first_gear_total / WHEEL_R
    traction_force = MU_LON_R * rear_load
    launch_force = min(drive_force, traction_force)

    top_gear_total = GEARS[-1] * FINAL_DRIVE
    wheel_rpm_at_redline = 7000.0 / top_gear_total
    top_speed = wheel_rpm_at_redline / 60.0 * 2 * math.pi * WHEEL_R

    grade_traction_deg = math.degrees(math.atan(MU_LON_R))
    grade_torque_deg = math.degrees(math.asin(min(1.0, drive_force / weight)))
    bank_friction_deg = math.degrees(math.atan(MU_LAT_F))
    # 低速静止在斜面/横坡上：WheelCollider 只有滑移摩擦、没有静摩擦，
    # 需要靠 slip 才能建立力，故给出"可见蠕滑"阈值（取 extremumSlip 0.4 的一半估算）
    bank_creep_deg = math.degrees(math.atan(0.55 * MU_LAT_F))
    grade_creep_deg = math.degrees(math.atan(0.55 * MU_LON_R))

    speed_rows = []
    for v_kmh in [30, 60, 90, 120, 160, 200, 250]:
        v = v_kmh / 3.6
        speed_rows.append({
            "speed_kmh": v_kmh,
            "steer_limit_deg": round(MAX_STEER_DEG * steer_limit_multiplier(v), 1),
            "geometric_radius_m": round(geometric_radius(v), 1),
            "grip_radius_design_m": round(grip_radius(v), 1),
            "grip_radius_absolute_m": round(grip_radius(v, min(MU_LAT_F, MU_LAT_R)), 1),
        })

    radius_rows = []
    for radius in [25, 50, 80, 120, 160, 220, 300, 430]:
        v_bank = math.sqrt(radius * G * math.tan(math.radians(30.0)))
        v_grip = math.sqrt(radius * MU_DESIGN * G)
        radius_rows.append({
            "radius_m": radius,
            "v_at_30deg_bank_kmh": round(v_bank * 3.6, 0),
            "v_grip_limit_design_kmh": round(v_grip * 3.6, 0),
        })

    crest_rows = []
    for v_kmh in [80, 120, 160, 200]:
        v = v_kmh / 3.6
        crest_rows.append({
            "speed_kmh": v_kmh,
            "min_crest_radius_m": round(v * v / G, 0),
        })

    return {
        "vehicle": {
            "mass_kg": MASS,
            "wheelbase_m": WHEELBASE,
            "track_m": TRACK,
            "wheel_radius_m": WHEEL_R,
            "front_load_frac": round(FRONT_FRAC, 3),
            "rear_load_frac": round(REAR_FRAC, 3),
            "com_height_m": 0.237,
            "max_steer_deg": MAX_STEER_DEG,
            "max_torque_nm": MAX_TORQUE,
            "gears": GEARS,
            "final_drive": FINAL_DRIVE,
            "mu_long_front_rear": [MU_LON_F, MU_LON_R],
            "mu_lat_front_rear": [MU_LAT_F, MU_LAT_R],
            "drive": "RWD (rear 2 wheels)",
        },
        "derived": {
            "launch_drive_force_n": round(drive_force, 0),
            "rear_traction_force_n": round(traction_force, 0),
            "launch_accel_g": round(launch_force / weight, 2),
            "top_speed_kmh_gearing": round(top_speed * 3.6, 0),
            "static_front_load_n": round(front_load, 0),
            "static_rear_load_n": round(rear_load, 0),
        },
        "hard_limits": {
            "grade_traction_deg": round(grade_traction_deg, 1),
            "grade_torque_deg": round(grade_torque_deg, 1),
            "grade_creep_deg": round(grade_creep_deg, 1),
            "bank_friction_deg": round(bank_friction_deg, 1),
            "bank_creep_deg": round(bank_creep_deg, 1),
            "min_radius_standstill_m": round(geometric_radius(0.0), 2),
            "min_radius_at_60kmh_m": round(geometric_radius(60 / 3.6), 2),
        },
        "speed_vs_radius": speed_rows,
        "radius_vs_speed": radius_rows,
        "crest_radius": crest_rows,
    }


# ----------------------------------------------------------------------------
# 2. 候选闭合中心线：三瓣自绕 + 交叉净空
# ----------------------------------------------------------------------------
def unit_trefoil(t):
    """(2,3) 环面纽结投影：一条闭合曲线自绕出三个圈。"""
    x = np.sin(t) + 2.0 * np.sin(2.0 * t)
    y = np.cos(t) - 2.0 * np.cos(2.0 * t)
    return x, y


def resample_closed(pts, n):
    seg = np.linalg.norm(np.diff(np.vstack([pts, pts[:1]]), axis=0), axis=1)
    s = np.concatenate([[0.0], np.cumsum(seg)])
    total = s[-1]
    closed = np.vstack([pts, pts[:1]])
    s_target = np.linspace(0.0, total, n, endpoint=False)
    out = np.column_stack([np.interp(s_target, s, closed[:, k]) for k in range(3)])
    return out, total


def crossing_pairs(pts, ds, min_s_gap_m):
    plan = pts[:, :2]
    n = len(pts)
    min_gap = int(min_s_gap_m / ds)
    candidates = []
    for i in range(0, n, 250):
        a = plan[i:i + 250]
        d = np.linalg.norm(a[:, None, :] - plan[None, :, :], axis=2)
        idx = np.argwhere(d < 8.0)
        for r, c in idx:
            gi, gj = i + r, c
            gap = abs(gj - gi)
            gap = min(gap, n - gap)          # 闭合曲线按环向最短距离算
            if gap >= min_gap:
                candidates.append((min(gi, gj), max(gi, gj)))
    # 同一交叉会在相邻样本上重复出现，按样本位置聚类合并
    merged = []
    for gi, gj in sorted(candidates):
        duplicated = False
        for a, b in merged:
            if abs(gi - a) <= 60 and abs(gj - b) <= 60:
                duplicated = True
                break
        if not duplicated:
            merged.append((gi, gj))
    return merged


def plan_crossing_pairs(ux, uy, min_gap_samples, tol):
    n = len(ux)
    candidates = []
    for i in range(0, n, 500):
        d = np.hypot(ux[i:i + 500, None] - ux[None, :], uy[i:i + 500, None] - uy[None, :])
        idx = np.argwhere(d < tol)
        for r, c in idx:
            gi, gj = i + r, c
            gap = min(abs(gj - gi), n - abs(gj - gi))
            if gap >= min_gap_samples:
                candidates.append((min(gi, gj), max(gi, gj)))
    merged = []
    for gi, gj in sorted(candidates):
        if not any(abs(gi - a) <= 30 and abs(gj - b) <= 30 for a, b in merged):
            merged.append((gi, gj))
    return merged


def choose_height_profile(tc, uxc, uyc, pairs, max_grade, scale, iterations=4000, seed=7):
    """
    在三次谐波空间里搜索高度剖面：让三个自交叉点的高度差尽量大，
    同时把最大纵坡压在 max_grade 以内。返回 (z_amp, 参数, 最小净空)。
    """
    rng = np.random.default_rng(seed)
    dxy = np.hypot(np.gradient(uxc, tc), np.gradient(uyc, tc))
    best = None
    for _ in range(iterations):
        a1 = rng.uniform(0.4, 1.4)
        p1 = rng.uniform(0.0, 2.0 * np.pi)
        a2 = rng.uniform(0.0, 0.7)
        p2 = rng.uniform(0.0, 2.0 * np.pi)
        a3 = rng.uniform(0.0, 0.5)
        p3 = rng.uniform(0.0, 2.0 * np.pi)
        zc = a1 * np.sin(tc + p1) + a2 * np.sin(2.0 * tc + p2) + a3 * np.sin(3.0 * tc + p3)
        dz = np.abs(np.gradient(zc, tc))
        ratio = float(np.max(dz / np.maximum(dxy, 1e-9)))
        diffs = [abs(zc[i] - zc[j]) for i, j in pairs]
        if len(diffs) < 3 or ratio <= 1e-9:
            continue
        score = min(diffs) / ratio
        if best is None or score > best[0]:
            best = (score, (a1, p1, a2, p2, a3, p3), ratio, min(diffs))
    score, params, ratio, min_diff = best
    z_amp = max_grade * scale / ratio
    return z_amp, params, min_diff * z_amp


def build_centerline(target_bbox=1100.0, max_grade=0.09, n=4000):
    t = np.linspace(0.0, 2.0 * np.pi, 30000, endpoint=False)
    ux, uy = unit_trefoil(t)

    # 打破 120° 对称：三个圈大小不同，交叉点自然错开
    w = 1.0 + 0.16 * np.sin(t + 0.6)
    ux = ux * w
    uy = uy * w

    unit_bbox = max(ux.max() - ux.min(), uy.max() - uy.min())
    scale = target_bbox / unit_bbox

    # 粗采样上先找平面自交叉，再搜索高度剖面
    step = 5
    tc, uxc, uyc = t[::step], ux[::step], uy[::step]
    min_gap_samples = int(250.0 / (scale * 25.0 / len(tc)))
    pairs = plan_crossing_pairs(uxc, uyc, min_gap_samples, tol=0.02)
    z_amp, params, min_clearance = choose_height_profile(
        tc, uxc, uyc, pairs, max_grade, scale
    )

    a1, p1, a2, p2, a3, p3 = params
    z_shape = a1 * np.sin(t + p1) + a2 * np.sin(2.0 * t + p2) + a3 * np.sin(3.0 * t + p3)

    pts = np.column_stack([ux * scale, uy * scale, z_shape * z_amp])
    pts, total_len = resample_closed(pts, n)
    return pts, total_len, {
        "plan_scale_m": round(scale, 1),
        "z_amplitude_m": round(z_amp, 1),
        "design_min_crossing_clearance_m": round(min_clearance, 1),
        "height_harmonics": [round(v, 3) for v in params],
        "lobe_radius_range_m": [
            round(scale * 0.75, 0), round(scale * 3.05, 0)
        ],
    }


def analyze(pts, total_len):
    n = len(pts)
    ds = total_len / n
    d1 = np.gradient(pts, axis=0) / ds
    d2 = np.gradient(d1, axis=0) / ds
    speed = np.linalg.norm(d1, axis=1)
    kappa = np.linalg.norm(np.cross(d1, d2), axis=1) / np.maximum(speed ** 3, 1e-12)
    radius = 1.0 / np.maximum(kappa, 1e-9)

    horiz = np.hypot(d1[:, 0], d1[:, 1])
    grade = d1[:, 2] / np.maximum(horiz, 1e-6)

    # 竖曲线半径（凸为正）
    z2 = np.gradient(grade, axis=0) / ds
    kv = z2 / np.maximum((1 + grade ** 2) ** 1.5, 1e-6)
    r_vert = 1.0 / np.maximum(np.abs(kv), 1e-9)
    is_crest = kv < 0

    # 设计车速：banking 30° 对应 v = sqrt(R g tan30)
    v_design = np.clip(np.sqrt(radius * G * math.tan(math.radians(30.0))), 8.0, 55.0)
    # 凸竖曲线限制：v <= sqrt(R_v g)
    v_crest = np.sqrt(r_vert * G)
    v_final = np.minimum(v_design, np.where(is_crest, v_crest, 1e9))
    v_final = np.clip(v_final, 8.0, 55.0)

    lap_time = float(np.sum(ds / v_final))
    crossings = []
    for gi, gj in crossing_pairs(pts, ds, 250.0):
        crossings.append({
            "s_low_m": round(min(gi, gj) * ds, 0),
            "s_high_m": round(max(gi, gj) * ds, 0),
            "z_a_m": round(pts[gi, 2], 1),
            "z_b_m": round(pts[gj, 2], 1),
            "clearance_m": round(abs(pts[gi, 2] - pts[gj, 2]), 1),
            "upper": "a" if pts[gi, 2] > pts[gj, 2] else "b",
        })

    return {
        "length_m": round(total_len, 0),
        "bbox_m": [round(float(pts[:, k].max() - pts[:, k].min()), 0) for k in range(3)],
        "height_range_m": [round(float(pts[:, 2].min()), 1), round(float(pts[:, 2].max()), 1)],
        "min_radius_m": round(float(radius.min()), 1),
        "min_radius_at_m": round(float(np.argmin(radius) * ds), 0),
        "max_grade_pct": round(float(np.abs(grade).max() * 100), 1),
        "max_grade_at_m": round(float(np.argmax(np.abs(grade)) * ds), 0),
        "min_crest_radius_m": round(float(r_vert[is_crest].min()), 0) if np.any(is_crest) else None,
        "speed_kmh": {
            "min": round(float(v_final.min()) * 3.6, 0),
            "max": round(float(v_final.max()) * 3.6, 0),
            "avg": round(float(v_final.mean()) * 3.6, 0),
        },
        "lap_time_s": round(lap_time, 0),
        "lateral_accel_max_g": round(float(np.max(v_final ** 2 / radius) / G), 2),
        "min_crossing_clearance_m": round(min([c["clearance_m"] for c in crossings], default=0.0), 1),
        "crossings": crossings,
    }


def render(pts, total_len, metrics, out_png):
    s = np.arange(len(pts)) * total_len / len(pts)
    n = len(pts)
    d1 = np.gradient(pts, axis=0) / (total_len / n)
    d2 = np.gradient(d1, axis=0) / (total_len / n)
    speed = np.linalg.norm(d1, axis=1)
    kappa = np.linalg.norm(np.cross(d1, d2), axis=1) / np.maximum(speed ** 3, 1e-12)
    radius = 1.0 / np.maximum(kappa, 1e-9)

    fig = plt.figure(figsize=(15, 9.5), facecolor="white")
    ax1 = fig.add_subplot(2, 2, 1)
    ax2 = fig.add_subplot(2, 2, 2)
    ax3 = fig.add_subplot(2, 2, 3, projection="3d")
    ax4 = fig.add_subplot(2, 2, 4)

    sc = ax1.scatter(pts[:, 0], pts[:, 1], c=pts[:, 2], s=3, cmap="viridis")
    for c in metrics["crossings"]:
        i = int(c["s_low_m"] / (total_len / n))
        j = int(c["s_high_m"] / (total_len / n))
        ax1.plot([pts[i, 0], pts[j, 0]], [pts[i, 1], pts[j, 1]], "r-", lw=3, alpha=0.7)
    ax1.set_aspect("equal")
    ax1.set_title("平面（俯视）· 颜色=高度 · 红线=自交叉")
    ax1.set_xlabel("X (m)")
    ax1.set_ylabel("Y (m)")
    plt.colorbar(sc, ax=ax1, shrink=0.75, label="Z (m)")

    ax2.plot(s, pts[:, 2], lw=1.2, color="#1f77b4")
    ax2.set_xlabel("弧长 s (m)")
    ax2.set_ylabel("高度 Z (m)")
    ax2.set_title("高程剖面")
    ax2b = ax2.twinx()
    grade = np.gradient(pts[:, 2], s)
    ax2b.plot(s, grade * 100, lw=0.8, color="#d62728", alpha=0.6)
    ax2b.set_ylabel("纵坡 (%)", color="#d62728")
    ax2b.tick_params(axis="y", colors="#d62728")
    ax2.grid(alpha=0.25)

    ax4.semilogy(s, radius, lw=0.9, color="#2ca02c", label="弯半径 R")
    ax4.axhline(55, color="k", ls="--", lw=1, label="设计下限 55 m")
    ax4b = ax4.twinx()
    vf = np.clip(np.sqrt(radius * G * math.tan(math.radians(30.0))), 8.0, 55.0)
    ax4b.plot(s, vf * 3.6, lw=0.8, color="#ff7f0e", alpha=0.7)
    ax4b.set_ylabel("设计车速 (km/h)", color="#ff7f0e")
    ax4b.tick_params(axis="y", colors="#ff7f0e")
    ax4.set_xlabel("弧长 s (m)")
    ax4.set_ylabel("半径 R (m, 对数)")
    ax4.set_title("弯半径 / 设计车速（banking 30° 约束）")
    ax4.legend(loc="upper right", fontsize=8)
    ax4.grid(alpha=0.25, which="both")

    ax3.plot(pts[:, 0], pts[:, 1], pts[:, 2], lw=1.0, color="#444")
    ax3.scatter(pts[::20, 0], pts[::20, 1], pts[::20, 2], c=pts[::20, 2], s=2, cmap="viridis")
    ax3.set_title("三维走向（一条闭合线）")
    ax3.set_box_aspect((1, 1, 0.25))
    for axis in (ax3.xaxis, ax3.yaxis, ax3.zaxis):
        axis.set_tick_params(labelsize=7)

    fig.suptitle(
        "候选闭合空间中心线 v0.1：一条线自绕三圈，交叉处上下分离\n"
        f"总长 {metrics['length_m']:.0f} m · 最小半径 {metrics['min_radius_m']:.0f} m · "
        f"最大纵坡 {metrics['max_grade_pct']:.1f}% · 高差 {metrics['height_range_m'][1] - metrics['height_range_m'][0]:.0f} m",
        fontsize=11,
    )
    fig.tight_layout(rect=[0, 0, 1, 0.94])
    fig.savefig(out_png, dpi=150)
    plt.close(fig)


def main():
    limits = build_limits()
    pts, total_len, gen = build_centerline()
    metrics = analyze(pts, total_len)
    metrics.update(gen)

    render(pts, total_len, metrics, os.path.join(HERE, "centerline_design.png"))

    with open(os.path.join(HERE, "limits.json"), "w", encoding="utf-8") as f:
        json.dump(limits, f, ensure_ascii=False, indent=2)
    with open(os.path.join(HERE, "centerline.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, ensure_ascii=False, indent=2)

    print(json.dumps(limits["hard_limits"], ensure_ascii=False, indent=2))
    print(json.dumps(limits["derived"], ensure_ascii=False, indent=2))
    print("--- 候选中心线 ---")
    print(json.dumps(metrics, ensure_ascii=False, indent=2))
    print("--- 车速-半径 ---")
    for row in limits["speed_vs_radius"]:
        print(row)
    for row in limits["radius_vs_speed"]:
        print(row)
    for row in limits["crest_radius"]:
        print(row)


if __name__ == "__main__":
    main()
