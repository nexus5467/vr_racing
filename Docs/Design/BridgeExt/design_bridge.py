r"""石林出口下一站 · 跨海斜拉桥高架（Cable-Stayed Bridge）· 走线设计稿
================================================================================
从 PORT_C = (-1473.138, 10.000, -143.932) 精确接出。参考图：白色双门塔斜拉索、
白色高墩引桥、暖色落日、深蓝海面。本脚本只出设计 JSON / 指标 / 走线图，
**不动 Unity 场景**；确认后才用 build_bridge_mesh.py 生成 FBX 装机。

设计要点（全部对齐出口段方法论）：
  · 端口侧 s=0 强制 P=P_C、T=T_C、UPV=(0,1,0)、width=20、alpha=0；
  · 纵坡 0 → 抬升 → 主跨平段 → 缓降 → 末端 0%，全部用 smoothstep 保证坡度连续；
  · 横坡 0（直线走线，无曲率）—— 与 PORT_C 天然严丝合缝，避免横坡接缝折角；
  · UV 相位从出口末端 ALONG 续上（3804.314），不从 0 重开。
  · 桥塔/拉索/桥墩布点独立于路面，写入 JSON 供 Blender 生成器使用。

常规：numpy + matplotlib；路径 /d/python/python.exe。
"""
import json
import math
import os

import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib import font_manager

