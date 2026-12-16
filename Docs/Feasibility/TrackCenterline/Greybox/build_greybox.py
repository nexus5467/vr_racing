"""
赛道中心线灰模 v0.2（开放段 · 变宽）
====================================
由 centerline_open.json 驱动：一条开口闭合线，入口 / 出口各一个接入口。
路面净宽：弯道 16 m、大直道 20 m，两侧各 1.0 m 缓冲；护栏随路面 banking 倾斜。
真实尺度、无砌筑细节、无成品材质；导出 FBX 供 Unity 下一轮接入。

运行：
  & "D:\\steam\\steamapps\\common\\Blender\\blender.exe" -b --factory-startup \
      --python "D:\\Unity\\vr_racing\\Docs\\Feasibility\\TrackCenterline\\Greybox\\build_greybox.py"
预览：先设 $env:PV='1'。
"""

import bpy
import bmesh
import json
import math
import os
import time

import numpy as np
from mathutils import Vector

T0 = time.time()
OUT = r"D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox"
OPEN_JSON = os.path.join(OUT, "centerline_open.json")
PREVIEW = os.environ.get("PV", "0") == "1"

G = 9.81
SAMPLES = 1600
CLOSED_SAMPLES = 4000
SHOULDER = 1.0          # 路面净宽以外、每侧的硬路肩宽度
DECK_THICK = 1.2
BODY_INSET = 0.02       # 侧墙相对甲板边缘内缩 2 cm，避免共面 z-fighting
BODY_DEPTH = 5.0

# 防撞墙（原来的薄护栏升级成实体墙）
WALL_T = 0.42           # 墙厚
WALL_H = 1.15           # 墙高（路面以上）
WALL_FOOT = 0.10        # 墙脚伸到甲板底面以下，避免与甲板底面共面

# 路缘石：占满墙内侧到路面边缘之间的硬路肩
KERB_W = SHOULDER - WALL_T + 0.01   # 多 1 cm 压进墙里，防止接缝
KERB_H = 0.075          # 高出路面
KERB_DEPTH = 0.35       # 埋进甲板的深度

with open(OPEN_JSON, "r", encoding="utf-8") as f:
    OPEN = json.load(f)
D = OPEN["design"]
SEG = OPEN["segment"]
PORTS = OPEN["ports"]
V_DESIGN = D["v_design_m_s"]
BANK_MAX = math.radians(D["bank_max_deg"])
W_MIN = D["clear_width_typical_m"]
W_MAX = D["clear_width_straight_m"]
R_W_MIN, R_W_MAX = D["width_radius_range_m"]
Z_AMP = D["z_amplitude_m"]
A1, P1, A2, P2, A3, P3 = D["height_harmonics"]
SCALE = D["plan_scale_m"]

for _ob in list(bpy.data.objects):
    bpy.data.objects.remove(_ob, do_unlink=True)
for _me in list(bpy.data.meshes):
    bpy.data.meshes.remove(_me)


# ------------------------------------------------------------------ 中心线
def resample(pts, n, closed=False):
    if closed:
        pts = np.vstack([pts, pts[:1]])
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    s = np.concatenate([[0.0], np.cumsum(seg)])
    st = np.linspace(0.0, s[-1], n, endpoint=True)
    return np.column_stack([np.interp(st, s, pts[:, k]) for k in range(3)])


