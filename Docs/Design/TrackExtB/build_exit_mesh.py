r"""B 口出口段路面网格（B1a：跨线段箱梁收薄 + 纵坡重解）

与入场段 build_entry_mesh_v12.py 同一套做法：截面自适应细分（TOL_FOLD 1.5 mm / MAX_STEP 0.70 m）、
横坡内倾、flat 法线、UV0/UV1、端口逐位对齐。差别只有三处：

  1. 端口在**首端**：P[0]=PORT_B、T[0]=PORT_T、UPV[0]=PORT_U、width[0]=20.0 全部强制；
     横坡从端口的 +11.35° 用 300 m 平滑收敛到本段几何横坡（右弯内倾，-5° 封顶）。
  2. 箱梁深度是**逐截面变量**（design_exit_final.json: girder_depth）：
     端口 5.0 m → 0.6 m（s=38）→ 保持到 s=130 → 回到 5.0 m（s=185）。
     跨线段收薄是为了给入场段那条被 17.95° 横坡抬高的护栏让出净空。
  3. UV 的 v 直接从主赛道接续（A0_UV = 2502.662，主赛道 B 口顶面实测值），
     不再像入场段那样把 v 归零到接缝——否则虚线相位在接缝处会跳 24.66 m。

运行：
  "D:/steam/steamapps/common/Blender/blender.exe" -b --factory-startup \
      --python "D:/Unity/vr_racing/Docs/Design/TrackExtB/build_exit_mesh.py"
"""
import sys
import os

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExtB"
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import bpy
import bmesh
import json
import math
import numpy as np

import exit_frames as EF

FBX = os.path.join(HERE, "exit_1300.fbx")
META = os.path.join(HERE, "exit_1300_mesh.json")

F = EF.build()
P, T, UPV, RIGHT = F["P"], F["T"], F["UPV"], F["RIGHT"]
width, alpha, ALONG = F["width"], F["alpha"], F["ALONG"]
hw, ho, BODY = F["hw"], F["ho"], F["girder_depth"]
n = len(P)
W_WALL_IN = F["w_wall_in"]
W_KERB_OUT = F["w_kerb_out"]
DECK_THICK = EF.DECK_THICK
WALL_H, WALL_FOOT = EF.WALL_H, EF.WALL_FOOT
KERB_H, KERB_DEPTH = EF.KERB_H, EF.KERB_DEPTH
BODY_INSET = EF.BODY_INSET

print("\n".join("DIAG " + s for s in F["diag"]))
print("DIAG girder: s=0 ->%.2f m | min %.2f m @ s=%.0f | s=185 ->%.2f m"
      % (BODY[0], BODY.min(), F["s_sub"][int(np.argmin(BODY))], BODY[int(np.searchsorted(F["s_sub"], 185))]))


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
    secs = np.asarray(sections, dtype=float)          # (ns,4,3) Unity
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

    # UV：vi = i*4 + c，c: 0=(a,top) 1=(b,top) 2=(b,bot) 3=(a,bot)
    # a 侧 = 驾驶员右侧（RIGHT 指驾驶员左），u=w 在 a 侧、u=0 在 b 侧 = 左侧，与主赛道一致。
    # v 直接接主赛道的弧长（A0_UV），不再归零。
    w = np.linalg.norm(secs[:, 1] - secs[:, 0], axis=1)
    h = np.linalg.norm(secs[:, 3] - secs[:, 0], axis=1)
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
            along = float(ALONG[i])
            if k in (0, 2):
                b_side = c in (1, 2)
                uv0.data[lp].uv = (0.0 if b_side else float(w[i]), along)
                uv1.data[lp].uv = (0.0 if b_side else 1.0, along)
            else:
                bot = c in (2, 3)
                uv0.data[lp].uv = (along, float(h[i]) if bot else 0.0)
                uv1.data[lp].uv = (along, 1.0 if bot else 0.0)

    ob = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.data.materials.append(mat)
    for poly in mesh.polygons:
        poly.use_smooth = False          # flat：顶面法线 = 截面法向，接缝与主赛道逐点一致
    return ob


def ribbon(name, a_fn, b_fn, top_fn, bot_fn, mat, cap_start, cap_end):
    secs = []
    for i in range(n):
        a, b = a_fn(i), b_fn(i)
        t, bo = top_fn(i), bot_fn(i)
        secs.append((
            P[i] + RIGHT[i] * a + UPV[i] * t,
            P[i] + RIGHT[i] * b + UPV[i] * t,
            P[i] + RIGHT[i] * b + UPV[i] * bo,
            P[i] + RIGHT[i] * a + UPV[i] * bo,
        ))
    return tube_object(name, secs, mat, cap_start, cap_end), np.asarray(secs)


mat_deck = make_material("M_ExitDeck", (0.36, 0.37, 0.385), 0.82)
mat_body = make_material("M_ExitBody", (0.27, 0.28, 0.30), 0.86)
mat_rail = make_material("M_ExitRail", (0.66, 0.66, 0.64), 0.62)
mat_kerb = make_material("M_ExitKerb", (0.55, 0.55, 0.53), 0.75)


