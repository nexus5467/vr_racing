r"""
入场段路面网格 v7（UV0/UV1 与主赛道统一：横向不镜像、沿路相位归零）
==================================================================
起因（2026-11-28 第四次反馈）：接缝处有一条**浅色分界线**。几何已平（§12.6x），
剩下的是贴图不连续。

实测接缝断面（Unity，Rtrue=cross(up,PT) 为驾驶员右侧）：

  主赛道 Road_Deck   lat=-10.112 → uv0 u=0.000,  v=0.000   uv1 x=0.0, y=0.0
                     lat=+10.112 → uv0 u=21.260, v=0.000   uv1 x=1.0, y=0.0
  入场段 Entry_Deck  lat=-10.112 → uv0 u=21.260, v=5670.0  uv1 x=1.0, y=5670.0
                     lat=+10.112 → uv0 u=0.000,  v=5670.0  uv1 x=0.0, y=5670.0

两处不一致：
  1) 横向 u 完全镜像（主赛道 0 点在左，入场段 0 点在右）→ 沥青纹理左右翻转；
  2) 沿路 v 差 5670 m，而 _TileScale=0.125（8 m 一个 tile），5670/8=708.75
     → 纹理沿路错开 6 m，接缝两侧采到不同亮度的纹素 → 一条浅色带。

v7 只改 UV 写入（几何、横坡、宽度、截面、端环、标架全部不动）：
  - 顶面 u：0 与 w 互换（把 0 点从右侧挪到左侧，与主赛道一致）
  - 顶/侧面沿路：along - ALONG[-1]，使接缝处 v = 0，与主赛道 PORT_A 的弧长起点对齐
  - UV1 同步处理（横向 0/1 互换 + 沿路平移）；主赛道 PORT_A 的 s 起点为 0，
    平移量 5670 = 3×1890 = 14×405，所以红白路缘(3 m)与虚线(14 m)相位本来就连续，平移不破坏。
  - 端盖（末圈封口）不走 UV 规则，保持原世界投影。

v6 的成果保留：横坡内倾、V_DESIGN=25.814、BANK_MAX=5°、END_BLEND=300 m。

运行：
  "D:/steam/steamapps/common/Blender/blender.exe" -b --factory-startup \
      --python "D:/Unity/vr_racing/Docs/Design/TrackExt/build_entry_mesh_v7.py"
"""

import bpy
import bmesh
import json
import math
import os
import numpy as np

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
JSON = os.path.join(HERE, "design_h550w.json")
FBX = os.path.join(HERE, "entry_h550w_v7.fbx")
META = os.path.join(HERE, "entry_h550w_v7_mesh.json")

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
    "sections": n, "sample_m": round(float(DS), 4), "length_m": round(float(st[-1]), 1),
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