def clear_width(radius):
    x = 1.0 / np.maximum(radius, 1e-6)
    t = np.clip((1.0 / R_W_MIN - x) / (1.0 / R_W_MIN - 1.0 / R_W_MAX), 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return W_MIN + (W_MAX - W_MIN) * t


def build_open():
    t = np.linspace(0.0, 2.0 * math.pi, 60000, endpoint=False)
    x = np.sin(t) + 2.0 * np.sin(2.0 * t)
    y = np.cos(t) - 2.0 * np.cos(2.0 * t)
    w = 1.0 + 0.16 * np.sin(t + 0.6)
    z = A1 * np.sin(t + P1) + A2 * np.sin(2.0 * t + P2) + A3 * np.sin(3.0 * t + P3)
    closed = np.column_stack([x * w * SCALE, y * w * SCALE, z * Z_AMP])
    total = float(np.linalg.norm(np.diff(np.vstack([closed, closed[:1]]), axis=0), axis=1).sum())
    closed = resample(closed, CLOSED_SAMPLES, closed=True)
    closed = closed[:-1]                              # 回到不重复的 n 点
    ds0 = total / len(closed)

    i0 = int(round(SEG["start_s_m"] / ds0)) % len(closed)
    m = int(round(SEG["removed_arc_m"] / ds0))
    keep = np.arange(i0, i0 + len(closed) - m + 1) % len(closed)
    poly = closed[keep]
    pts = resample(poly, SAMPLES)
    ds = np.linalg.norm(np.diff(pts, axis=0), axis=1).mean()

    t1 = np.gradient(pts, axis=0)
    t1 /= np.linalg.norm(t1, axis=1)[:, None]
    dt = np.gradient(t1, axis=0) / ds

    up = np.array([0.0, 0.0, 1.0])
    u0 = up[None, :] - (t1 @ up)[:, None] * t1
    u0 /= np.linalg.norm(u0, axis=1)[:, None]
    r0 = np.cross(t1, u0)

    th, th2 = t1[:, :2], dt[:, :2]
    k = (th[:, 0] * th2[:, 1] - th[:, 1] * th2[:, 0]) / (np.linalg.norm(th, axis=1) ** 3 + 1e-9)
    radius = 1.0 / np.maximum(np.abs(k), 1e-9)
    bank = np.minimum(np.arctan(np.abs(k) * V_DESIGN ** 2 / G), BANK_MAX)
    width = clear_width(radius)

    alpha = -np.sign(k) * bank
    right = r0 * np.cos(alpha)[:, None] - u0 * np.sin(alpha)[:, None]
    upv = u0 * np.cos(alpha)[:, None] + r0 * np.sin(alpha)[:, None]

    # 两端对齐接口规格（位置 / 切线 / 法向 / 宽度），保证 FBX 与 JSON 一致
    for idx, port in ((0, PORTS[0]), (len(pts) - 1, PORTS[1])):
        pts[idx] = np.array(port["position_m"])
        t1[idx] = np.array(port["tangent"])
        upv[idx] = np.array(port["up"])
        right[idx] = np.array(port["right"])
        width[idx] = port["clear_width_m"]

    return {
        "pts": pts, "tangent": t1, "right": right, "up": upv,
        "r0": r0, "bank": bank, "curvature": k, "width": width,
        "ds": ds,
    }


# ------------------------------------------------------------------ 几何
def make_material(name, rgb, rough=0.75, metallic=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


def tube_object(name, sections, mat, cap=True):
    verts = []
    for sec in sections:
        verts.extend(sec)
    faces = []
    n = len(sections)
    for i in range(n - 1):
        for k in range(4):
            k2 = (k + 1) % 4
            faces.append((i * 4 + k, i * 4 + k2, (i + 1) * 4 + k2, (i + 1) * 4 + k))
    if cap:
        faces.append((0, 1, 2, 3))
        b = (n - 1) * 4
        faces.append((b + 3, b + 2, b + 1, b))

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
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
    for p in mesh.polygons:
        p.use_smooth = True
    try:
        bpy.context.view_layer.objects.active = ob
        ob.select_set(True)
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(26.0))
        ob.select_set(False)
    except Exception:
        pass
    return ob


def ribbon(name, cl, off_fn, top, bot, mat):
    """off_fn(i, cl) -> (inner_off, outer_off)，沿中心线扫一个矩形截面。"""
    P, R, U = cl["pts"], cl["right"], cl["up"]
    secs = []
    for i in range(len(P)):
        a, b = off_fn(i, cl)
        secs.append((
            P[i] + R[i] * a + U[i] * top,
            P[i] + R[i] * b + U[i] * top,
            P[i] + R[i] * b + U[i] * bot,
            P[i] + R[i] * a + U[i] * bot,
        ))
    return tube_object(name, secs, mat)


def box_along(name, origin, right, up, fwd, hr, hu, hf, mat):
    """以 (right, up, fwd) 为轴、以 origin 为中心的盒子。"""
    o = np.array(origin)
    r, u, f = np.array(right), np.array(up), np.array(fwd)
    corners = []
    for sf in (-1, 1):
        for su in (-1, 1):
            for sr in (-1, 1):
                corners.append(o + r * (sr * hr) + u * (su * hu) + f * (sf * hf))
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1),
             (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in corners], [], faces)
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
    return ob


