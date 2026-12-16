r"""
入场段路面网格 v11（走线重做：消掉末段"向内斜→向右甩"的 S 形）
=============================================================
起因（2026-11-28 第六次反馈）："路面先是向内斜紧接着路面又向右边延申，
导致这个路面有一个起伏的坡，这个坡导致车飞起来，主要还是路的模型有问题"。

诊断（全部有数据）：末段 110 m 内横向从 -22.98 m 以 R=90 m **反向**甩回 0，
是对反向甩尾 + 端口强制的 +17.95° 横坡方向相反 → 车被双重向外甩。

v11 只做一件事：换走线，f∈[-360,0] 用正交端口坐标系下的 θ(f) 剖面重建
（Tools/tmp/make_design_v11.py，design_h550w_v11.json）。
  minR 90 → 131 m；横向摆幅 35.4 → 25.9 m（+11.27 .. -14.65，原 +11.27 .. -24.16）；
  反向甩尾整段消失；柱子净距 min +2.92 m；拼接点 θ 7.39°→7.59° 连续；
  端点误差 0.0000 m（接缝截面与 v8 逐位相同）。
网格侧沿用 v8 的截面自适应细分，参数一字未改。

v8 的成果保留：截面自适应细分（TOL_FOLD 1.5 mm）、横坡内倾、V_DESIGN=25.814、
BANK_MAX=5°、END_BLEND=300 m、UV0/UV1 统一、flat 法线。

=============== 以下为 v8 历史记录（保留备查）===============

实测（Unity 射线剖面，0.5 m 间隔，Tools/tmp/out_entry_profile.csv）：

    s=5460 处路面高度相对设计中心线呈 3.000 m 周期的三角波，
    峰峰值 29.4 mm；s=5380~5600 整段 20~29 mm；中段 7~11 mm；
    横坡几乎不变的地方（s=4900~4960）只有 2 mm。

机理（实测与解析一致）：
  相邻两个 3 m 截面之间是一个**非平面四边形** —— 两条截面线不平行（横坡 α 在变），
  四个角点不共面。Unity 沿对角线切两个三角面，而这条对角线正好穿过行车线，
  于是路面中心每 3 m 起伏一次：

      中心处塌陷 = ho · |Δsin(α)| / 2          （ho = 半宽+路肩 ≈ 9.6 m）

  s=5460：Δα/3m ≈ 0.33° → 9.6 × 0.00576 / 2 = 27.6 mm  ← 实测 29.4 mm ✓
  17.95° 横坡收敛段（END_BLEND=300 m 的中段）Δα 最大 → 起伏最大 → 就是用户报的那段。
  主赛道截面 0.63 m（Δα 只有 1/5），所以主赛道没有这个问题。

v8 做法（**不碰任何设计量，只加密网格**）：
  - 3 m 设计网格上的一切（P/T/alpha/width/UPV/ALONG、END_BLEND、端口标架）与 v7 逐位相同；
  - 在第 i 与 i+1 个节点之间插入 m-1 个中间截面，
        m = ceil( ho·|Δsinα| / 2 / TOL_FOLD )，上限 MAX_SUB
    TOL_FOLD = 2.0 mm → 单块折面的塌陷 ≤ 2 mm；
  - 中间截面的 P / T / UPV 用归一化线性插值（slerp），width / alpha / ALONG 线性插值，
    UPV 插值后再对 T 正交归一化。节点值原样保留（不重算），所以
    接缝截面、出生点、柱距、横坡剖面全部不变。

代价：截面数 1,892 → 约 4,000（三倍），单件 8k → 约 32k tris。

v7 的成果保留：横坡内倾、V_DESIGN=25.814、BANK_MAX=5°、END_BLEND=300 m、UV0/UV1 统一、flat 法线。

运行：
  "D:/steam/steamapps/common/Blender/blender.exe" -b --factory-startup \
      --python "D:/Unity/vr_racing/Docs/Design/TrackExt/build_entry_mesh_v11.py"
"""

import bpy
import bmesh
import json
import math
import os
import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
JSON = os.path.join(HERE, "design_h550w_v11.json")
FBX = os.path.join(HERE, "entry_h550w_v11.fbx")
META = os.path.join(HERE, "entry_h550w_v11_mesh.json")

