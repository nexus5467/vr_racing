r"""
入场段 5,656 m 路面网格（Blender -> FBX）
========================================
输入：design_h550w.json 的 path（Unity 世界坐标，5,231 点）
断面：完全复用 build_greybox.py 的规则
  - 净宽：弯道 16 m / 大直道 20 m（按曲率平滑插值）
  - 硬路肩：每侧 1.0 m
  - 桥面板厚：1.2 m
  - 防撞墙：0.42 厚 × 1.15 高，墙脚伸到板底以下 0.10 m
  - 路缘石：宽 0.59 m，高 0.075 m
  - banking：atan(|k| v²/g)，上限 30°

坐标：Blender 顶点 = (-X, Z, -Y)，其中 (X,Y,Z) 是 Unity 世界坐标。
      导出 axis_forward='-Z', axis_up='Y', bake_space_transform=True
      （与 sky_rings.fbx / 石柱 FBX 完全同一套参数，导入后自动重合）。

运行：
  & "D:\steam\steamapps\common\Blender\blender.exe" -b --factory-startup \
      --python "D:\Unity\vr_racing\Docs\Design\TrackExt\build_entry_mesh.py"

⚠️ 产物只写到 Docs，不复制到 Assets、不改场景、不动石柱。
"""

import bpy
import bmesh
import json
import math
import os
import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
JSON = os.path.join(HERE, "design_h550w.json")
FBX = os.path.join(HERE, "entry_h550w.fbx")
META = os.path.join(HERE, "entry_h550w_mesh.json")

SAMPLE_M = 3.0          # 截面间距
G = 9.81
V_DESIGN = 44.0         # m/s ≈ 158 km/h（与设计报告一致）
BANK_MAX = math.radians(30.0)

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
P0 = np.asarray(d["path"], dtype=float)          # Unity 世界坐标
s0 = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P0, axis=0), axis=1))])
st = np.arange(0.0, s0[-1] + SAMPLE_M, SAMPLE_M)
P = np.column_stack([np.interp(st, s0, P0[:, k]) for k in range(3)])
P[-1] = P0[-1]                                    # 精确落在 PORT_A
n = len(P)

# ---------------------------------------------------------------- 局部标架
def tangent(p):
    t = np.empty_like(p)
    t[1:-1] = p[2:] - p[:-2]
    t[0] = p[1] - p[0]
    t[-1] = p[-1] - p[-2]
    return t / np.linalg.norm(t, axis=1)[:, None]

T = tangent(P)
# 水平航向角 -> 曲率（左转为正）
hdg = np.unwrap(np.arctan2(T[:, 2], T[:, 0]))
k = np.gradient(hdg, SAMPLE_M)
radius = 1.0 / np.maximum(np.abs(k), 1e-9)

def clear_width(rad):
    x = 1.0 / np.maximum(rad, 1e-6)
    t = np.clip((1.0 / R_W_MIN - x) / (1.0 / R_W_MIN - 1.0 / R_W_MAX), 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return W_MIN + (W_MAX - W_MIN) * t

width = clear_width(radius)
bank = np.minimum(np.arctan(np.abs(k) * V_DESIGN ** 2 / G), BANK_MAX)
alpha = -np.sign(k) * bank

up_world = np.array([0.0, 1.0, 0.0])
u0 = up_world[None, :] - (T @ up_world)[:, None] * T
u0 /= np.linalg.norm(u0, axis=1)[:, None]
r0 = np.cross(T, u0)
RIGHT = r0 * np.cos(alpha)[:, None] - u0 * np.sin(alpha)[:, None]
UPV = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]

# ---------------------------------------------------------------- 坐标转换
def to_bl(v):
    """Unity 世界 (X,Y,Z) -> Blender (x,y,z)。

    项目既定映射：Blender (x,y,z) -> Unity (-x, z, -y)。
    反解：bx=-X, by=-Z, bz=Y。
    ⚠️ 早期版本写成 (-X, Z, -Y)，导致导入 Unity 后 y/z 反号，
       且 verify 脚本用了互逆的错误公式所以没发现。以 Unity 侧 bounds 实测为准。
    """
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
    """sections: list of 4-tuples，每个是 Unity 世界坐标的四个截面角点。"""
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

hw = width / 2.0
ho = hw + SHOULDER
wi = ho - WALL_T + 0.02        # 墙内侧相对甲板边缘内缩 2 cm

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
    "sample_m": SAMPLE_M,
    "length_m": round(float(s0[-1]), 1),
    "triangles": tris,
    "width_range_m": [round(float(width.min()), 2), round(float(width.max()), 2)],
    "bank_max_deg": round(float(np.degrees(bank.max())), 2),
    "radius_min_m": round(float(radius.min()), 1),
    "unity_start": [round(float(v), 3) for v in P[0]],
    "unity_end": [round(float(v), 3) for v in P[-1]],
    "objects": [ob.name for ob in objs],
}
json.dump(meta, open(META, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print("EXPORTED", FBX)
print(json.dumps(meta, ensure_ascii=False))
