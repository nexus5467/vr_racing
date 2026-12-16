r"""
入场段 5,677 m 路面网格 v2（修截面扭转）
========================================
相对 v1 的改动（只动截面标架，中心线完全不变）：
  1. 弧长重采样改为 linspace，消除末段 1.44 m 短截面造成的 8.6° 跳变；
  2. 对设计曲率做高斯低通（sigma 50 m），避免曲率变号处 banking 突变；
  3. 横坡角再平滑一次（sigma 30 m），消除 30° 限幅产生的平台边缘；
  4. 末端 200 m 用 smoothstep 收敛到 PORT_A 既有赛道横坡 +17.95°
     （由 Port_Interface_v0.2.md 的路面法向反解，符号与本项目 alpha 一致）；
  5. 输出新文件名 entry_h550w_v2.fbx，不覆盖 v1。

诊断：v1 相邻截面 RIGHT 最大转角 13.49°/3m（s=5631），
       v2 目标 < 3°/3m。

运行：
  "D:/steam/steamapps/common/Blender/blender.exe" -b --factory-startup \
      --python "D:/Unity/vr_racing/Docs/Design/TrackExt/build_entry_mesh_v2.py"
"""

import bpy
import bmesh
import json
import math
import os
import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
JSON = os.path.join(HERE, "design_h550w.json")
FBX = os.path.join(HERE, "entry_h550w_v2.fbx")
META = os.path.join(HERE, "entry_h550w_v2_mesh.json")

SAMPLE_M = 3.0
G = 9.81
V_DESIGN = 44.0
BANK_MAX = math.radians(30.0)
PORT_ALPHA = math.radians(17.95)   # 目标端口横坡（v2 新增）
K_SIGMA = 50.0                     # 曲率低通 sigma (m)
A_SIGMA = 30.0                     # 横坡低通 sigma (m)
END_BLEND = 200.0                  # 末端端口横坡收敛长度 (m)

W_MIN, W_MAX = 16.0, 20.0
R_W_MIN, R_W_MAX = 90.0, 400.0
SHOULDER = 1.0
DECK_THICK = 1.2
WALL_T = 0.42
WALL_H = 1.15
WALL_FOOT = 0.10
KERB_W = SHOULDER - WALL_T + 0.01
KERB_H = 0.075
KERB_DEPTH = 0.35


# ---------------------------------------------------------------- 数据
d = json.load(open(JSON, "r", encoding="utf-8"))
P0 = np.asarray(d["path"], dtype=float)
s0 = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))])
n_sections = int(math.ceil(s0[-1] / SAMPLE_M)) + 1
st = np.linspace(0.0, s0[-1], n_sections)          # v2: 均匀、恰好落在 PORT_A
P = np.column_stack([np.interp(st, s0, P0[:, k]) for k in range(3)])
P[-1] = P0[-1]
n = len(P)
DS = st[1] - st[0]


# ---------------------------------------------------------------- 滤波工具
def gauss_smooth(x, sigma_m, ds):
    """镜像 padding 的高斯低通，保持端点值不被拉向 0。"""
    r = int(math.ceil(3.0 * sigma_m / ds))
    t = np.arange(-r, r + 1) * ds
    w = np.exp(-0.5 * (t / sigma_m) ** 2)
    w /= w.sum()
    xp = np.concatenate([x[:r][::-1], x, x[-r:][::-1]])
    return np.convolve(xp, w, mode="valid")


# ---------------------------------------------------------------- 局部标架
def tangent(p):
    t = np.empty_like(p)
    t[1:-1] = p[2:] - p[:-2]
    t[0] = p[1] - p[0]
    t[-1] = p[-1] - p[-2]
    return t / np.linalg.norm(t, axis=1)[:, None]


T = tangent(P)
hdg = np.unwrap(np.arctan2(T[:, 2], T[:, 0]))
k_raw = np.gradient(hdg, DS)
k_s = gauss_smooth(k_raw, K_SIGMA, DS)             # v2: 曲率低通（只用于横坡）

# 路宽仍按原始曲率算，保持 v1 的 16~20 m 与柱间净距，不被滤波吃掉
radius = 1.0 / np.maximum(np.abs(k_raw), 1e-9)
radius_bank = 1.0 / np.maximum(np.abs(k_s), 1e-9)
bank = np.minimum(np.arctan(np.abs(k_s) * V_DESIGN ** 2 / G), BANK_MAX)
alpha_raw = -np.sign(k_s) * bank
alpha_s = gauss_smooth(alpha_raw, A_SIGMA, DS)     # v2: 横坡低通

# v2: 末端 200 m 平滑收敛到端口既有横坡
nb = int(math.ceil(END_BLEND / DS))
w = np.linspace(0.0, 1.0, nb)
w = w * w * (3.0 - 2.0 * w)
alpha_s[-nb:] = alpha_s[-nb:] * (1.0 - w) + PORT_ALPHA * w
alpha = alpha_s

up_world = np.array([0.0, 1.0, 0.0])
u0 = up_world[None, :] - (T @ up_world)[:, None] * T
u0 /= np.linalg.norm(u0, axis=1)[:, None]
r0 = np.cross(T, u0)
RIGHT = r0 * np.cos(alpha)[:, None] - u0 * np.sin(alpha)[:, None]
UPV = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]