SAMPLE_M = 3.0
G = 9.81
V_DESIGN = 25.814                 # v5: 与主赛道 centerline_open.json 一致（原 44.0）
BANK_MAX = math.radians(5.0)      # v5: 原 30.0
K_SIGMA = 50.0
A_SIGMA = 30.0
W_BLEND = 150.0                  # 末端宽度收敛长度
F_BLEND = 60.0                   # 末端标架收敛长度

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

# ---- PORT_A 精确接口（Port_Interface_v0.2.md，Z-up → Unity(-x, z+40.8, -y)）----
PORT_POS = np.array([-302.939, 51.536, -34.571])
PORT_T = np.array([-0.500246, -0.075731, -0.862565]); PORT_T /= np.linalg.norm(PORT_T)
PORT_U = np.array([0.230511, 0.948573, -0.216968]); PORT_U /= np.linalg.norm(PORT_U)
PORT_WIDTH = 19.26
PORT_R = np.cross(PORT_T, PORT_U)          # 本生成器的 RIGHT 约定：RIGHT x UPV = -T


# ---------------------------------------------------------------- 数据
d = json.load(open(JSON, "r", encoding="utf-8"))
P0 = np.asarray(d["path"], dtype=float)
s0 = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))])
n_sections = int(math.ceil(s0[-1] / SAMPLE_M)) + 1
st = np.linspace(0.0, s0[-1], n_sections)
P = np.column_stack([np.interp(st, s0, P0[:, k]) for k in range(3)])
P[-1] = PORT_POS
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


# ---------------------------------------------------------------- 标架
T = tangent(P)
hdg = np.unwrap(np.arctan2(T[:, 2], T[:, 0]))
k_raw = np.gradient(hdg, DS)
k_s = gauss_smooth(k_raw, K_SIGMA, DS)

radius = 1.0 / np.maximum(np.abs(k_raw), 1e-9)
bank = np.minimum(np.arctan(np.abs(k_s) * V_DESIGN ** 2 / G), BANK_MAX)
alpha_raw = np.sign(k_s) * bank   # v6: 原 -np.sign(k_s)（Unity 坐标下 r0 是左侧，符号必须取正）
END_BLEND = 300.0                 # v5: 200 -> 300，横坡收敛更缓；v2 起收敛到端口横坡
alpha = gauss_smooth(alpha_raw, A_SIGMA, DS)
PORT_ALPHA = math.radians(17.95)
wa = smooth_w(END_BLEND)
alpha[-len(wa):] = alpha[-len(wa):] * (1 - wa) + PORT_ALPHA * wa

up_world = np.array([0.0, 1.0, 0.0])
u0 = up_world[None, :] - (T @ up_world)[:, None] * T
u0 /= np.linalg.norm(u0, axis=1)[:, None]
r0 = np.cross(T, u0)
UPV = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]

# v4: 末端标架收敛到端口精确标架
dot_t0 = float(T[-1] @ PORT_T)
dot_u0_ = float(UPV[-1] @ PORT_U)
if dot_t0 < 0.9999 or dot_u0_ < 0.9999:
    raise SystemExit("PORT FRAME MISMATCH T=%.5f U=%.5f" % (dot_t0, dot_u0_))
wf = smooth_w(F_BLEND)
T[-len(wf):] = T[-len(wf):] * (1 - wf)[:, None] + PORT_T[None, :] * wf[:, None]
T /= np.linalg.norm(T, axis=1)[:, None]
Ub = UPV[-len(wf):] * (1 - wf)[:, None] + PORT_U[None, :] * wf[:, None]
Ub -= (Ub @ T[-len(wf):].T).diagonal()[:, None] * T[-len(wf):]
UPV[-len(wf):] = Ub / np.linalg.norm(Ub, axis=1)[:, None]
RIGHT = np.cross(T, UPV)

