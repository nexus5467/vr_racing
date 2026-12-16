# -*- coding: utf-8 -*-
"""出口段桥墩生成器（Blender）：读 pier_plan.json，输出 exit_piers.fbx + exit_piers_mesh.json

每根墩 = 盖梁（水平箱） + 独柱（顶面贴在倾斜的箱梁底面上、底面水平），都是闭合体。
    blender -b -P build_pier_mesh.py
"""
import bpy, bmesh, json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = r"D:\Unity\vr_racing\Assets\_Game\Environment\NewTrack\StoneForest"
FBX = os.path.join(OUT_DIR, "exit_piers.fbx")

P = json.load(open(os.path.join(HERE, "pier_plan.json"), encoding="utf-8"))
ST = P["stations"]
HL, HW_TOP = P["HL"], P["HW_TOP"]
HL_BOT, HW_BOT = P["HL_BOT"], P["HW_BOT"]
PIER_BOT = P["PIER_BOT"]
DECK_THICK = P["deck_thick"]

CAP_HL, CAP_HW, CAP_H = 3.6, 6.1, 1.6     # 盖梁：顺桥向半长 / 横桥向半宽 / 厚（沿 U 量）
EMBED = 0.10                              # 顶面顶进箱梁 0.1 m：既消共面 z-fighting，又不留缝


def to_bl(v):
    """Unity (X,Y,Z) -> Blender (-X,-Z,Y)。"""
    v = np.asarray(v, dtype=float)
    return np.stack([-v[..., 0], -v[..., 2], v[..., 1]], axis=-1)


for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
for me in list(bpy.data.meshes):
    bpy.data.meshes.remove(me)

verts, faces = [], []


def add_loft(top4, bot4):
    b = len(verts)
    for v in list(top4) + list(bot4):
        verts.append(tuple(v))
    # 上下封盖
    faces.append((b + 0, b + 1, b + 2, b + 3))
    faces.append((b + 7, b + 6, b + 5, b + 4))
    # 侧面显式三角化（顶面倾斜 → 四边形不共面）
    for j in range(4):
        j2 = (j + 1) % 4
        faces.append((b + j, b + j2, b + 4 + j2))
        faces.append((b + j, b + 4 + j2, b + 4 + j))


def hdir(v):
    h = np.array([v[0], 0.0, v[2]])
    n = np.linalg.norm(h)
    return h / n if n > 1e-9 else np.array([1.0, 0.0, 0.0])


rows = []
for s in ST:
    p = np.asarray(s["P"], float)
    t3 = np.asarray(s["T"], float); t3 /= np.linalg.norm(t3)   # 完整 3D 轴（含纵坡）
    r3 = np.asarray(s["R"], float); r3 /= np.linalg.norm(r3)
    u = np.asarray(s["U"], float)
    gd = s["gd"]
    t = hdir(s["T"]); r = hdir(s["R"])                          # 水平轴（用于水平底面/盖梁）

    # ---- 柱：顶面 4 角贴在箱梁底面（局部 (-(DECK_THICK+gd))·U 平面，必须用 3D 轴才有横坡）
    def top_pt(df, da):
        return p - (DECK_THICK + gd) * u + df * t3 + da * r3
    top = [top_pt(-HL, -HW_TOP), top_pt(-HL, HW_TOP), top_pt(HL, HW_TOP), top_pt(HL, -HW_TOP)]
    top_y = [float(v[1]) for v in top]
    top_max, top_min = max(top_y), min(top_y)

    bx, bz = float(p[0]), float(p[2])
    bot = [np.array([bx, PIER_BOT, bz]) + (-HL_BOT) * t + (-HW_BOT) * r,
           np.array([bx, PIER_BOT, bz]) + (-HL_BOT) * t + (HW_BOT) * r,
           np.array([bx, PIER_BOT, bz]) + (HL_BOT) * t + (HW_BOT) * r,
           np.array([bx, PIER_BOT, bz]) + (HL_BOT) * t + (-HW_BOT) * r]
    add_loft(top, bot)

    # ---- 盖梁：与箱梁底面平行的斜盖板（顶面顶进 0.1 m，底面沿 -U 下移 CAP_H）
    def cap_pt(df, da, drop):
        return p - (DECK_THICK + gd - EMBED + drop) * u + df * t3 + da * r3
    top_cap = [cap_pt(-CAP_HL, -CAP_HW, 0.0), cap_pt(-CAP_HL, CAP_HW, 0.0),
               cap_pt(CAP_HL, CAP_HW, 0.0), cap_pt(CAP_HL, -CAP_HW, 0.0)]
    bot_cap = [cap_pt(-CAP_HL, -CAP_HW, CAP_H), cap_pt(-CAP_HL, CAP_HW, CAP_H),
               cap_pt(CAP_HL, CAP_HW, CAP_H), cap_pt(CAP_HL, -CAP_HW, CAP_H)]
    add_loft(top_cap, bot_cap)
    cy_top = float(np.mean([v[1] for v in top_cap]))
    rows.append(dict(s=s["s"], x=bx, z=bz, top_max=top_max, top_min=top_min,
                     cap_top=cy_top, cap_bot=float(np.mean([v[1] for v in bot_cap])),
                     shaft_h=top_min - PIER_BOT))

mesh = bpy.data.meshes.new("Exit_Piers")
mesh.from_pydata([tuple(v) for v in to_bl(np.asarray(verts))], [], faces)
mesh.validate()
mesh.update()
bm = bmesh.new(); bm.from_mesh(mesh)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(mesh); bm.free()

mat = bpy.data.materials.new("M_PierStone")
mat.use_nodes = True
bsdf = next((nd for nd in mat.node_tree.nodes if nd.type == "BSDF_PRINCIPLED"), None)
if bsdf:
    bsdf.inputs["Base Color"].default_value = (0.435, 0.47, 0.495, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.85
mesh.materials.append(mat)

ob = bpy.data.objects.new("Exit_Piers", mesh)
bpy.context.collection.objects.link(ob)
bpy.context.view_layer.objects.active = ob
ob.select_set(True)

tris = sum(len(pg.vertices) - 2 for pg in mesh.polygons)
print(f"piers={len(ST)} verts={len(mesh.vertices)} faces={len(mesh.polygons)} tris={tris}")

bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.export_scene.fbx(
    filepath=FBX, use_selection=True, object_types={"MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    mesh_smooth_type="FACE", use_mesh_modifiers=True,
)

meta = dict(source="pier_plan.json", fbx=os.path.basename(FBX), piers=len(ST),
            verts=len(mesh.vertices), faces=len(mesh.polygons), tris=tris,
            dims=dict(HL=HL, HW_TOP=HW_TOP, HL_BOT=HL_BOT, HW_BOT=HW_BOT,
                      CAP_HL=CAP_HL, CAP_HW=CAP_HW, CAP_H=CAP_H, EMBED=EMBED,
                      PIER_BOT=PIER_BOT),
            rows=rows)
json.dump(meta, open(os.path.join(HERE, "exit_piers_mesh.json"), "w", encoding="utf-8"), indent=1)
print("wrote", FBX)
print(json.dumps([{k: (round(v, 2) if isinstance(v, float) else v) for k, v in r.items()} for r in rows[:3]], ensure_ascii=False))
