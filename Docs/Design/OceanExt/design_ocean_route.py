"""
斜拉桥 PORT_D -> 潜海俯冲引桥 -> 全景玻璃海底隧道 赛道走线设计 (OCEAN-v1.1)
纯 numpy/matplotlib 数值积分，直接积分平滑纵坡 grade(s) 与曲率 kappa(s)，
保证 C2 连续、最大纵坡严格控制在 -9.0% (-5.1°)、精确在 s=700m 穿入海面 y=2.0m。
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

# 1. PORT_D 精确锚点（来自 Docs/Design/BridgeExt/design_bridge.json）
PORT_D_POS = np.array([-4063.3071853293072, 52.0, -369.81438397995095], dtype=float)
PORT_D_TAN = np.array([-0.9962189685592356, 0.0, -0.08687788373788104], dtype=float)
PORT_D_TAN /= np.linalg.norm(PORT_D_TAN)
PORT_D_UV = 6404.314252028978
SEA_LEVEL_Y = 2.0

L_TOTAL = 2250.0
DS = 2.0
N = int(round(L_TOTAL / DS)) + 1
s = np.linspace(0.0, L_TOTAL, N)


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / max(edge1 - edge0, 1e-9), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smootherstep(edge0, edge1, x):
    t = np.clip((x - edge0) / max(edge1 - edge0, 1e-9), 0.0, 1.0)
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def raised_pulse(s_arr, s0, s1, ramp, peak):
    up = smootherstep(s0, s0 + ramp, s_arr)
    dn = 1.0 - smootherstep(s1 - ramp, s1, s_arr)
    return peak * up * dn


# 2. 水平曲率 kappa(s) (rad/m，Unity 左手系：+ 为右转，- 为左转)
kappa = np.zeros_like(s)
kappa += raised_pulse(s, 100.0, 670.0, 130.0, -1.0 / 540.0)   # S1 左缓弯 R=540m
kappa += raised_pulse(s, 810.0, 1280.0, 110.0, +1.0 / 255.0)  # S3 浅海阳光鲨鱼右大弯 R=255m
kappa += raised_pulse(s, 1300.0, 1555.0, 70.0, -1.0 / 168.0)  # S4a 珊瑚峡谷左弯 R=168m
kappa += raised_pulse(s, 1565.0, 1830.0, 70.0, +1.0 / 158.0)  # S4b 珊瑚峡谷右弯 R=158m
kappa += raised_pulse(s, 1850.0, 2070.0, 65.0, -1.0 / 340.0)  # S5 深海水母海沟柔和收弯进直道

# 3. 直接构造平滑梯形纵坡 dy/ds 并积分（严格限制最大下坡 <= 9.0%，精确在 s≈700m 过 y=2m）
# S1 俯冲段：0 -> -0.090，积分校准使 y(700) = 2.0m（落差 50.0m）
g_dive = -0.090 * smootherstep(40.0, 190.0, s) * (1.0 - smootherstep(620.0, 810.0, s))
# 自动微调 S1 纵坡幅度，使 y(700) 精准落到 SEA_LEVEL_Y = 2.0m
idx_700 = int(round(700.0 / DS))
# 水下缓降段：S2/S3 (-3.4%) -> S4 (-2.8%) -> S5 平缓收零 (s=2050 归 0)
g_under = (
    -0.036 * smootherstep(650.0, 780.0, s) * (1.0 - smootherstep(1260.0, 1400.0, s))
    - 0.028 * smootherstep(1260.0, 1400.0, s) * (1.0 - smootherstep(1820.0, 2040.0, s))
)

# 计算在 s=700 处的总降幅并精确归一化 g_dive
dive_drop_700 = -float(np.trapezoid(g_dive[: idx_700 + 1], s[: idx_700 + 1]))
under_drop_700 = -float(np.trapezoid(g_under[: idx_700 + 1], s[: idx_700 + 1]))
target_dive_drop = (52.0 - SEA_LEVEL_Y) - under_drop_700
scale_dive = target_dive_drop / max(dive_drop_700, 1e-6)
dy_ds = g_dive * scale_dive + g_under

y = np.zeros_like(s)
y[0] = PORT_D_POS[1]
for i in range(1, N):
    y[i] = y[i - 1] + 0.5 * (dy_ds[i - 1] + dy_ds[i]) * DS

grade_pct = dy_ds * 100.0

# 4. 水平轨迹数值积分
psi0 = math.atan2(PORT_D_TAN[0], PORT_D_TAN[2])
psi = np.zeros_like(s)
psi[0] = psi0
for i in range(1, N):
    psi[i] = psi[i - 1] + 0.5 * (kappa[i - 1] + kappa[i]) * DS

horiz_scale = np.sqrt(np.clip(1.0 - dy_ds ** 2, 0.25, 1.0))
x = np.zeros_like(s)
z = np.zeros_like(s)
x[0], z[0] = PORT_D_POS[0], PORT_D_POS[2]
for i in range(1, N):
    tx_mid = math.sin(0.5 * (psi[i - 1] + psi[i]))
    tz_mid = math.cos(0.5 * (psi[i - 1] + psi[i]))
    step_h = 0.5 * (horiz_scale[i - 1] + horiz_scale[i]) * DS
    x[i] = x[i - 1] + tx_mid * step_h
    z[i] = z[i - 1] + tz_mid * step_h

# 5. 横坡（Banking）与路面宽度
bank_deg = np.clip(kappa * 1050.0, -6.5, 6.5)
bank_deg *= smoothstep(60.0, 140.0, s) * (1.0 - smoothstep(2040.0, 2140.0, s))
width = 20.0 - 2.0 * smootherstep(500.0, 740.0, s) + 1.0 * raised_pulse(s, 1280.0, 1840.0, 80.0, 1.0)

abs_k = np.abs(kappa)
v_ms = np.where(abs_k > 1e-5, np.sqrt(9.5 / np.maximum(abs_k, 1e-5)), 62.0)
v_kmh = np.minimum(v_ms * 3.6, 220.0)

# 6. 自相交净距检查
pts_xz = np.stack([x, z], axis=1)
min_nonlocal_dist = 9999.0
for i in range(0, N, 5):
    j_start = i + 60
    if j_start < N:
        d = np.linalg.norm(pts_xz[j_start:] - pts_xz[i], axis=1)
        m = float(d.min())
        if m < min_nonlocal_dist:
            min_nonlocal_dist = m

idx_sea = int(np.argmin(np.abs(y - SEA_LEVEL_Y)))
s_sea = float(s[idx_sea])

zones = [
    {"id": "S0", "name": "桥尾顺接段", "s0": 0, "s1": 80, "color": "#94A3B8"},
    {"id": "S1", "name": "星河潜海俯冲引桥", "s0": 80, "s1": 700, "color": "#C084FC"},
    {"id": "S2", "name": "穿水蓝光遮罩口", "s0": 700, "s1": 800, "color": "#38BDF8"},
    {"id": "S3", "name": "浅海阳光鲨鱼弧道", "s0": 800, "s1": 1300, "color": "#0EA5E9"},
    {"id": "S4", "name": "珊瑚峡谷高速S弯", "s0": 1300, "s1": 1820, "color": "#F59E0B"},
    {"id": "S5", "name": "深海发光水母海沟", "s0": 1820, "s1": 2250, "color": "#6366F1"},
]

out_data = {
    "version": "OCEAN-v1.1",
    "port_d": {
        "pos": PORT_D_POS.tolist(),
        "tangent": PORT_D_TAN.tolist(),
        "uv": PORT_D_UV,
        "width": 20.0,
    },
    "port_e": {
        "pos": [float(x[-1]), float(y[-1]), float(z[-1])],
        "tangent": [float(math.sin(psi[-1])), 0.0, float(math.cos(psi[-1]))],
        "uv": float(PORT_D_UV + L_TOTAL),
        "width": float(width[-1]),
    },
    "summary": {
        "length_m": L_TOTAL,
        "s_enter_sea_m": s_sea,
        "y_start_m": float(y[0]),
        "y_at_700m": float(y[idx_700]),
        "y_min_m": float(y.min()),
        "max_depth_below_sea_m": float(SEA_LEVEL_Y - y.min()),
        "min_grade_pct": float(grade_pct.min()),
        "max_grade_deg": float(math.degrees(math.atan(abs(grade_pct.min()) / 100.0))),
        "min_turn_radius_m": float(1.0 / np.max(np.abs(kappa))),
        "max_bank_deg": float(np.max(np.abs(bank_deg))),
        "min_nonlocal_clearance_m": min_nonlocal_dist,
        "est_drive_time_sec": float(np.sum(DS / (v_kmh / 3.6))),
    },
    "zones": zones,
    "path": [[float(x[i]), float(y[i]), float(z[i])] for i in range(N)],
    "s": [float(v) for v in s],
    "psi_rad": [float(v) for v in psi],
    "kappa": [float(v) for v in kappa],
    "grade_pct": [float(v) for v in grade_pct],
    "bank_deg": [float(v) for v in bank_deg],
    "width": [float(v) for v in width],
    "uv": [float(PORT_D_UV + v) for v in s],
}

json_path = os.path.join(OUT_DIR, "design_ocean_route.json")
with open(json_path, "w", encoding="utf-8") as f:
    json.dump(out_data, f, ensure_ascii=False, indent=2)

# 8. 绘制零重叠高清 4 面板蓝图
fig = plt.figure(figsize=(16.5, 10.8), dpi=135, facecolor="#0B1120")
gs = fig.add_gridspec(2, 2, height_ratios=[1.25, 1.0], width_ratios=[1.35, 1.0], hspace=0.28, wspace=0.22)

def style_ax(ax, title):
    ax.set_facecolor("#111A2E")
    ax.set_title(title, color="#F1F5F9", fontsize=12.2, fontweight="bold", pad=10)
    ax.tick_params(colors="#94A3B8", labelsize=9)
    for sp in ax.spines.values():
        sp.set_color("#334155")
    ax.grid(True, color="#1E293B", linestyle="--", linewidth=0.7)

# --- Panel 1: 俯视平面走线图 ---
ax1 = fig.add_subplot(gs[0, 0])
style_ax(ax1, "① 俯视平面路线图（Unity 世界坐标 X-Z，自东向西接出 PORT_D）")

bx = PORT_D_POS[0] - PORT_D_TAN[0] * np.linspace(350, 0, 40)
bz = PORT_D_POS[2] - PORT_D_TAN[2] * np.linspace(350, 0, 40)
ax1.plot(bx, bz, color="#E2E8F0", lw=4.5, alpha=0.65, label="斜拉桥末端 (PORT_D前350m)")

for zn in zones:
    m = (s >= zn["s0"]) & (s <= zn["s1"])
    ax1.plot(x[m], z[m], color=zn["color"], lw=4.5, solid_capstyle="round",
             label=f'{zn["id"]} {zn["name"]} ({zn["s1"]-zn["s0"]}m)')

milestones = [
    (0, "PORT_D\ny=52m", (-18, 32), "#F8FAFC"),
    (idx_sea, f"穿入海面 y=2m\ns={s_sea:.0f}m", (-20, 40), "#38BDF8"),
    (int(1050 / DS), "浅海阳光\n巨型锤头鲨群", (18, -42), "#7DD3FC"),
    (int(1430 / DS), "珊瑚峡谷\n左弯 R=168m", (-22, 34), "#FBBF24"),
    (int(1690 / DS), "海草岩礁\n右弯 R=158m", (-15, -48), "#F59E0B"),
    (int(2020 / DS), "深海发光\n水母海沟", (-25, -52), "#A5B4FC"),
    (N - 1, f"PORT_E 预留口\ny={y[-1]:.0f}m", (12, 34), "#E2E8F0"),
]
for idx, txt, off, col in milestones:
    ax1.scatter([x[idx]], [z[idx]], color=col, s=58, zorder=6, edgecolors="#0B1120", linewidths=1.2)
    ax1.annotate(
        txt, xy=(x[idx], z[idx]), xytext=off, textcoords="offset points",
        color=col, fontsize=8.6, fontweight="bold",
        arrowprops=dict(arrowstyle="->", color=col, lw=1.0, alpha=0.85),
        bbox=dict(boxstyle="round,pad=0.25", fc="#0F172A", ec=col, alpha=0.90, lw=0.8),
    )

for s_arr_pt in [350, 1050, 1560, 2000]:
    idx = int(s_arr_pt / DS)
    ax1.annotate("", xy=(x[idx + 14], z[idx + 14]), xytext=(x[idx], z[idx]),
                 arrowprops=dict(arrowstyle="->", color="#FFFFFF", lw=1.8))

ax1.set_xlim(x.min() - 220, PORT_D_POS[0] + 430)
ax1.set_ylim(z.min() - 260, z.max() + 360)
ax1.set_aspect("equal", adjustable="box")
ax1.set_xlabel("Unity X (m)", color="#CBD5E1", fontsize=9.5)
ax1.set_ylabel("Unity Z (m)", color="#CBD5E1", fontsize=9.5)
ax1.legend(loc="upper left", fontsize=7.8, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0", ncol=2)

# --- Panel 2: 全景玻璃隧道横断面示意图 ---
ax2 = fig.add_subplot(gs[0, 1])
style_ax(ax2, "② 海底透明全景玻璃隧道 · 典型横断面（比例 1:1）")

ax2.axhspan(-3.0, 18.0, color="#0B2447", alpha=0.55)
ang = np.linspace(-0.08, np.pi + 0.08, 120)
gx = 10.5 * np.cos(ang)
gy = 1.0 + 9.5 * np.sin(ang)
ax2.fill(gx, gy, color="#0F172A", alpha=0.58)
ax2.plot(gx, gy, color="#38BDF8", lw=3.2, label="85% 通透全景弧形玻璃罩 (R=10.5m)")
ax2.plot(gx * 1.045, gy + 0.35, color="#64748B", lw=1.4, ls="--", label="极细深钛骨架肋环 (每30m一道)")

ax2.fill([-10.6, 10.6, 10.6, -10.6], [-2.2, -2.2, 0.0, 0.0], color="#1E293B", edgecolor="#475569", lw=1.2)
ax2.plot([-9.0, 9.0], [0.05, 0.05], color="#94A3B8", lw=4.0, label="可驶路面 (宽 18.0m)")
ax2.scatter([-8.8, 8.8], [0.35, 0.35], color="#22D3EE", s=68, zorder=6, label="路肩青白导引灯带 (±8.8m)")
ax2.plot([-8.5, -8.5], [0, 3.2], color="#F43F5E", lw=1.6, ls=":", label="平滑隐形护栏碰撞面 (±8.5m)")
ax2.plot([8.5, 8.5], [0, 3.2], color="#F43F5E", lw=1.6, ls=":")

car = FancyBboxPatch((-0.985, 0.08), 1.97, 1.24, boxstyle="round,pad=0.08", fc="#EF4444", ec="#FCA5A5", lw=1.5, zorder=7)
ax2.add_patch(car)
ax2.text(0, 1.75, "法拉利 812 (1.97×1.28m)", color="#FCA5A5", ha="center", fontsize=8.4, fontweight="bold")

ax2.annotate("", xy=(0, 10.5), xytext=(0, 0.05), arrowprops=dict(arrowstyle="<->", color="#7DD3FC", lw=1.3))
ax2.text(0.55, 5.2, "穹顶净高\n10.5 m\n(VR不压抑)", color="#7DD3FC", fontsize=8.6, fontweight="bold")
ax2.annotate("", xy=(9.0, -1.15), xytext=(-9.0, -1.15), arrowprops=dict(arrowstyle="<->", color="#E2E8F0", lw=1.3))
ax2.text(0, -1.95, "路面净宽 18.0 m", color="#E2E8F0", ha="center", fontsize=8.6, fontweight="bold")

ax2.text(0, 11.9, "↑ 穹顶外 3~12m：巨型锤头鲨 / 发光水母 / 阳光水面 ↑", color="#7DD3FC", ha="center", fontsize=8.5, fontweight="bold")
ax2.text(-13.0, 4.5, "珊瑚礁\n海草林\n气泡柱", color="#FBBF24", ha="center", fontsize=8.4, fontweight="bold")
ax2.text(13.0, 4.5, "火山岩礁\n发光水母\n鱼群", color="#A5B4FC", ha="center", fontsize=8.4, fontweight="bold")

ax2.set_xlim(-16.0, 16.0)
ax2.set_ylim(-2.8, 17.5)
ax2.set_aspect("equal", adjustable="box")
ax2.set_xlabel("横向距离 (m)", color="#CBD5E1", fontsize=9.5)
ax2.set_ylabel("相对路面高度 (m)", color="#CBD5E1", fontsize=9.5)
ax2.legend(loc="upper center", fontsize=7.5, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0", ncol=2)

# --- Panel 3: 纵断面高程与海面水深图 ---
ax3 = fig.add_subplot(gs[1, 0])
style_ax(ax3, "③ 纵断面高程剖面与水深关系（海面 y = 2.0 m）")

ax3.axhspan(-58, SEA_LEVEL_Y, color="#0C4A6E", alpha=0.35)
ax3.axhline(SEA_LEVEL_Y, color="#38BDF8", lw=2.0, ls="--", label="海平面 y = 2.0 m")

for zn in zones:
    m = (s >= zn["s0"]) & (s <= zn["s1"])
    ax3.plot(s[m], y[m], color=zn["color"], lw=3.8)
    mid_s = 0.5 * (zn["s0"] + zn["s1"])
    mid_y = float(np.interp(mid_s, s, y))
    ax3.text(mid_s, mid_y + 6.5, zn["id"], color=zn["color"], ha="center", fontsize=9, fontweight="bold")

ax3.scatter([s_sea], [SEA_LEVEL_Y], color="#38BDF8", s=70, zorder=6)
ax3.annotate(
    f"穿水口 s={s_sea:.0f}m (y={y[idx_sea]:.1f}m)\n最大下坡 {grade_pct.min():.1f}% (~{out_data['summary']['max_grade_deg']:.1f}°)",
    xy=(s_sea, SEA_LEVEL_Y), xytext=(s_sea + 110, 22),
    color="#7DD3FC", fontsize=8.8, fontweight="bold",
    arrowprops=dict(arrowstyle="->", color="#7DD3FC", lw=1.2),
    bbox=dict(boxstyle="round,pad=0.25", fc="#0F172A", ec="#38BDF8", alpha=0.92)
)

ax3.text(1050, -33, "浅海水深 ~25m\n(可见阳光水面)", color="#7DD3FC", ha="center", fontsize=8.5)
ax3.text(1560, -47, "中层珊瑚峡谷 ~38m", color="#FBBF24", ha="center", fontsize=8.5)
ax3.text(2040, -53, f"深海水母海沟 {SEA_LEVEL_Y - y.min():.0f}m", color="#A5B4FC", ha="center", fontsize=8.5)

ax3.set_xlim(0, L_TOTAL)
ax3.set_ylim(-58, 62)
ax3.set_xlabel("沿赛道里程 s (m)", color="#CBD5E1", fontsize=9.5)
ax3.set_ylabel("世界高程 y (m)", color="#CBD5E1", fontsize=9.5)
ax3.legend(loc="upper right", fontsize=8.5, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0")

# --- Panel 4: 纵坡 / 横坡 / 推荐车速 曲线 ---
ax4 = fig.add_subplot(gs[1, 1])
style_ax(ax4, "④ 纵坡(%)、横坡(°)与舒适过弯车速(km/h)")

l1, = ax4.plot(s, grade_pct, color="#38BDF8", lw=2.3, label="纵坡 Grade (%) [左轴]")
l2, = ax4.plot(s, bank_deg, color="#F472B6", lw=2.3, label="横坡 Bank (°) [左轴，向弯心倾]")
ax4.axhline(0, color="#475569", lw=0.9)
ax4.set_ylim(-11.5, 9.5)
ax4.set_xlim(0, L_TOTAL)
ax4.set_xlabel("沿赛道里程 s (m)", color="#CBD5E1", fontsize=9.5)
ax4.set_ylabel("纵坡 (%) / 横坡 (°)", color="#CBD5E1", fontsize=9.5)

ax4r = ax4.twinx()
l3, = ax4r.plot(s, v_kmh, color="#FACC15", lw=2.0, ls="--", alpha=0.9, label="舒适车速 (km/h) [右轴]")
ax4r.set_ylabel("推荐车速 (km/h)", color="#FACC15", fontsize=9.5)
ax4r.tick_params(colors="#FACC15", labelsize=9)
ax4r.set_ylim(90, 245)
ax4r.spines["right"].set_color("#FACC15")

ax4.legend(handles=[l1, l2, l3], loc="lower right", fontsize=8.0, facecolor="#0F172A", edgecolor="#334155", labelcolor="#E2E8F0")

fig.suptitle(
    f"跨海斜拉桥 PORT_D → 全景玻璃海底隧道 · 路线设计蓝图 (OCEAN-v1.1)  |  全长 {L_TOTAL:.0f} m · 最大下坡 {grade_pct.min():.1f}% ({out_data['summary']['max_grade_deg']:.1f}°) · 最大水深 {SEA_LEVEL_Y - y.min():.0f} m · 预计耗时 {out_data['summary']['est_drive_time_sec']:.0f} s",
    color="#F8FAFC", fontsize=13.0, fontweight="bold", y=0.968
)

sheet_path = os.path.join(OUT_DIR, "design_ocean_route_sheet.png")
plt.savefig(sheet_path, dpi=135, bbox_inches="tight", facecolor=fig.get_facecolor())
plt.close(fig)

print("SUMMARY:", json.dumps(out_data["summary"], ensure_ascii=False, indent=2))
print("PORT_E:", out_data["port_e"])