# ---------------------------------------------------------------- 宽度
def clear_width(rad):
    x = 1.0 / np.maximum(rad, 1e-6)
    t = np.clip((1.0 / R_W_MIN - x) / (1.0 / R_W_MIN - 1.0 / R_W_MAX), 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return W_MIN + (W_MAX - W_MIN) * t

width = clear_width(radius)
ww = smooth_w(W_BLEND)
width[-len(ww):] = width[-len(ww):] * (1 - ww) + PORT_WIDTH * ww
hw = width / 2.0
ho = hw + SHOULDER
w_wall_in = ho - WALL_T
w_kerb_out = ho - WALL_T + 0.01

# 沿路坐标：接缝处里程取 42 的整数倍（3 m 条纹 / 14 m 虚线同时连续）
ALONG = st + (round(st[-1] / 42.0) * 42.0 - st[-1])

# ---------------------------------------------------------------- 诊断
dot = np.clip(np.sum(RIGHT[:-1] * RIGHT[1:], axis=1), -1, 1)
turn = np.degrees(np.arccos(dot))
print("DIAG sections=%d length=%.2f ds=%.4f" % (n, st[-1], DS))
print("DIAG radius.min=%.1f width=[%.2f..%.2f] width_end=%.3f"
      % (radius.min(), width.min(), width.max(), width[-1]))
print("DIAG max RIGHT turn=%.2f deg at s=%.1f" % (turn.max(), st[int(np.argmax(turn))]))
print("DIAG end frame: T.PortT=%.6f  UPV.PortU=%.6f  RIGHT.PortR=%.6f"
      % (T[-1] @ PORT_T, UPV[-1] @ PORT_U, RIGHT[-1] @ PORT_R))
print("DIAG end bank=%.3f deg  along_end=%.2f" % (math.degrees(math.asin(float(PORT_R @ up_world))), ALONG[-1]))
print("DIAG pos err=%.4f m" % float(np.linalg.norm(P[-1] - PORT_POS)))
_ab = np.abs(np.degrees(alpha))
print("DIAG bank(deg): mean=%.2f p50=%.2f p90=%.2f max=%.2f  len>5deg=%.1f m  len>10deg=%.1f m"
      % (_ab.mean(), np.percentile(_ab, 50), np.percentile(_ab, 90), _ab.max(),
         float(np.sum(DS * (_ab > 5.0))), float(np.sum(DS * (_ab > 10.0)))))

# 手性自检：法线偏向弯心(内倾) 还是 偏离弯心(外倾)
# R_true = cross(up_world, T) 才是驾驶员右侧（Unity 左手系）；上一步的 r0 是左侧。
_Rtrue = np.cross(up_world[None, :], T)
_Rtrue /= np.linalg.norm(_Rtrue, axis=1)[:, None]
_lean = np.degrees(np.arcsin(np.clip(np.sum(UPV * _Rtrue, axis=1), -1.0, 1.0)))  # >0 法线偏右
_outer_low = _lean * np.sign(k_s)      # >0 => 外侧低 => 外倾
_frac_out = 100.0 * float(np.mean(_outer_low > 0.3))
_frac_in = 100.0 * float(np.mean(_outer_low < -0.3))
print("DIAG HANDEDNESS: inward=%.1f%% outward=%.1f%% (外倾必须≈0，否则符号写反)" % (_frac_in, _frac_out))
if _frac_out > 5.0:
    raise SystemExit("BANK SIGN BUG: %.1f%% sections banked outward" % _frac_out)


# ---------------------------------------------------------------- v8 截面自适应细分
# 相邻两个截面之间是一个非平面四边形（两条截面线不平行）。Unity 沿对角线切三角面，
# 折痕穿过行车线 → 路面中心每段起伏一次。这里把"四角点算出来的塌陷量"压到 TOL_FOLD。
#
# 塌陷量的直接定义（不靠公式外推）：
#   A = P - ho·R 是左侧外缘、B = P + ho·R 是右侧外缘，
#   a = y(A) - y(P) = -ho·R.y 是外缘相对中心线的抬升，
#   对角线上跨过中心的那一点 = (a_t0 - a_t1)/2   ← 就是要压的量。
TOL_FOLD = 0.0015        # m
SUB_SCAN = 64            # 每个 3 m 区间按 1/64 细格（0.047 m）搜索
MAX_STEP_M = 0.70        # 截面最大间距（对齐主赛道 0.63 m 的量级）


def slerp_unit(a, b, t):
    v = a * (1.0 - t) + b * t
    nv = np.linalg.norm(v)
    if nv < 1e-9:
        return a
    return v / nv


def frame_at(i, t):
    """第 i 与 i+1 个设计节点之间 t 处的截面标架（与真正生成网格时完全一致）。"""
    Pv = P[i] * (1.0 - t) + P[i + 1] * t
    Tv = slerp_unit(T[i], T[i + 1], t)
    Uv = slerp_unit(UPV[i], UPV[i + 1], t)
    Uv = Uv - Tv * float(Uv @ Tv)
    Uv = Uv / np.linalg.norm(Uv)
    Rv = np.cross(Tv, Uv)
    ho_v = 0.5 * (width[i] * (1.0 - t) + width[i + 1] * t) + SHOULDER
    return Pv, Tv, Uv, Rv, ho_v


def quad_dip(i, t0, t1):
    P0, _, _, R0, h0 = frame_at(i, t0)
    P1, _, _, R1, h1 = frame_at(i, t1)
    a0 = -h0 * float(R0[1])
    a1 = -h1 * float(R1[1])
    return abs(a0 - a1) / 2.0


_P2, _T2, _U2, _W2, _A2, _L2 = [], [], [], [], [], []
_sub_hist = []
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
    # 不要在这里补 t=1.0：下一区间的 t=0 就是同一个截面，
    # 补了会在每个设计节点重复发一次截面 → 4 个退化面/节点，Unity 焊接时剔除
    # （v8 早期实测：48,986 → 33,842 tris，正好少 1893×4）。
    _sub_hist.append(len(ts))
    for t in ts:
        Pv, Tv, Uv, _Rv, _hv = frame_at(i, t)
        _P2.append(Pv)
        _T2.append(Tv)
        _U2.append(Uv)
        _W2.append(width[i] * (1.0 - t) + width[i + 1] * t)
        _A2.append(alpha[i] * (1.0 - t) + alpha[i + 1] * t)
        _L2.append(ALONG[i] * (1.0 - t) + ALONG[i + 1] * t)
# 末截面原样收尾（接缝截面必须逐位不变）
_P2.append(P[-1])
_T2.append(T[-1])
_U2.append(UPV[-1])
_W2.append(width[-1])
_A2.append(alpha[-1])
_L2.append(ALONG[-1])

n_design = n
n = len(_P2)
P = np.asarray(_P2)
T = np.asarray(_T2)
UPV = np.asarray(_U2)
width = np.asarray(_W2)
alpha = np.asarray(_A2)
ALONG = np.asarray(_L2)
RIGHT = np.cross(T, UPV)
hw = width / 2.0
ho = hw + SHOULDER
w_wall_in = ho - WALL_T
w_kerb_out = ho - WALL_T + 0.01

_a = -ho * RIGHT[:, 1]
_fold_new = np.abs(_a[1:] - _a[:-1]) / 2.0
# 调试：把每根截面的 (里程, 半宽, 边高 a, 预测塌陷) 导出，便于和 Unity 射线剖面对账
_S_EMIT = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
with open(os.path.join(HERE, "_dbg_sections_v8.csv"), "w") as _f:
    _f.write("s,ho,a,dip\n")
    for _i in range(n):
        _d = 0.0 if _i == 0 else abs(_a[_i] - _a[_i - 1]) / 2.0
        _f.write("%.4f,%.4f,%.5f,%.5f\n" % (_S_EMIT[_i], ho[_i], _a[_i], _d))
_max_step = np.max(np.linalg.norm(np.diff(P, axis=0), axis=1))
print("DIAG v8 subdiv: sections %d -> %d  (max sub per 3m = %d, 实测最大步长 %.3f m)"
      % (n_design, n, max(_sub_hist), _max_step))
print("DIAG v8 fold: max=%.2f mm  p95=%.2f mm  (目标 ≤ %.2f mm)"
      % (_fold_new.max() * 1000, np.percentile(_fold_new, 95) * 1000, TOL_FOLD * 1000))
if _fold_new.max() > TOL_FOLD * 1.3:
    print("WARN: fold exceeds target (MAX_SUB 上限触发)")
# 接缝截面一致性自检
assert abs(float(ALONG[-1]) - float(round(st[-1] / 42.0) * 42.0)) < 1e-6, "ALONG 接缝相位漂了"


# ---------------------------------------------------------------- 坐标转换
def to_bl(v):
    """Unity (X,Y,Z) -> Blender (-X,-Z,Y)。"""
    v = np.asarray(v, dtype=float)
    return np.stack([-v[..., 0], -v[..., 2], v[..., 1]], axis=-1)


for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
for me in list(bpy.data.meshes):
    bpy.data.meshes.remove(me)


def make_material(name, rgb, rough=0.8):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next((nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    return mat


def tube_object(name, sections, mat, cap_start=True, cap_end=False):
    secs = np.asarray(sections, dtype=float)                  # (ns,4,3) Unity 坐标
    ns = len(secs)
    verts = [tuple(v) for v in to_bl(secs).reshape(-1, 3)]
    faces = []
    for i in range(ns - 1):
        for j in range(4):
            j2 = (j + 1) % 4
            faces.append((i * 4 + j, i * 4 + j2, (i + 1) * 4 + j2, (i + 1) * 4 + j))
    if cap_start:
        faces.append((3, 2, 1, 0))
    if cap_end:
        b = (ns - 1) * 4
        faces.append((b, b + 1, b + 2, b + 3))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.validate()
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    # ---- UV 按顶点序号写入：vi = i*4 + c，c: 0=(a,top) 1=(b,top) 2=(b,bot) 3=(a,bot)
    # v7：a 侧是驾驶员右侧，主赛道约定 u=0 在左侧 → 横向 0 / w 互换；
    #     沿路平移 -ALONG[-1]，使接缝处 v=0（主赛道 PORT_A 的弧长起点就是 0）。
    w = np.linalg.norm(secs[:, 1] - secs[:, 0], axis=1)
    h = np.linalg.norm(secs[:, 3] - secs[:, 0], axis=1)
    ALONG_END = float(ALONG[-1])
    uv0 = mesh.uv_layers.new(name="UVMap")
    uv1 = mesh.uv_layers.new(name="UV1")
    for p in mesh.polygons:
        if p.index >= (ns - 1) * 4:
            for lp in p.loop_indices:
                vi = mesh.loops[lp].vertex_index
                x, y, z = verts[vi]
                uv0.data[lp].uv = (x * 0.25, y * 0.25)
                uv1.data[lp].uv = (0.5, 0.5)
            continue
        k = p.index % 4
        for lp in p.loop_indices:
            vi = mesh.loops[lp].vertex_index
            i, c = divmod(vi, 4)
            along = float(ALONG[i]) - ALONG_END
            if k in (0, 2):                                    # 顶面 / 底面
                b_side = c in (1, 2)
                uv0.data[lp].uv = (0.0 if b_side else float(w[i]), along)
                uv1.data[lp].uv = (0.0 if b_side else 1.0, along)
            else:                                              # 侧面
                bot = c in (2, 3)
                uv0.data[lp].uv = (along, float(h[i]) if bot else 0.0)
                uv1.data[lp].uv = (along, 1.0 if bot else 0.0)

    ob = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.data.materials.append(mat)
    # ---- 法线：按面法线（flat），与主赛道 mesh_smooth_type='FACE' 一致 ----
    # 只开 use_smooth=True 会把"顶面法线"和 45° 斜边板法线平均，
    # 实测顶面法线与端口法向差 45°，整段路面受光比主赛道暗 → 接缝一条浅色分界线。
    # 改为 flat 后，顶面法线 = 截面法向（接缝处与主赛道逐点一致）。
    # 截面间距 3 m，弯道上相邻面法线差约 1.9° → 亮度调制 <1%，肉眼不可见。
    for poly in mesh.polygons:
        poly.use_smooth = False
    return ob


def ribbon(name, a_fn, b_fn, top, bot, mat):
    secs = []
    for i in range(n):
        a, b = a_fn(i), b_fn(i)
        secs.append((
            P[i] + RIGHT[i] * a + UPV[i] * top,
            P[i] + RIGHT[i] * b + UPV[i] * top,
            P[i] + RIGHT[i] * b + UPV[i] * bot,
            P[i] + RIGHT[i] * a + UPV[i] * bot,
        ))
    return tube_object(name, secs, mat), np.asarray(secs)


mat_deck = make_material("M_EntryDeck", (0.36, 0.37, 0.385), 0.82)
mat_body = make_material("M_EntryBody", (0.27, 0.28, 0.30), 0.86)
mat_rail = make_material("M_EntryRail", (0.66, 0.66, 0.64), 0.62)
mat_kerb = make_material("M_EntryKerb", (0.55, 0.55, 0.53), 0.75)

specs = [
    ("Entry_Deck", lambda i: -ho[i], lambda i: ho[i], 0.0, -DECK_THICK, mat_deck),
    ("Entry_Body", lambda i: -(ho[i] - BODY_INSET), lambda i: ho[i] - BODY_INSET,
     -DECK_THICK, -DECK_THICK - BODY_DEPTH, mat_body),
    ("Entry_Wall_L", lambda i: -ho[i], lambda i: -w_wall_in[i], WALL_H, -DECK_THICK - WALL_FOOT, mat_rail),
    ("Entry_Wall_R", lambda i: w_wall_in[i], lambda i: ho[i], WALL_H, -DECK_THICK - WALL_FOOT, mat_rail),
    ("Entry_Kerb_L", lambda i: -w_kerb_out[i], lambda i: -hw[i], KERB_H, -KERB_DEPTH, mat_kerb),
    ("Entry_Kerb_R", lambda i: hw[i], lambda i: w_kerb_out[i], KERB_H, -KERB_DEPTH, mat_kerb),
]
objs, end_ring = [], {}
for nm, a_fn, b_fn, top, bot, mat in specs:
    ob, secs = ribbon(nm, a_fn, b_fn, top, bot, mat)
    objs.append(ob)
    ring = secs[-1] - PORT_POS
    end_ring[nm] = np.column_stack([ring @ PORT_R, ring @ PORT_U, ring @ PORT_T])   # (s, n, along)

print("DIAG end ring (s=横向[RIGHT, 低侧为正], n=法向, a=沿路) —— 应与既有赛道端口一致")
for nm, r in end_ring.items():
    print("  %-14s" % nm + "  ".join("(%.3f,%.3f,%.3f)" % tuple(c) for c in r))

# ---------------------------------------------------------------- 导出
bpy.ops.object.select_all(action="DESELECT")
for ob in objs:
    ob.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(
    filepath=FBX, use_selection=True, object_types={"MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    mesh_smooth_type="FACE", use_mesh_modifiers=True,
)

tris = sum(len(ob.data.polygons) for ob in objs)
meta = {
    "source": os.path.basename(JSON), "fbx": os.path.basename(FBX),
    "sections": n, "sections_design": n_design,
    "subdiv": {"tol_fold_mm": TOL_FOLD * 1000, "max_sub_per_3m": int(max(_sub_hist)),
               "fold_max_mm": round(float(_fold_new.max() * 1000), 2),
               "fold_p95_mm": round(float(np.percentile(_fold_new, 95) * 1000), 2),
               "max_step_m": round(float(_max_step), 3)},
    "sample_m": round(float(DS), 4), "length_m": round(float(st[-1]), 1),
    "quads": tris,
    "width_range_m": [round(float(width.min()), 2), round(float(width.max()), 2)],
    "width_end_m": round(float(width[-1]), 3),
    "max_section_turn_deg": round(float(turn.max()), 2),
    "radius_min_m": round(float(radius.min()), 1),
    "bank_deg": {"v_design": V_DESIGN, "cap": round(math.degrees(BANK_MAX), 2),
                 "mean": round(float(np.abs(np.degrees(alpha)).mean()), 2),
                 "max": round(float(np.abs(np.degrees(alpha)).max()), 2),
                 "end": 17.95, "end_blend_m": END_BLEND},
    "unity_start": [round(float(v), 3) for v in P[0]],
    "unity_end": [round(float(v), 3) for v in P[-1]],
    "along_end_m": round(float(ALONG[-1]), 3),
    "objects": [ob.name for ob in objs],
    "uv_layers": ["UVMap", "UV1"],
    "uv_convention": {"uv0_top": "u=横向米(0=驾驶员左侧,与主赛道一致), v=沿路米(接缝处=0)",
                      "uv0_side": "u=沿路米(接缝处=0), v=高度米",
                      "uv1_top": "u=横向归一化(0=左,1=右), v=沿路米(接缝处=0)"},
    "end_ring_port_frame": {k: [[round(float(x), 3) for x in c] for c in v] for k, v in end_ring.items()},
    "unity_materials": {"Entry_Deck": "M_Track_Asphalt", "Entry_Body": "M_Track_BodySide",
                        "Entry_Wall_L": "M_Track_Rail", "Entry_Wall_R": "M_Track_Rail",
                        "Entry_Kerb_L": "M_Track_Kerb", "Entry_Kerb_R": "M_Track_Kerb"},
}
json.dump(meta, open(META, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print("EXPORTED", FBX)