# 中文字体（Windows 雅黑），缺字时用英文标签兜底
for _fp in [r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"]:
    if os.path.exists(_fp):
        font_manager.fontManager.addfont(_fp)
        plt.rcParams["font.sans-serif"] = [font_manager.FontProperties(fname=_fp).get_name()]
        break
plt.rcParams["axes.unicode_minus"] = False

HERE = os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- 端口 C（实测，来自 design_exit_final.json）
# 2026-12-01 起直接读出口段设计稿，避免两边标高/切线各写一份而漂移
_EXIT = os.path.join(HERE, "..", "TrackExtB", "design_exit_final.json")
if os.path.exists(_EXIT):
    _D = json.load(open(_EXIT, encoding="utf-8"))
    PORT_POS = np.array(_D["port_c"]["pos"], float)
    PORT_T = np.array(_D["port_c"]["tangent"], float)
else:
    PORT_POS = np.array([-1473.1378670752947, 42.0, -143.93188626146025])
    PORT_T = np.array([-0.9962189685592356, 0.0, -0.08687788373788104])
PORT_T /= np.linalg.norm(PORT_T)
PORT_UP = np.array([0.0, 1.0, 0.0])
A0_UV = 3804.3142520289784      # 出口段末端弧长（B 口 2502.662 + 1300），UV 接续用
PORT_WIDTH = 20.0

# ---------------------------------------------------------------- 桥型几何参数
L_TOTAL = 2600.0        # 全线长（s=0..2600）
Y_START = float(PORT_POS[1])   # 接 PORT_C（2026-12-01：10 → 42，出口段已抬高）
Y_DECK = Y_START + 36.0        # 主跨桥面标高（离海面 y=2 有 76 m 通航净空）
Y_END = Y_START + 10.0         # 末端标高（留下一站接口）
S_RISE = (150.0, 920.0) # 抬升段
S_FALL = (1680.0, 2430.0)  # 降坡段

# 桥塔（参考图：两组门式双柱塔，共 4 根塔柱；两塔夹主跨）
TOWER_S = [900.0, 1700.0]        # 塔位（沿 s），主跨 800 m
TOWER_H = 240.0                   # 塔柱高出桥面高度（m）
TOWER_LAT = 15.0                  # 每塔两柱横向间距的一半（m），略宽于净宽 20
TOWER_BASE_W = 5.4                # 塔柱底宽（沿前进方向 m）
TOWER_TOP_W = 3.2
TOWER_BASE_D = 6.0                # 塔柱横向厚
TOWER_TOP_D = 3.6
CROSSBEAM_FRACS = [0.42, 0.78]    # 门塔横梁高度（相对塔高）
CABLES_PER_FAN = 20               # 每塔每侧索数（主跨侧 + 两侧边跨侧）
CABLE_FAN_S = 340.0               # 扇面沿 s 展开长度
CABLE_ANCHOR_FRACS = (0.30, 0.96) # 塔上锚点高度分布
CABLE_DECK_LAT = 12.2             # 索锚在桥面外侧一点

# 引桥高墩（只铺引桥段，主跨内不设墩）
PIER_SPACING = 90.0
PIER_TOP_W = 4.6        # 墩顶（沿 s）
PIER_BOT_W = 6.0
PIER_TOP_D = 5.0        # 墩横向
PIER_BOT_D = 6.2
PIER_SEA_BOTTOM = -14.0 # 墩底在海面下
PIER_CAP_H = 1.8
PIER_EXCLUDE = [(TOWER_S[0] - 60, TOWER_S[1] + 60), (0.0, 30.0), (L_TOTAL - 30.0, L_TOTAL)]  # 塔区与两端不设墩

# 路面截面（与出口段同规格）
SHOULDER = 1.0
DECK_THICK = 1.2
BODY_DEPTH = 5.0
WALL_T, WALL_H = 0.42, 1.15
SAMPLE_M = 2.0


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def elevation(s):
    """桥面中心线高程 y(s)，C1 连续（坡度在端点为 0）。"""
    y = np.full_like(np.asarray(s, dtype=float), Y_START)
    # 抬升
    t = (np.asarray(s) - S_RISE[0]) / (S_RISE[1] - S_RISE[0])
    y = y + (Y_DECK - Y_START) * smoothstep(t)
    # 降坡
    t2 = (np.asarray(s) - S_FALL[0]) / (S_FALL[1] - S_FALL[0])
    y = y - (Y_DECK - Y_END) * smoothstep(t2)
    return y


def build():
    n = int(math.ceil(L_TOTAL / SAMPLE_M)) + 1
    s = np.linspace(0.0, L_TOTAL, n)
    # 走线：直线，方向 = PORT_T 的水平投影（桥面纵坡由 y(s) 提供）
    th = PORT_T / np.linalg.norm(PORT_T[[0, 2]])  # 水平单位切向（y=0）
    th = np.array([th[0], 0.0, th[2]])
    lateral = np.array([th[2], 0.0, -th[0]])     # 驾驶员右（Unity 右手）
    xy = PORT_POS[None, :] + s[:, None] * th[None, :]
    P = xy.copy()
    P[:, 1] = elevation(s)

    # 纵坡（解析导数，检查连续性）
    dy_ds = np.gradient(P[:, 1], s)
    # 帧：T 由相邻差分给出（含纵坡），UPV 保持竖直（横坡 0）
    T = np.empty_like(P)
    T[1:-1] = P[2:] - P[:-2]
    T[0] = P[1] - P[0]
    T[-1] = P[-1] - P[-2]
    T /= np.linalg.norm(T, axis=1)[:, None]
    UPV = np.tile(np.array([0.0, 1.0, 0.0]), (n, 1))
    RIGHT = np.cross(T, UPV)
    width = np.full(n, PORT_WIDTH)
    ALONG = A0_UV + s

    # ---------------- 自检
    diag = []
    diag.append("sections=%d  L=%.1f m  ds=%.2f" % (n, L_TOTAL, SAMPLE_M))
    diag.append("start pos=(%.4f,%.4f,%.4f) err=%.4f m"
                % (P[0, 0], P[0, 1], P[0, 2], np.linalg.norm(P[0] - PORT_POS)))
    diag.append("start T·PortT=%.6f  UPV=(0,1,0)  right=(%.4f,%.4f,%.4f)"
                % (T[0] @ PORT_T, RIGHT[0, 0], RIGHT[0, 1], RIGHT[0, 2]))
    diag.append("end pos=(%.3f,%.3f,%.3f)  y[0]=%.4f y[max]=%.4f y[end]=%.4f"
                % (P[-1, 0], P[-1, 1], P[-1, 2], P[0, 1], P[:, 1].max(), P[-1, 1]))
    diag.append("grade: start=%.4f%% max=%.2f%% min=%.2f%% end=%.4f%%"
                % (dy_ds[0] * 100, dy_ds.max() * 100, dy_ds.min() * 100, dy_ds[-1] * 100))
    diag.append("UV: ALONG[0]=%.4f ALONG[-1]=%.4f" % (ALONG[0], ALONG[-1]))

    # ---------------- 塔 / 索 / 墩布点
    towers = []
    for k, s0 in enumerate(TOWER_S):
        p = center_at(s0)
        towers.append(dict(id="T%d" % (k + 1), s=s0, pos=p.tolist(), height=TOWER_H,
                           lat=TOWER_LAT, base_w=TOWER_BASE_W, top_w=TOWER_TOP_W,
                           base_d=TOWER_BASE_D, top_d=TOWER_TOP_D,
                           crossbeam_fracs=CROSSBEAM_FRACS))

    cables = []
    for k, s0 in enumerate(TOWER_S):
        tower_top = center_at(s0) + np.array([0.0, TOWER_H, 0.0])
        for side in (-1, 1):  # -1 边跨侧（远离主跨），+1 主跨侧
            for j in range(CABLES_PER_FAN):
                u = (j + 1) / float(CABLES_PER_FAN)
                sa = s0 + side * CABLE_FAN_S * u
                if sa < 5.0 or sa > L_TOTAL - 5.0:
                    continue
                # 塔上锚点：近塔索锚得低、远索锚得高（扇形自塔顶散开）
                frac = CABLE_ANCHOR_FRACS[0] + (CABLE_ANCHOR_FRACS[1] - CABLE_ANCHOR_FRACS[0]) * u
                # 两侧桥面锚点各一组（左右对称），每根索派生两条
                for lr in (-1, 1):
                    top = tower_top.copy()
                    top += lateral * (lr * TOWER_LAT)
                    top[1] = center_at(s0)[1] + TOWER_H * frac
                    deck = center_at(sa) + lateral * (lr * CABLE_DECK_LAT)
                    cables.append(dict(id="C%d_%s_%02d_%s" % (k + 1, "main" if side > 0 else "side", j + 1, "L" if lr < 0 else "R"),
                                       s_deck=sa, s_tower=s0, top=top.tolist(), deck=deck.tolist(),
                                       tower="T%d" % (k + 1), side="main" if side > 0 else "side"))

    piers = []
    sp = PIER_SPACING
    s0 = sp
    while s0 < L_TOTAL - 20.0:
        if not any(a <= s0 <= b for a, b in PIER_EXCLUDE):
            piers.append(dict(id="P%02d" % (len(piers) + 1), s=s0, pos=center_at(s0).tolist(),
                              top_w=PIER_TOP_W, bot_w=PIER_BOT_W, top_d=PIER_TOP_D, bot_d=PIER_BOT_D,
                              sea_bottom=PIER_SEA_BOTTOM, cap_h=PIER_CAP_H))
        s0 += sp

    return dict(P=P, s=s, T=T, UPV=UPV, RIGHT=RIGHT, width=width, ALONG=ALONG,
                dy_ds=dy_ds, towers=towers, cables=cables, piers=piers,
                lateral=lateral, heading=th, diag=diag)


def center_at(sv):
    sv = float(sv)
    tt = np.array([PORT_T[0], 0.0, PORT_T[2]])
    tt /= np.linalg.norm(tt)
    p = PORT_POS + tt * sv
    p[1] = float(elevation(np.array([sv]))[0])
    return p


def save(f):
    out = dict(version="CSB2-v2", port_c=dict(pos=PORT_POS.tolist(), tangent=PORT_T.tolist(),
                                              up=PORT_UP.tolist(), width=PORT_WIDTH, uv=A0_UV),
               params=dict(L_TOTAL=L_TOTAL, Y_START=Y_START, Y_DECK=Y_DECK, Y_END=Y_END,
                           S_RISE=list(S_RISE), S_FALL=list(S_FALL), TOWER_S=TOWER_S,
                           TOWER_H=TOWER_H, CABLES_PER_FAN=CABLES_PER_FAN, PIER_SPACING=PIER_SPACING),
               path=f["P"].tolist(), s=f["s"].tolist(), grade=f["dy_ds"].tolist(),
               uv=f["ALONG"].tolist(), towers=f["towers"], cables=f["cables"], piers=f["piers"],
               diag=f["diag"])
    json.dump(out, open(os.path.join(HERE, "design_bridge.json"), "w", encoding="utf-8"), ensure_ascii=False)
    print("\n".join(f["diag"]))
    print("towers=%d cables=%d piers=%d" % (len(f["towers"]), len(f["cables"]), len(f["piers"])))
    print("-> design_bridge.json")


def plot(f):
    P, s, dy = f["P"], f["s"], f["dy_ds"]
    th = f["heading"]
    along = (P[:, 0] - PORT_POS[0]) * th[0] + (P[:, 2] - PORT_POS[2]) * th[2]
    fig, axs = plt.subplots(3, 1, figsize=(13, 11), gridspec_kw={"height_ratios": [1, 1, 1.5]})
    # 纵断面
    a = axs[0]
    a.plot(along, P[:, 1], color="#1565c0", lw=2)
    a.axhline(2.0, color="#0277bd", ls="--", lw=1, label="sea y=2")
    for t in f["towers"]:
        a.axvline(t["s"], color="#c62828", lw=2)
        a.text(t["s"], P[0, 1] + 8, "塔 %s" % t["id"], ha="center", color="#c62828")
    for p in f["piers"]:
        a.plot([p["s"], p["s"]], [p["pos"][1] - 5, p["pos"][1]], color="#555", lw=2)
    a.set_title("纵断面（塔位 / 墩位 / 桥面高程 / 海面）")
    a.set_ylabel("y (m)"); a.grid(alpha=.3); a.legend(loc="lower right")
    # 坡度
    b = axs[1]
    b.plot(along, dy * 100, color="#2e7d32", lw=2)
    b.axhline(0, color="k", lw=.6); b.set_title("纵坡（%）"); b.set_ylabel("grade %"); b.grid(alpha=.3)
    # 平面图
    c = axs[2]
    c.plot(P[:, 0], P[:, 2], color="#1565c0", lw=2, label="bridge centerline")
    c.scatter([PORT_POS[0]], [PORT_POS[2]], c="gold", s=90, zorder=5, label="PORT_C (接入口)")
    for t in f["towers"]:
        lat = f["lateral"]
        p = np.array(t["pos"])
        c.plot([p[0] - lat[0] * TOWER_LAT, p[0] + lat[0] * TOWER_LAT],
               [p[2] - lat[2] * TOWER_LAT, p[2] + lat[2] * TOWER_LAT], color="#c62828", lw=5)
    for p in f["piers"]:
        c.scatter([p["pos"][0]], [p["pos"][2]], c="#666", s=16)
    c.set_title("平面（正西方向跨海，塔位红线 / 墩位灰点）"); c.set_xlabel("x"); c.set_ylabel("z")
    c.grid(alpha=.3); c.legend(loc="upper right"); c.set_aspect("equal")
    plt.tight_layout()
    path = os.path.join(HERE, "design_bridge_sheet.png")
    fig.savefig(path, dpi=130)
    print("figure -> design_bridge_sheet.png")


if __name__ == "__main__":
    f = build()
    save(f)
    plot(f)