def const(v):
    return lambda i: v


specs = [
    # name, a, b, top, bot, mat, cap_start, cap_end
    ("Exit_Deck", lambda i: -ho[i], lambda i: ho[i], const(0.0), const(-DECK_THICK),
     mat_deck, False, True),
    ("Exit_Body", lambda i: -(ho[i] - BODY_INSET), lambda i: ho[i] - BODY_INSET,
     const(-DECK_THICK), lambda i: -DECK_THICK - BODY[i], mat_body, False, True),
    ("Exit_Wall_L", lambda i: -ho[i], lambda i: -W_WALL_IN[i],
     const(WALL_H), const(-DECK_THICK - WALL_FOOT), mat_rail, False, True),
    ("Exit_Wall_R", lambda i: W_WALL_IN[i], lambda i: ho[i],
     const(WALL_H), const(-DECK_THICK - WALL_FOOT), mat_rail, False, True),
    ("Exit_Kerb_L", lambda i: -W_KERB_OUT[i], lambda i: -hw[i],
     const(KERB_H), const(-KERB_DEPTH), mat_kerb, False, True),
    ("Exit_Kerb_R", lambda i: hw[i], lambda i: W_KERB_OUT[i],
     const(KERB_H), const(-KERB_DEPTH), mat_kerb, False, True),
]
objs, start_ring = [], {}
for nm, a_fn, b_fn, top_fn, bot_fn, mat, cs, ce in specs:
    ob, secs = ribbon(nm, a_fn, b_fn, top_fn, bot_fn, mat, cs, ce)
    objs.append(ob)
    ring = secs[0] - EF.PORT_POS
    start_ring[nm] = np.column_stack([ring @ EF.PORT_R, ring @ EF.PORT_U, ring @ EF.PORT_T])

# ---------------------------------------------------------------- 墙顶钢管栏杆（2026-12-01）
# 用户：「高架桥那里，桥的边缘还是加点围栏吧」。
# 现有是 1.15 m 实体防撞墙（Exit_Wall_L/R，带 MeshCollider）。在其顶面再加一道
# 立柱 + 三道横杆的钢管栏杆到 1.75 m：不挡视线、能看见海，跨海段读起来才像真高架。
FENCE_TOP = 1.75
RAIL_H = (1.32, 1.51, 1.70)      # 三道横杆中心高（相对桥面，m）
RAIL_R = 0.035                   # 横杆半截面 0.07×0.07
POST_W = 0.05                    # 立柱半宽 0.10
POST_T = 0.05                    # 立柱沿路半厚 0.10
STEP_M = 4.0                     # 立柱 / 横杆采样间距（R=650 时 4 m 弦高仅 3 mm）


class Acc:
    """极简四边形累加器（栏杆是一个对象，横杆 + 立柱都塞进去）"""

    def __init__(self):
        self.v = []
        self.f = []

    def ring_tube(self, rings, cap_start=False, cap_end=False):
        base = len(self.v)
        for rg in rings:
            self.v.extend(tuple(p) for p in rg)
        n = len(rings)
        for i in range(n - 1):
            for j in range(4):
                j2 = (j + 1) % 4
                self.f.append((base + i * 4 + j, base + i * 4 + j2,
                               base + (i + 1) * 4 + j2, base + (i + 1) * 4 + j))
        if cap_start:
            self.f.append((base + 3, base + 2, base + 1, base + 0))
        if cap_end:
            b = base + (n - 1) * 4
            self.f.append((b, b + 1, b + 2, b + 3))

    def mesh(self, name, mat):
        me = bpy.data.meshes.new(name)
        # 坑：这里攒的顶点是 **Unity 世界坐标**，必须先 to_bl() 再做 FBX 轴变换，
        # 否则导出后会被 (-x, z, -y) 翻到镜像位置（栏杆跑到 +x、y 变成 -154，画面里直接消失）。
        me.from_pydata([tuple(v) for v in to_bl(np.asarray(self.v))], [], self.f)
        me.validate()
        me.update()
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        uv0 = me.uv_layers.new(name="UVMap")
        uv1 = me.uv_layers.new(name="UV1")
        for p in me.polygons:
            for lp in p.loop_indices:
                x, y, z = me.vertices[me.loops[lp].vertex_index].co
                uv0.data[lp].uv = (x * 0.25, y * 0.25)
                uv1.data[lp].uv = (0.5, 0.5)
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        ob.data.materials.append(mat)
        for poly in me.polygons:
            poly.use_smooth = False
        return ob


def square(i, ac, tc, a0, t0):
    """第 i 站上以 (ac, tc) 为中心的 4 角环，半宽 a0 / 半高 t0（沿 RIGHT / UPV）"""
    c = P[i]
    return [c + RIGHT[i] * (ac - a0) + UPV[i] * (tc - t0),
            c + RIGHT[i] * (ac + a0) + UPV[i] * (tc - t0),
            c + RIGHT[i] * (ac + a0) + UPV[i] * (tc + t0),
            c + RIGHT[i] * (ac - a0) + UPV[i] * (tc + t0)]


