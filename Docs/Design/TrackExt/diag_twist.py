"""诊断入场段路面截面标架是否存在扭转/跳变（Blender -b --python 运行）"""
import json, math, os
import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
d = json.load(open(os.path.join(HERE, "design_h550w.json"), encoding="utf-8"))
P0 = np.asarray(d["path"], float)
s0 = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))])
DS = 3.0
st = np.arange(0.0, s0[-1] + DS, DS)
P = np.column_stack([np.interp(st, s0, P0[:, k]) for k in range(3)])
P[-1] = P0[-1]
n = len(P)
print("sections", n, "length", round(s0[-1], 2), "last ds", round(st[-1] - st[-2], 3))

def tangent(p):
    t = np.empty_like(p)
    t[1:-1] = p[2:] - p[:-2]
    t[0] = p[1] - p[0]
    t[-1] = p[-1] - p[-2]
    return t / np.linalg.norm(t, axis=1)[:, None]

T = tangent(P)
hdg = np.unwrap(np.arctan2(T[:, 2], T[:, 0]))
k = np.gradient(hdg, DS)
radius = 1.0 / np.maximum(np.abs(k), 1e-9)
V = 44.0; G = 9.81
bank = np.minimum(np.arctan(np.abs(k) * V * V / G), math.radians(30))
alpha = -np.sign(k) * bank
up = np.array([0., 1., 0.])
u0 = up[None, :] - (T @ up)[:, None] * T
u0 /= np.linalg.norm(u0, axis=1)[:, None]
r0 = np.cross(T, u0)
RIGHT = r0 * np.cos(alpha)[:, None] - u0 * np.sin(alpha)[:, None]
UPV = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]

# 相邻截面 RIGHT 的夹角（度）
dot = np.sum(RIGHT[:-1] * RIGHT[1:], axis=1)
dot = np.clip(dot, -1, 1)
turn = np.degrees(np.arccos(dot))
# alpha 跳变
dalpha = np.degrees(np.diff(alpha))

print("min radius", round(radius.min(), 1), "max bank deg", round(np.degrees(bank.max()), 2))
print("sign changes in k:", int(np.sum(np.diff(np.sign(k)) != 0)))
print("max |dalpha| deg", round(np.abs(dalpha).max(), 2), "at s", round(st[int(np.argmax(np.abs(dalpha)))], 1))
print("max section turn deg", round(turn.max(), 2), "at s", round(st[int(np.argmax(turn))], 1))

idx = np.argsort(np.abs(dalpha))[::-1][:12]
print("\nTop alpha jumps:")
for i in sorted(idx):
    print("  s=%7.1f  k=%+9.5f  bank=%5.1f  alpha %+6.1f -> %+6.1f  d=%+6.1f  RIGHTturn=%5.1f  R=%7.1f"
          % (st[i], k[i], np.degrees(bank[i]), np.degrees(alpha[i]), np.degrees(alpha[i+1]),
             np.degrees(alpha[i+1]-alpha[i]), turn[i], radius[i]))

print("\nLast 25 sections:")
for i in range(n-25, n-1):
    print("  s=%7.1f  k=%+9.5f  bank=%5.1f  alpha=%+6.1f  Rturn=%5.2f  R=%8.1f  P=(%8.2f,%7.2f,%8.2f)"
          % (st[i], k[i], np.degrees(bank[i]), np.degrees(alpha[i]), turn[i], radius[i],
             P[i,0], P[i,1], P[i,2]))

# 检查 PORT_A 处与既有赛道切线的夹角
tan_a = np.array([-0.500246, -0.075731, -0.862565])
tan_a2 = tan_a[[0,2]] / np.linalg.norm(tan_a[[0,2]])
end_t = T[-1][[0,2]] / np.linalg.norm(T[-1][[0,2]])
print("\nPORT_A horizontal tangent dot:", round(float(np.dot(tan_a2, end_t)), 6))
print("end hdg deg", round(np.degrees(np.arctan2(end_t[1], end_t[0])), 3),
      "port hdg deg", round(np.degrees(np.arctan2(tan_a2[1], tan_a2[0])), 3))