def main():
    t = time.time()
    cl = build_open()
    W = cl["width"]

    mat_deck = make_material("M_Deck", (0.36, 0.37, 0.385), 0.82)
    mat_body = make_material("M_Body", (0.27, 0.28, 0.30), 0.86)
    mat_rail = make_material("M_Rail", (0.66, 0.66, 0.64), 0.62)
    mat_kerb = make_material("M_Kerb", (0.66, 0.13, 0.12), 0.62)

    def deck_off(i, cl):
        return -(cl["width"][i] * 0.5 + SHOULDER), (cl["width"][i] * 0.5 + SHOULDER)

    def body_off(i, cl):
        half = max(2.0, cl["width"][i] * 0.5 + SHOULDER - BODY_INSET)
        return -half, half

    def edge_of(cl, i):
        return cl["width"][i] * 0.5 + SHOULDER

    def wall_off(i, cl, s):
        """防撞墙：外侧与甲板边缘齐平，向内 WALL_T。"""
        w = edge_of(cl, i)
        return (w - WALL_T, w) if s > 0 else (-w, -w + WALL_T)

    def kerb_off(i, cl, s):
        """路缘石：从墙内侧面一直铺到路面边缘。"""
        w = edge_of(cl, i)
        outer = w - WALL_T + 0.01
        inner = w - SHOULDER
        return (inner, outer) if s > 0 else (-outer, -inner)

    objs = [
        ribbon("Road_Deck", cl, deck_off, 0.0, -DECK_THICK, mat_deck),
        ribbon("Ring_Body", cl, body_off, -DECK_THICK, -DECK_THICK - BODY_DEPTH, mat_body),
        ribbon("Kerb_L", cl, lambda i, c: kerb_off(i, c, -1), KERB_H, -KERB_DEPTH, mat_kerb),
        ribbon("Kerb_R", cl, lambda i, c: kerb_off(i, c, 1), KERB_H, -KERB_DEPTH, mat_kerb),
        ribbon("Guardrail_L", cl, lambda i, c: wall_off(i, c, -1),
               WALL_H, -DECK_THICK - WALL_FOOT, mat_rail),
        ribbon("Guardrail_R", cl, lambda i, c: wall_off(i, c, 1),
               WALL_H, -DECK_THICK - WALL_FOOT, mat_rail),
    ]
    print(f"[geo] open centerline + ribbons: {time.time() - t:.1f}s")

    # 接入口门架：让两张图和 FBX 里都能一眼找到接口位置
    mat_port = make_material("M_Port", (0.18, 0.19, 0.21), 0.7)
    for port in PORTS:
        pos = np.array(port["position_m"])
        rr = np.array(port["right"])
        uu = np.array(port["up"])
        tt = np.array(port["tangent"])
        half = port["deck_width_m"] * 0.5 + 0.7
        objs.append(box_along(f"{port['name']}_Frame_L", pos - rr * half + uu * 4.5,
                              rr, uu, tt, 0.45, 4.5, 0.45, mat_port))
        objs.append(box_along(f"{port['name']}_Frame_R", pos + rr * half + uu * 4.5,
                              rr, uu, tt, 0.45, 4.5, 0.45, mat_port))
        objs.append(box_along(f"{port['name']}_Frame_Top", pos + uu * 9.0,
                              rr, uu, tt, half, 0.45, 0.45, mat_port))

    P = cl["pts"]
    min_z, max_z = float(P[:, 2].min()), float(P[:, 2].max())
    bpy.ops.mesh.primitive_plane_add(size=16000, location=(0, 0, min_z - 38.0))
    ground = bpy.context.object
    ground.name = "Ground"
    ground.data.materials.append(make_material("M_Ground", (0.15, 0.15, 0.16), 0.95))

    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24 if PREVIEW else 48
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.02
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 6
    scene.render.resolution_x = 960 if PREVIEW else 1920
    scene.render.resolution_y = 540 if PREVIEW else 1080
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    try:
        scene.view_settings.view_transform = 'AgX'
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass
    scene.view_settings.exposure = 0.15

    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    wnt = world.node_tree
    wnt.nodes.clear()
    wout = wnt.nodes.new("ShaderNodeOutputWorld")
    wbg = wnt.nodes.new("ShaderNodeBackground")
    wtc = wnt.nodes.new("ShaderNodeTexCoord")
    wsep = wnt.nodes.new("ShaderNodeSeparateXYZ")
    wramp = wnt.nodes.new("ShaderNodeValToRGB")
    wramp.color_ramp.elements[0].position = 0.0
    wramp.color_ramp.elements[0].color = (0.62, 0.66, 0.70, 1.0)
    wramp.color_ramp.elements[1].position = 1.0
    wramp.color_ramp.elements[1].color = (0.20, 0.26, 0.33, 1.0)
    wnt.links.new(wtc.outputs["Generated"], wsep.inputs[0])
    wnt.links.new(wsep.outputs["Z"], wramp.inputs["Fac"])
    wnt.links.new(wramp.outputs["Color"], wbg.inputs["Color"])
    wbg.inputs["Strength"].default_value = 1.0
    wnt.links.new(wbg.outputs["Background"], wout.inputs["Surface"])
    scene.world = world

    sun_data = bpy.data.lights.new("Sun", 'SUN')
    sun_data.energy = 3.4
    sun_data.angle = math.radians(2.0)
    sun = bpy.data.objects.new("Sun", sun_data)
    bpy.context.collection.objects.link(sun)
    sun_dir = Vector((0.38, -0.52, 0.76)).normalized()
    sun.rotation_euler = sun_dir.to_track_quat('Z', 'Y').to_euler()

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.clip_start = 0.2
    cam_data.clip_end = 30000.0
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    def look_at(pos, target, lens):
        cam.location = Vector(pos)
        cam.data.lens = lens
        cam.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()

    def render(name):
        if os.environ.get("NORENDER", "0") == "1":
            print(f"[render] skip {name}")
            return
        scene.render.filepath = os.path.join(OUT, name)
        bpy.ops.render.render(write_still=True)
        print(f"[render] {name}.png  {time.time() - t:.1f}s")

    center = np.array([P[:, 0].mean(), P[:, 1].mean(), (min_z + max_z) * 0.5])
    size = float(max(P[:, 0].max() - P[:, 0].min(), P[:, 1].max() - P[:, 1].min()))
    ds = cl["ds"]

    # 1) 整体鸟瞰：三个圈、两处上下交叉、东侧开口
    look_at(center + np.array([0.95, -1.05, 0.50]) * (size * 0.92),
            center + np.array([0.0, 0.0, 4.0]), 45.0)
    render("shot_01_overall")

    # 2) 自交叉特写：选夹角最大的一处
    scored = []
    for c in OPEN["metrics"]["crossings"]:
        i = int(c["s_a_m"] / ds) % len(P)
        j = int(c["s_b_m"] / ds) % len(P)
        t1 = cl["tangent"][i][:2] / (np.linalg.norm(cl["tangent"][i][:2]) + 1e-9)
        t2 = cl["tangent"][j][:2] / (np.linalg.norm(cl["tangent"][j][:2]) + 1e-9)
        ang = math.degrees(math.acos(float(np.clip(abs(np.dot(t1, t2)), -1.0, 1.0))))
        scored.append((ang, c, i, j, t1, t2))
        print(f"[crossing] s={c['s_a_m']:.0f}/{c['s_b_m']:.0f} clear={c['clearance_m']:.1f}m angle={ang:.1f}deg")
    ang, c, i, j, t1, t2 = max(scored, key=lambda x: x[0])
    mid = (P[i] + P[j]) * 0.5
    b = t1 + t2
    b /= np.linalg.norm(b) + 1e-9
    side = np.array([-b[1], b[0], 0.0])
    sgn = 1.0 if float(np.dot(side[:2], mid[:2] - center[:2])) > 0.0 else -1.0
    look_at(mid + side * (size * 0.30 * sgn) + np.array([0.0, 0.0, 0.42 * size]),
            mid, 50.0)
    render("shot_02_crossing")

    # 3) 最紧弯：外侧上方 3/4，看清 banking、22 m 桥面与两侧护栏
    m = int(np.argmax(np.abs(cl["curvature"])))
    inward3 = -np.sign(cl["curvature"][m]) * cl["r0"][m]
    inward3 /= np.linalg.norm(inward3) + 1e-9
    r_m = 1.0 / (abs(cl["curvature"][m]) + 1e-9)
    look_at(P[m] - inward3 * (2.2 * r_m) + np.array([0.0, 0.0, 0.55 * r_m]),
            P[m] + np.array([0.0, 0.0, 2.0]), 45.0)
    render("shot_03_road")

    # 4) 高空斜俯视：看清三瓣自绕的拓扑与东侧开口
    look_at(center + np.array([0.55, -0.30, 0.95]) * (size * 1.15),
            center, 28.0)
    render("shot_04_ring")

    # 5) 接入口：从开口外侧 3/4 角度看清端口断面与门架
    pa = PORTS[0]
    p_pos = np.array(pa["position_m"])
    p_out = np.array(pa["outward"])
    p_up = np.array(pa["up"])
    p_right = np.array(pa["right"])
    look_at(p_pos + p_out * 50.0 + p_right * 26.0 + p_up * 20.0,
            p_pos + p_up * 3.0, 42.0)
    render("shot_05_port")

    # ---------------- FBX
    for ob in bpy.data.objects:
        ob.select_set(False)
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    fbx = os.path.join(OUT, "track_centerline_greybox.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx,
        use_selection=True,
        object_types={'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
    )
    for ob in objs:
        ob.select_set(False)

    tris = 0
    for ob in objs:
        ob.data.calc_loop_triangles()
        tris += len(ob.data.loop_triangles)
    stats = {
        "format": "track-greybox/0.2",
        "segment_length_m": round(float(SEG["length_m"]), 0),
        "removed_arc_m": round(float(SEG["removed_arc_m"]), 1),
        "clear_width_m": [round(float(W.min()), 2), round(float(W.max()), 2)],
        "deck_width_m": [round(float(W.min()) + 2 * SHOULDER, 2),
                         round(float(W.max()) + 2 * SHOULDER, 2)],
        "max_bank_deg": round(math.degrees(float(cl["bank"].max())), 1),
        "bbox_m": [round(float(P[:, 0].max() - P[:, 0].min()), 0),
                   round(float(P[:, 1].max() - P[:, 1].min()), 0),
                   round(max_z - min_z, 0)],
        "tris": tris,
        "objects": [o.name for o in objs],
        "ports": [{"name": p["name"], "position_m": p["position_m"],
                   "grade_pct": p["grade_pct"], "bank_deg": p["bank_deg"]} for p in PORTS],
        "fbx": os.path.basename(fbx),
        "render_seconds": round(time.time() - T0, 1),
    }
    with open(os.path.join(OUT, "stats_greybox.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=2)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "track_greybox.blend"))
    print(json.dumps(stats, ensure_ascii=False, indent=2))


main()
