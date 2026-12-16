r"""诊断入场段（design_h550w.json）当前的横向倾角 / 纵向坡度分布。
复刻 build_entry_mesh_v4.py 的标架计算，只读，不生成任何东西。
用法： Blender python 直接跑（需要 numpy）
  "D:/steam/steamapps/common/Blender/5.3/python/bin/python.exe" \
      "D:/Unity/vr_racing/Docs/Design/TrackExt/diag_bank_v4.py"
"""
import json
import math
import os

import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
JSON = os.path.join(HERE, "design_h550w.json")

SAMPLE_M = 3.0
G = 9.81
V_DESIGN = 44.0
BANK_MAX = math.radians(30.0)
K_SIGMA = 50.0
A_SIGMA = 30.0
END_BLEND = 200.0
PORT_ALPHA = math.radians(17.95)

d = json.load(open(JSON, "r", encoding="utf-8"))
P0 = np.asarray(d["path"], dtype=float)
s0 = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))])
n_sections = int(math.ceil(s0[-1] / SAMPLE_M)) + 1
st = np.linspace(0.0, s0[-1], n_sections)
P = np.column_stack([np.interp(st, s0, P0[:, k]) for k in range(3)])
n = len(P)
DS = st[1] - st[0]


def gauss_smooth(x, sigma_m, ds):
    r = int(math.ceil(3.0 * sigma_m / ds))
    t = np.arange(-r, r + 1) * ds
    w = np.exp(-0.5 * (t / sigma_m) ** 2)
    w /= w.sum()
    xp = np.concatenate([x[:r][::-1], x, x[-r:][::-1]])
    return np.convolve(xp, w, mode="valid")


def smooth_w(m):
    w = np.linspace(0.0, 1.0, int(math.ceil(m / DS)))
    return w * w * (3.0 - 2.0 * w)


def tangent(p):
    t = np.empty_like(p)
    t[1:-1] = p[2:] - p[:-2]
    t[0] = p[1] - p[0]
    t[-1] = p[-1] - p[-2]
    return t / np.linalg.norm(t, axis=1)[:, None]


T = tangent(P)
hdg = np.unwrap(np.arctan2(T[:, 2], T[:, 0]))
k_raw = np.gradient(hdg, DS)
k_s = gauss_smooth(k_raw, K_SIGMA, DS)
radius = 1.0 / np.maximum(np.abs(k_raw), 1e-9)

bank_cap = np.minimum(np.arctan(np.abs(k_s) * V_DESIGN ** 2 / G), BANK_MAX)
alpha_raw = -np.sign(k_s) * bank_cap
alpha = gauss_smooth(alpha_raw, A_SIGMA, DS)
wa = smooth_w(END_BLEND)
alpha[-len(wa):] = alpha[-len(wa):] * (1 - wa) + PORT_ALPHA * wa
adeg = np.degrees(alpha)

# 纵坡：中心线高程沿弧长
grade = np.gradient(P[:, 1], st) * 100.0

print("== 基础 ==")
print("sections=%d  length=%.1f m  ds=%.4f" % (n, st[-1], DS))
print("radius min=%.1f m   width 由 v4 另算" % radius.min())
print("纵坡: min=%.2f%%  max=%.2f%%  mean=%.2f%%" % (grade.min(), grade.max(), grade.mean()))

print("\n== 当前横坡 alpha（v_design=44 m/s，cap 30°）==")
a = np.abs(adeg)
print("max=%.2f°   mean=%.2f°   p50=%.2f°  p90=%.2f°  p99=%.2f°"
      % (a.max(), a.mean(), np.percentile(a, 50), np.percentile(a, 90), np.percentile(a, 99)))
tot = st[-1]
for th in (3, 5, 8, 10, 15, 20, 25, 29):
    L = float(np.sum(DS * (a > th)))
    print("  |alpha| > %2d° : %7.1f m (%.1f%% of length)" % (th, L, 100 * L / tot))
print("  触到 30° 限幅的截面占比: %.1f%%" % (100 * np.mean(bank_cap >= BANK_MAX - 1e-9)))

print("\n== 每 500 m 分段 ==")
print("  s范围          纵坡mean  |   横坡 mean / max   | R min")
edges = np.arange(0, tot + 500, 500)
for i in range(len(edges) - 1):
    m = (st >= edges[i]) & (st < edges[i + 1])
    if not m.any():
        continue
    print("  %5.0f-%5.0f m   %6.2f%%   |  %6.2f° / %6.2f°  | %5.1f"
          % (edges[i], edges[i + 1], grade[m].mean(), np.abs(adeg[m]).mean(),
             np.abs(adeg[m]).max(), radius[m].min()))

print("\n== 灵敏度：不同设计车速下的横坡上限（未限幅前的 atan(k v^2/g)）==")
need = np.degrees(np.arctan(np.abs(k_s) * V_DESIGN ** 2 / G))
for v in (20, 25, 30, 35, 44):
    b = np.degrees(np.arctan(np.abs(k_s) * v ** 2 / G))
    print("  v=%2d m/s (%3.0f km/h): mean=%5.2f°  p90=%5.2f°  max=%5.2f°"
          % (v, v * 3.6, b.mean(), np.percentile(b, 90), b.max()))

print("\n== 场景：不同设计车速 + 不同上限（末端仍 200 m 收敛到 17.95°）==")
wa2 = smooth_w(200.0)
for v in (25.814, 30.0, 44.0):
    for capd in (3.0, 5.0, 6.0, 10.0, 17.0, 30.0):
        b = np.minimum(np.arctan(np.abs(k_s) * v ** 2 / G), math.radians(capd))
        al = gauss_smooth(-np.sign(k_s) * b, 30.0, DS)
        al[-len(wa2):] = al[-len(wa2):] * (1 - wa2) + PORT_ALPHA * wa2
        print("  v=%5.1f cap=%4.1f° -> mean %5.2f°  p90 %5.2f°  max %5.2f°  @s=12: %4.1f°  @s=5000: %4.1f°"
              % (v, capd, np.abs(np.degrees(al)).mean(), np.percentile(np.abs(np.degrees(al)), 90),
                 np.abs(np.degrees(al)).max(), abs(np.degrees(al[4])), abs(np.degrees(al[int(5000 / DS)]))))

print("\n== 沿程采样（当前版）==")
for s in (0, 100, 500, 1000, 2000, 3000, 4000, 5000, 5400, 5600):
    i = min(int(s / DS), n - 1)
    print("  s=%5d m  bank=%6.2f°  grade=%6.2f%%  R=%6.1f m" % (s, adeg[i], grade[i], radius[i]))
print("  纵坡单独造成的路面倾角 = %.1f°" % math.degrees(math.atan(np.abs(grade.mean()) / 100)))

print("\n== 相邻截面 RIGHT 转角（扭率）==")
# 重建 UPV 求 RIGHT
up_world = np.array([0.0, 1.0, 0.0])
u0 = up_world[None, :] - (T @ up_world)[:, None] * T
u0 /= np.linalg.norm(u0, axis=1)[:, None]
r0 = np.cross(T, u0)
UPV = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]
RIGHT = np.cross(T, UPV)
dot = np.clip(np.sum(RIGHT[:-1] * RIGHT[1:], axis=1), -1, 1)
turn = np.degrees(np.arccos(dot))
print("max=%.2f°/3m at s=%.1f   mean=%.3f°" % (turn.max(), st[int(np.argmax(turn))], turn.mean()))