S_SUB = F["s_sub"]
IDX = list(np.searchsorted(S_SUB, np.arange(0.0, S_SUB[-1], STEP_M)))
if IDX[-1] != len(P) - 1:
    IDX.append(len(P) - 1)


def build_fence():
    acc = Acc()
    for sgn in (-1.0, 1.0):
        ac_of = lambda i: sgn * (ho[i] - EF.WALL_T / 2)
        # 三道横杆（连续方管）
        for h in RAIL_H:
            acc.ring_tube([square(i, ac_of(i), h, RAIL_R, RAIL_R) for i in IDX],
                          cap_start=False, cap_end=False)
        # 立柱：每 4 m 一根，从墙顶 1.14 到 1.75（下端埋进墙 1 cm 防缝）
        for i in IDX:
            ac = ac_of(i)
            c0 = P[i] - T[i] * POST_T
            c1 = P[i] + T[i] * POST_T
            a_lo, a_hi = ac - POST_W, ac + POST_W
            ring0 = [c0 + RIGHT[i] * a_lo + UPV[i] * 1.14,
                     c0 + RIGHT[i] * a_hi + UPV[i] * 1.14,
                     c0 + RIGHT[i] * a_hi + UPV[i] * FENCE_TOP,
                     c0 + RIGHT[i] * a_lo + UPV[i] * FENCE_TOP]
            ring1 = [c1 + RIGHT[i] * a_lo + UPV[i] * 1.14,
                     c1 + RIGHT[i] * a_hi + UPV[i] * 1.14,
                     c1 + RIGHT[i] * a_hi + UPV[i] * FENCE_TOP,
                     c1 + RIGHT[i] * a_lo + UPV[i] * FENCE_TOP]
            acc.ring_tube([ring0, ring1], cap_start=True, cap_end=True)
    return acc.mesh("Exit_Fence", mat_rail)


fence = build_fence()
objs.append(fence)
print("DIAG fence: rails %s | 立柱 %d 根/侧 | tris=%d"
      % (list(RAIL_H), len(IDX), len(fence.data.polygons) * 2))

print("DIAG start ring (s=横向[PORT_R, 指驾驶员左], n=法向, a=沿路) —— 应与主赛道 B 口断面一致")
for nm, r in start_ring.items():
    print("  %-12s" % nm + "  ".join("(%.3f,%.3f,%.3f)" % tuple(c) for c in r))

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

quads = sum(len(ob.data.polygons) for ob in objs)
meta = {
    "source": "design_exit_final.json", "fbx": os.path.basename(FBX),
    "sections": n, "sections_design": F["n_design"],
    "subdiv": {"tol_fold_mm": EF.TOL_FOLD * 1000, "max_sub_per_node": F["max_sub"],
               "fold_max_mm": round(float(F["fold"].max() * 1000), 2),
               "fold_p95_mm": round(float(np.percentile(F["fold"], 95) * 1000), 2),
               "max_step_m": round(float(F["max_step"]), 3)},
    "length_m": round(float(F["s_sub"][-1]), 1),
    "quads": quads,
    "width_m": [round(float(width.min()), 2), round(float(width.max()), 2)],
    "girder_depth_m": {"at_port": round(float(BODY[0]), 2),
                       "min": round(float(BODY.min()), 2),
                       "back_to_full_at_s": 185.0},
    "bank_deg": {"at_port": round(math.degrees(float(alpha[0])), 2),
                 "max": round(float(np.abs(np.degrees(alpha)).max()), 2)},
    "unity_start": [round(float(v), 4) for v in P[0]],
    "unity_end": [round(float(v), 4) for v in P[-1]],
    "along_range_m": [round(float(ALONG[0]), 3), round(float(ALONG[-1]), 3)],
    "objects": [ob.name for ob in objs],
    "uv_layers": ["UVMap", "UV1"],
    "uv_convention": {"uv0_top": "u=横向米(0=驾驶员左侧,与主赛道一致), v=沿路米(接续主赛道 B 口 2502.662)",
                      "uv0_side": "u=沿路米(接续), v=高度米",
                      "uv1_top": "u=横向归一化(0=左,1=右), v=沿路米(接续)"},
    "start_ring_port_frame": {k: [[round(float(x), 3) for x in c] for c in v]
                              for k, v in start_ring.items()},
    "unity_materials": {"Exit_Deck": "M_Track_Asphalt", "Exit_Body": "M_Track_BodySide",
                        "Exit_Wall_L": "M_Track_Rail", "Exit_Wall_R": "M_Track_Rail",
                        "Exit_Kerb_L": "M_Track_Kerb", "Exit_Kerb_R": "M_Track_Kerb"},
}
json.dump(meta, open(META, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print("EXPORTED", FBX, "quads/tris =", quads, "x6 objects =", quads * 2)