# ---------------------------------------------------------------- 诊断
dot = np.clip(np.sum(RIGHT[:-1] * RIGHT[1:], axis=1), -1, 1)
turn = np.degrees(np.arccos(dot))
print("DIAG sections=%d length=%.2f ds=%.4f" % (n, st[-1], DS))
print("DIAG radius.min=%.1f bank.max=%.2f alpha_end=%.2f target=%.2f"
      % (radius.min(), np.degrees(bank.max()), np.degrees(alpha[-1]), np.degrees(PORT_ALPHA)))
print("DIAG max RIGHT turn=%.2f deg at s=%.1f  (v1 was 13.49)"
      % (turn.max(), st[int(np.argmax(turn))]))


# ---------------------------------------------------------------- 坐标转换
def to_bl(v):
    """Unity (X,Y,Z) -> Blender (-X,-Z,Y)。"""
    v = np.asarray(v, dtype=float)
    return np.stack([-v[..., 0], -v[..., 2], v[..., 1]], axis=-1)


# ---------------------------------------------------------------- Blender 工具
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


def tube_object(name, sections, mat, cap=True):
    verts = to_bl(np.asarray([v for sec in sections for v in sec], dtype=float).reshape(-1, 4, 3))
    verts = [tuple(v) for sec in verts for v in sec]
    faces = []
    for i in range(len(sections) - 1):
        for j in range(4):
            j2 = (j + 1) % 4
            faces.append((i * 4 + j, i * 4 + j2, (i + 1) * 4 + j2, (i + 1) * 4 + j))
    if cap:
        faces.append((0, 1, 2, 3))
        b = (len(sections) - 1) * 4
        faces.append((b + 3, b + 2, b + 1, b))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.validate()
    mesh.update()
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.data.materials.append(mat)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = True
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
    return tube_object(name, secs, mat)


mat_deck = make_material("M_EntryDeck", (0.36, 0.37, 0.385), 0.82)
mat_body = make_material("M_EntryBody", (0.27, 0.28, 0.30), 0.86)
mat_rail = make_material("M_EntryRail", (0.66, 0.66, 0.64), 0.62)
mat_kerb = make_material("M_EntryKerb", (0.55, 0.55, 0.53), 0.75)

hw = width = np.empty(n)
# clear_width 与 v1 完全一致
def clear_width(rad):
    x = 1.0 / np.maximum(rad, 1e-6)
    t = np.clip((1.0 / R_W_MIN - x) / (1.0 / R_W_MIN - 1.0 / R_W_MAX), 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return W_MIN + (W_MAX - W_MIN) * t
width = clear_width(radius)
hw = width / 2.0
ho = hw + SHOULDER
wi = ho - WALL_T + 0.02

objs = []
objs.append(ribbon("Entry_Deck", lambda i: -hw[i], lambda i: hw[i], 0.0, -0.02, mat_deck))
objs.append(ribbon("Entry_Body", lambda i: -ho[i], lambda i: ho[i], -0.02, -DECK_THICK, mat_body))
objs.append(ribbon("Entry_Wall_L", lambda i: -ho[i], lambda i: -wi[i], WALL_H, -DECK_THICK - WALL_FOOT, mat_rail))
objs.append(ribbon("Entry_Wall_R", lambda i: wi[i], lambda i: ho[i], WALL_H, -DECK_THICK - WALL_FOOT, mat_rail))
objs.append(ribbon("Entry_Kerb_L", lambda i: -wi[i], lambda i: -hw[i], KERB_H, -KERB_DEPTH, mat_kerb))
objs.append(ribbon("Entry_Kerb_R", lambda i: hw[i], lambda i: wi[i], KERB_H, -KERB_DEPTH, mat_kerb))

# ---------------------------------------------------------------- 导出
bpy.ops.object.select_all(action="DESELECT")
for ob in objs:
    ob.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(
    filepath=FBX,
    use_selection=True,
    object_types={"MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_NONE",
    axis_forward="-Z",
    axis_up="Y",
    bake_space_transform=True,
    mesh_smooth_type="FACE",
    use_mesh_modifiers=True,
)

tris = sum(len(ob.data.polygons) for ob in objs)
meta = {
    "source": os.path.basename(JSON),
    "fbx": os.path.basename(FBX),
    "sections": n,
    "sample_m": round(float(DS), 4),
    "length_m": round(float(s0[-1]), 1),
    "triangles": tris,
    "width_range_m": [round(float(width.min()), 2), round(float(width.max()), 2)],
    "bank_max_deg": round(float(np.degrees(alpha.max())), 2),
    "alpha_end_deg": round(float(np.degrees(alpha[-1])), 2),
    "max_section_turn_deg": round(float(turn.max()), 2),
    "radius_min_m": round(float(radius.min()), 1),
    "radius_bank_min_m": round(float(radius_bank.min()), 1),
    "unity_start": [round(float(v), 3) for v in P[0]],
    "unity_end": [round(float(v), 3) for v in P[-1]],
    "objects": [ob.name for ob in objs],
}
json.dump(meta, open(META, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print("EXPORTED", FBX)
print(json.dumps(meta, ensure_ascii=False))
